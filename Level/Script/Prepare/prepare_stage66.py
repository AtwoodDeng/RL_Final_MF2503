"""Freeze scope from configuration before evaluation. Does not fit schemas to sampled trajectories."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
from pathlib import Path
from level_challenge.config import read_json, write_json, artifact_path, digest, snapshot_path
from level_challenge.schema import create_schema
from level_challenge.normalization import effect

STAGES = (662111, 663111, 664111, 662210, 663210, 664210)
MECHANISMS = dict(adventure=2, stat=3, loot=4, scout=5, combo=8)

def reachable(catalog, stages=None):
    scope = tuple(STAGES if stages is None else stages)
    stages = [s for s in catalog['stages'] if s['stageId'] in scope]
    if {s['stageId'] for s in stages} != set(scope): raise ValueError('Missing test stage')
    refs = [r for s in stages for w in s['waves'] for r in w['choices']]
    if set(r['mechanism'] for r in refs)-{1,2,3,4,5,7,8}: raise ValueError('Unsupported scoped event type')
    result = {}
    for name, mechanism in MECHANISMS.items():
        selected = [q for q in refs if q['mechanism']==mechanism]
        result[name] = [r for r in catalog['eventTables'][name] if any(
            r['id']==q['eventId'] if q['selectionType']==1 else r['eventLayerId']==q['layer'] and r['eventWeight']>0 for q in selected)]
        for q in selected:
            if not any(r['id']==q['eventId'] if q['selectionType']==1 else r['eventLayerId']==q['layer'] for r in result[name]):
                raise ValueError(f'Missing referenced {name} row: {q}')
    return stages, result

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--catalog',required=True)
    parser.add_argument('--roster',default='Research/Level/Script/configs/stage_663111_six_hero_smoke.json')
    parser.add_argument('--output',default='out/BattleLab/level_challenge/stage66')
    parser.add_argument('--snapshot')
    args=parser.parse_args()
    catalog=read_json(args.catalog); stages,events=reachable(catalog)
    snapshot=snapshot_path(args.snapshot)
    if read_json(snapshot/'manifest.json')['sha256'] != catalog['dataFingerprint']: raise ValueError('Catalog/snapshot mismatch')
    import re
    allowed = dict(adventure={'PMO','SSEL'},scout={'PMO','PMOR','SSEL','FIGHT'},loot={'PMO','DMG'})
    for name,tags in allowed.items():
        for row in events[name]:
            for key,value in row.items():
                if 'config' in key.lower() and isinstance(value,str):
                    if set(re.findall(r'\[([^]]+)\]',value))-tags: raise ValueError(f'Unreviewed {name} rule: {row["id"]}')
    projected = {(r['eventId'],r['round']) for r in catalog['scoutRules']}
    if projected != {(r['id'],i) for r in events['scout'] for i in range(r['count'])}: raise ValueError('Incomplete static Scout coverage')
    for row in catalog['scoutRules']:
        s=row['semantic']
        for raw in s['banked']+[e for c in s['candidates'] for e in c['effects']]: effect(raw)
    root=artifact_path(args.output); skills=catalog['skillCatalog']
    # Static PMO is <=2 entries/slot (two slots). Largest Adventure batch is four cards;
    # direct PMO Adventure is <=7; Scout stores <=3 previous cards, <=4 descriptors each.
    # AutoGen produces a bounded positive/negative pair. No BBUF/EMY in these event rows.
    bounds=dict(candidates=3,effects=32,persistent=1,banked=12)
    evidence={
        'Stat':'Core GetSkillSelectionCount=3; static two-slot cards <=4 descriptors; AutoGen PMO pair.',
        'Combo':'Core phase1=2, phase2=3; six direction types; Count<=3; same per-card bound.',
        'Adventure':'All 376 reachable rows: PMO/SSEL only; largest batch 4, <=4 descriptors/card; 32 reserved.',
        'Scout':'All 86 reachable rows: Count=3; PMO/PMOR/SSEL rewards and PMO/FIGHT risk; banked <=3*4. No persistent BBUF/EMY.'}
    schema=create_schema([h['key'] for h in catalog['heroes']],skills['skills'],[d['reference'] for d in skills['definitions']],
                         bounds,evidence,[f'Camp:{i}' for i in range(11,16)]+[f'Job:{i}' for i in (1,5,6)],skills['selections'])
    configs=[]
    for stage in STAGES:
        config=read_json(args.roster);config.update(stageId=stage,name=f'stage66_{stage}_engineering')
        path=root/f'config/{stage}.json';write_json(path,config);configs.append(str(path))
    write_json(root/'catalog.json',catalog)
    write_json(root/'scope.json',dict(stageIds=list(STAGES),dataFingerprint=catalog['dataFingerprint'],events=events,
        eventCounts={k:len(v) for k,v in events.items()},catalogDigest=digest(catalog),capacityEvidence=evidence,
        automatic=['Fight','Loot','Mining: Core seeded random settlement'],skills=skills,
        scoutPublicRuleChecks=len(projected)))
    write_json(root/'schema.json',schema)
    write_json(root/'verification.json',dict(configs=configs,schema=str(root/'schema.json'),scope=str(root/'scope.json'),snapshot=str(snapshot),
        policies=['first','last','continueScout','random'],seeds=[12345,23456],extraSeedsByStage={'662210':[1,987654321]}))
    print(root)

if __name__=='__main__': main()
