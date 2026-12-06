"""Derive unpublished V3 ratio inputs from archived paired cases; never rerun battles."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy
import json
import statistics
from pathlib import Path
from level_challenge.config import REPO, digest, file_hash, write_json
from Audit.skill_input_policy import apply_policy, VERSION as POLICY_VERSION

METRICS = ('totalDps','physical','magic','attack','ultimate','passive','dot','nominalHeal','nominalArmor')
DEFINITION = 'increment_over_root_and_parent_total_dps_v1'


def derive(record, cases, review):
    out = copy.deepcopy(record)
    out.update(ratioDefinition=DEFINITION, metricRelevance=review, gainRatios={})
    for scope in ('self','team'):
        out['gainRatios'][scope] = {}
        for metric in METRICS:
            values = dict(absolute=[], relative=[])
            if not (record['ownerKind']=='camp' and scope=='self'):
                for pair in record['pairs']:
                    before, after = cases[pair['before']], cases[pair['after']]
                    root = cases.get(pair['baseline'])
                    if not before['valid'] or not after['valid']:
                        continue
                    b, a = before['metrics'][scope], after['metrics'][scope]
                    if b.get(metric) is None or a.get(metric) is None:
                        continue
                    delta = a[metric] - b[metric]
                    # Excluded DOT must not re-enter through the aggregate damage channel.
                    if metric=='totalDps' and review.get('dot',{}).get('include') is False:
                        delta -= a['dot'] - b['dot']
                    for field, denominator in [('absolute',root),('relative',before)]:
                        if not denominator or not denominator['valid']:
                            continue
                        d = denominator['metrics'][scope]['totalDps']
                        if d is not None and d>0:
                            values[field].append(delta/d)
            result = {}
            for field, samples in values.items():
                result[field+'N'] = len(samples)
                # Partial denominator coverage is missing, not a biased subset estimate.
                result[field] = statistics.mean(samples) if len(samples)==record['pairedN'] and samples else None
            out['gainRatios'][scope][metric] = result
    return out


def main():
    root = REPO/'Analysis/Data/Latest'
    pointer = json.loads((root/'database_manifest.json').read_text(encoding='utf-8'))
    release = (root/pointer.get('measuredSnapshot',pointer['manifest'])).parent
    run = root/'results/_local/20261204_121000_skill_database'
    cases_path = run/'analysis/cases.json'
    cases = json.loads(cases_path.read_text(encoding='utf-8'))
    nominal_path=root/'derived/nominal_armor_recovered.json'
    nominal=json.loads(nominal_path.read_text(encoding='utf-8'))['cases'] if nominal_path.exists() else {}
    for cid,case in cases.items():
        for scope in ('self','team'):
            case['metrics'][scope]['nominalArmor']=nominal.get(cid,{}).get(scope)
    source = release/'skill_references.json'
    records = json.loads(source.read_text(encoding='utf-8'))['records']
    catalog = {}
    for f in ('hero_cards.json','camp_cards.json'):
        catalog.update({r['key']:r for r in json.loads((release/f).read_text(encoding='utf-8'))['records']})
    output = []
    review_path=root/'checks/metric_relevance_reviews.json'
    accepted=json.loads(review_path.read_text(encoding='utf-8'))['cards'] if review_path.exists() else {}
    inferred_path=root/'checks/remaining_metric_reviews.json'
    inferred=json.loads(inferred_path.read_text(encoding='utf-8'))['cards'] if inferred_path.exists() else {}
    for r in records:
        if r['ownerKind'] not in ('hero','camp'):
            continue
        review = {m:dict(include=None,reason='description/config relevance review pending') for m in METRICS}
        review['totalDps'] = dict(include=True,reason='aggregate paired damage outcome; specific mechanism certification remains pending')
        review.update(inferred.get(r['card'],{}).get('metrics',{}))
        if r['card']=='SEL4_baseball_atk_r2a':
            for m in ('physical','attack','ultimate','passive'):
                review[m] = dict(include=True,reason='physical damage +20%; attack/passive I ignore 30% defense; physical ultimate also benefits')
            for m in ('magic','dot','nominalHeal','nominalArmor'):
                review[m] = dict(include=False,reason='no corresponding mechanism in this upgrade; exclude unrelated measurement changes')
            review['dot']['reason'] = 'user-confirmed exclusion; physical damage and defense-ignore upgrade, no DOT mechanism'
            review['dot']['evidence'] = catalog[r['card']]['row']
        for metric,reason in accepted.get(r['card'],{}).items():
            if metric not in METRICS: raise ValueError('Unknown reviewed metric: '+metric)
            review[metric]=dict(include=True,reason=reason,source='user_review')
        evidence=inferred.get(r['card'],{})
        text=evidence.get('expandedDescription',catalog[r['card']]['row'].get('Desc',''))
        configs=evidence.get('triggerConfigs','')
        output.append(apply_policy(derive(r,cases,review),text,configs,evidence.get('directDescription')))
    payload = dict(version='skill_gain_reference_v4',published=False,ratioDefinition=DEFINITION,
                   defaultProfiles=dict(hero='hero_full_allies_v1',camp='camp_full_allies_v1'),
                   source=dict(reference=str(source.relative_to(REPO)),sha256=file_hash(source),casesSha256=file_hash(cases_path)),
                   limitations=['unpublished; mechanism gates pending','unreviewed metric channels masked',
                                'damage-type/source components overlap; do not sum','heal/armor ratios use total DPS denominator, not own-channel growth'],
                   records=output)
    if review_path.exists(): payload['source']['metricReviewSha256']=file_hash(review_path)
    if nominal_path.exists(): payload['source']['nominalArmorSha256']=file_hash(nominal_path)
    if inferred_path.exists(): payload['source']['provisionalReviewSha256']=file_hash(inferred_path)
    payload['supportValuation']='nominal_heal_and_preapplication_armor_v1'
    payload['inputPolicyVersion']=POLICY_VERSION
    # Profiles are read from actual archived measurements.
    for owner in ('hero','camp'):
        profiles={r['profile'] for r in output if r['ownerKind']==owner}
        if len(profiles)!=1: raise ValueError('Ambiguous profile')
        payload['defaultProfiles'][owner]=profiles.pop()
    payload['fingerprint']=digest(payload)
    path=root/'derived/skill_gain_reference_v4_draft.json'
    write_json(path,payload)
    print(json.dumps(dict(records=len(output),output=str(path))))
    example=next(r for r in output if r['card']=='SEL4_baseball_atk_r2a')
    write_json(root/'checks/baseball_gain_v8_example.json',dict(card=example['card'],gainRatios=example['gainRatios'],metricRelevance=example['metricRelevance']))


if __name__=='__main__': main()
