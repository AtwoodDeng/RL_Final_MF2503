"""One separately recorded replay of failed evaluation requests; preserve originals."""
import sys,json,time,copy
from pathlib import Path
from datetime import datetime
from p10_pvp_rl.config import OUT,TrainingConfig
from p10_pvp_rl.battle_client import BattleLabProcess
from p10_pvp_rl.schemas import BattleResult
def main(path):
    root=Path(path).resolve();original=json.loads((root/'analysis/run_summary.json').read_text())
    record=OUT/'实验记录.md'
    def note(s):
        with record.open('a',encoding='utf-8') as f:f.write('\n'+s+'\n')
    note(f'- {datetime.now().astimezone().isoformat()} {root.name} 补跑attempt2准备：仅对已记录失败的独立评估请求各重放一次，保持实际配置和引擎，超时从15秒增至120秒，无进一步重试；原evaluation.json和失败记录保留，补齐结果写evaluation_recovered.json。此为主实验无重试方案后的显式补充。')
    recovered=copy.deepcopy(original);count=0;start=time.monotonic()
    for s in recovered['runs']:
        folder=root/'raw'/f'seed{s["seed"]}';file=folder/'test/evaluation.json'
        data=json.loads(file.read_text());invalid=[r for r in data['rows'] if not r['valid']]
        if not invalid:continue
        dest=folder/'test/recovery_attempt2';dest.mkdir(exist_ok=False)
        cfg=TrainingConfig.load(root/'config'/f'seed{s["seed"]}.json');cfg.battle.timeout_s=120
        errors=[json.loads(x) for x in (folder/'test/errors/worker_1000.errors.jsonl').read_text().splitlines()]
        assert len(errors)==len(invalid),'Cannot safely match error records'
        cases={r['case_id']:r for r in [json.loads(x) for x in (folder/'test_cases.jsonl').read_text().splitlines()]}
        client=BattleLabProcess(cfg.battle,dest/'process.log')
        try:
            for i,(r,e) in enumerate(zip(invalid,errors)):
                case=cases[r['case_id']];config=e['config'];assert config['seed']==case['battle_seed']
                (dest/f'{i:03}_request.json').write_text(json.dumps(config,indent=2),encoding='utf-8')
                before=time.monotonic();raw=client.request(config,120)
                (dest/f'{i:03}_response.json').write_text(json.dumps(raw,indent=2),encoding='utf-8')
                if not BattleResult(raw).valid:raise RuntimeError('Supplemental battle invalid')
                lookup={str(h['hero_id']):j for j,h in enumerate(case['candidates'])}
                r.update(valid=True,reward=float(raw['winTeam']==1),slots=[lookup[u['unitId']] for u in config['playerUnits']],seconds=time.monotonic()-before,cached=False,recovered=True,original_error=r['error'])
                del r['error'];count+=1
        finally:client.close()
        for name in data['summary']:
            rs=[r for r in data['rows'] if r['policy']==name and r['valid']]
            data['summary'][name]={'valid':len(rs),'wins':sum(r['reward'] for r in rs),'win_rate':sum(r['reward'] for r in rs)/len(rs),'expected':768}
        data['complete']=len(data['rows'])==7*768 and all(r['valid'] for r in data['rows'])
        data['recovery_note']='attempt2 exact failed configurations only; original evaluation retained; grouped stats recomputed separately'
        (folder/'test/evaluation_recovered.json').write_text(json.dumps(data,indent=2),encoding='utf-8')
        s['test_complete']=data['complete'];s['test']=data['summary']
    recovered['complete']=len(recovered['runs'])==5 and all(s['test_complete'] and s['training']['updates']==30 for s in recovered['runs'])
    recovered['recovered_requests']=count;recovered['recovery_seconds']=time.monotonic()-start
    (root/'analysis/run_summary_recovered.json').write_text(json.dumps(recovered,indent=2),encoding='utf-8')
    note(f'- {datetime.now().astimezone().isoformat()} {root.name} 补跑attempt2结束：补齐{count}个请求，耗时{time.monotonic()-start:.1f}秒；补齐后完整={recovered["complete"]}；原始数据未覆盖。')
    print(json.dumps({'recovered':count,'complete':recovered['complete'],'seconds':time.monotonic()-start}))
if __name__=='__main__':main(sys.argv[1])
