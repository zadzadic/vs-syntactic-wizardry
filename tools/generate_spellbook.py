import pathlib, re, json, os, struct, zlib, copy

root = pathlib.Path(os.environ["VINTAGE_STORY"]) / "assets"
out = pathlib.Path("assets/syntacticwizardry")

def load_asset(path):
    text = path.read_text(encoding="utf-8-sig")
    text = re.sub(r'/\*.*?\*/|//[^\n]*', '', text, flags=re.S)
    text = re.sub(r'([{,]\s*)([A-Za-z_][\w-]*)(\s*:)', r'\1"\2"\3', text)
    text = re.sub(r"'([^'\n]*)'", lambda m: json.dumps(m.group(1)), text)
    text = re.sub(r',\s*([}\]])', r'\1', text)
    return json.loads(text)

def write_asset(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2) + "\n")

# Use the precise shape specified by the game's actual book item.
native = load_asset(root / "survival/itemtypes/lore/book.json")
lore = load_asset(root / "survival/itemtypes/lore/lore.json")
assert native["class"] == "ItemBook" and native["code"] == "book"
colors = next(v["states"] for v in native["variantgroups"] if v["code"] == "color")
lore_colors = next(v["states"] for v in lore["variantgroups"] if v["code"] == "color")
assert set(lore_colors) <= set(colors)
assert lore["shapeByType"]["lore-book-*"] == native["shape"]
shape = load_asset(root / "survival/shapes" / (native["shape"]["base"] + ".json"))
shape["textures"]["cover"] = "game:" + shape["textures"]["cover"]
shape["textures"]["gold"] = "syntacticwizardry:item/spellbook-gold"
shape["textures"]["paper"] = "syntacticwizardry:item/spellbook-paper"

# Add narrow raised metal edging to the outer faces of both existing covers.
# Child coordinates are relative to the parent cover's 'from', so the trim
# remains attached to it during an opening animation.
covers = {e["name"]: e for e in shape["elements"][0]["children"]}
def trim(cover, front):
    w, h, d = [b-a for a,b in zip(cover["from"], cover["to"])]
    x0, x1 = (-0.045, 0.0) if front else (w, w+0.045)
    inset, width = 0.12, 0.14
    def bar(name, y0, y1, z0, z1):
        return {"name": cover["name"] + " gold " + name,
                "from":[x0,y0,z0], "to":[x1,y1,z1],
                "faces":{f:{"texture":"#gold","uv":[0,0,1,1]} for f in ("north","east","south","west","up","down")}}
    cover["children"] = [
        bar("top", h-inset-width, h-inset, inset, d-inset),
        bar("bottom", inset, inset+width, inset, d-inset),
        bar("foredge", inset+width, h-inset-width, inset, inset+width),
        bar("spine edge", inset+width, h-inset-width, d-inset-width, d-inset)
    ]
trim(covers["cover front"], True)
trim(covers["cover back"], False)
# Articulate the real front cover about the native spine, not the empty root.
front = covers["cover front"]
# Vanilla hides both broad faces of the page block behind the covers.
# Give the newly exposed face a paper surface and line the inside cover.
covers["pages"]["faces"]["west"] = {"texture":"#paper","uv":[0,0,16,16]}
front["faces"]["east"] = {"texture":"#paper","uv":[0,0,16,16]}
front["rotationOrigin"] = [sum((front["from"][0],front["to"][0]))/2, front["from"][1], front["to"][2]]
shape["animations"] = []
for code in ("open", "close"):
    frames = []
    for frame in range(33):
        t = frame/32
        if code == "close": t = 1-t
        t = t*t*(3-2*t)
        frames.append({"frame":frame,"elements":{"cover front":{"rotationY":170*t}}})
    shape["animations"].append({"name":code,"code":code,"quantityframes":33,
        "onActivityStopped":"Stop","onAnimationEnd":"Hold","keyframes":frames})
write_asset(out / "shapes/item/spellbook.json", shape)

# Keep the original item code for existing worlds and existing inventories.
# New books have one variant per real vanilla colour, with exact recipes.
itempath = out / "itemtypes/spellbook.json"
item = {"code":"spellbook","class":"WizardrySpellbook","maxstacksize":1,
        "creativeinventory":{"general":["*"]},
        "shape":{"base":"syntacticwizardry:item/spellbook"},
        "textures":{"cover":{"base":"game:item/lore/normal-purple"},
                    "gold":{"base":"syntacticwizardry:item/spellbook-gold"},
                    "paper":{"base":"syntacticwizardry:item/spellbook-paper"}}}
for key in ("guiTransform", "tpHandTransform", "groundTransform"):
    item[key] = copy.deepcopy(native[key])
# The 1.22.7 EntityShapeRenderer.RenderItem uses (after the hand pose):
# T(origin) * S(scale) * T(attachmentPos / 16 + translation) * R * T(-origin).
# Both vanilla player hand attachment positions are zero. Scaling the item
# around its hand attachment therefore requires compensating its translation,
# not simply doubling scale (which moved v0.93 by -origin).
def enlarge_in_hand(transform, factor):
    scaled = copy.deepcopy(transform)
    old_scale = transform["scale"]
    scaled["scale"] = old_scale * factor
    for a in "xyz":
        origin = transform["origin"][a]
        old_translation = transform["translation"][a]
        scaled["translation"][a] = old_translation + (factor - 1) * origin / scaled["scale"]
        # Compare transformed samples in hand-space before/after scaling.
        # q is any rotated model point relative to the model origin; this
        # verifies the identity independently of rotation or animation pose.
        for q in (-0.5, 0.0, 0.5):
            before = origin + old_scale * (old_translation + q)
            after = origin + scaled["scale"] * (scaled["translation"][a] + q)
            assert abs(after - factor * before) < 1e-9
    return scaled

item["tpHandTransform"] = enlarge_in_hand(native["tpHandTransform"], 2)
# Correct sideways held orientation without changing the hand pivot or scale.
item["tpHandTransform"]["rotation"]["y"] += 90
# The actual player held-item renderer selects tpHandTransform in both
# camera modes. Do not replace the vanilla legacy FP transform with a
# scale-only definition; leave the game's default intact when unspecified.
if "fpHandTransform" in native:
    item["fpHandTransform"] = copy.deepcopy(native["fpHandTransform"])
write_asset(itempath, item)
variants = copy.deepcopy(item)
variants["code"] = "spellbook-colored"
variants["variantgroups"] = [{"code":"color","states":colors}]
variants["textures"]["cover"]["base"] = "game:item/lore/{color}"
write_asset(out / "itemtypes/spellbook-colored.json", variants)

recipes = []
for prefix, palette in (("book", colors), ("lore-book", lore_colors)):
    for color in palette:
        recipes.append({"ingredientPattern":"BKG","width":3,"height":1,"shapeless":True,
            "ingredients":{"B":{"type":"item","code":"game:"+prefix+"-"+color},
                           "K":{"type":"item","code":"game:knife-*","isTool":True,"toolDurabilityCost":1},
                           "G":{"type":"item","code":"game:nugget-gold"}},
            "output":{"type":"item","code":"syntacticwizardry:spellbook-colored-"+color,"quantity":1}})
write_asset(out / "recipes/grid/spellbook.json", recipes)
assert len({r["ingredients"]["B"]["code"] for r in recipes}) == len(recipes)
assert all(r["output"]["code"].endswith(r["ingredients"]["B"]["code"].split("book-",1)[1]) for r in recipes)
print(f"Spellbook: native shape {native['shape']['base']}, {len(colors)} colours, {len(recipes)} exact recipes, hand-anchored 2x transform {item['tpHandTransform']}")

# Retain the old packaged textures for compatibility; gold is used by trim.
p=out/"textures/item/spellbook.png"
p.parent.mkdir(parents=True,exist_ok=True)
def pixel(x,y):
 if not (2<=x<=13 and 1<=y<=14):return (0,0,0,0)
 if x==13 or y==14:return (213,190,144,255)
 if x==2 or x==3:return (48,25,66,255)
 if (x in (5,11) and y in (3,12)) or (x==8 and 5<=y<=10) or (y==7 and 6<=x<=10):return (211,168,62,255)
 return (84,42,110,255)
raw=b"".join(bytes([0])+b"".join(bytes(pixel(x,y)) for x in range(16)) for y in range(16))
def chunk(k,d):return struct.pack(">I",len(d))+k+d+struct.pack(">I",zlib.crc32(k+d)&0xffffffff)
p.write_bytes(bytes.fromhex("89504e470d0a1a0a")+chunk(b"IHDR",struct.pack(">IIBBBBB",16,16,8,6,0,0,0))+chunk(b"IDAT",zlib.compress(raw))+chunk(b"IEND",b""))

for name,color in [("gold",(211,168,62,255)),("paper",(224,209,171,255))]:
 raw=b"".join(bytes([0])+bytes(color)*16 for _ in range(16))
 (p.parent/("spellbook-"+name+".png")).write_bytes(bytes.fromhex("89504e470d0a1a0a")+chunk(b"IHDR",struct.pack(">IIBBBBB",16,16,8,6,0,0,0))+chunk(b"IDAT",zlib.compress(raw))+chunk(b"IEND",b""))

# Hand alignment regression checked by enlarge_in_hand during every build.
