#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
: "${VINTAGE_STORY:?Set VINTAGE_STORY to the Vintage Story install directory}"
python3 tools/generate_spellbook.py
python3 tools/generate_axialrift.py
python3 tools/generate_dimensional_anchor.py
python3 tools/validate_switch.py
python3 tools/generate_placement_variants.py
python3 tools/generate_aetheric_forge.py
python3 - <<'PYICON'
import pathlib,struct,zlib
p=pathlib.Path('assets/syntacticwizardry/textures/item/magicschema.png')
p.parent.mkdir(parents=True,exist_ok=True)
raw=b''.join(b'\x00'+b''.join(bytes((80,45,100,255) if 4<=x<=11 and 5<=y<=10 and (x+y)%3==0 else (224,199,147,255) if 2<=x<=13 and 1<=y<=14 else (0,0,0,0)) for x in range(16)) for y in range(16))
def chunk(k,d):return struct.pack('>I',len(d))+k+d+struct.pack('>I',zlib.crc32(k+d)&0xffffffff)
p.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',16,16,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))
PYICON
python3 - <<'PYPAPER'
import pathlib,struct,zlib
p=pathlib.Path('assets/syntacticwizardry/textures/item/parchment-sheet.png')
p.parent.mkdir(parents=True,exist_ok=True)
raw=b''.join(bytes([0])+b''.join(bytes((210+(x*7+y*11)%16,184+(x*7+y*11)%16,133+(x*7+y*11)%16,255)) for x in range(16)) for y in range(16))
def chunk(k,d):return struct.pack('>I',len(d))+k+d+struct.pack('>I',zlib.crc32(k+d)&0xffffffff)
p.write_bytes(bytes.fromhex('89504e470d0a1a0a')+chunk(b'IHDR',struct.pack('>IIBBBBB',16,16,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))
PYPAPER
dotnet build SyntacticWizardry.csproj -c Release
mkdir -p dist
python3 - <<'PY'
import pathlib,zipfile
p=pathlib.Path('.')
with zipfile.ZipFile('dist/vs_syntactic_wizardry_0.93-mod.zip','w',zipfile.ZIP_DEFLATED) as z:
 for f in [p/'modinfo.json',*sorted(p.glob('assets/**/*'))]:
  if f.is_file():z.write(f,f.as_posix())
 z.write('bin/Release/net10.0/SyntacticWizardry.dll','SyntacticWizardry.dll')
with zipfile.ZipFile('dist/vs_syntactic_wizardry_0.93-mod.zip') as z:
 import json
 assert z.testzip() is None
 import hashlib
 expected={line.split('  ',1)[1]:line.split('  ',1)[0] for line in pathlib.Path('tools/v076-assets.sha256').read_text().splitlines()}
 actual={name:hashlib.sha256(z.read(name)).hexdigest() for name in z.namelist() if name.startswith('assets/') and not name.endswith('/')}
 changed={'assets/syntacticwizardry/lang/en.json','assets/syntacticwizardry/itemtypes/spellbook.json','assets/syntacticwizardry/recipes/grid/spellbook.json','assets/syntacticwizardry/textures/item/spellbook.png'}
 changed.update({'assets/syntacticwizardry/shapes/item/spellbook.json','assets/syntacticwizardry/textures/item/spellbook-gold.png','assets/syntacticwizardry/textures/item/spellbook-paper.png'})
 changed.add('assets/syntacticwizardry/itemtypes/spellbook-colored.json')
 assert changed <= actual.keys()
 actual={k:v for k,v in actual.items() if k not in changed}
 expected={k:v for k,v in expected.items() if k not in changed}
 assert actual==expected, 'Packaged assets differ from v0.76: '+str(sorted(name for name in actual.keys() | expected.keys() if actual.get(name)!=expected.get(name)))
 print(f'Verified {len(actual)} packaged assets against v0.76')
 assert json.loads(z.read('modinfo.json'))['modid']=='syntacticwizardry'
 assert 'SyntacticWizardry.dll' in z.namelist()
 icons=[n for n in z.namelist() if n.startswith('assets/syntacticwizardry/textures/gui/components/') and n.endswith('.png')]
 assert len(icons)==28, f'Expected 28 component icons, got {len(icons)}'
 assert json.loads(z.read('assets/syntacticwizardry/blocktypes/dormantdimensionalanchor.json'))['sidesolid']['up'] is True
 for asset in ('itemtypes/dormantdimensionalanchor.json','blocktypes/dormantdimensionalanchor.json','shapes/block/dormantdimensionalanchor.json','shapes/item/dormantdimensionalanchor.json','blocktypes/activedimensionalanchor.json','shapes/block/activedimensionalanchor.json','shapes/block/activedimensionalanchor-inventory.json','recipes/grid/dormantdimensionalanchor-migrate.json','recipes/grid/dormantdimensionalanchor.json','recipes/grid/axialcore.json','textures/item/anchor-glass.png'):
  assert 'assets/syntacticwizardry/'+asset in z.namelist()
PY

