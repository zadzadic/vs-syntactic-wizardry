"""Generate original anchor model and resolve its ingredients from the target game."""
import json, math, os, re, struct, zlib
from pathlib import Path

root = Path(__file__).resolve().parents[1]
domain = root / 'assets/syntacticwizardry'
game = Path(os.environ['VINTAGE_STORY'])

def save(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2) + '\n', encoding='utf-8')

# The localization uniquely identifies the vanilla sub-assembly, without guessing
# its variant number (which may change between supported game releases).
localizations = {}
for path in sorted(game.glob('assets/**/lang/en.json')):
    for match in re.finditer(r'"([^"\n]+)"\s*:\s*"((?:\\.|[^"\\])*)"', path.read_text(encoding='utf-8-sig')):
        localizations[match[1]] = match[2]
gear_keys = [k for k,v in localizations.items() if k.startswith('item-') and 'an exquisite planetary gear' in v.lower()]
assert len(gear_keys) == 1, f'Expected one planetary gear item, found: {gear_keys}'
glass_keys = [k for k,v in localizations.items() if k.startswith('block-glass-') and v.strip().lower() == 'glass']
if 'block-glass-plain' in localizations:
    glass_keys = ['block-glass-plain']
assert len(glass_keys) == 1, f'Expected one clear glass block, found: {glass_keys}'
gear = 'game:' + gear_keys[0][5:]
glass = 'game:' + glass_keys[0][6:]
print(f'Anchor ingredients: {gear}, {glass}, game:saw-*')
save(domain/'recipes/grid/dormantdimensionalanchor.json', {
    'ingredientPattern':'SGP', 'width':3, 'height':1, 'shapeless':True,
    'ingredients':{
        'S':{'type':'item','code':'game:saw-*','isTool':True,'toolDurabilityCost':1},
        'G':{'type':'block','code':glass},
        'P':{'type':'item','code':gear}
    },
    'output':{'type':'block','code':'syntacticwizardry:dormantdimensionalanchor','quantity':1}
})

def resolve_axial(label, predicate):
    keys = [k for k,v in localizations.items() if k.startswith('item-') and predicate(k,v.lower())]
    assert len(keys) == 1, f'Expected one {label}, found {keys}; related: {[(k,v) for k,v in localizations.items() if k.startswith("item-") and any(w in v.lower() for w in label.split())][:100]}'
    return 'game:' + keys[0][5:]

flux = resolve_axial('flux gap connector', lambda k,v: 'flux' in v and 'connector' in v)
copper = resolve_axial('copper rod', lambda k,v: ('copper' in k and 'rod' in k and 'rod' in v and 'copper' in v) or v.strip() == 'copper rod')
assert 'item-gear-temporal' in localizations
print(f'Axial Core ingredients: {flux}, game:gear-temporal, {copper}')

save(domain/'recipes/grid/axialcore.json', {
    'ingredientPattern':'_F_,TAT,_C_', 'width':3, 'height':3, 'shapeless':False,
    'ingredients':{
        'F':{'type':'item','code':flux},
        'T':{'type':'item','code':'game:gear-temporal'},
        'A':{'type':'block','code':'syntacticwizardry:activedimensionalanchor'},
        'C':{'type':'item','code':copper}
    },
    'output':{'type':'block','code':'syntacticwizardry:axialcore','quantity':1}
})

elements = []
directions = {'west':(-1,0,0),'east':(1,0,0),'down':(0,-1,0),'up':(0,1,0),'north':(0,0,-1),'south':(0,0,1)}
def box(name, lo, hi, tex, faces=None, rotation=None, renderpass=None):
    e = {'name':name,'from':[round(x,4) for x in lo],'to':[round(x,4) for x in hi],
         'faces':{f:{'texture':'#'+tex,'uv':[0,0,16,16]} for f in (faces or directions)}}
    if rotation:
        e.update(rotation)
    if renderpass is not None: e['renderPass'] = renderpass
    elements.append(e)

# Three satellite gears around one central sun gear. All rotate around the same
# Z axis and the assembly is held in the centre of the glass.
def cog(name,x,y,r,n,z0,z1):
    for i in range(n):
        angle = i*360/n
        box(name+'-spoke-'+str(i), [x-r*.30,y-r,z0],[x+r*.30,y+r,z1],
            'bronze', rotation={'rotationOrigin':[x,y,8],'rotationZ':angle})
    for i in range(n):
        box(name+'-tooth-'+str(i), [x-r*.24,y+r*.73,z0],[x+r*.24,y+r*1.14,z1],
            'gold', rotation={'rotationOrigin':[x,y,8],'rotationZ':i*360/n})
    box(name+'-axle',[x-.36,y-.36,z0-.35],[x+.36,y+.36,z1+.35],'steel')

cog('sun',8,8,1.3,8,7.15,8.85)
for i in range(3):
    a=math.radians(90+i*120)
    cog('planet-'+str(i),8+2.55*math.cos(a),8+2.55*math.sin(a),1.08,7,7.25,8.75)

# Hollow stepped sphere, exposing only exterior faces. Dithered glass stays
# visibly transparent even in item renderers that use alpha testing.
n=8
s=1.5
voxels={(x,y,z) for x in range(n) for y in range(n) for z in range(n)
        if sum((v-(n-1)/2)**2 for v in (x,y,z)) <= (n/2)**2}
for x,y,z in sorted(voxels):
    exposed=[face for face,(dx,dy,dz) in directions.items() if (x+dx,y+dy,z+dz) not in voxels]
    if not exposed: continue
    lo=[2+s*v for v in (x,y,z)]
    hi=[v+s for v in lo]
    box(f'glass-{x}-{y}-{z}',lo,hi,'glass',exposed,renderpass=2)

save(domain/'shapes/item/dormantdimensionalanchor.json',{
    'textureWidth':16,'textureHeight':16,
    'textures':{k:'syntacticwizardry:item/anchor-'+k for k in ('glass','bronze','gold','steel')},
    'elements':elements
})

# Preserve the old inventory model for migration. The placed model fills a
# single world cell and uses the transparent terrain pass for its shell.
for element in elements:
    for key in ('from', 'to', 'rotationOrigin'):
        if key in element:
            element[key] = [round(8 + (v - 8) * 4/3, 5) for v in element[key]]
    element['renderPass'] = 3 if element['name'].startswith('glass-') else 0
save(domain/'shapes/block/dormantdimensionalanchor.json',{
    'textureWidth':16,'textureHeight':16,
    'textures':{k:'syntacticwizardry:item/anchor-'+k for k in ('glass','bronze','gold','steel')},
    'elements':elements
})

# Activation replaces the central gear with an independently rendered, miniature
# vanilla Rift. The inventory model uses the Axial Core's static Rift sprite.
shell = [e for e in elements if e['name'].startswith('glass-')]
textures = {'glass':'syntacticwizardry:item/anchor-glass',
            'riftblack':'syntacticwizardry:block/axialrift'}
save(domain/'shapes/block/activedimensionalanchor.json',{
    'textureWidth':16,'textureHeight':16,'textures':textures,'elements':shell
})
elements = shell.copy()
box('rift-icon-ns',[3.5,3.5,7.99],[12.5,12.5,8.01],'riftblack',['north','south'],renderpass=2)
box('rift-icon-ew',[7.99,3.5,3.5],[8.01,12.5,12.5],'riftblack',['east','west'],renderpass=2)
save(domain/'shapes/block/activedimensionalanchor-inventory.json',{
    'textureWidth':16,'textureHeight':16,'textures':textures,'elements':elements
})

# Small original RGBA textures. Sparse opaque highlights + transparent glass
# preserve visibility of the gear with or without alpha blending.
def png(path, fn):
    size=16
    raw=b''.join(b'\x00'+bytes(c for x in range(size) for c in fn(x,y)) for y in range(size))
    def chunk(t,d):
        return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',size,size,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))

def glass_pixel(x,y):
    if (x,y) in ((2,2),(3,2),(2,3)): return (220,249,250,220)
    if (x+3*y)%19==0: return (157,213,220,140)
    return (143,208,218,22)

png(domain/'textures/item/anchor-glass.png',glass_pixel)
for name,base in [('bronze',(139,91,46)),('gold',(199,159,85)),('steel',(95,106,108))]:
    def pixel(x,y,base=base):
        bump=(x*13+y*7+x*y*3)%17-8
        return (*[min(255,max(0,c+bump)) for c in base],255)
    png(domain/f'textures/item/anchor-{name}.png',pixel)
