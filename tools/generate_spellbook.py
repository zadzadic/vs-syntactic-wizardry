import pathlib,re,json,os,struct,zlib
root=pathlib.Path(os.environ["VINTAGE_STORY"])/"assets"
out=pathlib.Path("assets/syntacticwizardry")
books=set()
for p in root.rglob("*.json"):
 if "itemtypes" not in p.parts: continue
 s=p.read_text(encoding="utf-8-sig")
 if not re.search(r'["\']?class["\']?\s*:\s*["\'](?:ItemBook|ItemRandomLore)["\']',s): continue
 m=re.search(r'["\']?code["\']?\s*:\s*["\']([^"\']+)["\']',s)
 if m:
  code=m.group(1)
  if re.search(r'["\']?variantgroups["\']?\s*:',s,re.I): code+="*"
  books.add(code)
assert books,"No native book definitions found"
print("Native book codes:",sorted(books))
recipes=[]
for code in sorted(books):
 recipes.append({"ingredientPattern":"BKG","width":3,"height":1,"shapeless":True,"ingredients":{"B":{"type":"item","code":"game:"+code},"K":{"type":"item","code":"game:knife-*","isTool":True,"toolDurabilityCost":1},"G":{"type":"item","code":"game:nugget-gold"}},"output":{"type":"item","code":"syntacticwizardry:spellbook","quantity":1}})
(out/"recipes/grid/spellbook.json").write_text(json.dumps(recipes,indent=2))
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

# Resolve the vanilla book shape from the installed game assets.
candidates=sorted(p for p in root.rglob("book.json") if "shapes" in p.parts)
assert candidates,"Native book shape not found"
native=next((p for p in candidates if "item" in p.parts),candidates[0])
parts=native.relative_to(root).parts
shape_index=parts.index("shapes")
domain=parts[shape_index-1]
shape_code=domain+":"+("/".join(parts[shape_index+1:])[:-5])
itempath=out/"itemtypes/spellbook.json"
item=json.loads(itempath.read_text())
item["shape"]={"base":shape_code}
item.pop("textures",None)
for key in ("fpHandTransform","tpHandTransform","groundTransform","guiTransform"):
 item[key]={"scale":2}
itempath.write_text(json.dumps(item,indent=2))
print("Spellbook native shape:",shape_code)

# Preserve native geometry and texture references; articulate the upper cover.
def load_asset(path):
 text=path.read_text(encoding="utf-8-sig")
 text=re.sub(r'/\*.*?\*/|//[^\n]*','',text,flags=re.S)
 text=re.sub(r'([{,]\s*)([A-Za-z_][\w-]*)(\s*:)',r'\1"\2"\3',text)
 text=re.sub(r',\s*([}\]])',r'\1',text)
 return json.loads(text)
shape=load_asset(native)
print("Native book elements:",[(e.get("name"),e.get("from"),e.get("to")) for e in shape["elements"]])
for k,v in shape.get("textures",{}).items():
 if isinstance(v,str) and ":" not in v: shape["textures"][k]=domain+":"+v
elements=shape["elements"]
covers=[e for e in elements if any(w in e.get("name","").lower() for w in ("cover","lid","front","top")) and "from" in e and "to" in e]
if not covers: covers=[e for e in elements if "from" in e and "to" in e]
assert covers,"No articulated book geometry found"
# Choose the uppermost cover, with the thinnest dimension as the cover normal.
cover=min(covers,key=lambda e:min(e["to"][i]-e["from"][i] for i in range(3)))
normal=min(range(3),key=lambda i:cover["to"][i]-cover["from"][i])
parallel=[i for i in range(3) if i!=normal]
axis=max(parallel,key=lambda i:cover["to"][i]-cover["from"][i])
hinge=next(i for i in parallel if i!=axis)
cover=max(covers,key=lambda e:(e["from"][normal]+e["to"][normal])/2)
origin=[(cover["from"][i]+cover["to"][i])/2 for i in range(3)]
origin[hinge]=cover["from"][hinge]
cover["rotationOrigin"]=origin
name=cover["name"]
rotation="rotation"+"XYZ"[axis]
# Select rotation sign so the cover swings away from the page block.
sign=1 if (axis+1)%3==hinge else -1
shape["animations"]=[]
for code in ("open","close"):
 frames=[]
 for frame in range(16):
  t=frame/15
  if code=="close":t=1-t
  t=t*t*(3-2*t)
  frames.append({"frame":frame,"elements":{name:{rotation:sign*170*t}}})
 shape["animations"].append({"name":code,"code":code,"quantityframes":16,"onActivityStopped":"Stop","onAnimationEnd":"Hold","keyframes":frames})
(out/"shapes/item/spellbook.json").write_text(json.dumps(shape,indent=2))
item["shape"]={"base":"syntacticwizardry:item/spellbook"}
itempath.write_text(json.dumps(item,indent=2))
print("Animated native cover:",name,origin,rotation)
