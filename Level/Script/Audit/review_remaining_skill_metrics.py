"""Evidence-led provisional relevance review; user decisions always take priority."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import collections
import json
import re
import sys
from level_challenge.config import REPO, file_hash, write_json
from Audit.build_gain_reference import METRICS


def main():
    root=REPO/'Analysis/Data/Latest'
    pointer=json.loads((root/'database_manifest.json').read_text());release=(root/pointer['manifest']).parent
    sys.path.insert(0,str(REPO/'Tools/BattleLab/batch/hero'))
    from retest_tables import read_table
    tables=root/'results/_local/20261204_121000_skill_database/config/tables'
    rows=[r for table in ('P10BattleSkillParameter','P10BattleBuff') for r in read_table(REPO,tables,table)]
    lookup={r['Key']:r for r in rows};groups=collections.defaultdict(list)
    for r in rows:
        if r.get('GroupKey'):groups[r['GroupKey']].append(r)
    results={};counts=collections.Counter()
    for filename in ('hero_cards.json','camp_cards.json','unlock_cards.json'):
        for card in json.loads((release/filename).read_text(encoding='utf-8'))['records']:
            row=card['row']; visited={};queue=[{k:row.get(k,'') for k in ('SkillRef','SkillRefSec','EffectConfig','EffectConfigSec')}]
            while queue:
                part=queue.pop()
                for key in re.findall(r'(?:SKI_|SKIG_|BUF_)[A-Za-z0-9_]+',json.dumps(part)):
                    for child in ([lookup[key]] if key in lookup else groups.get(key,[])):
                        if child['Key'] not in visited:
                            visited[child['Key']]=child;queue.append(child)
            direct=[]
            for field in ('SkillRef','SkillRefSec'):
                key=row.get(field,'')
                direct.extend([lookup[key]] if key in lookup else groups.get(key,[]))
            relevant=[row,*visited.values()]
            text=' '.join(str(r.get(k,'')) for r in relevant for k in ('Desc','BriefDesc'))
            configs=' '.join(str(r.get(k,'')) for r in relevant for k in ('EffectConfig','EffectConfigSec','ActionEffectConfig','DamageCfg','DamageCfgSec','BuffCfg','BuffCfgSec'))
            prop_ids={int(seg.split('#')[0]) for match in re.findall(r'\[PMO\]\{([^{}]+)\}',configs) for seg in match.split('|')}
            dmg=[s.split('#') for s in re.findall(r'\[DMG\]\{([^{}]+)\}',configs)]
            physical=bool(prop_ids & {1,7}) or any(len(d)>3 and d[3]=='1' and float(d[1])>0 for d in dmg)
            magic=bool(prop_ids & {9,20}) or any(len(d)>3 and d[3]=='2' and float(d[1])>0 for d in dmg)
            general=bool(prop_ids & {6,11,13,15,24}) or bool(re.search('伤害段数|所有伤害|全系|暴击伤害|暴击率',text))
            indirect=bool(prop_ids & {2,3,4}) or '[MPU]' in configs
            heal=bool(prop_ids & {22,23}) or any(len(d)>1 and float(d[1])<0 for d in dmg)
            armor='[ARM]' in configs or bool(prop_ids & {2,3,23})
            dot=any(len(d)>4 and int(d[4])&8 for d in dmg) or bool(re.search('流血|中毒|木马|持续伤害',text))
            measurement=card.get('measurement'); metrics=measurement.get('metrics',{}) if measurement else {}
            def evidence(metric):
                legacy={'nominalArmor':'armorGiven'}.get(metric,metric)
                scopes=('team',) if card['ownerKind']=='camp' else ('self','team')
                return {s:metrics.get(s,{}).get(legacy) for s in scopes}
            def observed(metric):
                return any(m and abs(m.get('delta',0))>1e-8 for m in evidence(metric).values())
            own=metrics.get('self' if card['ownerKind']=='hero' else 'team',{})
            own_dot=own.get('dot') or {}
            flags={
                'totalDps':True,
                'physical':physical or ((general or indirect) and observed('physical')),
                'magic':magic or ((general or indirect) and observed('magic')),
                'attack':observed('attack') and (physical or magic or general or indirect or '普通攻击' in text),
                'ultimate':observed('ultimate') and (physical or magic or general or indirect or '大招' in text),
                'passive':observed('passive') and (physical or magic or general or indirect or '被动' in text or '追击' in text),
                'dot':dot or ((physical or magic or general or indirect) and bool(own_dot.get('before',0)) and observed('dot')),
                'nominalHeal':heal or (indirect and observed('nominalHeal')),
                'nominalArmor':armor and observed('nominalArmor')}
            review={}
            for metric in METRICS:
                include=True if flags[metric] else None
                reason=('描述/关联配置支持该通道，结合配对测量保留；间接联动为待人工复核的推断，不代表机制已认证。' if include else '已复查，尚无充分描述/配置关联证据；保留实测值供审核，不因非零波动自动启用。')
                if metric=='nominalArmor' and include:reason+='实际增甲仅作相关性线索；输入必须另取名义 FinalArmor，禁止用实际量代替。'
                if metric=='totalDps':reason='保留全队/个人配对总输出结果，不把它当作治疗或护甲价值的替代。'
                review[metric]=dict(include=include,reason=reason,source='assistant_provisional_review',measurementEvidence=evidence(metric))
                counts['enabled' if include else 'pending']+=1
            results[card['key']]=dict(metrics=review,description=row.get('Desc'),references=list(visited),
                expandedDescription=text,
                directDescription=' '.join(str(r.get('Desc','')) for r in [row,*direct]),
                directReferences=[r['Key'] for r in direct],
                triggerConfigs=' '.join(str(r.get('TriggerConditionConfig','')) for r in relevant),
                flags=dict(physical=physical,magic=magic,general=general,indirect=indirect,heal=heal,armor=armor,dot=dot),
                status='provisional_review_not_mechanism_certification',hasMeasurements=bool(measurement))
    write_json(root/'checks/remaining_metric_reviews.json',dict(version='provisional_metric_review_v1',
        method='configuration/reference graph + signed paired changes; explicit user review wins; no magnitude cutoff',
        cards=results,counts=dict(cards=len(results),measured=sum(r['hasMeasurements'] for r in results.values()),**counts)))
    print(json.dumps(dict(cards=len(results),**counts)))


if __name__=='__main__':main()
