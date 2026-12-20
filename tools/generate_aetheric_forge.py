"""Generate the original 3-part Aetheric Forge in four directions."""
import copy
import json
import math
import struct
import zlib
from pathlib import Path

root = Path(__file__).resolve().parents[1] / "assets/syntacticwizardry"
textures = {
    "steel": "game:block/metal/tarnished/lead",
    "stone": "syntacticwizardry:block/forge-polished-stone",
    "brass": "game:block/metal/ingot/brass",
    "copper": "game:block/metal/sheet/copper1",
    "gold": "game:block/metal/sheet/gold1",
    "glass": "syntacticwizardry:item/anchor-glass",
    "rune": "syntacticwizardry:block/forge-rune",
}
def save(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2) + "\n")

def box(name, a, b, tex, **extra):
    faces = {k: {"texture": "#" + tex, "uv": [0,0,16,16]} for k in ("north","east","south","west","up","down")}
    if tex == "rune":
        for face in faces.values(): face["glow"] = 220
    return {"name": name, "from":list(a), "to":list(b), "rotationOrigin":list(a), "faces":faces, **extra}

def base():
    return [box("Chassis",(0,0,0),(16,1.1,16),"steel"),
            box("CopperTrim",(0,1.1,0),(16,1.5,16),"copper"),
            box("FrontPlate",(1,0.2,0),(15,1.05,.35),"brass")]
def duct(side):
    x=14 if side=="right" else 0
    return [box("Duct"+side,(x,1.5,6),(x+2,3,10),"copper")]

# Solid stone housing with a recessed descending feed channel.
left = base()
left += [box("LeftCheek",(0,1.5,0),(2,16,16),"stone"),
         box("RightCheek",(14,1.5,0),(16,16,16),"stone"),
         box("LowerBody",(2,1.5,0),(14,9,16),"stone")]
# Each slice leaves a narrow opening which descends toward the rear.
for i in range(16):
    z=i
    low=13.5-i*.25
    high=low+1.5
    left.append(box("SlitFloor"+str(i),(2,9,z),(14,low,z+1),"stone"))
    if high<16:
        left.append(box("SlitRoof"+str(i),(2,high,z),(14,16,z+1),"stone"))
left.append(box("SlitEnd",(2,9,15.75),(14,16,16),"stone"))

# Hollow, stepped circular cauldron, with a broad belly and reinforced rim.
middle = base()+duct("left")+duct("right")
middle.append(box("BowlFloor",(4,1.5,4),(12,2.4,12),"steel"))
for layer,(y,h,radius) in enumerate([(2.4,1,4.8),(3.4,1,5.7),(4.4,1,6.3),(5.4,1,6.6),(6.4,.7,6.3)]):
    for i in range(16):
        a=math.tau*i/16
        x,z=8+radius*math.cos(a),8+radius*math.sin(a)
        e=box(f"Bowl{layer}_{i}",(x-.65,y,z-1.4),(x+.65,y+h,z+1.4),"steel")
        e["rotationOrigin"]=[x,y,z]
        e["rotationY"]=-math.degrees(a)
        middle.append(e)
for i in range(16):
    a=math.tau*i/16
    x,z=8+6.3*math.cos(a),8+6.3*math.sin(a)
    e=box("Rim"+str(i),(x-.8,7.1,z-1.4),(x+.8,7.7,z+1.4),"brass")
    e["rotationOrigin"]=[x,7.1,z]
    e["rotationY"]=-math.degrees(a)
    middle.append(e)

# Distinct original glyph silhouettes: flat rows of luminous strokes.
glyphs=[
    ["101","101","111","001","001"],
    ["111","010","010","010","111"],
    ["110","101","110","101","110"],
    ["101","010","010","101","101"],
    ["011","100","111","001","110"],
    ["010","111","010","111","010"],
    ["100","110","101","110","100"],
    ["111","100","110","100","111"],
]
spiral=[]
for i in range(24):
    t=i/23
    theta=math.tau*2.15*t
    radius=4.4+2.2*min(1,t*3)
    x,z=8+radius*math.cos(theta),8+radius*math.sin(theta)
    y=3.05+11.95*t
    # A tangential glyph plane, with little depth so the strokes remain visible
    # from both sides; a common parent spins the helix.
    size=.30
    bars=[]
    for row,line in enumerate(glyphs[i%len(glyphs)]):
        col=0
        while col<3:
            if line[col]=="0": col+=1; continue
            end=col+1
            while end<3 and line[end]=="1": end+=1
            xx=x+(col-1.5)*size
            yy=y+(2-row)*size
            bars.append(box(f"Rune{i}Stroke{row}_{col}",(xx,yy,z-.065),(x+(end-1.5)*size,yy+size,z+.065),"rune"))
            col=end
    spiral.append({"name":f"Glyph{i}","from":[0,0,0],"to":[0,0,0],"rotationOrigin":[x,y,z],
                   "rotationY":-math.degrees(theta)+90,"faces":{},"children":bars})
runes={"name":"RuneSpiral","from":[0,0,0],"to":[0,0,0],"rotationOrigin":[8,8,8],"faces":{},"children":spiral}
animation={"name":"Forge Spiral","code":"forgespiral","quantityframes":144,"onActivityStopped":"Rewind","onAnimationEnd":"Repeat",
    "keyframes":[{"frame":f,"elements":{"RuneSpiral":{"rotationY":f*2.5,"rotationX":0,"rotationZ":0,"offsetX":0,"offsetY":0,"offsetZ":0}}} for f in range(0,144,6)]}

right=base()+duct("left")
right += [box("DisplayTray",(2,1.5,2),(14,2.4,14),"brass"),
          box("DisplayInset",(3,2.4,3),(13,2.7,13),"steel")]
for x in (1,14):
    for z in (1,14):
        right.append(box(f"Column{x}_{z}",(x,2.5,z),(x+1,14.6,z+1),"brass"))
right += [box("TopFront",(1,14.6,1),(15,15.2,2),"brass"),
          box("TopBack",(1,14.6,14),(15,15.2,15),"brass"),
          box("TopLeft",(1,14.6,2),(2,15.2,14),"brass"),
          box("TopRight",(14,14.6,2),(15,15.2,14),"brass"),
          box("LeftGlass",(1.45,3,2),(1.6,14.6,14),"glass",renderPass=3),
          box("RightGlass",(14.4,3,2),(14.55,14.6,14),"glass",renderPass=3),
          box("BackGlass",(2,3,14.4),(14,14.6,14.55),"glass",renderPass=3),
          box("TopGlass",(2,14.7,2),(14,14.85,14),"glass",renderPass=3)]

models={"left":left,"middle":middle,"active":middle+[runes],"right":right}
# Preserve old block IDs for existing worlds, but expose only the single cauldron.
standalone=[e for e in middle if not e["name"].startswith("Duct")]
models.update({"cauldron":standalone,"lit":standalone+[runes]})
for direction,angle in {"north":0,"east":-90,"south":180,"west":90}.items():
    for part,elements in models.items():
        if part in ("cauldron","lit") and direction!="north": continue
        code=f"aethericforge-{part}-{direction}"
        shape={"textureWidth":16,"textureHeight":16,"textures":textures,"elements":copy.deepcopy(elements)}
        if angle:
            shape["elements"]=[{"name":"ForgeOrientation","from":[0,0,0],"to":[0,0,0],"rotationOrigin":[8,8,8],"rotationY":angle,"faces":{},"children":shape["elements"]}]
        if part in ("active","lit"): shape["animations"]=[animation]
        save(root/"shapes/block"/(code+".json"),shape)
        b={"code":code,"class":"WizardryAethericForge","drawtype":"JSON","shape":{"base":"block/"+code},
           "placedPriorityInteract":True,"blockmaterial":"Metal","resistance":3,"maxstacksize":1,"replaceable":0,
           "creativeinventory":{"general":["*"]} if part=="cauldron" and direction=="north" else {},
           "textures":{k:{"base":v} for k,v in textures.items()},"sideopaque":{"all":False},"sidesolid":{"all":False},
           "collisionbox":{"x1":0,"y1":0,"z1":0,"x2":1,"y2":.48 if part in ("middle","active","cauldron","lit") else 1,"z2":1},
           "selectionbox":{"x1":0,"y1":0,"z1":0,"x2":1,"y2":1,"z2":1}}
        if part in ("left","cauldron","lit"): b["entityClass"]="WizardryAethericForge"
        if part in ("cauldron","lit"): b["entityBehaviors"]=[{"name":"Animatable"}]
        if part=="active":
            b["entityClass"]="WizardryForgeSpiral"
            b["entityBehaviors"]=[{"name":"Animatable"}]
        save(root/"blocktypes"/(code+".json"),b)
# A custom, flat lavender/cyan texture for the luminous runic strokes.
p=root/"textures/block/forge-rune.png"
p.parent.mkdir(parents=True,exist_ok=True)
n=16
raw=b"".join(b"\0"+bytes((180,149,255,255))*n for _ in range(n))
def chunk(k,d):return struct.pack(">I",len(d))+k+d+struct.pack(">I",zlib.crc32(k+d)&0xffffffff)
p.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",n,n,8,6,0,0,0))+chunk(b"IDAT",zlib.compress(raw))+chunk(b"IEND",b""))
assert len(spiral)==24
print("Generated Aetheric Forge block and shape variants.")

# Self-contained polished stone texture; avoids guessed vanilla asset paths.
p=root/"textures/block/forge-polished-stone.png"
raw=b"".join(b"\x00"+b"".join(bytes((v,v+2,v+5,255)) for x in range(n) for v in [83+((x*13+y*7+x*y*3)%9)]) for y in range(n))
p.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",n,n,8,6,0,0,0))+chunk(b"IDAT",zlib.compress(raw))+chunk(b"IEND",b""))
