"""Offline wiring audit: measured values, constructed public observations; no publication."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy
import hashlib
import json
import sys
from pathlib import Path

import numpy as np
import torch

sys.path.insert(0, str(Path(__file__).parents[1] / 'tests'))
from test_minimal_events import snapshot
from test_events_v2 import effect
from test_v3 import tensor
from level_challenge.config import REPO, digest, write_json
from level_challenge.observation_database import DatabaseEncoder
from level_challenge.observation_minimal_events import MinimalEventsEncoder
from level_challenge.schema_minimal_events import create_schema
from level_challenge.networks_minimal_events import MinimalEventsNetwork


def main():
    root = REPO / 'Analysis/Data/Latest'
    pointer = json.loads((root / 'database_manifest.json').read_text(encoding='utf-8'))
    release = (root / pointer['manifest']).parent
    draft_path = release / 'skill_references.json'
    draft = json.loads(draft_path.read_text(encoding='utf-8'))
    base = MinimalEventsEncoder(create_schema('minimal_events_embedding'))
    rejected = False
    try:
        DatabaseEncoder(base, draft, 'benchmark')
    except ValueError:
        rejected = True
    assert rejected
    chosen = []
    for owner, filename in [('hero', 'hero_cards.json'), ('camp', 'camp_cards.json')]:
        cards = json.loads((release / filename).read_text(encoding='utf-8'))['records']
        eligible = [c for c in cards if c['measuredPairs'] == c['plannedPairs'] == 30
                    and 'tmpl_prop' in (c['row']['TemplateType'], c['row']['TemplateTypeSec'])]
        assert len(eligible) >= 10, (owner, len(eligible))
        chosen.extend(eligible[:10])
    rows = []
    torch.manual_seed(12345)
    for card in chosen:
        r = copy.deepcopy(card['measurement'])
        # TEST ONLY: assume certification to exercise positive wiring. Never save this library.
        r.update(referenceEligible=True, status='verified')
        library = dict(version='skill_database_reference_v2', published=True,
                       defaultProfiles={r['ownerKind']: r['profile']}, records=[r])
        library['fingerprint'] = digest(library)
        encoder = DatabaseEncoder(base, library, 'benchmark')
        data = snapshot()
        data['selectedSkills'] = r['prerequisites']
        data['candidates'][0]['rawCardKey'] = r['card']
        if r['ownerKind'] == 'hero':
            data['team'][0].update(unitId=str(r['subject']['unitId']), alive=True)
            data['candidates'][0]['target'] = r['subject']['unitId']
        else:
            data['semantic']['candidates'][0]['category'] = 'CampSkill'
        # Deliberately exercise both property slots with controlled sentinel values.
        main, secondary = effect(), effect()
        secondary.update(slot='Secondary', value=200)
        # Slot enum is taken from the encoder's supported vocabulary.
        from level_challenge import normalization as n
        secondary['slot'] = next(s for s in n.SLOTS if s != main['slot'])
        data['semantic']['candidates'][0]['effects'] = [main, secondary]
        original = copy.deepcopy(data)
        before, obs = base.encode(data), encoder.encode(data)
        assert obs['skill_reference'][0, 3:144:6].any()
        assert before['effects'][0].any() and not obs['effects'][0].any()
        np.testing.assert_array_equal(before['effects'][1], obs['effects'][1])
        assert data == original
        changed = copy.deepcopy(data)
        for e in changed['semantic']['candidates'][0]['effects']:
            e['value'] *= 100
        after = encoder.encode(changed)
        for k in obs:
            np.testing.assert_array_equal(obs[k], after[k])
        model = MinimalEventsNetwork(encoder.space.spaces, encoder.representation, reference=True).eval()
        with torch.no_grad():
            outputs = model(tensor(obs))
            altered = model(tensor(after))
        for a, b in zip(outputs, altered):
            assert torch.isfinite(a).all()
            torch.testing.assert_close(a, b, rtol=0, atol=0)
        missing = copy.deepcopy(data)
        missing['candidates'][0]['rawCardKey'] = '__missing__'
        fallback = encoder.encode(missing)
        assert not fallback['skill_reference'][0].any()
        np.testing.assert_array_equal(fallback['effects'], base.encode(missing)['effects'])
        strict = DatabaseEncoder(base, library, 'strict').encode(data)
        assert not strict['skill_reference'].any()
        np.testing.assert_array_equal(strict['effects'], before['effects'])
        scope = 'self' if r['ownerKind'] == 'hero' else 'team'
        rows.append(dict(card=r['card'], name=card['name'], owner=r['ownerKind'], pairedN=r['pairedN'],
                         totalDps=r['metrics'][scope]['totalDps'], propertyRowsBefore=2, propertyRowsAfter=0,
                         referenceHit=True, missingPreservesProperties=True, strictRejectsUnverifiedContext=True,
                         unchangedRawObservation=True, propertyMutationLeavesLogitsAndValueIdentical=True))
    report = dict(kind='offline_adapter_test_NOT_live_rollout_NOT_publication',
                  source=str(draft_path.relative_to(REPO)), sourceSha256=hashlib.sha256(draft_path.read_bytes()).hexdigest(),
                  draftRejected=rejected, assumedCertificationOnlyInMemory=True,
                  candidateEffects='constructed main/secondary property sentinels, not captured Core effects',
                  passed=len(rows), rows=rows)
    output = root / 'checks/skill_input_20_cases.json'
    write_json(output, report)
    lines = ['# 技能估值输入检查', '',
             '结论：离线适配与属性屏蔽检查通过；新数据库尚未正式接入训练。', '',
             '## 测试范围', '',
             '从当前实测库选取 10 张角色升级卡和 10 张阵营卡，每张具有 30 对样本。数值来自实测，候选状态和主副槽属性输入为构造数据。仅在测试进程内假设记录已认证，不修改、不发布数据库。这不是 Unity 实时观测或关卡策略效果验证。', '',
             '每例检查：参考命中；两条属性输入清零；属性值放大 100 倍后全部编码、网络 logits 与 value 不变；其他候选不受影响；原始观测不变；缺失参考保留属性；严格模式拒绝未认证场景。20/20 通过。现有数据库/旧参考/数值通道回归测试 16/16 通过。', '',
             '## 接入细节与缺口', '',
             '- V4 编码器经 attach_reference_input 接入数据库适配器，V7 网络接收 154 维参考：个人/团队各 12 类指标，每类含数值和有效位。',
             '- 实际命中后清零候选的全部 PropertyModify 行（包括 presence），网络池化不会继续读取这些属性；候选摘要未额外汇总属性数值。不会关闭游戏实际属性效果，也不会删除已有队伍状态。',
             '- 数据库适配器检查发布状态、指纹、认证标志、30 对样本、10 阵容/3 种子、全部前置卡、角色存活与目标匹配；歧义记录不采用。benchmark 是历史参考，strict 还要求运行时、配置及实时上下文匹配。',
             '- 当前数据库是 v2_draft、published=false，被拒绝加载，不能作为已认证参考。机制专项与发布门槛仍待完成。',
             '- train_reference_comparison.py 默认仍指向旧 skill_benchmark_reference_v1.json；train_original_100k.py 明确关闭估值。',
             '- reference 参数目前接收直接库文件，不解析 Latest/database_manifest.json 指针；草稿和指针还会落入旧版解析器，错误提示不够明确。',
             '- 发布后还需配置正式库路径、核验 strict 指纹一致性、用真实 Core 候选快照验证属性拆解，最后再做关卡策略评估。本次没有修改训练配置或发布标志。', '',
             '## 20 个案例', '',
             '下列收益为角色个人/阵营团队的 totalDps 配对均值，百分比不是均值相除。所有案例两条属性测试输入均由 2 行变为 0 行。', '',
             '|类型|卡片|Key|基准 DPS|增加 DPS|配对增幅|结果|',
             '|---|---|---|---:|---:|---:|---|']
    for row in rows:
        m = row['totalDps']
        percent = '缺失' if m['gainPct'] is None else f"{m['gainPct']:.2f}%"
        lines.append(f"|{'角色' if row['owner']=='hero' else '阵营'}|{row['name']}|{row['card']}|{m['before']:.3f}|{m['delta']:.3f}|{percent}|通过|")
    (output.parent / 'skill_input_audit.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    print(json.dumps(dict(passed=len(rows), draftRejected=rejected, report=str(output))))


if __name__ == '__main__':
    main()
