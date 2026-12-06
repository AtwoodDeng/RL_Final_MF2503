"""Recorded six-run PPO experiment: normalized reward, v9-RH, published skill values."""
import sys, os
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
os.environ['DOTNET_PROCESSOR_COUNT'] = '1'
import argparse, copy, gzip, json, math, random, shutil, time, subprocess
from types import SimpleNamespace
import numpy as np
import torch
from level_challenge.config import REPO, OUT, read_json, write_json, file_hash
from level_challenge.records import Experiment, now
from level_challenge.bridge import BattleBridge
from level_challenge.isolated_bridge import IsolatedBridge
from level_challenge.contracts import encoder_for
from level_challenge.schema_minimal_events import create_schema
from level_challenge.observation_skill_value import resolve_library_path
from level_challenge.policy import CandidatePolicy
from level_challenge.run_budget import RunBudget
from Audit.audit_minimal_events import audit
from Train.train_reference_comparison import ScheduledEnv, BoundedBridge, RecordedPPO, Recorder, ComparisonReward, validate_episode_return, win_flag, allowed_timeout, EXCLUDED


class ResearchBridge(BoundedBridge):
    """Explicit frozen research coefficient support; base validation remains intact."""
    def reset(self, config, output, episode, **kwargs):
        self.research_overrides = copy.deepcopy(config.get('waveCoefOverrides', []))
        assert config['stageId'] in (667301, 668301)
        assert len(self.research_overrides) == 10
        for row in self.research_overrides:
            assert set(row) == {'eventId', 'lifeCoef', 'attackCoef'}
            assert all(math.isfinite(row[k]) and row[k] > 0 for k in ('lifeCoef','attackCoef'))
        cfg = copy.deepcopy(config); cfg.pop('waveCoefOverrides', None)
        self.raw_dir = Path(output); self.raw_dir.mkdir(parents=True, exist_ok=True)
        self.wire = gzip.open(self.raw_dir.with_suffix('.wire.ndjson.gz'), 'xt', encoding='utf-8')
        return super().reset(cfg, output, episode, **dict(kwargs, artifacts='summary'))

    def send(self, message):
        if message.get('type') == 'reset':
            message = copy.deepcopy(message)
            message['config']['waveCoefOverrides'] = self.research_overrides
        if getattr(self, 'wire', None):
            self.wire.write(json.dumps(dict(direction='send', message=message), ensure_ascii=False)+'\n')
            self.wire.flush()
        return super().send(message)

    def receive(self):
        message = super().receive()
        if getattr(self, 'wire', None):
            self.wire.write(json.dumps(dict(direction='receive', message=message), ensure_ascii=False)+'\n')
            self.wire.flush()
        return message

    def close(self):
        super().close()
        if getattr(self, 'wire', None):
            self.wire.close(); self.wire = None
        # Older runtimes may ignore artifacts=summary; preserve their raw logs losslessly.
        for p in getattr(self, 'raw_dir', Path('__no_raw__')).glob('*.ndjson'):
            dest = p.with_suffix(p.suffix+'.gz')
            with p.open('rb') as src, gzip.open(dest, 'xb', compresslevel=1) as dst:
                shutil.copyfileobj(src, dst)
            p.unlink()


class ResearchEnv(ScheduledEnv):
    def connect(self, kind):
        self.connection += 1
        return IsolatedBridge(ResearchBridge, self.runtime, self.snapshot,
            self.exp.path/f'logs/train_{self.connection:03d}', snapshot_schema=4,
            budget=self.budget, bucket=f'{self.stage}.{kind}')


def evaluate(exp, model, enc, teams, cases, runtime, data, budget, reward, stage, step):
    rng = random.getstate(), np.random.get_state(), torch.get_rng_state()
    mode = model.policy.training; rows = []
    try:
        with IsolatedBridge(ResearchBridge, runtime, data, exp.path/f'logs/eval_{step:05d}',
                            snapshot_schema=4, budget=budget, bucket=f'{stage}.eval') as bridge:
            enc.validate_bridge(bridge)
            for case in cases:
                cfg = copy.deepcopy(teams[case['teamId']]); cfg.update(seed=case['seed'], waveSeed=case['seed'])
                msg = bridge.reset(cfg, exp.path/f'raw/eval_{step:05d}'/case['caseId'], case['caseId'], action_timeout=300)
                tracker = ComparisonReward(reward); tracker.reset(msg); score = 0.; actions = []
                while msg['type'] == 'decision':
                    obs = enc.encode(msg['data'])
                    action = int(model.predict(obs, deterministic=True, action_masks=obs['mask'].astype(bool))[0])
                    assert obs['mask'][action]
                    actions.append(action); msg = bridge.step(action); score += tracker.step(msg)
                validate_episode_return(tracker, score, msg)
                assert -1e-6 <= score <= 1+1e-6
                rows.append(dict(**case, win=win_flag(msg), reward=score, actions=actions, timeout=allowed_timeout(msg)))
                if len(rows) % 50 == 0:
                    write_json(exp.path/'analysis/status.json', dict(phase='evaluation', step=step, completed=len(rows), total=len(cases), time=now()))
                    print(f'EVAL {stage} {step} {len(rows)}/{len(cases)}', flush=True)
        write_json(exp.path/f'analysis/eval_{step:05d}.json', rows)
        return dict(step=step, episodes=len(rows), wins=sum(r['win'] for r in rows),
                    winRate=sum(r['win'] for r in rows)/len(rows), timeouts=sum(r['timeout'] for r in rows))
    finally:
        random.setstate(rng[0]); np.random.set_state(rng[1]); torch.set_rng_state(rng[2]); model.policy.set_training_mode(mode)


def run_job(root, stage, seed):
    shared = read_json(root/'config/shared.json')
    for name, expected in read_json(root/'config/frozen_hashes.json').items():
        assert file_hash(root/name)==expected, f'Frozen input changed: {name}'
    parameters = dict(shared, stage=stage, modelSeed=seed, launchCommand=f'{sys.executable} -X utf8 -B {__file__} --run {root} --stage {stage} --seed {seed}')
    with Experiment(f'mixed30_{stage}_seed{seed}_10000', parameters) as exp:
        pointer = root/f'analysis/{stage}_{seed}.json'
        write_json(pointer, dict(status='running', path=str(exp.path), time=now()))
        teams = read_json(root/f'config/teams_{stage}.json'); cases = read_json(root/f'config/cases_{stage}.json')
        schema = read_json(root/'config/schema.json'); options = shared['options']
        enc, _, contract = encoder_for(options, schema)
        reward = read_json(root/f'config/reward_{stage}.json')
        schedule = [dict(teamId=list(teams)[i % len(teams)], seed=4100000+i//len(teams), waveSeed=4100000+i//len(teams)) for i in range(10001)]
        for name, obj in [('teams',teams),('cases',cases),('schedule',schedule),('options',options),('contract',contract),('reward',reward)]:
            write_json(exp.path/f'config/{name}.json', obj)
        limits = {f'{stage}.train':10001, f'{stage}.eval':3000, f'{stage}.replay':4, 'total':13005}
        budget = RunBudget(exp.path/'config/budget.sqlite', limits)
        runtime = root/'config/runtime/P10Battle.Harness.dll'; data = root/'config/data'
        env = recorder = None; curve = []
        try:
            env = ResearchEnv(exp, enc, teams, schedule, runtime, data, budget, stage, reward)
            model = RecordedPPO(CandidatePolicy, env, seed=seed, device='cpu', **shared['ppo'],
                policy_kwargs=dict(network_version=contract['networkVersion'], representation=options['representation']))
            recorder = Recorder(exp); model.recorder = recorder; model.update_rows = []
            model.update_path = exp.path/'analysis/updates.json'
            def check(m):
                step = m.num_timesteps
                m.save(exp.path/f'analysis/model_{step:05d}.zip', exclude=EXCLUDED)
                curve.append(evaluate(exp,m,enc,teams,cases,runtime,data,budget,reward,stage,step))
                write_json(exp.path/'analysis/curve.json',curve)
                write_json(pointer,dict(status='running',path=str(exp.path),curve=curve,time=now()))
                exp.append(f'- {now()} [{exp.id}]：{step}步评估 {curve[-1]["wins"]}/500。\n')
            def hook(m):
                write_json(exp.path/'analysis/status.json',dict(phase='training',step=m.num_timesteps,time=now()))
                if m.num_timesteps % 2000 == 0:
                    env.suspend(m.num_timesteps); check(m)
                    if m.num_timesteps < 10000: env.resume()
            model.hook = hook
            env.bridge.close(); check(model)
            env.bridge = env.connect('train'); enc.validate_bridge(env.bridge)
            model.learn(10000,callback=recorder)
            assert model.num_timesteps == len(recorder.rows) == 10000
            assert len(model.update_rows) == 100 and len(curve) == 6
            assert enc.base.coverage['nonzeroValueCandidates'] > 0
            assert all(torch.isfinite(p).all() for p in model.policy.parameters())
            result = dict(status='complete',path=str(exp.path),stage=stage,seed=seed,curve=curve,
                skillCoverage=enc.base.coverage,stateCoverage=enc.coverage,counts=budget.counts(),time=now())
            write_json(exp.path/'analysis/result.json',result); write_json(pointer,result)
        except BaseException as exc:
            write_json(pointer,dict(status='failed',path=str(exp.path),error=str(exc),curve=curve,time=now())); raise
        finally:
            if recorder: recorder.stream.close()
            if env: env.close()
            write_json(exp.path/'analysis/budget_counts.json',budget.counts())


def prepare():
    index = read_json(REPO/'Research/Level/Script/configs/mixed30_target50/index.json')
    params = dict(stages=[667301,668301], modelSeeds=[2026120501,2026120502,2026120503], steps=10000,
                  evaluationSteps=[0,2000,4000,6000,8000,10000], evaluationCases=500,
                  evaluationDesign='20 fixed training rosters x 25 independent validation seeds; deterministic policy',
                  workers=1,retries=0,decisionTimeout=300,engineeringOnly=True,trainingEligible=False,sourceIndex=index)
    exp = Experiment('mixed30_multiseed_prepare',params)
    with exp:
        root = exp.path
        write_json(OUT/'mixed30_multiseed_latest.json',dict(path=str(root),status='preparing'))
        shutil.copytree(index['snapshot'],root/'config/data')
        shutil.copytree(Path(index['harness']).parent,root/'config/runtime')
        package=Path(read_json(OUT/'suite_original_preparation_latest.json')['path'])
        source=root/'config/harness_source'
        source.mkdir()
        for path in (package/'frozen/harness_source').glob('*.cs'):
            shutil.copy2(path,source/path.name)
        catalog_source=source/'LevelCatalog.cs'
        text=catalog_source.read_text(encoding='utf-8-sig')
        assert text.count('667401, 667501, 667601, 668401, 668501, 668601')==1
        catalog_source.write_text(text.replace('667401, 667501, 667601, 668401, 668501, 668601',
            '667301, 667401, 667501, 667601, 668301, 668401, 668501, 668601'),encoding='utf-8')
        stdio=source/'LevelStdio.cs';text=stdio.read_text(encoding='utf-8-sig')
        guard='if (cfg.WaveCoefOverrides.Count != 0 || cfg.IsDuelMode)'
        assert text.count(guard)==1
        stdio.write_text(text.replace(guard,'if ((cfg.WaveCoefOverrides.Count != 0 && cfg.StageId != 667301 && cfg.StageId != 668301) || cfg.IsDuelMode)'),encoding='utf-8')
        (source/'Run.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><AllowUnsafeBlocks>true</AllowUnsafeBlocks><AssemblyName>P10Battle.Harness</AssemblyName><DefineConstants>P10_BATTLE_LOG</DefineConstants><NoWarn>CS8632;CS0618;CS0168;CS0219;CS0414;CS1591</NoWarn></PropertyGroup><ItemGroup><Reference Include="P10Framework"><HintPath>../runtime/P10Framework.dll</HintPath></Reference><Reference Include="P10Battle.Core"><HintPath>../runtime/P10Battle.Core.dll</HintPath></Reference></ItemGroup></Project>',encoding='utf-8')
        with (root/'logs/build.log').open('w',encoding='utf-8') as log:
            temp=root/'logs/build_temp';temp.mkdir()
            build_env=dict(os.environ,TEMP=str(temp),TMP=str(temp),DOTNET_CLI_HOME=str(temp))
            subprocess.run(['dotnet','build',str(source/'Run.csproj'),'-c','Release','-o',str(root/'config/runtime'),'--configfile',str(REPO/'Tools/BattleLab/NuGet.config'),'-p:NuGetAudit=false','-p:UseSharedCompilation=false','-nodeReuse:false'],env=build_env,stdout=log,stderr=subprocess.STDOUT,check=True)
        library = resolve_library_path(); shutil.copy2(library,root/'config/skill_references.json')
        with BattleBridge(root/'config/runtime/P10Battle.Harness.dll',root/'config/data',root/'logs/catalog',snapshot_schema=4) as bridge:
            bridge.send(dict(type='catalog')); message=bridge.receive(); assert message['type']=='catalog'
        catalog=message['data'];write_json(root/'config/catalog.json',catalog)
        schema=create_schema('minimal_events_embedding',audit(catalog,[667301,668301]));write_json(root/'config/schema.json',schema)
        package=Path(read_json(OUT/'suite_original_preparation_latest.json')['path'])
        ppo=read_json(package/'config/stages/667601/training.json')['ppo']
        options=dict(obsVersion='level_minimal_events_v4',representation='minimal_events_embedding',
            stateInput=dict(enabled=True,tier='v9-RH'),skillDamageInput=dict(enabled=True,mode='benchmark',reference=str(root/'config/skill_references.json')))
        enc,_,contract=encoder_for(options,schema)
        write_json(root/'config/shared.json',dict(params,options=options,ppo=ppo,contract=contract,librarySha256=file_hash(library)))
        for entry in index['stages']:
            stage=entry['stage'];teams={}
            for path in entry['teams']:
                team=read_json(path); layout=root/'config/layout.json'
                if not layout.exists():shutil.copy2(team['layoutFile'],layout)
                team['layoutFile']=str(layout);team.pop('harness',None);team.pop('snapshot',None)
                teams[Path(path).stem]=team
            write_json(root/f'config/teams_{stage}.json',teams)
            cases=[dict(caseId=f'{t}_V{i:03d}',teamId=t,seed=5100000+i) for t in teams for i in range(25)]
            write_json(root/f'config/cases_{stage}.json',cases)
            s=next(s for s in catalog['stages'] if s['stageId']==stage)
            fights={f['id']:f for w in s['waves'] for c in w['choices'] for f in c['fights']}
            weights={'normal':1,'elite':3,'boss':10}
            write_json(root/f'config/fights_{stage}.json',list(fights.values()))
            # Catalog uses named difficulty labels; require the actual full-stage denominator.
            stage_info=read_json(Path(index['run'])/'config/stages.json')[str(stage)]
            assert set(fights)=={f['eventId'] for f in stage_info['fights']}
            denom=sum(weights[f['kind']] for f in stage_info['fights'])
            write_json(root/f'config/stage_info_{stage}.json',stage_info)
            reward=dict(enabled=True,mode='r1_weighted',weights={k:v/denom for k,v in weights.items()},alpha=1,terminalBonus=0,gamma=1)
            write_json(root/f'config/reward_{stage}.json',reward)
        write_json(root/'config/frozen_hashes.json',{str(p.relative_to(root)):file_hash(p) for folder in ['config/data','config/runtime'] for p in (root/folder).rglob('*') if p.is_file()})
        write_json(root/'analysis/result.json',dict(prepared=True,contract=contract))
        write_json(OUT/'mixed30_multiseed_latest.json',dict(path=str(root),status='prepared'))
        print(root,flush=True)


def queue(root):
    jobs=[(stage,seed) for stage in (667301,668301) for seed in (2026120501,2026120502,2026120503)]
    state=dict(status='running',pid=os.getpid(),jobs=jobs,completed=[],started=now())
    target=root/'analysis/queue.json'
    assert not target.exists(), 'Queue already exists; inspect before resuming'
    write_json(target,state)
    try:
        for stage,seed in jobs:
            state.update(stage=stage,seed=seed,updated=now());write_json(target,state)
            with (root/f'logs/{stage}_{seed}.log').open('x',encoding='utf-8') as log:
                result=subprocess.run([sys.executable,'-X','utf8','-B',str(Path(__file__).resolve()),'--run',str(root),'--stage',str(stage),'--seed',str(seed)],stdout=log,stderr=subprocess.STDOUT,cwd=REPO)
            if result.returncode:raise RuntimeError(f'{stage}/{seed} failed with {result.returncode}; see per-run log')
            completed=read_json(root/f'analysis/{stage}_{seed}.json');assert completed['status']=='complete'
            state['completed'].append(completed);write_json(target,state)
        lines=['# 两关各三种子：10000步 PPO','', '| 关卡 | 初始化种子 | 0 | 2000 | 4000 | 6000 | 8000 | 10000 |','|---|---|---|---|---|---|---|---|']
        for row in state['completed']:
            lines.append('| '+str(row['stage'])+' | '+str(row['seed'])+' | '+' | '.join(f'{p["winRate"]:.1%}' for p in row['curve'])+' |')
        lines+=['','每点500局（20个固定训练阵容×25个保留随机种子），确定性策略。模型初始化种子不同；评估用例一致。','配置：归一化逐战reward、v9-RH补全维度、已发布九指标技能价值。研究关卡使用冻结的最新30波候选系数，非正式表修改。']
        (root/'analysis/report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
        state.update(status='complete',finished=now());write_json(target,state)
    except BaseException as exc:
        state.update(status='failed',error=str(exc),finished=now());write_json(target,state);raise
    finally:
        with (OUT/'实验记录.md').open('a',encoding='utf-8') as stream:
            stream.write(f'- {now()} [{root.name}]：六训练队列 {state["status"]}，完成{len(state["completed"])}/6；analysis/queue.json。\n')


if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--prepare',action='store_true');p.add_argument('--queue',type=Path);p.add_argument('--run',type=Path);p.add_argument('--stage',type=int);p.add_argument('--seed',type=int);a=p.parse_args()
    torch.set_num_threads(1)
    if a.prepare: prepare()
    elif a.queue: queue(a.queue)
    else: run_job(a.run,a.stage,a.seed)
