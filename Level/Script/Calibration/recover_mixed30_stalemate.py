"""Documented coefficient-only recovery, never treating timeout as normal defeat."""
import sys,copy
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from Calibration import tune_mixed30 as m
c=m.c;out=Path(sys.argv[1]).resolve()
cases=([(667301,'validation01',55)] if '--validation' in sys.argv else
       [(667301,'r052',52)] if '--again' in sys.argv else [(667301,'r035',35),(668301,'validation02',25)])
for sid,label,iteration in cases:
    sp=out/'analysis'/f'{sid}_state.json';state=c.read(sp)
    if state.get('stalemateRecovery') and not any(x in sys.argv for x in ['--again','--validation']):continue
    c.dump(out/'config'/f'{sid}_state_before_stalemate_recovery_{label}.json',state)
    result=c.read(out/'raw'/str(sid)/label/'result.json');assert result['timeouts']
    coefs=copy.deepcopy(result['coefs']);key=str(c.read(out/'config/stages.json')[str(sid)]['fights'][-1]['eventId'])
    coefs[key]['lifeCoef']=round(coefs[key]['lifeCoef']*.85,8)
    coefs[key]['attackCoef']=round(coefs[key]['attackCoef']*1.15,8)
    state.update(iteration=iteration,coefs=coefs,stalemateRecovery=dict(invalidBatch=label,cause='Intentional SKI_nurse_atk_heal heals enemy by max HP; lower boss HP and raise attack to escape healing stalemate',coefficientOnly=True,rateNotUsed=True))
    if '--again' in sys.argv or '--validation' in sys.argv:state['lifeCeilings']={key:coefs[key]['lifeCoef']}
    if sid==668301:
        state.pop('validationBias',None);state['tuningSeedRevision']=True
    if '--validation' in sys.argv:
        state.pop('validationBias',None);state['tuningSeedRevision']=True
    c.dump(sp,state)
params=c.read(out/'config/parameters.json');params.setdefault('tuningSeedsByStage',{})['668301']=[4510203,4510204]
if '--validation' in sys.argv:
    params['tuningSeedsByStage']['667301']=[4510112,4510108]
    params.setdefault('tuningCasesByStage',{})['667301']={'T01':[3510001,3510002],'T18':[4527261,4527271]}
params['stalemateRecovery']='Boss life*0.85, attack*1.15. Region2 tuning includes known timeout T18/4527356. Final validation03 uses untouched 4510300..4510319 seeds.'
c.dump(out/'config/parameters.json',params)
c.note(out,'超时诊断结论：护士代价活力/回春按设计给敌人治疗，造成高HP关底僵持，非引擎错误。只对两关关底生命×0.85、攻击×1.15，未使用异常通过率调参；地区2调整40局种子以纳入T18失败案例；第3次400局仍保留全新种子。')
