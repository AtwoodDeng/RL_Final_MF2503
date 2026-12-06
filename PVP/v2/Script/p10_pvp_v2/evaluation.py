import time
import numpy as np
from .schemas import EvaluationResult,BattleExecutionError

class PairedEvaluator:
    def evaluate(self,policies,cases,env,deadline=float('inf')):
        rows=[]; complete=True
        for case in cases:
            for name,policy in policies.items():
                if time.monotonic()>=deadline: complete=False; break
                try:
                    obs,_=env.reset(options={'case':case}); start=time.monotonic(); decision_seconds=0
                    for _ in range(6):
                        t=time.monotonic(); action=policy.select_action(obs,env.action_masks(),case,env.state)
                        decision_seconds+=time.monotonic()-t
                        obs,reward,done,_,info=env.step(action)
                    rows.append({'case_id':case.case_id,'policy':name,'valid':True,'reward':reward,
                                 'slots':list(env.state.selected_slots),'decision_ms':decision_seconds*1000,
                                 'seconds':time.monotonic()-start,'cached':info['cached']})
                except BattleExecutionError as ex:
                    rows.append({'case_id':case.case_id,'policy':name,'valid':False,'error':str(ex)})
                    complete=False
            if time.monotonic()>=deadline: complete=False; break
        summary={}
        for name in policies:
            rs=[r for r in rows if r['policy']==name and r['valid']]; n=len(rs); wins=sum(r['reward'] for r in rs)
            rate=wins/n if n else None
            # Default dataset has distinct contexts per case: Wilson interval applies to these cases.
            if n:
                z=1.96; center=(rate+z*z/(2*n))/(1+z*z/n)
                half=z*((rate*(1-rate)/n+z*z/(4*n*n))**.5)/(1+z*z/n)
                ci=[center-half,center+half]
            else: ci=None
            summary[name]={'valid':n,'wins':wins,'win_rate':rate,'ci95':ci,'expected':len(cases)}
        if len(rows)!=len(cases)*len(policies): complete=False
        if 'current' in policies:
            current={r['case_id']:r for r in rows if r['policy']=='current' and r['valid']}
            for name in policies:
                if name=='current': continue
                paired=[(current[r['case_id']]['reward'],r['reward']) for r in rows if r['policy']==name and r['valid'] and r['case_id'] in current]
                summary[name]['paired_current_gain']=sum(a>b for a,b in paired)
                summary[name]['paired_current_loss']=sum(a<b for a,b in paired)
        return EvaluationResult(rows,complete,summary)

class BestModelSelector:
    @staticmethod
    def compare(result):
        if not result.complete: return False
        current=result.summary['current']['win_rate']
        best=result.summary.get('previous_best',{}).get('win_rate')
        return current is not None and (best is None or current>best)
