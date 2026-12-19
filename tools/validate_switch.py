"""Guard against incomplete animation channels and missing rock texture references."""
import json
import os
from pathlib import Path

assets = Path("assets/syntacticwizardry")
shape = json.loads((assets / "shapes/block/knifeswitch.json").read_text())
block = json.loads((assets / "blocktypes/knifeswitch.json").read_text())
recipe = json.loads((assets / "recipes/grid/knifeswitch.json").read_text())
for animation in shape["animations"]:
    frames = animation["keyframes"]
    assert frames[0]["frame"] == 0
    assert frames[-1]["frame"] == animation["quantityframes"] - 1
    for frame in frames:
        for element in frame["elements"].values():
            for axes in (("rotationX", "rotationY", "rotationZ"),
                         ("offsetX", "offsetY", "offsetZ"),
                         ("stretchX", "stretchY", "stretchZ")):
                if any(axis in element for axis in axes):
                    assert all(isinstance(element.get(axis), (int, float)) for axis in axes), (animation["code"], frame)
    assert abs(frames[-1]["elements"]["lever"]["rotationX"] - frames[0]["elements"]["lever"]["rotationX"]) == 180

rocks = recipe["ingredients"]["R"]["allowedVariants"]
assert rocks and "{rock}" in recipe["output"]["code"]
asset_root = Path(os.environ["VINTAGE_STORY"]) / "assets"
texture_dirs = list(asset_root.glob("*/textures/block/stone/rock"))
assert block["textures"]["base"]["base"] == "game:block/stone/rock/{rock}1"
if texture_dirs:
    for rock in rocks:
        assert any((folder / f"{rock}1.png").is_file() for folder in texture_dirs), f"Missing rock texture: {rock}1"
else:
    print("Server distribution has no rock texture directory; skipping PNG existence check.")
print("Switch animation and recipe validation passed.")
