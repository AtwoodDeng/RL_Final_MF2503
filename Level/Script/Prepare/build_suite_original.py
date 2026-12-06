"""Build an isolated PPO interaction harness against the calibrated Core."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import shutil
import subprocess
from level_challenge.config import OUT, REPO, read_json, write_json, file_hash
from pathlib import Path
root=Path(read_json(OUT/'suite_original_preparation_latest.json')['path'])
src=root/'frozen/harness_source';src.mkdir(exist_ok=False)
for folder in ['Tools/BattleLab/P10Battle.Harness','Research/Level/Script/Harness']:
    for path in (REPO/folder).glob('*.cs'):shutil.copy2(path,src/path.name)
# Recent shared Harness offers an unseeded random policy absent from the calibrated
# Core. Explicitly reject that unused mode; PPO and seeded policies are unchanged.
path=src/'HarnessBattle.cs';text=path.read_text(encoding='utf-8-sig')
assert text.count('return new FsRealRandomPolicy();')==1
text=text.replace('return new FsRealRandomPolicy();','throw new InvalidOperationException("Unseeded random is unavailable in this frozen PPO runtime.");')
path.write_text(text,encoding='utf-8')
(src/'Suite.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><AllowUnsafeBlocks>true</AllowUnsafeBlocks><AssemblyName>P10Battle.Harness</AssemblyName><DefineConstants>P10_BATTLE_LOG</DefineConstants><NoWarn>CS8632;CS0618;CS0168;CS0219;CS0414;CS0649;CS1591</NoWarn></PropertyGroup><ItemGroup><Reference Include="P10Framework"><HintPath>../lib/P10Framework.dll</HintPath></Reference><Reference Include="P10Battle.Core"><HintPath>../lib/P10Battle.Core.dll</HintPath></Reference></ItemGroup></Project>''',encoding='utf-8')
with (root/'logs/runtime_build.log').open('w',encoding='utf-8') as log:
    subprocess.run(['dotnet','build',str(src/'Suite.csproj'),'-c','Release','-o',str(root/'frozen/runtime'),
                    '--configfile',str(REPO/'Tools/BattleLab/NuGet.config'),'-p:NuGetAudit=false'],stdout=log,stderr=subprocess.STDOUT,check=True)
for name in ['P10Battle.Core.dll','P10Framework.dll']:
    assert file_hash(root/'frozen/lib'/name)==file_hash(root/'frozen/runtime'/name)
write_json(root/'config/runtime_manifest.json',dict(files={p.name:file_hash(p) for p in (root/'frozen/runtime').iterdir() if p.is_file()},
           sources={p.name:file_hash(p) for p in src.glob('*.cs')},compatibilityPatch='Reject unused unseeded-random policy; no Core modification'))
print(root/'frozen/runtime/P10Battle.Harness.dll')
