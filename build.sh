#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
: "${VINTAGE_STORY:?Set VINTAGE_STORY to the Vintage Story install directory}"
python3 tools/generate_axialrift.py
python3 tools/generate_dimensional_anchor.py
dotnet build SyntacticWizardry.csproj -c Release
mkdir -p dist
python3 - <<'PY'
import pathlib,zipfile
p=pathlib.Path('.')
with zipfile.ZipFile('dist/vs_syntactic_wizardry_0.23-mod.zip','w',zipfile.ZIP_DEFLATED) as z:
 for f in [p/'modinfo.json',*sorted(p.glob('assets/**/*'))]:
  if f.is_file():z.write(f,f.as_posix())
 z.write('bin/Release/net10.0/SyntacticWizardry.dll','SyntacticWizardry.dll')
with zipfile.ZipFile('dist/vs_syntactic_wizardry_0.23-mod.zip') as z:
 import json
 assert z.testzip() is None
 assert json.loads(z.read('modinfo.json'))['modid']=='syntacticwizardry'
 assert 'SyntacticWizardry.dll' in z.namelist()
 for asset in ('itemtypes/dormantdimensionalanchor.json','blocktypes/dormantdimensionalanchor.json','shapes/block/dormantdimensionalanchor.json','shapes/item/dormantdimensionalanchor.json','recipes/grid/dormantdimensionalanchor-migrate.json','recipes/grid/dormantdimensionalanchor.json','textures/item/anchor-glass.png'):
  assert 'assets/syntacticwizardry/'+asset in z.namelist()
PY
