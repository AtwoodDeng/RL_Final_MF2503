"""Fixed 20-roster/stage random-policy survival-curve calibration.

All experiments use a private immutable boss-layout snapshot. Only an explicit
apply command writes a converged configuration, with backups and hash checks.
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import concurrent.futures as cf
import copy
import csv
from datetime import datetime
import hashlib
import json
import math
import os
import random
import shutil
import subprocess
import sys
import threading
import time
from pathlib import Path
import re
import zipfile
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[4]
BASE = ROOT / 'out/BattleLab/level_challenge'
sys.path.insert(0, str(ROOT / 'Tools/DataMigration'))
import clone_worldmap_test_stages as migration
sys.path.insert(0, str(ROOT / 'Tools/BattleLab/tools'))
import datatable

SUITE = ROOT / 'out/BattleLab/stage66_event_suite/20261203_v1'
LOCK = threading.Lock()
WORKERS = max(1, int(os.environ.get('P10_CALIBRATION_WORKERS', '4')))
STAGE_WORKERS = max(1, int(os.environ.get('P10_CALIBRATION_STAGE_WORKERS', '2')))
POOL = cf.ThreadPoolExecutor(max_workers=WORKERS)


def read(p): return json.loads(Path(p).read_text(encoding='utf-8-sig'))
def dump(p, x):
    p = Path(p)
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(json.dumps(x, ensure_ascii=False, indent=2), encoding='utf-8')
def now(): return datetime.now().astimezone().isoformat(timespec='seconds')
def note(out, text):
    with LOCK, (BASE / '实验记录.md').open('a', encoding='utf-8') as f:
        f.write(f'- {now()} [{out.name}]：{text}\n')
def table(name):
    _, raw = migration.table._load(name + '.xlsx')
    return {int(r[1]): dict(zip(raw[1], r)) for r in migration.table._split(raw)[1]
            if len(r) > 1 and r[1].isdigit()}


def patch_bytes(path, name, changed):
    records = migration.records(path.read_bytes())
    for key, row in changed.items():
        assert key in records
        records[key] = migration.encode(row, migration.fields_for(name))
    path.write_bytes(b''.join(records.values()))


def prepare():
    out = BASE / 'results/_local' / (datetime.now().strftime('%Y%m%d_%H%M%S') + '_event_suite_curve')
    for part in ['config', 'raw', 'logs', 'analysis', 'config/harness_source', 'config/lib', 'snapshot']:
        (out / part).mkdir(parents=True, exist_ok=False)
    with (BASE / '实验记录.md').open('a', encoding='utf-8') as f:
        f.write(f'\n## {out.name} — 11关固定20队指数生存曲线标定\n\n- 状态：准备中\n- 时间：{now()}\n'
                f'- 数据：[本次运行](results/_local/{out.name}/)\n'
                '- 内容：真实Core随机策略校准，非模型训练；每关20队，3前3后，独立1–5星，67–80级、均值约75。\n'
                '- 目标：累计通过率 exp(-lambda*累计权重)，普通权重1、精英及末尾BOSS权重3，末尾目标22.5%、验收15–30%。\n')
    heroes, units = table('Hero'), table('P10BattleUnit')
    bykey = {r['Key']: r for r in units.values()}
    pool = []
    excluded = []
    for hid, hero in heroes.items():
        if not 1000000 < hid < 1100000 or str(hid) not in bykey: continue
        unit = bykey[str(hid)]
        if int(hero['Camp']) == 15 or unit['Model'].lower().startswith('yellow_'):
            excluded.append(dict(heroId=hid, name=hero['Name'], model=unit['Model']))
            continue
        if int(hero['Camp']) not in (11, 12, 13, 14) or int(unit['ChaseType']) not in (1, 2): continue
        pool.append(dict(heroId=hid, name=hero['Name'], chaseType=int(unit['ChaseType']), camp=int(hero['Camp'])))
    front, rear = [[h for h in pool if h['chaseType'] == c] for c in (1, 2)]
    assert len(front) >= 3 and len(rear) >= 3
    manifest = read(SUITE / 'manifest.json')
    teams = []
    for s in manifest['stages']:
        signatures = set()
        for index in range(1, 21):
            rng = random.Random(2026120300 + s['stage'] * 100 + index)
            while True:
                chosen = rng.sample(front, 3) + rng.sample(rear, 3)
                signature = tuple(sorted(h['heroId'] for h in chosen))
                if signature not in signatures:
                    signatures.add(signature); break
            while True:
                levels = [min(80, max(67, round(rng.gauss(75, 4)))) for _ in range(6)]
                if 74 <= sum(levels) / 6 <= 76: break
            roster = [dict(h, level=level, star=rng.randint(1, 5), equipSpecs='',
                           posRow='Front' if h['chaseType'] == 1 else 'Mid', posIndex=i % 3 + 1)
                      for i, (h, level) in enumerate(zip(chosen, levels))]
            assert max(levels) / min(levels) <= 1.2
            teams.append(dict(stage=s['stage'], teamId=f'T{index:02}', units=roster))
    dump(out / 'config/teams.json', dict(pool=pool, excluded=excluded, teams=teams, seed=2026120300))
    teamroot = ROOT / 'Research/Level/Script/BattleLab/event_suite_teams'
    for team in teams:
        dump(teamroot / str(team['stage']) / (team['teamId'] + '.json'), team)
    dump(teamroot / 'index.json', dict(run=str(out), teams=220, perStage=20,
                                     levelBounds=[67, 80], meanLevelBounds=[74, 76], stars=[1, 5], chaseTypes={'1': 'Front', '2': 'Mid'}))
    source = datatable.current()
    for p in source.glob('*.bytes'): shutil.copy2(p, out / 'snapshot' / p.name)
    fights, monsters = table('P10BattleEventFight'), table('LevelMonster')
    changed_fights, changed_monsters, stages = {}, {}, {}
    for s in manifest['stages']:
        fw = [copy.deepcopy(w) for w in s['waves'] if w['kind'] != 'event']
        last = fw[-1]; eid = s['stage'] * 1000 + last['wave']
        row = dict(fights[eid]); row['EventFightType'] = 3
        row['Info'] = f'TEST_{s["stage"]}|W{last["wave"]}|关底BOSS|随机策略标定'
        changed_fights[eid] = row
        groupid = int(row['MonsterGroupId'])
        # Regional boss uses its actual ChaseType; never put the melee robot in Mid.
        formation = ('782102003#1|782101018#2|782101001#3|782101013#4|782101017#5|782101017#6'
                     if s['region'] == 1 else
                     '782101012#1|782103003#2|782101012#3|782101013#4|782102002#5|782103002#6')
        for entry in formation.split('|'):
            unit_key, slot = entry.split('#')
            assert int(bykey[unit_key]['ChaseType']) == (1 if int(slot) <= 3 else 2)
        changed_monsters[groupid] = dict(monsters[groupid], Monster=formation)
        fw[-1]['kind'] = 'boss'
        weights = [1 if w['kind'] == 'normal' else 3 for w in fw]
        lam = -math.log(.225) / sum(weights)
        acc = 0
        for w, weight in zip(fw, weights):
            acc += weight; w.update(eventId=s['stage'] * 1000 + w['wave'], weight=weight,
                                   target=math.exp(-lam * acc), conditionalTarget=math.exp(-lam * weight))
        # Starting estimate from the level-60 smoke: raise both table coefficients 12x.
        coefs = {str(w['eventId']): dict(lifeCoef=round(float(fights[w['eventId']]['LifeCoef']) * 12, 5),
                                        attackCoef=round(float(fights[w['eventId']]['AttackCoef']) * 12, 5)) for w in fw}
        stages[str(s['stage'])] = dict(stage=s['stage'], name=s['name'], region=s['region'], fights=fw,
                                      lambdaValue=lam, initialCoefs=coefs)
    for n, changed in [('P10BattleEventFight', changed_fights), ('LevelMonster', changed_monsters)]:
        patch_bytes(out / 'snapshot' / (n + '.bytes'), n, changed)
    files = datatable._hash_dir(out / 'snapshot')
    snapshot_manifest = dict(read(source / 'manifest.json'), kind='battlelab-dt-mirror', version=out.name,
                             source=str(source), sha256=datatable._aggregate(files), files=files,
                             totalBytes=sum(x['size'] for x in files.values()))
    dump(out / 'snapshot/manifest.json', snapshot_manifest)
    dump(out / 'config/boss_changes.json', {'P10BattleEventFight': changed_fights, 'LevelMonster': changed_monsters})
    dump(out / 'config/stages.json', stages)
    src = out / 'config/harness_source'
    for folder in ['Tools/BattleLab/P10Battle.Harness', 'Research/Level/Script/Harness']:
        for p in (ROOT / folder).glob('*.cs'): shutil.copy2(p, src / p.name)
    shutil.copy2(ROOT / 'Tools/BattleLab/batch/levelRL/BaselineRandom.cs', src / 'BaselineRandom.cs')
    program = (src / 'Program.cs').read_text(encoding='utf-8-sig')
    old = 'responder = new AutoResponder(cfg, battle);'
    assert program.count(old) == 1
    program = program.replace(old, old + '\n        var baseline = new BaselineRandom(cfg.Seed, cfg.WaveSeed);\n        responder.ExternalContext = baseline.Context;\n        responder.ExternalChoose = baseline.Choose;')
    (src / 'Program.cs').write_text(program, encoding='utf-8')
    for name in ['P10Framework.dll', 'P10Battle.Core.dll']:
        shutil.copy2(ROOT / 'out/BattleLab/lib' / name, out / 'config/lib' / name)
    (src / 'Curve.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><AllowUnsafeBlocks>true</AllowUnsafeBlocks><AssemblyName>P10Battle.Harness</AssemblyName><DefineConstants>P10_BATTLE_LOG</DefineConstants><NoWarn>CS8632;CS0618</NoWarn></PropertyGroup><ItemGroup><Reference Include="P10Framework"><HintPath>../lib/P10Framework.dll</HintPath></Reference><Reference Include="P10Battle.Core"><HintPath>../lib/P10Battle.Core.dll</HintPath></Reference></ItemGroup></Project>''', encoding='utf-8')
    params = dict(stages=list(map(int, stages)), teamsPerStage=20, policy='visible legal uniform random',
                  initialRunsPerTeam=5, validationRunsPerTeam=5, tuneSeedStart=510000, validationSeedStart=810000,
                  workers=8, stageWorkers=4, fps=15, maxFrames=90000, maxRounds=45, coefStep=.15,
                  targetOverall=.225, overallBand=[.15, .30], maxCumulativeError=.05,
                  bossDurationBand=[25, 45], snapshot=str(out / 'snapshot'), snapshotSha256=snapshot_manifest['sha256'],
                  sourceSnapshot=str(source), sourceTableHashes={n: migration.sha(migration.DT / (n + '.xlsx'))
                    for n in ['P10BattleEventFight', 'LevelMonster']})
    dump(out / 'config/parameters.json', params)
    shutil.copy2(__file__, out / 'config/calibrate_event_suite.py')
    dump(SUITE / 'current_calibration.json', dict(path=str(out)))
    note(out, '准备完成：220组队伍固定；所有末战BOSS仅在隔离镜像中生效；参数、源码、DLL、数据已保存；未写正式表。')
    print(out)


def config(out, team, seed, coefs):
    return dict(schemaVersion=1, name=f'curve_{team["stage"]}_{team["teamId"]}_{seed}',
                fps=15, seed=seed, waveSeed=seed, maxFrames=90000, stageId=team['stage'], waveSourceMode='stage',
                healingRes=0, isDuelMode=False, layoutFile='out/BattleLab/Data/layout_battlejd.json',
                playerUnits=[dict(unitId=str(u['heroId']), unitKind='hero', posRow=u['posRow'], posIndex=u['posIndex'],
                                  level=u['level'], star=u['star'], useTableProperty=True, equipSpecs='') for u in team['units']],
                selectionPolicy={'name': 'seededRandom'}, autoRespond={'mode': 'firstOption', 'delayFrames': 1},
                battleLog={'enabled': False}, logDecisions=False,
                waveCoefOverrides=[dict(eventId=int(k), **v) for k, v in coefs.items()], waves=[])


def batch(out, stage, coefs, seeds, label):
    info = read(out / 'config/stages.json')[str(stage)]
    folder = out / 'raw' / str(stage) / label
    if (folder / 'result.json').exists():
        saved = read(folder / 'parameters.json')
        assert saved['coefs'] == coefs and saved['seeds'] == seeds
        return read(folder / 'result.json')
    folder.mkdir(parents=True, exist_ok=True)
    teams = [t for t in read(out / 'config/teams.json')['teams'] if t['stage'] == stage]
    team_offset = read(out / 'config/parameters.json').get('seedPerTeamOffset', 0)
    reqs = [dict(config=config(out, t, seed + i * team_offset, coefs),
                 outDir=str(folder / t['teamId'] / str(seed + i * team_offset)))
            for i, t in enumerate(teams) for seed in seeds]
    dump(folder / 'parameters.json', dict(stage=stage, coefs=coefs, seeds=seeds, seedPerTeamOffset=team_offset, count=len(reqs)))
    (folder / 'requests.ndjson').write_text(''.join(json.dumps(x) + '\n' for x in reqs), encoding='utf-8')
    pending = [r for r in reqs if not (Path(r['outDir']) / 'summary.json').exists()]
    def chunk(offset):
        requests = pending[offset:offset + 25]
        command = ['dotnet', str(out / 'harness/P10Battle.Harness.dll'), '--batch-stdin', '--repo-root', str(ROOT), '--datatable-dir', str(out / 'snapshot')]
        attempt = 1
        while (folder / f'responses_{offset}_attempt{attempt}.ndjson').exists(): attempt += 1
        with (folder / f'responses_{offset}_attempt{attempt}.ndjson').open('w', encoding='utf-8') as stdout, (folder / f'stderr_{offset}_attempt{attempt}.log').open('w', encoding='utf-8') as stderr:
            result = subprocess.run(command, input=''.join(json.dumps(r) + '\n' for r in requests),
                                    text=True, encoding='utf-8', stdout=stdout, stderr=stderr, timeout=900,
                                    creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
        assert result.returncode == 0, (stage, label, result.returncode)
    futures = [POOL.submit(chunk, i) for i in range(0, len(pending), 25)]
    for future in futures: future.result()
    wave_stats = {w['eventId']: dict(eventId=w['eventId'], wave=w['wave'], kind=w['kind'], target=w['target'],
                                    attempted=0, cleared=0, timeouts=0, seconds=[]) for w in info['fights']}
    wins, timeouts, technical = 0, 0, []
    team_stats = {t['teamId']: dict(team=t['teamId'], runs=len(seeds), wins=0) for t in teams}
    for req in reqs:
        path = Path(req['outDir'])
        if not (path / 'summary.json').exists():
            technical.append(str(path)); continue
        s = read(path / 'summary.json')
        if (s.get('errors') and not s.get('timedOut')) or (not s.get('completed') and not s.get('timedOut')):
            technical.append(dict(path=str(path), errors=s.get('errors'), exit=s.get('exitReason')))
        timeouts += bool(s.get('timedOut'))
        won = s.get('completed') and s.get('winTeam') == 1 and not s.get('timedOut')
        wins += bool(won); team_stats[path.parent.name]['wins'] += bool(won)
        for w in s.get('battleWaves', []):
            if w['eventId'] not in wave_stats: continue
            a = wave_stats[w['eventId']]
            a['attempted'] += 1; a['cleared'] += bool(w['cleared']); a['seconds'].append(w['logicSeconds'])
            a['timeouts'] += w.get('endReason') == 'MaxFramesExceeded'
    waves = []
    for w in info['fights']:
        a = wave_stats[w['eventId']]
        secs = a.pop('seconds')
        a.update(cumulative=a['cleared'] / len(reqs), conditional=a['cleared'] / a['attempted'] if a['attempted'] else None,
                 meanSeconds=sum(secs) / len(secs) if secs else None)
        waves.append(a)
    error = max(abs(w['cumulative'] - w['target']) for w in waves[:-1])
    all_error = max(abs(w['cumulative'] - w['target']) for w in waves)
    rate = wins / len(reqs)
    acceptance = read(out / 'config/parameters.json').get('optimizationBand', [.15, .30])
    result = dict(stage=stage, label=label, scheduled=len(reqs), wins=wins, rate=rate, timeouts=timeouts,
                  technical=technical, waves=waves, teams=list(team_stats.values()), maxError=error, allWaveMaxError=all_error,
                  curveOk=error <= .05, rateOk=acceptance[0] <= rate <= acceptance[1],
                  durationOk=waves[-1]['meanSeconds'] is not None and 25 <= waves[-1]['meanSeconds'] <= 45)
    reference_path = out / 'config/prefix_references.json'
    if reference_path.exists() and label.endswith('validation01'):
        reference = read(reference_path)[str(stage)]
        assert [(w['eventId'], w['attempted'], w['cleared']) for w in waves[:-1]] == [
            (w['eventId'], w['attempted'], w['cleared']) for w in reference['waves']], (stage, 'prefix changed')
        result['prefixReplay'] = dict(status='PASS', source=reference['source'])
    dump(folder / 'result.json', result)
    if technical: raise RuntimeError(f'Technical errors in {stage}/{label}: {technical[:1]}')
    note(out, f'{stage} {label}：{len(reqs)}局，通过率{rate:.1%}，曲线最大偏差{error:.1%}，超时{timeouts}，末战平均{waves[-1]["meanSeconds"]}秒。')
    print(stage, label, f'rate={rate:.3f} maxerr={error:.3f}',
          'curve=' + ','.join(f'{w["cumulative"]:.2f}' for w in waves), flush=True)
    return result


def tune(out, stage):
    info = read(out / 'config/stages.json')[str(stage)]
    params = read(out / 'config/parameters.json')
    final_path = out / 'analysis' / f'{stage}_final.json'
    if final_path.exists() and read(final_path)['converged']: return read(final_path)
    state_path = out / 'analysis' / f'{stage}_state.json'
    state = read(state_path) if state_path.exists() else dict(coefs=info['initialCoefs'], iteration=0, validations=0, previous={})
    coefs = state['coefs']
    prefix = params.get('runPrefix', '')
    tune_count = params.get('runsPerTeamByStage', {}).get(str(stage), params['initialRunsPerTeam'])
    validation_count = params.get('runsPerTeamByStage', {}).get(str(stage), params['validationRunsPerTeam'])
    validation_base = params.get('validationBaseByStage', {}).get(str(stage), 810000)
    state.setdefault('steps', {})
    for iteration in range(state['iteration'] + 1, params['maxRounds'] + 1):
        tune_base = params.get('tuneSeedStart', 510000)
        result = batch(out, stage, coefs, list(range(tune_base, tune_base + tune_count)), f'{prefix}r{iteration:02d}')
        if result['curveOk'] and result['rateOk'] and not result['timeouts']:
            state['validations'] += 1
            start = validation_base + state['validations'] * 100
            final = batch(out, stage, coefs, list(range(start, start + validation_count)), f'{prefix}validation{state["validations"]:02d}')
            if final['curveOk'] and final['rateOk'] and not final['timeouts']:
                payload = dict(stage=stage, converged=True, coefs=coefs, result=final, rounds=iteration)
                dump(out / 'analysis' / f'{stage}_final.json', payload)
                return payload
            result = final
        next_coefs = copy.deepcopy(coefs)
        for i, w in enumerate(result['waves']):
            key = str(w['eventId']); target = w['target']; actual = w['cumulative']
            if params.get('freezePrefix') and w['kind'] != 'boss': continue
            previous_rate = result['waves'][i - 1]['cumulative'] if i else 1
            if w.get('timeouts'):
                # Resolve healer stalemates even when the empirical rate is in band.
                next_coefs[key]['lifeCoef'] = round(coefs[key]['lifeCoef'] * .85, 6)
                next_coefs[key]['attackCoef'] = round(coefs[key]['attackCoef'] * 1.15, 6)
                continue
            # Do not punish downstream fights for losses caused by an earlier fight.
            if not w['attempted'] or previous_rate < target - .025: continue
            delta = actual - target
            if w['kind'] == 'boss' and result['rateOk']: continue
            if abs(delta) <= (.01 if w['kind'] == 'boss' and 'optimizationBand' in params else .025): continue
            direction = 1 if delta > 0 else -1
            prev = state['previous'].get(key, 0)
            step = state['steps'].get(key, .15)
            if prev and prev != direction: step = max(.015, step / 2)
            elif abs(delta) > .10: step = min(.15, step * 1.25)
            state['steps'][key] = step
            state['previous'][key] = direction
            factor = math.sqrt(1 + direction * step)
            next_coefs[key] = {k: round(max(.01, min(500, v * factor)), 6) for k, v in coefs[key].items()}
            if direction > 0 and (w['meanSeconds'] or 0) > 25:
                next_coefs[key]['attackCoef'] = round(coefs[key]['attackCoef'] * (1 + step), 6)
                next_coefs[key]['lifeCoef'] = round(coefs[key]['lifeCoef'] * (.925 if w['meanSeconds'] > 60 else 1), 6)
            elif direction < 0 and (w['meanSeconds'] or 0) > 60:
                next_coefs[key]['lifeCoef'] = round(coefs[key]['lifeCoef'] * (1 - step), 6)
                next_coefs[key]['attackCoef'] = coefs[key]['attackCoef']
        # Duration is secondary to the requested survival curve; reciprocal changes
        # preserve the pressure product while extending/shortening the boss fight.
        last = result['waves'][-1]; key = str(last['eventId'])
        if result['curveOk'] and result['rateOk'] and not result['timeouts'] and last['meanSeconds'] and not result['durationOk']:
            factor = 1.075 if last['meanSeconds'] < 25 else 1 / 1.075
            next_coefs[key]['lifeCoef'] = round(coefs[key]['lifeCoef'] * factor, 6)
            next_coefs[key]['attackCoef'] = round(coefs[key]['attackCoef'] / factor, 6)
        state.update(coefs=next_coefs, iteration=iteration)
        dump(state_path, state)
        coefs = next_coefs
    payload = dict(stage=stage, converged=False, coefs=read(out / 'raw' / str(stage) / f'{prefix}r{iteration:02d}/parameters.json')['coefs'], result=result)
    dump(out / 'analysis' / f'{stage}_final.json', payload)
    return payload


def run(out, stages):
    params = read(out / 'config/parameters.json')
    note(out, f'状态：运行中；{WORKERS}个战斗进程槽、{STAGE_WORKERS}关并发；每关20队，种子数={params.get("runsPerTeamByStage", params["initialRunsPerTeam"])}；系数每轮不超过15%，验证使用独立种子。')
    with cf.ThreadPoolExecutor(max_workers=STAGE_WORKERS) as executor:
        results = list(executor.map(lambda stage: tune(out, stage), stages))
    dump(out / 'analysis/final.json', results)
    note(out, f'本批结束：{sum(r["converged"] for r in results)}/{len(results)}关曲线与末战通过率达标；未写正式表。')
    print('DONE', [(r['stage'], r['converged'], r['result']['rate']) for r in results], flush=True)


def recheck_acceptance(out):
    """Reanalyse saved independent batches; the boss has the user's own band."""
    accepted = []
    for stage in read(out / 'config/parameters.json')['stages']:
        dest = out / 'analysis' / f'{stage}_final.json'
        if dest.exists() and read(dest)['converged']: continue
        folders = sorted((out / 'raw' / str(stage)).glob('*validation*/result.json'), key=lambda p: p.stat().st_mtime)
        for path in folders:
            result = read(path)
            batch_params = read(path.parent / 'parameters.json')
            if batch_params.get('seedPerTeamOffset') != 1009: continue
            error = max(abs(w['cumulative'] - w['target']) for w in result['waves'][:-1])
            if result['technical'] or result['timeouts'] or result['scheduled'] != 100: continue
            if error > .05 or not .15 <= result['rate'] <= .30: continue
            revised = dict(result, maxError=error, allWaveMaxError=result['maxError'], curveOk=True, rateOk=True)
            prior_rounds = [int(re.search(r'r(\d+)$', p.parent.name)[1])
                            for p in (out / 'raw' / str(stage)).glob('*r*/result.json')
                            if re.search(r'r(\d+)$', p.parent.name) and p.stat().st_mtime <= path.stat().st_mtime]
            payload = dict(stage=stage, converged=True, coefs=batch_params['coefs'], result=revised,
                           rounds=max(prior_rounds, default=0), sourceValidation=str(path),
                           acceptance='Non-boss cumulative error <= 0.05; boss overall rate 0.15..0.30; no errors/timeouts')
            if dest.exists(): shutil.copy2(dest, dest.with_name(dest.stem + '_before_recheck.json'))
            dump(dest, payload)
            accepted.append(dict(stage=stage, label=result['label'], rate=result['rate'], curveError=error))
            break
    dump(out / 'analysis/acceptance_recheck.json', accepted)
    note(out, f'按用户关底15%–30%独立验收边界复查存档验证批次（原始结果不改动）：{accepted}')
    print('Rechecked independent validation:', accepted)


def prepare_apply(out):
    params = read(out / 'config/parameters.json')
    finals = [read(out / 'analysis' / f'{stage}_final.json') for stage in params['stages']]
    assert all(r['converged'] and r['result']['rateOk'] and r['result']['curveOk']
               and not r['result']['technical'] and not r['result']['timeouts'] for r in finals)
    for frozen in (out / 'snapshot').glob('*.bytes'):
        if frozen.stem not in ('P10BattleEventFight', 'LevelMonster'):
            assert migration.sha(frozen) == migration.sha(ROOT / 'Assets/GameRes/DataTables' / frozen.name), (frozen.name, 'runtime data changed during calibration')
    target = out / 'deployment'
    assert not target.exists(), 'Deployment already prepared'
    for folder in ['backup', 'xlsx', 'bytes']:
        (target / folder).mkdir(parents=True, exist_ok=False)
    names = ['P10BattleEventFight', 'LevelMonster', 'P10BattleEvent', 'MapLevel']
    rows = {n: table(n) for n in names}
    changes = {n: {} for n in names}
    boss = read(out / 'config/boss_changes.json')
    for n, values in boss.items():
        for key, value in values.items():
            k = int(key)
            if n == 'LevelMonster':
                changes[n][k] = {'Monster': value['Monster']}
            else:
                changes[n][k] = {'EventFightType': 3, 'Info': value['Info']}
    for result in finals:
        for key, coeffs in result['coefs'].items():
            changes['P10BattleEventFight'].setdefault(int(key), {}).update(
                LifeCoef=coeffs['lifeCoef'], AttackCoef=coeffs['attackCoef'])
        info = read(out / 'config/stages.json')[str(result['stage'])]
        last = info['fights'][-1]['eventId']
        changes['P10BattleEvent'][last] = {'Info': f'TEST_{result["stage"]}|关底BOSS|随机策略标定'}
        changes['MapLevel'][last] = {'Name': f'测试_{result["stage"]}_W{info["fights"][-1]["wave"]:02}_boss'}
    manifest = dict(tables={}, results=[dict(stage=r['stage'], rate=r['result']['rate'],
                                           maxError=r['result']['maxError'], validation=r['result']['label']) for r in finals])
    for n in names:
        original = migration.DT / (n + '.xlsx')
        original_bytes = ROOT / f'Assets/GameRes/DataTables/{n}.bytes'
        current_records = migration.records(original_bytes.read_bytes())
        frozen_records = migration.records((out / 'snapshot' / original_bytes.name).read_bytes())
        assert set(current_records) == set(frozen_records), (n, 'record IDs changed during calibration')
        assert all(current_records[k] == frozen_records[k] for k in current_records if k not in changes[n]), (n, 'shared records changed during calibration')
        if n in params['sourceTableHashes']:
            assert migration.sha(original) == params['sourceTableHashes'][n], (n, 'source changed')
        shutil.copy2(original, target / 'backup' / original.name)
        shutil.copy2(original_bytes, target / 'backup' / original_bytes.name)
        for key in changes[n]:
            assert str(key).startswith('66')
        fields = dict(migration.fields_for(n))
        with zipfile.ZipFile(original) as z:
            xml = z.read('xl/worksheets/sheet1.xml')
            root = ET.fromstring(xml)
            ns = {'m': 'http://schemas.openxmlformats.org/spreadsheetml/2006/main'}
            _, raw = migration.table._load(n + '.xlsx')
            header = raw[1]
            indexes = {k: i + 1 for i, k in enumerate(header) if k not in ('', '#')}
            def letters(num):
                text = ''
                while num:
                    num, rem = divmod(num - 1, 26); text = chr(65 + rem) + text
                return text
            _, data = migration.table._split(raw)
            # Row numbers come from XML; Id cells are numeric in the source tables.
            matched = set()
            for element in root.find('m:sheetData', ns):
                rid = element.attrib['r']
                cells = {re.sub(r'\d', '', c.attrib['r']): c for c in element}
                idcell = cells.get(letters(indexes['Id']))
                val = idcell.find('m:v', ns) if idcell is not None else None
                if val is None or not (val.text or '').isdigit(): continue
                key = int(val.text)
                if key not in changes[n]: continue
                matched.add(key)
                match = re.search(rb'<row\b[^>]*\br="' + rid.encode() + rb'"[^>]*>.*?</row>', xml, re.S)
                assert match, (n, rid)
                rowxml = match.group()
                for field, value in changes[n][key].items():
                    address = letters(indexes[field]) + rid
                    cpat = rb'<c\b[^>]*\br="' + address.encode() + rb'"[^>]*(?:/>|>.*?</c>)'
                    oldcell = re.search(cpat, rowxml, re.S)
                    attrs = {'r': address}
                    if oldcell:
                        style = re.search(rb'\bs="([^"]+)"', oldcell.group())
                        if style: attrs['s'] = style[1].decode()
                    cell = ET.Element('c', attrs)
                    if fields[field] == 'ReadString':
                        cell.set('t', 'inlineStr'); ET.SubElement(ET.SubElement(cell, 'is'), 't').text = str(value)
                    else: ET.SubElement(cell, 'v').text = str(value)
                    encoded = ET.tostring(cell, encoding='utf-8')
                    rowxml = (rowxml[:oldcell.start()] + encoded + rowxml[oldcell.end():]) if oldcell else rowxml.replace(b'</row>', encoded + b'</row>')
                xml = xml[:match.start()] + rowxml + xml[match.end():]
            assert matched == set(changes[n]), (n, matched, set(changes[n]))
            dest = target / 'xlsx' / original.name
            with zipfile.ZipFile(dest, 'w', zipfile.ZIP_DEFLATED) as output:
                for entry in z.infolist(): output.writestr(entry, xml if entry.filename == 'xl/worksheets/sheet1.xml' else z.read(entry.filename))
        changed_rows = {key: dict(rows[n][key], **value) for key, value in changes[n].items()}
        dest_bytes = target / 'bytes' / original_bytes.name
        shutil.copy2(original_bytes, dest_bytes)
        patch_bytes(dest_bytes, n, changed_rows)
        # Saved workbook, bytes, and untouched record validation before installation.
        previous = migration.table.TABLE_DIR
        try:
            migration.table.TABLE_DIR = str(target / 'xlsx')
            saved = table(n)
        finally: migration.table.TABLE_DIR = previous
        newrecords = migration.records(dest_bytes.read_bytes())
        oldrecords = migration.records(original_bytes.read_bytes())
        for key, old in rows[n].items():
            expected = changed_rows.get(key, old)
            assert saved[key] == {k: str(v) if v is not None else '' for k, v in expected.items()}, (n, key, 'xlsx values')
            assert newrecords[key] == (migration.encode(expected, list(fields.items())) if key in changed_rows else oldrecords[key])
        manifest['tables'][n] = dict(changed=len(changed_rows), ids=list(changed_rows),
                                     xlsx_original_sha256=migration.sha(original), bytes_original_sha256=migration.sha(original_bytes),
                                     xlsx_prepared_sha256=migration.sha(dest), bytes_prepared_sha256=migration.sha(dest_bytes))
    dump(target / 'manifest.json', manifest)
    dump(target / 'changes.json', changes)
    print('Prepared deployment', target, manifest['results'])


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('mode', choices=['prepare', 'run', 'pilot', 'recheck', 'prepare-apply', 'apply'])
    p.add_argument('--out', type=Path)
    p.add_argument('--stages', default='')
    args = p.parse_args()
    if args.mode == 'prepare': prepare()
    else:
        out = args.out.resolve()
        stages = list(map(int, args.stages.split(','))) if args.stages else read(out / 'config/parameters.json')['stages']
        if args.mode == 'run': run(out, stages)
        elif args.mode == 'recheck': recheck_acceptance(out)
        elif args.mode == 'prepare-apply': prepare_apply(out)
        elif args.mode == 'apply':
            migration.apply(out / 'deployment')
            dump(SUITE / 'current_calibration.json', dict(path=str(out), applied=True, appliedAt=now()))
            note(out, '已落表：备份及指纹核验通过；123条私有Fight系数、11个关底BOSS阵容及标签已写入xlsx和bytes。等待同步冻结库与无覆盖回放。')
        else:
            note(out, '状态：运行中；独立登记的初始压力探针，每队1种子；真实随机策略。')
            with cf.ThreadPoolExecutor(max_workers=4) as executor:
                list(executor.map(lambda stage: batch(out, stage, read(out / 'config/stages.json')[str(stage)]['initialCoefs'], [510000], 'pilot'), stages))
            note(out, '压力探针完成，原始数据位于各stage/pilot；未写正式表。')
