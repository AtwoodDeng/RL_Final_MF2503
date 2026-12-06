"""Analyze existing run only: export attributes, compression loss and paired v1 comparison."""
import json
import sys
from pathlib import Path
from dataclasses import asdict
from datetime import datetime
import numpy as np
from p10_pvp_v2.attributes import AttributeCalculator,ATTRIBUTES
from p10_pvp_v2.schemas import DraftCase

def main():
    root=Path(sys.argv[1]).resolve()
    assert 'v2' in root.parts
    cfg=json.loads((root/'config/training.json').read_text())
    calculator=AttributeCalculator(cfg['battle']['snapshot'])
    metadata=json.loads((root/'raw/training/projection.json').read_text())
    mean=np.array(metadata['mean']);scale=np.array(metadata['scale']);components=np.array(metadata['components'])
    seen=set();values={};errors={};counts={}
    with (root/'analysis/all_case_attributes.jsonl').open('w',encoding='utf-8') as output:
        for path in sorted(root.glob('raw/**/trajectory_cases/*.jsonl')):
            with path.open(encoding='utf-8') as source:
                for line in source:
                    item=json.loads(line)
                    if item['case_key'] in seen:continue
                    seen.add(item['case_key']);case=DraftCase.from_dict(item['case'])
                    record=dict(case_id=case.case_id,split=case.split)
                    for side,heroes in [('candidates',case.candidates),('opponent',case.opponent_slots)]:
                        stats=[calculator.calculate(h) for h in heroes]
                        record[side]=[dict(hero=asdict(h),entry_stats=s) for h,s in zip(heroes,stats)]
                        raw=np.array([list(s.values()) for s in stats],dtype=float)
                        values.setdefault(case.split,[]).append(raw)
                        z=(np.sign(raw)*np.log1p(abs(raw))-mean)/scale
                        errors.setdefault(case.split,[]).append((z-z@components.T@components)**2)
                    output.write(json.dumps(record)+'\n')
                    counts[case.split]=counts.get(case.split,0)+1
    summaries={}
    for split,blocks in values.items():
        raw=np.concatenate(blocks);error=np.concatenate(errors[split]);z=(np.sign(raw)*np.log1p(abs(raw))-mean)/scale
        summaries[split]=dict(cases=counts[split],heroes=len(raw),
            standardized_reconstruction_mse=float(error.mean()),
            retained_centered_energy=float(1-error.sum()/np.square(z).sum()),
            attributes={name:dict(min=float(raw[:,i].min()),max=float(raw[:,i].max()),mean=float(raw[:,i].mean()),
                standardized_reconstruction_mse=float(error[:,i].mean())) for i,name in enumerate(ATTRIBUTES.values())})
    old=root.parents[3]/'results/_local/20261127_162120_account_early10'
    comparison={}
    if old.exists():
        old_cases=[json.loads(x) for x in (old/'raw/training/cases.jsonl').read_text().splitlines()]
        new_cases=[json.loads(x) for x in (root/'raw/training/cases.jsonl').read_text().splitlines()]
        assert old_cases==new_cases,'v1 and v2 evaluation data differ'
        a=json.loads((old/'raw/test/evaluation.json').read_text());b=json.loads((root/'raw/test/evaluation.json').read_text())
        def current(e):return {r['case_id']:r['reward'] for r in e['rows'] if r['policy']=='current' and r['valid']}
        a=current(a);b=current(b);assert a.keys()==b.keys()
        delta=np.array([b[k]-a[k] for k in sorted(a)])
        rng=np.random.default_rng(190)
        ci=np.quantile(rng.choice(delta,(2000,len(delta)),replace=True).mean(1),[.025,.975])
        comparison=dict(same_fixed_dataset=True,cases=len(a),v1_wins=sum(a.values()),v2_wins=sum(b.values()),
            gain=float(delta.mean()),paired_bootstrap95=ci.tolist(),
            newly_won=int((delta>0).sum()),newly_lost=int((delta<0).sum()))
    result=dict(state_dimension=187,old_state_dimension=205,hero_encoder_input=25,old_hero_encoder_input=54,
        projection=metadata,attribute_statistics=summaries,v1_comparison=comparison)
    (root/'analysis/attribute_analysis.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps(dict(cases=counts,comparison=comparison,retention={k:v['retained_centered_energy'] for k,v in summaries.items()}),indent=2))
    with (root.parents[2]/'实验记录.md').open('a',encoding='utf-8') as f:
        f.write('\n- '+datetime.now().astimezone().isoformat()+' '+root.name+' 离线属性统计完成，未新增战斗；见analysis/attribute_analysis.json及all_case_attributes.jsonl；v1配对比较：'+json.dumps(comparison)+'。\n')

if __name__=='__main__':main()
