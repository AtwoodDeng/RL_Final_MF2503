"""Read frozen catalog and Core sources. No battles or fitted sample vocabulary."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import re
from collections import Counter
from pathlib import Path
from level_challenge.config import REPO, read_json, write_json, file_hash, digest
from level_challenge import normalization as n
from Prepare.prepare_stage66 import reachable


def audit(catalog, stages=None):
    stages, events = reachable(catalog, stages)
    source = REPO/'Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.cs'
    mapping_text = source.read_text(encoding='utf-8-sig').split('public static FsUnitPropertyType GetAttrPropertyTypeFromExcelId')[1].split('default:')[0]
    mapping = {int(i):p for i,p in re.findall(r'case (\d+):\s*return FsUnitPropertyType\.(\w+)',mapping_text)}
    operations, maxima, references = Counter(), {}, []
    groups = [('allStaticSkillDefinitions', catalog['skillCatalog']['definitions'])] + list(events.items())
    for group, rows in groups:
        maximum = 0
        for row in rows:
            size = 0
            for key, value in row.items():
                if not isinstance(value,str) or 'config' not in key.lower(): continue
                for tag, body in re.findall(r'\[(PMO|PMOR)\]\{([^}]*)\}',value):
                    entries = body.split('|')
                    size += len(entries) if tag == 'PMO' else 1
                    for entry in entries:
                        prop, op, amount = map(int,entry.split('#'))
                        if prop not in mapping or mapping[prop] not in n.PROPERTIES or op not in (0,1):
                            raise ValueError(f'Unregistered direct modifier {group}/{row.get("id",row.get("reference"))}: {entry}')
                        operations[f'{group}:{op}'] += 1
            maximum = max(maximum, size)
            references.append(dict(group=group,id=row.get('id',row.get('reference')),sha256=digest(row)))
        maxima[group] = maximum
    # Static definitions include both slots separately. AutoGen can have more than two entries.
    auto=catalog['minimalEventsAudit'];templates=auto['autoGenTemplates']
    indices={i for row in auto['autoGenRarityTemplateIndices'] for i in row if i>=0}
    if not indices or any(i>=len(templates) for i in indices):raise ValueError('Invalid AutoGen templates')
    auto_entries=max(sum(x!=0 for x in templates[i]) for i in indices)
    per_card = max(2 * max(1, maxima['allStaticSkillDefinitions']),auto_entries)
    batches=[]
    for rows in events.values():
        for row in rows:
            for key,value in row.items():
                if not isinstance(value,str) or 'config' not in key.lower():continue
                for body in re.findall(r'\[SSEL\]\{([^}]*)\}',value):
                    fields=body.split('#');batches.append(int(fields[2]) if len(fields)>2 else 1)
    batch=max(batches,default=1)
    rounds=max(row['count'] for row in events['scout'])
    cap=max(per_card+1,maxima['adventure']+batch*per_card,per_card+2)
    units={p:dict(unit='fraction' if p.endswith('Pct') else 'core_native',
                  divisor=1000 if p.endswith('Pct') else 1,
                  scope='TeamResource' if p in n.TEAM_PROPERTIES else 'Roster') for p in n.PROPERTIES}
    sources=['Assets/Scripts/DataTableUtil/DataCfgHeroProperty.cs',
             'Assets/Scripts/FrameSyncBattle/Core/Utils/NumericProperties.cs',
             'Assets/Scripts/FrameSyncBattle/Core/Logic/Unit/FsUnitProperty.cs',
             'Assets/Scripts/FrameSyncBattle/Core/Logic/FsBattleLogic.cs',
             'Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.ComboAutoGen.cs',
             'Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.SkillConfig.cs']
    result=dict(status='STATIC_DIRECT_SCOPE_VERIFIED', properties=n.PROPERTIES, units=units,
                operations=[0,1], levels=[1,2], stageIds=[s['stageId'] for s in stages],
                dataFingerprint=catalog['dataFingerprint'], catalogDigest=digest(catalog),
                capacities=dict(effects=cap,banked=rounds*per_card),
                capacityEvidence=dict(maxDirectEntries=maxima,autoGenMaxEntries=auto_entries,perCard=per_card,maxBatch=batch,scoutRounds=rounds,
                  method='Conservative full static card superset; both slots; all reachable event branches; no trajectory fitting'),
                operationCounts=dict(operations), entries=references,
                sources={p:file_hash(REPO/p) for p in sources},
                omissions=['SkillTemplate mechanics represented by template category only; no recursive trigger expansion',
                           'Future SkillOffer details remain hidden; only public rule is encoded'],
                limitations=['Static direct-property coverage only; runtime AutoGen and settlement require engineering verification',
                             'Non-percent native units preserved, not claimed to be physical SI units'])
    result['fingerprint']=digest(result)
    return result


def main():
    p=argparse.ArgumentParser();p.add_argument('--catalog',default='out/BattleLab/level_challenge/stage66/catalog.json')
    p.add_argument('--stages',help='Optional comma-separated stage ids overriding the default six-stage scope')
    p.add_argument('--output',default='Research/Level/Script/configs/minimal_events_registry.json');a=p.parse_args()
    stages=[int(x) for x in a.stages.split(',')] if a.stages else None
    registry=audit(read_json(a.catalog), stages);write_json(a.output,registry)
    print({k:registry[k] for k in ('status','capacities','operationCounts','fingerprint')})

if __name__=='__main__':main()
