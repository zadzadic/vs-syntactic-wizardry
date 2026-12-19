"""Generate mounted Switches and directional Axial Cores without changing legacy IDs."""
import copy
import itertools
import json
from pathlib import Path

assets = Path("assets/syntacticwizardry")
blocks = assets / "blocktypes"
shapes = assets / "shapes/block"

def load(path):
    return json.loads(path.read_text())

def save(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n")

def rotate(shape, rotations):
    # A zero-volume parent rotates the entire model, including its animated
    # joints. This is shared by terrain, inventory and animated tessellation.
    result = copy.deepcopy(shape)
    for axis, degrees in rotations:
        result["elements"] = [{
            "name": "MountRotation" + axis,
            "from": [0, 0, 0], "to": [0, 0, 0],
            "rotationOrigin": [8, 8, 8], "rotation" + axis: degrees,
            "faces": {}, "children": result["elements"]
        }]
    return result

def rotate_point(point, rotations):
    x,y,z = [v - 0.5 for v in point]
    for axis, degrees in rotations:
        for _ in range((degrees % 360) // 90):
            if axis == "X": y,z = -z,y
            if axis == "Y": x,z = z,-x
            if axis == "Z": x,y = -y,x
    return (x+0.5,y+0.5,z+0.5)

def rotate_box(box, rotations):
    points = [rotate_point(p, rotations) for p in itertools.product(
        (box["x1"],box["x2"]), (box["y1"],box["y2"]), (box["z1"],box["z2"]))]
    return {axis+str(i+1): round(fn(p[j] for p in points), 6)
            for i,fn in enumerate((min,max)) for j,axis in enumerate("xyz")}

switch = load(blocks / "knifeswitch.json")
switchshape = load(shapes / "knifeswitch.json")
# Face names indicate the outward normal, not the supporting block's side.
mounts = {
    "down": [("X",180)], "north": [("X",-90)],
    "south": [("X",90)], "east": [("X",-90),("Y",-90)],
    "west": [("X",-90),("Y",90)]
}
base_point = (0.5,0,0.5)
expected = {"down":(0.5,1,0.5), "north":(0.5,0.5,1),
            "south":(0.5,0.5,0), "east":(0,0.5,0.5), "west":(1,0.5,0.5)}
for face, rotations in mounts.items():
    code = "switchmounted-" + face
    assert rotate_point(base_point, rotations) == expected[face]
    b = copy.deepcopy(switch)
    b["code"] = code
    b["creativeinventory"] = {}
    b["shape"]["base"] = "block/" + code
    b["drops"] = [{"type":"block","code":"syntacticwizardry:switch-{rock}"}]
    for box_key in ("collisionbox","selectionbox"):
        b[box_key] = rotate_box(b[box_key], rotations)
    save(blocks / (code+".json"), b)
    save(shapes / (code+".json"), rotate(switchshape, rotations))

axial = load(blocks / "axialcore.json")
axialshape = load(shapes / "axialcore.json")
# Existing model's front plane faces north (-Z), its original ID is preserved.
for facing, angle in {"east":-90, "south":180, "west":90}.items():
    code = "axialcore-" + facing
    b = copy.deepcopy(axial)
    b["code"] = code
    b["creativeinventory"] = {}
    b["shape"]["base"] = "block/" + code
    b["drops"] = [{"type":"block","code":"syntacticwizardry:axialcore"}]
    save(blocks / (code+".json"), b)
    save(shapes / (code+".json"), rotate(axialshape, [("Y",angle)]))
print("Generated 5 mounted Switch shapes and 3 rotated Axial Core shapes.")
