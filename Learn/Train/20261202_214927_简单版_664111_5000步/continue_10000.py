from run import *

PARENT=lc.OUT/'results/_local/20261202_222234_simple_664111_5000_2c834f'

def main():
    torch.set_num_threads(1)
    manifest=read_json(HERE/'initialization_manifest.json')
    for name,sha in manifest['filesSha256'].items():
        if file_hash(HERE/name)!=sha:raise ValueError(f'Frozen initialization changed: {name}')
    cfg=read_json(HERE/'config/experiment.json');schema=read_json(HERE/'config/schema.json')
    cases=read_json(HERE/'config/evaluation_cases.json')
    schedule=read_json(HERE/'config/training_schedule.json')['episodes']
    teams={p.stem:read_json(p) for p in sorted((HERE/'config/teams').glob('*.json'))}
    encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=cfg['representation']),schema)
    checkpoint=PARENT/'analysis/checkpoints/step_05000.zip'
    previous=read_json(PARENT/'analysis/evaluations.json')
    parameters=dict(parentRun=str(PARENT),parentCheckpointSha256=file_hash(checkpoint),startStep=5000,
        additionalSteps=10000,targetStep=15000,evaluationSteps=list(range(5000,15001,500)),
        evaluationCases=cases,ppo=cfg['ppo'],resumeRngSeed=73404,
        rngNote='Parent RNG state unavailable; weights, optimizer and pending episode restored; fresh RNG seed recorded',
        timeoutPolicy='MaxFramesExceeded/MaxTicksExceeded count as failure; other errors abort',
        actualHarness=str(lc.HARNESS),actualSnapshot=str(SNAPSHOT),schemaFingerprint=schema['fingerprint'],
        launchCommand=f'python "{__file__}"',trainingEligible=False)
    with Experiment('simple_664111_continue_10000',parameters) as exp:
        shutil.copytree(HERE/'config',exp.path/'config/initialized')
        shutil.copytree(HERE/'reference',exp.path/'config/actual_reference')
        for filename in ['run.py','continue_10000.py']:shutil.copy2(HERE/filename,exp.path/'config'/filename)
        write_json(exp.path/'config/frozen_files.json',manifest)
        with (HERE/'实验记录.md').open('a',encoding='utf-8') as f:f.write(f'\n## {exp.id}\n\n- {now()}：准备并启动续训，5000 → 15000，新增10000步；每500步固定400场，超时计失败；新随机种子73404，模型/优化器/对局恢复。数据：{exp.path}\n')
        print(f'EXPERIMENT {exp.path}',flush=True)
        env=None;recorder=None;history=[];start=time.perf_counter()
        try:
            env=ScheduledEnv(exp,encoder,teams,schedule)
            model=PPO.load(checkpoint,env=env,device='cpu',force_reset=False)
            assert model.num_timesteps==5000 and model.policy.optimizer.state_dict()['state']
            saved=read_json(PARENT/'analysis/suspensions/05000.json')
            env.serial=saved['episode'];env.active_config=saved['config'];env.actions=saved['actions'][:]
            env.current={k:v[0].copy() for k,v in model._last_obs.items()}
            env.suspended=saved;env.bridge.close()
            random.seed(73404);np.random.seed(73404);torch.manual_seed(73404)
            recorder=Recorder(exp,env);model.recorder=recorder;model.update_rows=[];model.update_path=exp.path/'analysis/updates.json'
            def hook(m):
                if m.num_timesteps%500==0:
                    env.suspend(m.num_timesteps)
                    torch.save(dict(python=random.getstate(),numpy=np.random.get_state(),torch=torch.get_rng_state()),exp.path/f'analysis/suspensions/rng_{m.num_timesteps:05d}.pt')
                    evaluate(exp,m,encoder,teams,cases,history)
                    env.resume()
            model.hook=hook
            write_json(exp.path/'analysis/suspensions/05000.json',saved)
            torch.save(dict(python=random.getstate(),numpy=np.random.get_state(),torch=torch.get_rng_state()),exp.path/'analysis/suspensions/rng_05000.pt')
            evaluate(exp,model,encoder,teams,cases,history)
            assert [r['reward'] for r in history[0]['rows']]==[r['reward'] for r in previous[-1]['rows']], 'Restored baseline differs'
            env.resume()
            # New Monitor wrapper must accept the reconstructed, already active episode.
            model.env.envs[0].needs_reset=False
            model.learn(10000,callback=recorder,reset_num_timesteps=False)
            assert model.num_timesteps==15000 and len(recorder.rows)==10000 and len(model.update_rows)==100
            assert [h['step'] for h in history]==list(range(5000,15001,500))
            assert all(torch.isfinite(p).all() for p in model.policy.parameters())
            loaded=MaskablePPO.load(exp.path/'analysis/checkpoints/step_15000.zip',device='cpu')
            for a,b in zip(model.policy.parameters(),loaded.policy.parameters()):torch.testing.assert_close(a,b,rtol=0,atol=0)
            drain=0
            while env.bridge.pending is not None:
                obs=encoder.encode(env.bridge.pending['data'])
                action,_=loaded.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))
                end=env.bridge.step(int(action));drain+=1
                if end['type']=='terminal':terminal_reward(end)
            combined=copy.deepcopy(previous+history[1:]);baseline={r['caseId']:r['reward'] for r in previous[0]['rows']}
            for h in combined:
                h['improved']=sum(r['reward']>baseline[r['caseId']] for r in h['rows'])
                h['regressed']=sum(r['reward']<baseline[r['caseId']] for r in h['rows'])
            write_json(exp.path/'analysis/combined_evaluations.json',combined)
            write_json(exp.path/'analysis/combined_updates.json',read_json(PARENT/'analysis/updates.json')+model.update_rows)
            result=dict(status='completed',runId=exp.id,parentRun=str(PARENT),steps=15000,additionalSteps=10000,updates=100,
                evaluationEpisodes=8400,initialWinRate=history[0]['winRate'],originalWinRate=previous[0]['winRate'],finalWinRate=history[-1]['winRate'],
                maxWinRate=max(h['winRate'] for h in history),totalSeconds=time.perf_counter()-start,
                evaluationSeconds=sum(h['seconds'] for h in history),trainingTimeoutFailures=sum(r['timeoutCountedAsFailure'] for r in recorder.rows),
                evaluationTimeoutFailures=sum(h['timeoutFailures'] for h in history),exactReplays=len(env.replays),saveLoadExact=True,baselineExact=True,
                drainUntrainedDecisions=drain,trainingEligible=False)
            write_json(exp.path/'analysis/result.json',result);write_json(HERE/'续训10000步结果.json',result)
            write_json(HERE/'运行状态.json',dict(**result,runPath=str(exp.path),updatedAt=now()))
            with (HERE/'实验记录.md').open('a',encoding='utf-8') as f:f.write(f'- {now()}：续训完成，结果 {result}。\n')
            print(json.dumps(result),flush=True)
        except BaseException as exc:
            write_json(HERE/'运行状态.json',dict(status='failed',runId=exp.id,runPath=str(exp.path),error=str(exc),updatedAt=now()))
            raise
        finally:
            if recorder:recorder.stream.close()
            if env:env.close()

if __name__=='__main__':main()


