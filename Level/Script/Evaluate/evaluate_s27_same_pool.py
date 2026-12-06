"""S27 time-boxed historical same-pool baseline. No training, no retries.

Run prepare, audit, evaluate, analyze in that order with the same --output.
All engine inputs and imported project sources are frozen under that run.
"""
from __future__ import annotations
import argparse
import copy
import csv
import hashlib
import json
import os
from pathlib import Path
import random
import shutil
import sys
import time
import zipfile
from datetime import datetime, timezone

REPO = Path(__file__).resolve().parents[4]
ARMS = ('r0', 'r3', 'r4_05', 'r4_10')
SEED = 2026120603


def read(p):
    return json.loads(Path(p).read_text(encoding='utf-8-sig'))


def write(p, value):
    p = Path(p)
    p.parent.mkdir(parents=True, exist_ok=True)
    temporary = p.with_suffix(p.suffix + '.tmp')
    temporary.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False), encoding='utf-8')
    temporary.replace(p)


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(',', ':')).encode()).hexdigest()


def now():
    return datetime.now(timezone.utc).isoformat()


def artifact_alias(root):
    """The legacy Core requires lexical out/BattleLab paths; junction owns no data."""
    alias = REPO / 'out/BattleLab/level_challenge/s27_artifacts' / root.name
    alias.parent.mkdir(parents=True, exist_ok=True)
    (root / 'raw').mkdir(parents=True, exist_ok=True)
    if not alias.exists():
        import subprocess
        # Paths are positional arguments, not interpolated PowerShell code.
        subprocess.run(['powershell', '-NoProfile', '-Command',
                        '& { param($aliasPath, $rawPath) New-Item -ItemType Junction -Path $aliasPath -Target $rawPath | Out-Null }',
                        str(alias), str(root / 'raw')], check=True, capture_output=True)
    if alias.resolve() != (root / 'raw').resolve():
        raise ValueError('Artifact alias points to another run')
    write(root / 'config/artifact_paths.json', dict(alias=str(alias), target=str(root/'raw'),
          purpose='Legacy Core lexical path compatibility; raw files physically live inside this run'))
    return alias


def prepare(root, start):
    target = root / 'config/campaign.json'
    if target.exists():
        raise ValueError('Already prepared; no overwrite')
    artifact_alias(root)
    historical = REPO / 'out/BattleLab/level_challenge/s19_run'
    identity = read(historical / 'formal/identity.json')
    manifest = read(historical / 'formal/manifest.json')
    assets = {}
    def freeze(src, relative, expected=None):
        actual = sha(src)
        if expected is not None and actual != expected:
            raise ValueError(f'Historical fingerprint mismatch: {src}')
        dst = root / 'config' / relative
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)
        if sha(dst) != actual:
            raise ValueError('Copy verification failed')
        assets[relative] = dict(source=str(src), sha256=actual)
    freeze(historical / 'formal/manifest.json', 'historical_manifest.json', identity['manifest'])
    freeze(historical / 'formal/identity.json', 'historical_identity.json')
    for name, value in identity['pythonSources'].items():
        freeze(REPO / 'Research/Level/Script' / name, 'frozen_sources/' + name.replace('\\', '/'), value)
    for kind in ('runtime', 'data'):
        for name, value in identity[kind].items():
            freeze(historical / 'cases/frozen' / kind / name, f'frozen/{kind}/{name}', value)
    freeze(historical / 'cases/config/schema.json', 'schema.json', identity['schema'])
    freeze(historical / 'cases/config/stages/664111/training.json', 'training.json', identity['training'])
    freeze(historical / 'layout_battlejd.frozen.json', 'layout.json', manifest['layoutSha256'])
    fields = ('caseId', 'teamId', 'seed', 'waveSeed', 'actionSeed')
    assert len(manifest['testCases']) == 400
    assert len({c['caseId'] for c in manifest['testCases']}) == 400
    for arm in ARMS:
        for filename in ('checkpoint_05000.zip', 'test_05000.json', 'validation_05000.json'):
            freeze(historical / 'formal' / arm / filename, f'historical/{arm}/{filename}')
        for filename, cases in [('test_05000.json', manifest['testCases']), ('validation_05000.json', manifest['validationCases'])]:
            rows = read(root / 'config/historical' / arm / filename)
            assert len(rows) == len(cases)
            for row, case in zip(rows, cases):
                assert all(row[k] == case[k] for k in fields)
                assert (row['win'] in (0, 1)) if row['status'] == 'completed' else row['win'] is None
    cases = []
    for case in manifest['testCases']:
        team = manifest['teams'][case['teamId']]
        units = sorted(team['playerUnits'], key=lambda u: (u['posRow'], u['posIndex'], str(u['unitId'])))
        sig = digest(units)
        key = digest(dict(stage=664111, teamSignature=sig, seed=case['seed'], waveSeed=case['waveSeed'],
                          runtime=identity['runtime'], data=identity['data'], layout=manifest['layoutSha256']))
        cases.append(dict(**case, teamSignature=sig, canonicalKey=key,
                          baselineActionSeed=int(digest([SEED, key])[:16], 16)))
    assert len({c['canonicalKey'] for c in cases}) == 400
    write(root / 'config/cases.json', cases)
    audit = dict(modelCases=[manifest['validationCases'][i] for i in (0, 20)],
                 randomCases=manifest['validationCases'][:4], modelArms=list(ARMS))
    write(root / 'config/audit_plan.json', audit)
    campaign = dict(runId=root.name, preparedAt=now(), startedEpoch=start, stopSimulationEpoch=start + 3000,
                    deadlineEpoch=start + 3600, modelSeed=73403, actionSeed=SEED, bootstrapSeed=2026120604,
                    limits=dict(audit=20, report=400, total=420), historicalScope=True, retries=0,
                    actionTimeoutSeconds=300, responseTimeoutSeconds=60, maxActiveCore=1,
                    originalCaseCount=400, assets=assets)
    write(target, campaign)
    write(root / 'status.json', dict(status='prepared', at=now(), cases=400))
    print('PREPARED', len(assets), 'verified assets', flush=True)


def initialize(root):
    campaign = read(root / 'config/campaign.json')
    for relative, asset in campaign['assets'].items():
        if sha(root / 'config' / relative) != asset['sha256']:
            raise ValueError('Frozen input changed: ' + relative)
    sys.path[:0] = [str(root / 'config/python'), str(root / 'config/frozen_sources'),
                    str(REPO / 'out/BattleLab/level_challenge/s19_ppo_python'),
                    str(REPO / 'out/BattleLab/level_challenge/s19_python'),
                    str(REPO / 'out/BattleLab/rl/.venv/Lib/site-packages')]
    import level_challenge.config as config
    config.REPO = REPO
    config.OUT = REPO / 'out/BattleLab/level_challenge'
    alias = artifact_alias(root)
    def confined(path):
        path = Path(path).resolve()
        if not path.is_relative_to(root):
            raise ValueError('S27 artifact escaped explicit run directory')
        if path.is_relative_to(root / 'raw'):
            return alias / path.relative_to(root / 'raw')
        return path
    config.artifact_path = confined
    from level_challenge.bridge import BattleBridge
    from level_challenge.contracts import encoder_for
    from level_challenge.evaluation import choose, compare_replay_summaries
    from level_challenge.run_budget import RunBudget
    from Train.train_s19_reward_comparison import outcome
    from Train.train_reference_comparison import RecordedPPO
    import torch
    import numpy as np
    import stable_baselines3, gymnasium, cloudpickle, sb3_contrib
    torch.set_num_threads(1)
    versions = dict(Python='.'.join(map(str, sys.version_info[:3])), PyTorch=torch.__version__,
                    Numpy=np.__version__, Cloudpickle=cloudpickle.__version__,
                    Gymnasium=gymnasium.__version__, **{'Stable-Baselines3': stable_baselines3.__version__})
    for arm in ARMS:
        with zipfile.ZipFile(root / f'config/historical/{arm}/checkpoint_05000.zip') as z:
            info = z.read('system_info.txt').decode()
        for key, value in versions.items():
            if f'- {key}: {value}\n' not in info.replace('\r\n', '\n'):
                raise ValueError(f'Dependency mismatch: {arm}/{key}/{value}')
    dependency = dict(versions=versions, sb3Contrib=sb3_contrib.__version__, executable=sys.executable,
                      localPackageRecords={str(p.relative_to(root)):sha(p) for p in (root/'config/python').glob('*.dist-info/RECORD')},
                      projectImports={name: str(m.__file__) for name, m in list(sys.modules.items())
                                      if (name.startswith('level_challenge') or name.startswith('Train.')) and getattr(m, '__file__', None)},
                      pathAdapter='Only artifact path/REPO bindings; frozen source files remain unchanged')
    for name, path in dependency['projectImports'].items():
        if not Path(path).resolve().is_relative_to(root / 'config/frozen_sources'):
            raise ValueError('Live project import: ' + name)
    write(root / 'config/dependencies.json', dependency)
    cfg = read(root / 'config/training.json')
    options = dict(obsVersion=cfg['obsVersion'], representation=cfg['representation'],
                   skillDamageInput=dict(enabled=False), stateInput=dict(enabled=False), progressInput=dict(enabled=False))
    encoder, _, contract = encoder_for(options, read(root / 'config/schema.json'))
    assert contract == read(root / 'config/historical_identity.json')['contract']
    budget = RunBudget(root / 'budget.sqlite', campaign['limits'])
    return campaign, encoder, budget, BattleBridge, choose, outcome, RecordedPPO, compare_replay_summaries


def episode(root, ctx, case, label, bucket, model=None):
    campaign, encoder, budget, Bridge, choose, outcome, _, _ = ctx
    if time.time() >= campaign['stopSimulationEpoch']:
        raise TimeoutError('Simulation time box expired')
    destination = root / 'evaluation' / bucket / (label + '.json')
    if destination.exists():
        raise ValueError('No retries or overwriting started cases')
    manifest = read(root / 'config/historical_manifest.json')
    cfg = copy.deepcopy(manifest['teams'][case['teamId']])
    cfg.update(seed=case['seed'], waveSeed=case['waveSeed'], layoutFile=str(root / 'config/layout.json'))
    rng = random.Random(case.get('baselineActionSeed', int(digest([SEED, label])[:16], 16)))
    begin = time.time()
    row = dict(**case, policy='uniform_legal' if model is None else label.split('_case')[0], runId=root.name,
               pool='legacy_test' if bucket == 'report' else 'select_audit', status='reserved', win=None,
               modelSeed=73403 if model is not None else None, actions=[], masks=[], startedAt=now())
    write(destination, row)
    budget.reserve(bucket, dict(caseId=case['caseId'], label=label, destination=str(destination)))
    row['status'] = 'started'
    write(destination, row)
    # Core requires an empty episode output directory when reset is accepted.
    write(root / 'config/resets' / (label + '.json'), cfg)
    try:
        with Bridge(root / 'config/frozen/runtime/P10Battle.Harness.dll', root / 'config/frozen/data',
                    root / 'logs' / label, snapshot_schema=4,
                    timeout=min(60, max(.1, campaign['stopSimulationEpoch'] - time.time()))) as bridge:
            encoder.validate_bridge(bridge)
            msg = bridge.reset(cfg, root / 'raw' / label, label, action_timeout=300)
            if msg['type'] != 'decision':
                raise ValueError('Expected initial controlled decision')
            while msg['type'] == 'decision':
                if time.time() >= campaign['stopSimulationEpoch']:
                    raise TimeoutError('Simulation deadline reached')
                obs = encoder.encode(msg['data'])
                mask = obs['mask'].astype(bool)
                raw_mask = msg['data']['mask']
                assert mask[:len(raw_mask)].tolist() == raw_mask and not mask[len(raw_mask):].any()
                action = choose(msg, 'random', rng) if model is None else int(model.predict(obs, deterministic=True, action_masks=mask)[0])
                assert mask[action]
                row['actions'].append(action)
                row['masks'].append(mask.tolist())
                bridge.timeout = min(60, max(.1, campaign['stopSimulationEpoch'] - time.time()))
                msg = bridge.step(action)
            row['status'], row['win'] = outcome(msg)
            row['summary'] = msg['data']['summary']
            assert row['summary'] == read(root / 'raw' / label / 'summary.json')
    except Exception as exc:
        row.update(status='technical_failure', win=None, reason=f'{type(exc).__name__}: {exc}')
    row.update(seconds=time.time() - begin, endedAt=now())
    write(destination, row)
    if row['status'] == 'technical_failure':
        raise RuntimeError(row['reason'])
    return row


def audit(root, ctx):
    _, _, budget, _, choose, _, PPO, compare = ctx
    # A nontrivial semantic permutation test, including an illegal candidate.
    data = dict(candidates=[dict(key='b'), dict(key='a'), dict(key='c')], mask=[True, False, True])
    perm = [2, 0, 1]
    shifted = {k: [v[i] for i in perm] for k, v in data.items()}
    r1, r2 = random.Random(123), random.Random(123)
    for _ in range(100):
        i, j = choose(dict(data=data), 'random', r1), choose(dict(data=shifted), 'random', r2)
        assert data['mask'][i] and shifted['mask'][j]
        assert data['candidates'][i]['key'] == shifted['candidates'][j]['key']
    try:
        choose(dict(data=dict(candidates=[], mask=[])), 'random', r1)
        raise AssertionError('Empty mask accepted')
    except ValueError:
        pass
    plan = read(root / 'config/audit_plan.json')
    suffix = plan.get('labelSuffix', '')
    results = []
    def audit_episode(case, label, model=None):
        saved = root/'evaluation/audit'/ (label+'.json')
        if saved.exists():
            row = read(saved)
            if row['status'] != 'completed' or any(row[k] != case[k] for k in ('caseId','teamId','seed','waveSeed','actionSeed')):
                raise ValueError('Audit cannot retry failed or changed cases')
            return row
        return episode(root, ctx, case, label, 'audit', model)
    for arm in ARMS:
        model = PPO.load(root / f'config/historical/{arm}/checkpoint_05000.zip', device='cpu')
        previous = {r['caseId']: r for r in read(root / f'config/historical/{arm}/validation_05000.json')}
        for i, case in enumerate(plan['modelCases']):
            row = audit_episode(case, f'{arm}_case{i}{suffix}', model)
            old = previous[case['caseId']]
            assert all(row[k] == old[k] for k in ('status', 'win', 'actions', 'masks'))
            before, after = copy.deepcopy(old['summary']), copy.deepcopy(row['summary'])
            # Dataset location changed on archival; contents were verified byte-for-byte.
            expected_old = REPO/'out/BattleLab/level_challenge/s19_run/cases/frozen/data'
            assert Path(before['dataTables']['dir']).resolve() == expected_old.resolve()
            assert Path(after['dataTables']['dir']).resolve() == (root/'config/frozen/data').resolve()
            before['dataTables']['dir'] = after['dataTables']['dir'] = '<verified-frozen-data>'
            compare(before, after)
            results.append(dict(label=f'{arm}_case{i}{suffix}', status='PASS', seconds=row['seconds']))
        del model
    for i, case in enumerate(plan['randomCases']):
        row = audit_episode(case, f'random_audit{i}{suffix}')
        results.append(dict(label=f'random_audit{i}{suffix}', status=row['status'], seconds=row['seconds']))
    write(root / 'audits/result.json', dict(status='PASS', results=results, counts=budget.counts(),
                                           permutationTest='PASS', noIllegalActions=True,
                                           summaryNormalization=['config','realSeconds','dataTables.dir (both exact paths checked; all file hashes verified)']))
    write(root / 'status.json', dict(status='audit_passed', at=now(), counts=budget.counts()))
    print('AUDIT PASS', budget.counts(), flush=True)


def evaluate(root, ctx):
    campaign, _, budget, *_ = ctx
    audit_result = read(root / 'audits/result.json')
    assert audit_result['status'] == 'PASS'
    durations = [r['seconds'] for r in audit_result['results'] if r['label'].startswith('random_')]
    estimated = max(durations) * 400 * 1.25
    remaining = campaign['stopSimulationEpoch'] - time.time()
    write(root / 'config/throughput_gate.json', dict(estimatedSeconds=estimated, remainingSeconds=remaining, method='max of four random audit episodes * 400 * 1.25'))
    if estimated > remaining:
        raise TimeoutError('400-case budget cannot fit measured throughput; no cases started')
    for i, case in enumerate(read(root / 'config/cases.json')):
        episode(root, ctx, case, f'random_report_{i:04d}', 'report')
        if (i + 1) % 20 == 0:
            write(root / 'status.json', dict(status='evaluating', at=now(), completed=i+1, counts=budget.counts()))
            print('REPORT', i + 1, '/ 400', flush=True)
    write(root / 'status.json', dict(status='evaluated', at=now(), counts=budget.counts()))


def paired(cases, left, right, allowed=None):
    import numpy as np
    groups, low, high = {}, {}, {}
    pairs = []
    for c in cases:
        cid, team = c['caseId'], c['teamId']
        a, b = left.get(cid, {}), right.get(cid, {})
        av = a.get('win') if a.get('status') == 'completed' else None
        bv = b.get('win') if b.get('status') == 'completed' else None
        low.setdefault(team, []).append((av if av is not None else 0) - (bv if bv is not None else 1))
        high.setdefault(team, []).append((av if av is not None else 1) - (bv if bv is not None else 0))
        if av is not None and bv is not None and (allowed is None or cid in allowed):
            groups.setdefault(team, []).append(av-bv)
            pairs.append(dict(caseId=cid, teamId=team, left=av, right=bv, delta=av-bv))
    means = np.array([np.mean(groups[t]) for t in sorted(groups)])
    ci = None
    if len(means) > 1:
        rng = np.random.default_rng(2026120604)
        ci = (100*np.percentile(means[rng.integers(len(means), size=(10000, len(means)))].mean(axis=1), [2.5, 97.5])).tolist()
    return dict(validPairs=len(pairs), plannedPairs=len(cases), coverage=len(pairs)/len(cases),
                teamEqualDeltaPP=float(100*means.mean()) if len(means) else None, teamBootstrap95PP=ci,
                leftOnly=sum(p['delta'] == 1 for p in pairs), rightOnly=sum(p['delta'] == -1 for p in pairs),
                missingTeams=sorted(set(low)-set(groups)),
                conservativeBoundsPP=[100*float(np.mean([np.mean(v) for v in g.values()])) for g in (low, high)],
                perTeam={t:dict(n=len(v), deltaPP=100*float(np.mean(v))) for t,v in groups.items()}, pairs=pairs)


def analyze(root):
    sys.path[:0] = [str(root/'config/python'), str(REPO/'out/BattleLab/rl/.venv/Lib/site-packages')]
    cases = read(root / 'config/cases.json')
    tables = {a: {r['caseId']: r for r in read(root / f'config/historical/{a}/test_05000.json')} for a in ARMS}
    tables['uniform_legal'] = {r['caseId']: r for p in sorted((root / 'evaluation/report').glob('*.json')) if (r := read(p))}
    planned = {c['caseId']:c for c in cases}
    for name, table in tables.items():
        if set(table) - set(planned):
            raise ValueError('Unknown case in ' + name)
        for cid, row in table.items():
            fields = ('caseId','teamId','seed','waveSeed')
            if name == 'uniform_legal': fields += ('canonicalKey','teamSignature','baselineActionSeed')
            if any(row[k] != planned[cid][k] for k in fields):
                raise ValueError('Unpaired case identity: ' + name + '/' + cid)
    shared = {c['caseId'] for c in cases if all(t.get(c['caseId'], {}).get('status') == 'completed' for t in tables.values())}
    summary = {}
    for name, rows in tables.items():
        valid = [r for r in rows.values() if r['status'] == 'completed']
        summary[name] = dict(planned=400, valid=len(valid), wins=sum(r['win'] for r in valid),
                             winRate=sum(r['win'] for r in valid)/len(valid) if valid else None,
                             missing=400-len(valid), statusCounts={s:sum(r['status']==s for r in rows.values()) for s in {r['status'] for r in rows.values()}})
    comparisons = {a+'_minus_uniform': paired(cases,tables[a],tables['uniform_legal']) for a in ARMS}
    comparisons['r4_05_minus_r0'] = paired(cases,tables['r4_05'],tables['r0'])
    sensitivity = {a: paired(cases,tables[a],tables['uniform_legal'],shared) for a in ARMS}
    audit_pass = (root / 'audits/result.json').exists() and read(root / 'audits/result.json')['status']=='PASS'
    done = (len(tables['uniform_legal'])==400 and audit_pass and
            all(v['coverage']>=.99 and not v['missingTeams'] for v in comparisons.values()))
    import sqlite3
    with sqlite3.connect(root/'budget.sqlite') as db:
        counts = dict(db.execute('SELECT bucket,COUNT(*) FROM starts GROUP BY bucket'))
    counts['total'] = sum(counts.values())
    campaign = read(root/'config/campaign.json')
    result = dict(status='completed' if done else 'insufficient', at=now(), counts=counts,
                  elapsedSeconds=time.time()-campaign['startedEpoch'], newTrainingSteps=0,
                  scope='Historical exposed pool; single model seed; one fixed random-policy realization',
                  summaries=summary, comparisons=comparisons, commonValidCases=len(shared), commonCaseSensitivity=sensitivity)
    write(root / 'analysis/result.json',result)
    missing = {a:[dict(caseId=c['caseId'],status=t.get(c['caseId'],{}).get('status','not_started')) for c in cases if t.get(c['caseId'],{}).get('status')!='completed'] for a,t in tables.items()}
    write(root / 'analysis/missing_cases.json', missing)
    with (root / 'analysis/paired_cases.csv').open('w',encoding='utf-8-sig',newline='') as f:
        writer=csv.DictWriter(f,fieldnames=['comparison','caseId','teamId','left','right','delta']);writer.writeheader()
        for name, comp in comparisons.items():
            for row in comp['pairs']: writer.writerow(dict(comparison=name,**row))
    lines=['# S27 历史案例池同池随机基线补测','',f'状态：{result["status"]}。664111；模型种子73403；四臂固定5000步；400计划案例。',
           '', '旧池已公开，仅补充历史比较，不是新盲测；无新增训练，不能回答多种子稳健性。', '',
           '|策略|胜场/有效局|有效通过率|缺失/无效|','|---|---:|---:|---:|']
    for name,s in summary.items():
        rate=f'{100*s["winRate"]:.2f}%' if s['winRate'] is not None else 'NA'
        lines.append(f'|{name}|{s["wins"]}/{s["valid"]}|{rate}|{s["missing"]}|')
    lines += ['', '|配对比较|有效配对|队伍等权差(pp)|95%队伍区间(pp)|独赢/独输|缺失保守界(pp)|','|---|---:|---:|---|---:|---|']
    for name,c in comparisons.items():
        delta=f'{c["teamEqualDeltaPP"]:+.2f}' if c['teamEqualDeltaPP'] is not None else 'NA'
        ci=', '.join(f'{x:+.2f}' for x in c['teamBootstrap95PP']) if c['teamBootstrap95PP'] else 'NA'
        bounds=', '.join(f'{x:+.2f}' for x in c['conservativeBoundsPP'])
        lines.append(f'|{name}|{c["validPairs"]}/400|{delta}|[{ci}]|{c["leftOnly"]}/{c["rightOnly"]}|[{bounds}]|')
    lines += ['',f'本次开局记账：{counts}；新增训练0步；从实施开始计时{result["elapsedSeconds"]/60:.1f}分钟。',
              '',f'全部五策略共同有效案例：{len(shared)}。共同分母敏感性、逐队结果见 result.json；完整配对见 paired_cases.csv。',
              '', '区间按20个队伍整簇重采样10000次，bootstrapSeed=2026120604。单策略通过率为微平均，配对差为队伍等权；不手工相减代替配对差。',
              '', '原始协议、动作及重置参数保存在 ../raw；预算保存在 ../budget.sqlite；冻结输入与源码保存在 ../config。技术错误/截断/未启动不记战败，无自动重试。']
    (root / 'analysis/report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    write(root / 'status.json',dict(status=result['status'], at=now(), report='analysis/report.md'))
    print('ANALYSIS',result['status'],json.dumps(summary),flush=True)


def main():
    p=argparse.ArgumentParser()
    p.add_argument('phase',choices=['prepare','audit','evaluate','analyze'])
    p.add_argument('--output',required=True,type=Path)
    p.add_argument('--started-epoch',type=float)
    args=p.parse_args();root=args.output.resolve()
    if not root.is_relative_to(REPO/'Research/Level/results/_local'):
        p.error('Output must be an independent Level local run')
    if args.phase=='prepare':
        if args.started_epoch is None: p.error('Explicit time-box start required')
        prepare(root,args.started_epoch)
    elif args.phase=='analyze': analyze(root)
    else:
        try:
            ctx=initialize(root)
            (audit if args.phase=='audit' else evaluate)(root,ctx)
        except Exception as exc:
            write(root / f'{args.phase}_failure.json',dict(at=now(),reason=f'{type(exc).__name__}: {exc}'))
            write(root / 'status.json',dict(status='blocked',phase=args.phase,at=now(),reason=str(exc)))
            raise


if __name__=='__main__':
    main()
