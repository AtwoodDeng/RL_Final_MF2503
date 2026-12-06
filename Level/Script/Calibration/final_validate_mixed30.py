"""Use an available final validation on a previously tested candidate; never reset caps."""
import argparse,copy,shutil
from pathlib import Path
import tune_mixed30 as m
c=m.c

def run(out,sid):
    sp=out/'analysis'/f'{sid}_state.json';fp=out/'analysis'/f'{sid}_final.json'
    state=c.read(sp);params=c.read(out/'config/parameters.json')
    assert state['validations']<params['maxValidations']
    assert params['validationSeedsPerTeam']==5
    bias=state.get('validationBias',{})
    candidates=[c.read(p) for p in (out/'raw'/str(sid)).glob('r*/result.json')]
    # Restrict selection to the current seed revision, including known stalemate cases.
    minimum={667301:56,668301:26}[sid]
    candidates=[r for r in candidates if int(r['label'][1:])>=minimum and r['checks']['clean'] and r['checks']['duration'] and r['checks']['attackOrdered']]
    def score(r):
        diffs=[abs(w['cumulative']+b-w['target']) for w,b in zip(r['waves'],bias.get('waves',[0]*len(r['waves'])))]
        return max(diffs),sum(diffs)
    candidate=min(candidates,key=score)
    idx=state['validations'];state['validations']+=1
    state['finalCandidateSelection']=dict(label=candidate['label'],reason='End search to control runtime; best valid maximum curve error after available prior validation bias; acceptance unchanged',score=score(candidate))
    c.dump(sp,state)
    c.note(out,f'{sid}为控制耗时停止继续搜索，选择已测{candidate["label"]}进行最后一次100局复测；这是第{idx+1}/3次，不增加调参轮数。')
    base=params['validationSeedBases'][idx]
    result=m.batch(out,sid,candidate['coefs'],list(range(base,base+5)),f'validation{idx+1:02}',allow_invalid=True)
    state['lastValidation']=result;c.dump(sp,state)
    if fp.exists():shutil.copy2(fp,fp.with_name(fp.stem+'_before_final100.json'))
    c.dump(fp,dict(stage=sid,converged=result['passed'],coefs=result['coefs'],result=result,rounds=state['iteration'],validations=state['validations'],reason='Final independent 100-case validation; no acceptance relaxation'))
    c.note(out,f'{sid}最终100局结果：{result["rate"]:.2%}，达标={result["passed"]}；复测{state["validations"]}/3。')

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('out',type=Path);p.add_argument('--stage',type=int,default=667301);a=p.parse_args();run(a.out.resolve(),a.stage)
