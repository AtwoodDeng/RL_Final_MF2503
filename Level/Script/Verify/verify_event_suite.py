"""Full-path engineering smoke for the 11 new stages; not difficulty calibration."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import json
from collections import Counter
from pathlib import Path
from level_challenge.bridge import BattleBridge
from level_challenge.config import REPO, read_json, write_json, snapshot_path, runtime_hash
from level_challenge.evaluation import run_episode
from level_challenge.records import Experiment


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--suite', required=True)
    p.add_argument('--snapshot', required=True)
    p.add_argument('--level', type=int, default=60)
    p.add_argument('--stages', default='')
    args = p.parse_args()
    suite = Path(args.suite).resolve()
    manifest = read_json(suite / 'manifest.json')
    snapshot = snapshot_path(args.snapshot)
    harness = suite / 'harness/P10Battle.Harness.dll'
    template = read_json(REPO / 'Research/Level/Script/configs/stage_663111_six_hero_smoke.json')
    configs = []
    for stage in manifest['stages']:
        if args.stages and str(stage['stage']) not in args.stages.split(','):
            continue
        cfg = copy.deepcopy(template)
        cfg.update(name=f'event_suite_{stage["stage"]}_engineering', stageId=stage['stage'],
                   seed=12345, waveSeed=12345, maxFrames=135000)
        for unit in cfg['playerUnits']:
            unit['level'] = args.level
        configs.append(cfg)
    params = dict(configs=configs, snapshot=str(snapshot), snapshotManifest=read_json(snapshot / 'manifest.json'),
                  harness=str(harness), runtimeHash=runtime_hash(harness), workers=1, retries=0,
                  policy='first', snapshotSchema=2, responseTimeoutSeconds=60,
                  purpose='Strong-team full-path engineering smoke; no training or difficulty claim')
    with Experiment('stage66_event_suite_smoke', params) as exp:
        write_json(exp.path / 'config/suite_manifest.json', manifest)
        rows, errors = [], []
        with BattleBridge(harness, snapshot, exp.path / 'logs/catalog', snapshot_schema=2) as bridge:
            bridge.send({'type': 'catalog'})
            catalog = bridge.receive()['data']
            write_json(exp.path / 'analysis/catalog.json', catalog)
            for cfg in configs:
                listed = next(s for s in catalog['stages'] if s['stageId'] == cfg['stageId'])
                expected = next(s for s in manifest['stages'] if s['stage'] == cfg['stageId'])
                assert len(listed['waves']) == expected['length'] and not listed['warnings']
        for cfg in configs:
            episode = f's{cfg["stageId"]}_first'
            output = exp.path / 'raw' / episode
            write_json(exp.path / 'config' / (episode + '.json'), cfg)
            try:
                with BattleBridge(harness, snapshot, exp.path / 'logs' / episode, snapshot_schema=2) as bridge:
                    result = run_episode(bridge, cfg, output, episode, policy='first', policy_seed=12345)
                summary = read_json(output / 'summary.json')
                counts, selection_modes = Counter(), Counter()
                waves_seen = set()
                for line in (output / 'protocol.ndjson').read_text(encoding='utf-8').splitlines():
                    msg = json.loads(line)
                    if msg['type'] == 'decision':
                        data = msg['data']
                        counts[data['semantic']['eventPhase']] += 1
                        selection_modes[str(data.get('selectionMode', ''))] += 1
                        waves_seen.add(data['progress'].get('waveIndex', -1))
                compact = {k: v for k, v in result.items() if k not in ('actions', 'changes')}
                compact.update(phases=dict(counts), summary=summary, decisionWaves=sorted(waves_seen))
                rows.append(compact)
                assert result['outcome'] == 'win', result['outcome']
                assert result['validation']['allActionsApplied']
                theme = cfg['stageId'] // 1000 % 10
                if theme <= 5:
                    allowed = {1: {'AdventureChoice'}, 2: {'StatChoice'}, 3: {'StatChoice'},
                               4: {'StatChoice'}, 5: {'ComboDirection', 'ComboCard'}}[theme]
                    assert set(counts) <= allowed, (cfg['stageId'], dict(counts))
                    assert sum(counts.values()) >= 21, ('missing decisions', dict(counts))
                print(episode, result['outcome'], dict(counts), flush=True)
            except Exception as exc:
                errors.append(dict(stage=cfg['stageId'], type=type(exc).__name__, error=str(exc)))
                print(episode, 'FAIL', str(exc), flush=True)
            write_json(exp.path / 'analysis/progress.json', dict(completed=len(rows), errors=errors))
        report = dict(passed=not errors, episodes=rows, errors=errors,
                      claim='Engineering full-path check only; strong team; no pass-rate calibration', trainingEligible=False)
        write_json(exp.path / 'analysis/result.json', report)
        write_json(suite / 'latest_smoke.json', dict(run=str(exp.path), passed=not errors))
        print(exp.path, flush=True)
        if errors:
            raise ValueError(f'{len(errors)} failed checks; original evidence retained')


if __name__ == '__main__':
    main()
