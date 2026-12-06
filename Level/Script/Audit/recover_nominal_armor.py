"""Recover pre-application FinalArmor from frozen text logs, cross-check event counts."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import collections
import json
import re
from level_challenge.config import REPO, write_json, file_hash


def recover(log, events, seconds):
    stack=[]; measured=collections.Counter(); nominal=collections.Counter()
    begin=re.compile(r'\((\d+)\).*【护甲结算-开始】技能(\S+) 来源\(([^)]+)\)(Player|Enermy)-.* 目标\([^)]+\)(Player|Enermy)-')
    for line in log.open(encoding='utf-8-sig'):
        if '【护甲结算-开始】' in line:
            match=begin.search(line)
            if not match: raise ValueError('Unparsed armor header')
            stack.append([tuple(match.groups()),None])
        elif '计算后最终护甲值：' in line:
            if not stack:raise ValueError('Unmatched armor calculation')
            stack[-1][1]=int(line.split('计算后最终护甲值：')[1].strip())
        elif '【护甲结算-结束】' in line:
            key,value=stack.pop()
            if value is None:raise ValueError('Missing nominal armor')
            measured[key]+=1;nominal[key]+=max(0,value)
    if stack:raise ValueError('Incomplete armor log')
    observed=collections.Counter()
    for line in events.open(encoding='utf-8-sig'):
        e=json.loads(line)
        if e['kind']=='armor':
            position=re.sub(r'PositionID_(\w+)_(\d+)\(\d+\)',r'\1,\2',e['sourcePosition'])
            observed[(str(e['frame']),e['skill'],position,e['sourceTeam'],e['targetTeam'])]+=1
    if observed!=measured:raise ValueError(f'Armor log/event correspondence mismatch: {list((observed-measured).items())[:3]} / {list((measured-observed).items())[:3]}')
    team=sum(v for k,v in nominal.items() if k[3:]==('Player','Player'))
    own=sum(v for k,v in nominal.items() if k[2:] == ('Front,1','Player','Player'))
    return dict(self=own/seconds,team=team/seconds,eventCount=sum(measured.values()),logSha256=file_hash(log))


def main():
    root=REPO/'Analysis/Data/Latest';run=root/'results/_local/20261204_121000_skill_database'
    pointer=json.loads((root/'database_manifest.json').read_text());release=(root/pointer['manifest']).parent
    records=json.loads((release/'skill_references.json').read_text(encoding='utf-8'))['records']
    reviews=json.loads((root/'checks/metric_relevance_reviews.json').read_text(encoding='utf-8'))['cards']
    provisional_path=root/'checks/remaining_metric_reviews.json'
    provisional=json.loads(provisional_path.read_text(encoding='utf-8'))['cards'] if provisional_path.exists() else {}
    selected=[r for r in records if 'nominalArmor' in reviews.get(r['card'],{}) or provisional.get(r['card'],{}).get('metrics',{}).get('nominalArmor',{}).get('include') is True]
    ids={p[side] for r in selected for p in r['pairs'] for side in ('before','after','baseline')}
    cases=json.loads((run/'analysis/cases.json').read_text())
    existing=root/'derived/nominal_armor_recovered.json'
    output=json.loads(existing.read_text())['cases'] if existing.exists() else {}
    for index,cid in enumerate(sorted(ids),1):
        if cid in output:continue
        folder=run/'raw'/cid;logs=list((folder/'logs').glob('*.txt'))
        if len(logs)!=1:raise ValueError('Ambiguous case log')
        output[cid]=recover(logs[0],folder/'skill_gain_events.jsonl',cases[cid]['seconds'])
        if index%100==0:print(f'recovered {index}/{len(ids)}',flush=True)
    write_json(root/'derived/nominal_armor_recovered.json',dict(method='FinalArmor before ReceiveArmor; positive grants only; full event correspondence',cases=output))
    print(f'Recovered and verified {len(output)} cases')


if __name__=='__main__':main()
