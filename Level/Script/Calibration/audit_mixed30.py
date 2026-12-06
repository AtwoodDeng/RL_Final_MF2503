"""Read-only, independent accounting of sample caps and coefficient transitions."""
import sys,json,math
from pathlib import Path
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def audit(out):
    stages=read(out/'config/stages.json');counts={}
    for sid,info in stages.items():
        dirs=sorted(p for p in (out/'raw'/sid).glob('*') if (p/'parameters.json').exists())
        rounds=[p for p in dirs if p.name.startswith('r')];validations=[p for p in dirs if p.name.startswith('validation')]
        diagnostics=[p for p in dirs if p.name.startswith('diagnostic')]
        assert len(validations)<=3
        previous=None;cases=0
        for p in rounds+validations+diagnostics:
            params=read(p/'parameters.json');n=params['scheduled'] if p in validations else 40
            if p in validations:assert n in (100,400)
            assert params['scheduled']==n and len(params['seeds'])==n//20
            cases+=n
            if not (p/'result.json').exists():continue
            result=read(p/'result.json');assert result['scheduled']==n and result['coefs']==params['coefs']
            assert abs(result['rate']-result['wins']/n)<1e-12
            assert all(abs(w['cumulative']-w['cleared']/n)<1e-12 for w in result['waves'])
            coefs=params['coefs'];level={}
            for w in info['fights']:
                attack=coefs[str(w['eventId'])]['attackCoef']
                assert attack>=level.get(w['level'],0)-1e-7
                level[w['level']]=attack
            if p in rounds:
                if previous:
                    for key in coefs:
                        for field in coefs[key]:assert .849999<=coefs[key][field]/previous[key][field]<=1.150001,(sid,p.name,key,field)
                previous=coefs
        counts[sid]=dict(tuningBatches=len(rounds),validationBatches=len(validations),diagnosticBatches=len(diagnostics),scheduled=cases)
    result=dict(passed=True,counts=counts,sampleCaps=True,coefficientStepAndOrder=True,cumulativeDenominator=True)
    (out/'analysis/budget_and_constraint_audit.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps(result))
if __name__=='__main__':audit(Path(sys.argv[1]))
