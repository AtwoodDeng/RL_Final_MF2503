"""Independent recount of archived heal/armor events; no battle execution."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import collections
import json
import statistics
from level_challenge.config import REPO, write_json


def main():
    root=REPO/'Analysis/Data/Latest'
    run=root/'results/_local/20261204_121000_skill_database'
    cases=json.loads((run/'analysis/cases.json').read_text())
    lib=json.loads((root/'derived/skill_gain_reference_v4_draft.json').read_text(encoding='utf-8'))
    output=[]
    for key in ('SEL4_idol_pasv_I_r2b','SEL4_cannon_fin_plus'):
        r=next(r for r in lib['records'] if r['card']==key)
        recount={};mismatches=[]
        for cid in sorted({p[side] for p in r['pairs'] for side in ('before','after','baseline')}):
            folder=run/'raw'/cid
            sums={s:collections.Counter() for s in ('self','team')}
            by_skill=collections.defaultdict(collections.Counter)
            incoming=collections.Counter(); heal_events=collections.Counter()
            for line in (folder/'skill_gain_events.jsonl').open(encoding='utf-8-sig'):
                e=json.loads(line)
                if e['kind']=='damage' and e['targetTeam']=='Player' and e['sourceTeam']!='Player':
                    incoming['hits']+=1;incoming['calculated']+=e['calculated'];incoming['hpLost']+=max(0,e['hpDelta']);incoming['armorLost']+=max(0,e['armorDelta'])
                if e['sourceTeam']!='Player' or e['targetTeam']!='Player':continue
                own=str(e.get('sourceHero'))==str(r['subject']['unitId'])
                if e['kind']=='heal':
                    nominal=e['calculated']; effective=max(0,e['hpAfter']-e['hpBefore'])
                    if effective!=max(0,e['hpDelta']):mismatches.append([cid,'hpDelta'])
                    metrics=dict(nominalHeal=nominal,effectiveHeal=effective,overheal=max(0,nominal-effective))
                    if own:
                        heal_events['count']+=1
                        if effective==0:heal_events['zeroEffective']+=1
                        by_skill[e['skill']].update(metrics)
                elif e['kind']=='armor':
                    amount=max(0,e['armorAfter']-e['armorBefore'])
                    if amount!=e['given']:mismatches.append([cid,'given'])
                    metrics=dict(armorGiven=amount)
                    if own:by_skill[e['skill']].update(metrics)
                else:continue
                sums['team'].update(metrics)
                if own:sums['self'].update(metrics)
            for scope in sums:
                for metric in ('nominalHeal','effectiveHeal','overheal','armorGiven'):
                    expected=cases[cid]['totals'][scope][metric]
                    if abs(sums[scope][metric]-expected)>1e-6:mismatches.append([cid,scope,metric,sums[scope][metric],expected])
            recount[cid]=dict(valid=cases[cid]['valid'],issues=cases[cid]['issues'],seconds=cases[cid]['seconds'],
                totals=sums,bySkill=dict(by_skill),incoming=incoming,healEvents=heal_events,
                subjectCycles=cases[cid]['cycles'].get('Front,1'))
        paired=[]
        for p in r['pairs']:
            b,a=recount[p['before']],recount[p['after']]
            paired.append(dict(lineup=p['lineup'],seed=p['seed'],valid=b['valid'] and a['valid'],
                before=p['before'],after=p['after'],baseline=p['baseline'],
                issuesBefore=b['issues'],issuesAfter=a['issues'],baselineValid=recount[p['baseline']]['valid']))
        groups={}
        for status,subset in [('valid',[p for p in paired if p['valid']]),('invalid',[p for p in paired if not p['valid']])]:
            stats={}
            for side in ('before','after'):
                rows=[recount[p[side]] for p in subset]
                if not rows:continue
                stats[side]={scope:{m:statistics.mean(v['totals'][scope][m]/v['seconds'] for v in rows)
                    for m in ('nominalHeal','effectiveHeal','overheal','armorGiven')} for scope in ('self','team')}
                stats[side]['incomingPerSecond']={m:statistics.mean(v['incoming'][m]/v['seconds'] for v in rows) for m in ('hpLost','armorLost','calculated')}
            groups[status]=dict(n=len(subset),stats=stats)
        assert not mismatches,mismatches[:5]
        output.append(dict(card=key,filesChecked=len(recount),mismatches=mismatches,groups=groups,pairs=paired,cases=recount))
    path=root/'checks/manual_review_20/support_recheck.json'
    write_json(path,dict(method='independent raw-event recount using hpAfter-hpBefore / armorAfter-armorBefore',records=output))
    print(json.dumps([dict(card=r['card'],files=r['filesChecked'],groups=r['groups']) for r in output],ensure_ascii=False))


if __name__=='__main__':main()
