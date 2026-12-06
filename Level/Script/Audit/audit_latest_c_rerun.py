"""Offline input coverage audit over existing A trajectories, no new combats."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import importlib.util
import json
from collections import Counter
from pathlib import Path
import sys

REPO=Path(__file__).resolve().parents[4]
OUT=REPO/'out/BattleLab/level_challenge'
package=Path(json.loads((OUT/'suite_original_preparation_latest.json').read_text(encoding='utf-8'))['path'])
source=package/'frozen/python_source/Research/Level/Script'
sys.path.insert(0,str(REPO/'Research/Level/Script'))
from level_challenge import config
config.REPO=REPO;config.OUT=OUT
from level_challenge.contracts import encoder_for
from level_challenge.config import read_json,write_json,file_hash
spec=importlib.util.spec_from_file_location('level_challenge.bc_skill_value',REPO/'Research/Level/Script/level_challenge/observation_skill_value.py')
module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module)
pointer=read_json(REPO/'Analysis/Data/Latest/database_manifest.json')
manifest_path=REPO/'Analysis/Data/Latest'/pointer['publishedManifest']
assert file_hash(manifest_path)==pointer['manifestSha256']
manifest=read_json(manifest_path)
library=manifest_path.parent/'skill_references.json'
assert file_hash(library)==manifest['files']['skill_references.json']
result=dict(source=str(library),sha256=file_hash(library),manifest=manifest,stages={},
            note='Published nine-metric reviewed gains, 82 dimensions, property channel masking')
for stage in [662301,664301,665301,661301]:
    a=Path(read_json(OUT/('hero_upgrade_A_latest.json' if stage==662301 else f'serial_{stage}_A_latest.json'))['path'])
    schema=read_json(package/'config/schema.json')
    base,_,_=encoder_for(dict(obsVersion='level_minimal_events_v4',representation='minimal_events_embedding',skillDamageInput=dict(enabled=False)),schema)
    enc=module.SkillValueEncoder(base,library)
    categories=Counter();hits=Counter();examples=[];files=[]
    # One initial-validation trajectory for each of the 50 existing training rosters.
    for path in sorted((a/'raw/base_0').glob('*_V000/protocol.ndjson')):
        files.append(dict(path=str(path),sha256=file_hash(path)))
        with path.open(encoding='utf-8') as stream:
            for line in stream:
                msg=json.loads(line)
                if msg.get('type')!='decision':continue
                data=msg['data'];obs=enc.encode(data)
                for candidate in data['candidates']:
                    i=candidate['candidateIndex']
                    if not obs['mask'][i]:continue
                    category=data['semantic']['candidates'][i]['category'];categories[category]+=1
                    if obs['skill_reference'][i,:72].reshape(18,4)[:,2:].any():
                        hits[category]+=1
                        if len(examples)<5:examples.append(dict(card=candidate.get('rawCardKey'),category=category,vector=obs['skill_reference'][i].tolist()))
    assert len(files)==50
    result['stages'][str(stage)]=dict(coverage=enc.coverage,categories=categories,hits=hits,examples=examples,sourceFiles=files,
                                    eligible=sum(hits.values())>0)
    print(stage,dict(categories),dict(hits),flush=True)
write_json(OUT/'latest_C_rerun_input_audit.json',result)
