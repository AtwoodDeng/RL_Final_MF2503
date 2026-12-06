"""Publish verified historical outcomes and reconstructed one-step transitions. No battles."""
import copy
import json
import shutil
import sys
import traceback
from collections import defaultdict
from datetime import datetime
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
from model_common import ROOT
from model_common.records import RunRecord, write_json
from model_common.compare_existing import CHAIN, HISTORY
from dataset_registry.registry import sha, read, load

PVP = ROOT / 'Research/PVP'


def emit(file, row):
    file.write(json.dumps(row, ensure_ascii=False, separators=(',', ':'), allow_nan=False) + '\n')


def group(case):
    from p10_pvp_v2.schemas import digest
    return digest(dict(candidates=sorted(case['candidates'], key=lambda x: json.dumps(x, sort_keys=True)),
                       opponent_slots=case['opponent_slots']))


def build(record, dest):
    import numpy as np
    from p10_pvp_v2.schemas import DraftCase, DraftState, digest
    from p10_pvp_v2.catalog import BattleCatalog, FeatureVocabulary
    from p10_pvp_v2.attributes import AttributeCalculator
    from p10_pvp_v2.observation import SlimObservationEncoder
    from p10_pvp_v2.rules import DraftRules
    from p10_pvp_v2.config import BattleRuntimeConfig
    from p10_pvp_v2.battle_config import ArenaBattleConfigBuilder
    last = HISTORY / CHAIN[-1][0] / 'raw/training'
    cfg = read(last / 'resolved_config.json')
    reference = read(last / 'manifest.json')
    source_hashes = {}
    for label, folder, pattern in [('data', Path(cfg['battle']['snapshot']), '*.bytes'),
                                   ('binaries', Path(cfg['battle']['harness']).parent, '*.dll')]:
        actual = {p.name: sha(p) for p in folder.glob(pattern)}
        if actual != reference[label]:
            raise ValueError(f'Historical resource mismatch: {label}')
    if sha(cfg['battle']['layout']) != reference['layout']:
        raise ValueError('Historical layout mismatch')
    for folder in ('contexts', 'splits', 'requests', 'outcomes', 'trajectories/train',
                   'trajectories/validation', 'features', 'quality', 'resources'):
        (dest / folder).mkdir(parents=True, exist_ok=True)
    resources = dest / 'resources'
    shutil.copytree(cfg['battle']['snapshot'], resources / 'datatables')
    shutil.copytree(Path(cfg['battle']['harness']).parent, resources / 'runtime')
    shutil.copy2(cfg['battle']['layout'], resources / 'layout.json')
    for name in ('catalog.json', 'projection.json', 'vocabulary.json', 'resolved_config.json', 'manifest.json'):
        shutil.copy2(last / name, resources / name)
        source_hashes[str(last / name)] = sha(last / name)
    catalog = BattleCatalog.load(resources / 'catalog.json')
    catalog.calculator = AttributeCalculator(resources / 'datatables')
    catalog.projection = read(resources / 'projection.json')
    if catalog.calculator.sources != catalog.projection['source_hashes']:
        raise ValueError('Projection source mismatch')
    encoder = SlimObservationEncoder(FeatureVocabulary.load(resources / 'vocabulary.json'), catalog)
    rules = DraftRules(catalog)
    builder = ArenaBattleConfigBuilder(BattleRuntimeConfig(**cfg['battle']), catalog)
    signature_keys = ('data', 'binaries', 'layout', 'fps', 'arena_time', 'wave_seed_mode', 'obs')
    signature = {k: reference[k] for k in signature_keys}
    index = {k: [] for k in ('train', 'validation', 'test')}
    protected = {}
    source_hashes[str(last / 'cases.jsonl')] = sha(last / 'cases.jsonl')
    with (dest / 'contexts/benchmark.jsonl').open('w', encoding='utf-8') as output:
        for line in (last / 'cases.jsonl').read_text('utf-8').splitlines():
            case = json.loads(line)
            if case['split'] not in ('validation', 'test'):
                continue
            g = group(case)
            if g in protected and protected[g] != case['split']:
                raise ValueError('Existing benchmark split leakage')
            protected[g] = case['split']
            rules.validate_case(DraftCase.from_dict(case))
            case['metadata'] = {'role': 'historical_benchmark_context_only'}
            emit(output, dict(group_id=g, case=case))
            index[case['split']].append(dict(sample_id=case['case_id'], group_id=g, role='benchmark_context_only'))
    counters = dict(source_episodes=0, retained_episodes=0, excluded_overlap=0, duplicate_requests=0,
                    train_episodes=0, validation_episodes=0, newly_simulated_battles=0)
    seen = {}
    prediction = defaultdict(list)
    files = {}
    try:
        for key, path in [('contexts', dest / 'contexts/training.jsonl'),
                          ('requests', dest / 'requests/battles.jsonl'),
                          ('outcomes', dest / 'outcomes/battles.jsonl'),
                          ('raw', record.path / 'raw/source_episodes.jsonl')]:
            files[key] = path.open('w', encoding='utf-8')
        for name, low, high in CHAIN:
            training = HISTORY / name / 'raw/training'
            manifest = read(training / 'manifest.json')
            source_cfg = read(training / 'resolved_config.json')
            builder = ArenaBattleConfigBuilder(BattleRuntimeConfig(**source_cfg['battle']), catalog)
            source_hashes[str(training / 'resolved_config.json')] = sha(training / 'resolved_config.json')
            if {k: manifest[k] for k in signature_keys} != signature:
                raise ValueError('Incompatible historical resources')
            for filename in ('projection.json', 'vocabulary.json', 'catalog.json'):
                if sha(training / filename) != sha(last / filename):
                    raise ValueError(f'Incompatible historical {filename}')
            source_hashes[str(training / 'manifest.json')] = sha(training / 'manifest.json')
            for worker in range(4):
                cp = training / 'trajectory_cases' / f'worker_{worker}.jsonl'
                tp = training / 'trajectories' / f'worker_{worker}.jsonl'
                source_hashes[str(cp)], source_hashes[str(tp)] = sha(cp), sha(tp)
                cases = {r['case_key']: r['case'] for r in map(json.loads, cp.read_text('utf-8').splitlines())}
                shards = {s: defaultdict(list) for s in ('train', 'validation')}
                count = 0
                with tp.open(encoding='utf-8') as stream:
                    for line in stream:
                        row = json.loads(line)
                        if not low <= row['policy_version'] < high:
                            continue
                        count += 1
                        counters['source_episodes'] += 1
                        case = cases[row['case_key']]
                        if digest(case) != row['case_key'] or case['split'] != 'train':
                            raise ValueError('Invalid source case identity/split')
                        raw = row['battle_result']
                        if not (raw.get('completed') is True and not raw.get('errors') and
                                not raw.get('timedOut') and raw.get('winTeam') in (1, 2)):
                            raise ValueError('Invalid source outcome')
                        if row['reward'] != float(raw['winTeam'] == 1):
                            raise ValueError('Reward mismatch')
                        g = group(case)
                        if g in protected:
                            counters['excluded_overlap'] += 1
                            continue
                        split = 'validation' if int(g[:8], 16) % 10 == 0 else 'train'
                        state = DraftState(DraftCase.from_dict(case))
                        rules.validate_case(state.case)
                        slots = row['selected_slots']
                        if len(slots) != 6:
                            raise ValueError('Incomplete trajectory')
                        request = builder.build(state.case, slots)
                        if digest(dict(config=request, manifest=manifest)) != row['cache_key']:
                            raise ValueError('Reconstructed battle request differs from recorded cache key')
                        request['layoutFile'] = 'resources/layout.json'
                        request['dataTableDir'] = 'resources/datatables'
                        key = digest(dict(config=request, resources=signature))
                        if key in seen:
                            if seen[key] != raw:
                                raise ValueError('Conflicting duplicate outcome')
                            counters['duplicate_requests'] += 1
                            continue
                        seen[key] = raw
                        sample_id = key
                        index[split].append(dict(sample_id=sample_id, group_id=g, role='labeled_episode'))
                        compact = copy.deepcopy(case)
                        compact['split'] = split
                        compact['metadata'] = {'historical_case_key': row['case_key']}
                        emit(files['contexts'], dict(sample_id=sample_id, group_id=g, case=compact))
                        emit(files['requests'], dict(request_key=key, config=request, source_cache_key=row['cache_key']))
                        emit(files['outcomes'], dict(request_key=key, result=raw, reward=row['reward'], split=split))
                        emit(files['raw'], dict(source=str(tp), episode=row))
                        for step, action in enumerate(slots):
                            obs, mask = encoder.encode(state), rules.action_mask(state)
                            rules.apply(state, action)
                            nxt, next_mask = encoder.encode(state), rules.action_mask(state)
                            shard = shards[split]
                            for prefix, values in [('obs', obs), ('next_obs', nxt)]:
                                for field, value in values.items():
                                    if not np.isfinite(value).all():
                                        raise ValueError('Nonfinite observation')
                                    shard[f'{prefix}__{field}'].append(value)
                            for field, value in dict(mask=mask, next_mask=next_mask, action=action,
                                                     reward=row['reward'] if step == 5 else 0., done=step == 5,
                                                     step=step, episode_id=sample_id).items():
                                shard[field].append(value)
                        final = encoder.encode(state)
                        prediction['own_hero_ids'].append(final['candidate_hero_ids'][slots])
                        prediction['own_numeric'].append(final['candidate_numeric'][slots])
                        for k in ('opponent_hero_ids', 'opponent_numeric'):
                            prediction[k].append(final[k])
                        for k, v in dict(labels=row['reward'], groups=g, splits=split, requests=key).items():
                            prediction[k].append(v)
                        counters['retained_episodes'] += 1
                        counters[split + '_episodes'] += 1
                if count != (high - low) * 32:
                    raise ValueError(f'Chain count mismatch: {name}/{worker}/{count}')
                for split, arrays in shards.items():
                    if not arrays:
                        continue
                    converted = {k: np.asarray(v, dtype=np.float32 if k == 'reward' else None) for k, v in arrays.items()}
                    np.savez_compressed(dest / f'trajectories/{split}/{low:03d}_{worker}.npz', **converted)
                print(f'IMPORTED policies={low}:{high} worker={worker} episodes={counters["retained_episodes"]}', flush=True)
    finally:
        for file in files.values():
            file.close()
    if counters['source_episodes'] != 6400 or not counters['train_episodes'] or not counters['validation_episodes']:
        raise ValueError('Invalid corpus counts')
    for split, items in index.items():
        write_json(dest / f'splits/{split}.json', items)
    group_sets = {s: {x['group_id'] for x in values} for s, values in index.items()}
    for a, b in [('train', 'validation'), ('train', 'test'), ('validation', 'test')]:
        if group_sets[a] & group_sets[b]:
            raise ValueError('Group leakage')
    np.savez_compressed(dest / 'features/dataset.npz', **{
        k: np.asarray(v, dtype=np.float32 if k == 'labels' else None) for k, v in prediction.items()})
    write_json(dest / 'features/dataset.json', dict(schema='full_lineup_v2_v1', examples=counters['retained_episodes'],
               training=counters['train_episodes'], validation=counters['validation_episodes'],
               reference=dict(vocabulary=read(resources / 'vocabulary.json'))))
    counters['transitions'] = 6 * counters['retained_episodes']
    counters['benchmark_validation_contexts'] = sum(x['role'] == 'benchmark_context_only' for x in index['validation'])
    counters['test_contexts'] = len(index['test'])
    write_json(dest / 'quality/report.json', dict(counts=counters, group_leakage=0, request_hashes_verified=True,
               failed_imports=0, test_labels_available=False, split_rule='historical train groups: hash modulo 10; bucket 0 validation'))
    write_json(dest / 'quality/source_hashes.json', source_hashes)
    write_json(dest / 'generation_config.json', dict(mode='historical_import', chain=CHAIN, actual_battle_processes=0,
               import_workers=1, schema='one_step_transitions_v1', n_step='derive at training time',
               behavior_policy='historical v2 PPO', resources='2026-11-27 frozen snapshot',
               pca_fit_scope='inherited historical projection; not refitted on new partitions'))
    (dest / 'README.md').write_text(
        '# 历史 v2 六步轨迹与战斗结果\n\n'
        '这是历史数据导入与轨迹重建，未新跑战斗。使用 2026-11-27 冻结资源，不代表当前配表。\n\n'
        f'- 训练标签：{counters["train_episodes"]} 局；内部验证标签：{counters["validation_episodes"]} 局。\n'
        f'- 完整六步轨迹：{counters["retained_episodes"]} 条；单步 transition：{counters["transitions"]} 条。\n'
        f'- 原基准验证上下文：{counters["benchmark_validation_contexts"]}；测试上下文：{counters["test_contexts"]}。\n\n'
        '测试上下文没有在本数据集内附带对任意新模型有效的胜负标签；选出新阵容后需缓存命中或真实模拟。\n'
        'features/dataset.npz 可用于现有胜率预测器。DQN 分片含 obs__/next_obs__、mask、next_mask、action、'
        'reward、done、step、episode_id；为单步轨迹，三步回报应按完整 episode 构造，禁止跨 split 拼接。\n'
        'PPO 仍需当前策略采样。离线 DQN 入口尚待接入，不能声称已有离线训练结果。\n'
        'requests 中资源路径相对本目录，实际模拟前需解析；不要直接当成当前工作目录的路径。\n'
        '加载时先调用 Script/dataset_registry/registry.py 的 load 校验完整性；数据发布后只读。\n', encoding='utf-8')
    return counters


def main():
    stamp = datetime.now().astimezone().strftime('%Y%m%d-%H%M%S')
    name = f'{stamp}_模型对照 六选人轨迹与战斗结果 历史6400局_v001'
    dest = PVP / 'Data' / ('.building_' + stamp)
    final = PVP / 'Data' / name
    record = RunRecord(PVP, 'publish_historical_dataset', dict(mode='historical_import', chain=CHAIN,
                       battle_processes=0, import_workers=1, destination=str(final)))
    print(f'RUN_DIR={record.path}', flush=True)
    try:
        # Archive this feature as well as the shared code captured by RunRecord.
        for folder in ('dataset_builder', 'dataset_registry'):
            shutil.copytree(Path(__file__).resolve().parents[1] / folder, record.path / 'config/source' / folder)
        dest.mkdir(exist_ok=False)
        record.log('运行中', dict(destination=str(final), phase='verify and import', actual_battle_processes=0))
        counts = build(record, dest)
        manifest = dict(schema='pvp_dataset_v1', dataset_id=name, created_at=datetime.now().astimezone().isoformat(),
                        counts=counts, run=str(record.path), files={
                            p.relative_to(dest).as_posix(): sha(p) for p in sorted(dest.rglob('*')) if p.is_file()})
        write_json(dest / 'manifest.json', manifest)
        (dest / 'READY').write_text(sha(dest / 'manifest.json') + '\n')
        load(dest)
        from dataset_registry.verify import verify
        write_json(record.path / 'analysis/verification.json', verify(dest))
        dest.rename(final)
        write_json(record.path / 'raw/dataset_reference.json', dict(path=str(final), manifest_hash=sha(final / 'manifest.json')))
        record.finish(dict(status='完成', dataset=str(final), counts=counts))
        print('DATASET=' + str(final), flush=True)
        print(json.dumps(counts, ensure_ascii=False), flush=True)
    except BaseException as exc:
        (record.path / 'logs/failure.txt').write_text(traceback.format_exc(), encoding='utf-8')
        record.finish(dict(status='失败', error=str(exc), staging=str(dest)))
        raise


if __name__ == '__main__':
    main()
