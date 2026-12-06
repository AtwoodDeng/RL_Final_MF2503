"""Prepare immutable inputs only. Does not launch a battle or train a model."""
import copy
import hashlib
import json
import shutil
from datetime import datetime
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
def read(p): return json.loads(p.read_text(encoding='utf-8-sig'))
def write(p, obj):
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(json.dumps(obj, ensure_ascii=False, indent=2, allow_nan=False), encoding='utf-8')
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()

def main():
    if (HERE/'initialization_manifest.json').exists():
        raise SystemExit('Already initialized; refusing to replace frozen inputs.')
    old = ROOT/'out/BattleLab/level_challenge/results/_local/20261202_212200_minimal_events_v4_200step_curves_c77ac0'
    schema = read(old/'config/minimal_events_embedding.schema.json')
    source = ROOT/'Research/Level/Script/BattleLab/teams.json'
    rosters = read(source)
    teams = [t for t in rosters['teams'] if t['stage']==664111]
    assert len(teams)==20 and len({t['teamId'] for t in teams})==20
    teams.sort(key=lambda t:int(t['teamId'][1:]))
    base = read(ROOT/'out/BattleLab/level_challenge/stage66/config/664111.json')
    heroes = {str(h['heroId']) for h in rosters['heroPool']}
    fingerprints = set()
    for t in teams:
        units = t['units']
        assert len(units)==6 and len({u['heroId'] for u in units})==6
        assert all(str(u['heroId']) in heroes and u['level']>=1 for u in units)
        assert {(u['posRow'],u['posIndex']) for u in units}=={(r,i) for r in ['Front','Mid'] for i in [1,2,3]}
        fingerprint = json.dumps(sorted((u['heroId'],u['level'],u['star'],u['posRow'],u['posIndex']) for u in units))
        assert fingerprint not in fingerprints
        fingerprints.add(fingerprint)
        case=copy.deepcopy(base);case['name']=f'learn_664111_{t["teamId"]}'
        case['playerUnits']=[dict(unitId=str(u['heroId']),posRow=u['posRow'],posIndex=u['posIndex'],
            useTableProperty=True,level=u['level'],star=u['star'],equipSpecs=u.get('equipSpecs','')) for u in units]
        # Seed is assigned by the frozen schedule, never by the team template.
        case['seed']=case['waveSeed']=0
        write(HERE/f'config/teams/{t["teamId"]}.json',case)
    write(HERE/'config/rosters.json',dict(source=str(source.relative_to(ROOT)),sourceSha256=sha(source),teams=teams))
    write(HERE/'config/schema.json',schema)
    train_seeds=list(range(202612020,202612120))
    eval_seeds=list(range(202612200,202612220))
    assert not set(train_seeds)&set(eval_seeds)
    write(HERE/'config/seeds.json',dict(modelSeed=73403,training=train_seeds,evaluation=eval_seeds))
    evaluation=[dict(caseId=f'{t["teamId"]}_S{i+1:02d}',teamId=t['teamId'],seed=s,waveSeed=s)
                for t in teams for i,s in enumerate(eval_seeds)]
    write(HERE/'config/evaluation_cases.json',evaluation)
    # Each 20-episode cycle covers all teams; each team sees all 100 seeds in 100 cycles.
    training=[dict(episode=i+1,teamId=teams[i%20]['teamId'],seed=train_seeds[(i//20+i%20)%100],
                   waveSeed=train_seeds[(i//20+i%20)%100]) for i in range(2000)]
    write(HERE/'config/training_schedule.json',dict(onExhaustion='error',episodes=training))
    write(HERE/'config/experiment.json',dict(status='INITIALIZED_NOT_RUN',readyToLaunch=False,
        representation='minimal_events_embedding',stageId=664111,freshInitialization=True,
        totalTimesteps=5000,stepUnit='model decision',evaluationSteps=list(range(0,5001,500)),
        evaluationCases='evaluation_cases.json',evaluationsPerCheckpoint=400,totalEvaluationEpisodes=4400,
        teamDirectory='teams',trainingSchedule='training_schedule.json',seeds='seeds.json',schema='schema.json',
        ppo=dict(n_steps=100,batch_size=100,n_epochs=2,gamma=1.,gae_lambda=.95,learning_rate=.0003,
                 clip_range=.2,ent_coef=0.,vf_coef=.5,max_grad_norm=.5),
        device='cpu',torchThreads=1,workers=1,retries=0,reward='terminal win=1 loss=0; technical errors abort',
        deterministicEvaluation=True,preserveTrainingRng=True,checkpointSelection='report final step 5000, not best evaluation',
        dataSnapshot='../frozen/data',harness='../frozen/runtime/P10Battle.Harness.dll',
        proposedArtifactRoot='out/BattleLab/level_challenge/results/_local/<new_run_id>',
        pending=['Implement runner consuming these frozen configs and balanced episode schedule',
                 'Resolve pending-training-action timeout across 400-episode evaluation',
                 'Validate frozen runtime/data/schema with actual 20-team preflight before training'],
        limitations=['V4 does not explicitly encode stars, current HP, accumulated build or overall wave progress',
                     'Same teams across train/eval; seeds disjoint; no unseen-team generalization claim']))
    snapshot=ROOT/'out/BattleLab/DataTables/v/20261202_210308_09744130'
    assert read(snapshot/'manifest.json')['sha256']==schema['registry']['dataFingerprint']
    shutil.copytree(snapshot,HERE/'frozen/data')
    shutil.copytree(ROOT/'out/BattleLab/level_harness',HERE/'frozen/runtime')
    for name in ['train_minimal_events_recorded.py','plot_minimal_events_recorded.py']:
        dest=HERE/'reference'/name;dest.parent.mkdir(exist_ok=True)
        shutil.copy2(ROOT/'Research/Level/Script'/name,dest)
    # Prior source is provenance/reference, not a runnable 5000-step implementation.
    shutil.copytree(old/'config/source/Research/Level/Script/level_challenge',HERE/'reference/level_challenge')
    write(HERE/'config/preparation_checks.json',dict(teamCount=20,uniqueConfigurations=20,
        sixDistinctHeroesAndUniqueSlots=True,heroIdsInKnownPool=True,evaluationCaseCount=len(evaluation),
        disjointTrainingEvaluationSeeds=True,registryDataFingerprintMatches=True,
        runtimeIntegration='NOT_RUN',training='NOT_RUN',modelWeights='NOT_CREATED',
        rosterStars=sorted({u['star'] for t in teams for u in t['units']})))
    files={p.relative_to(HERE).as_posix():sha(p) for p in HERE.rglob('*') if p.is_file()}
    write(HERE/'initialization_manifest.json',dict(createdAt=datetime.now().astimezone().isoformat(),
        status='INITIALIZED_NOT_RUN',filesSha256=files,
        provenance='Schema/data frozen from prior V4 experiment; runtime copied from current build; integration pending'))
    print(HERE)
    print('Prepared 20 teams, 400 fixed evaluation cases, 11 checkpoints. No training started.')

if __name__=='__main__': main()
