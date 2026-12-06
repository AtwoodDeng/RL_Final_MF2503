"""Audit the complete frozen catalog without promoting any record or rerunning battles."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import collections
import json
from level_challenge.config import REPO, file_hash, write_json
from level_challenge.observation_gains import gain_values
from Audit.build_gain_reference import derive, METRICS
from Audit.skill_input_policy import apply_policy, VERSION


def main():
    root=REPO/'Analysis/Data/Latest'
    read=lambda p:json.loads(p.read_text(encoding='utf-8'))
    release=(root/read(root/'database_manifest.json')['manifest']).parent
    library_path=root/'derived/skill_gain_reference_v4_draft.json'
    library=read(library_path)
    records={r['card']:r for r in library['records']}
    reviews=read(root/'checks/remaining_metric_reviews.json')['cards']
    cases=read(root/'results/_local/20261204_121000_skill_database/analysis/cases.json')
    nominal=read(root/'derived/nominal_armor_recovered.json')['cases']
    for key,case in cases.items():
        for scope in ('self','team'):
            case['metrics'][scope]['nominalArmor']=nominal.get(key,{}).get(scope)
    raw={r['card']:r for r in read(release/'skill_references.json')['records']}
    labels=dict(zip(METRICS,['总 DPS','物理','魔法','普攻','大招','被动','DOT','名义治疗','名义护甲']))
    audit=[];counts=collections.Counter();details=[]
    fmt=lambda v:'缺失' if v is None else f'{v*100:.4f}%'
    for filename in ('hero_cards.json','camp_cards.json','unlock_cards.json'):
        for card in read(release/filename)['records']:
            key=card['key'];e=reviews[key];r=records.get(key)
            if r is None and key in raw:
                r=apply_policy(derive(raw[key],cases,e['metrics']),e['expandedDescription'],e['triggerConfigs'],e['directDescription'])
            problems=[];channels=[]
            counts[card['ownerKind']]+=1
            if r is None:
                problems.append('无可用配对参考；不可生成数值输入')
                counts['missingMeasurement']+=1
            else:
                counts['measured']+=1
                scope=r['inputPolicy']['selectedScope'];counts['scope_'+scope]+=1
                if scope=='unresolved':problems.append('归属待复核，暂按个人＋团队双侧处理；两侧仍执行负值、相关性、低值和缺失过滤')
                if r['pairedN']<30:problems.append(f"配对不足：{r['pairedN']}/30")
                pending=[labels[m] for m in METRICS if r['metricRelevance'][m]['include'] is None]
                if pending:problems.append('相关性证据待复核：'+'、'.join(pending))
                for s in ('self','team'):
                    for m in METRICS:
                        v=gain_values(r,s,m);ratio=r['gainRatios'][s][m];mask=r['inputMasks'][s][m]
                        reason=mask['reason'] if not mask['include'] else r['metricRelevance'][m]['reason']
                        if not any(v[2:]) and mask['include'] and r['metricRelevance'][m]['include'] is True:
                            reason='比例缺失或此侧不适用；'+reason
                        channels.append(dict(scope=s,metric=m,ratios=ratio,input=v,reason=reason))
                        counts['enabledChannels' if any(v[2:]) else 'maskedChannels']+=1
                        if any(ratio[f] is not None and ratio[f]<0 for f in ('absolute','relative')):
                            assert v==[0.]*4
                if scope in ('self','team'):
                    assert all(not any(c['input']) for c in channels if c['scope']!=scope)
                if card['ownerKind']=='unlock':problems.append('解锁卡仅离线预审计，当前正式派生输入库不收录此类')
            counts['needsReview']+=bool(problems)
            entry=dict(key=key,name=card['name'],owner=card['ownerKind'],description=e['directDescription'],
                directReferences=e['directReferences'],triggerConfigs=e['triggerConfigs'],
                policy=r['inputPolicy'] if r else None,pairedN=r['pairedN'] if r else 0,
                channels=channels,issues=problems,catalogReasons=card.get('reasons',[]),formalEligible=False)
            audit.append(entry)
            details += [f"## {len(audit)}. {card['name']}（{key}）",'',f"类别：{card['ownerKind']}；配对：{entry['pairedN']}/30；归属：{entry['policy']['selectedScope'] if r else '缺测'}。",'',
                entry['policy']['scopeDisposition'] if r else '缺测，保持缺失。','',
                '直接技能描述（保留配置占位符，未伪造解析数值）：', '',e['directDescription'],'',
                '直接引用：'+', '.join(e['directReferences']),'',
                '触发条件：`'+e['triggerConfigs']+'`','',
                '待办：'+('；'.join(problems) if problems else '规则初审无新增阻塞；仍需机制认证与发布门禁。'),'',
                '目录状态：'+'；'.join(card.get('reasons',[])),'']
            if r:
                details += ['|侧/指标|原始绝对|原始相对|覆盖绝对/相对|四维输入|采用或屏蔽依据|','|---|---|---|---|---|---|']
                for c in channels:
                    a=c['ratios'];v=', '.join(f'{x:.6g}' for x in c['input'])
                    details.append(f"|{c['scope']}/{labels[c['metric']]}|{fmt(a['absolute'])}|{fmt(a['relative'])}|{a['absoluteN']}/{a['relativeN']}|[{v}]|{c['reason'].replace('|','/')}|")
                details.append('')
    assert len(audit)==235 and len({r['key'] for r in audit})==235
    black=next(r for r in audit if r['key']=='SEL4_black_pasv_II_r2b')
    assert black['policy']['selectedScope']=='self'
    assert all(c['input']==[0.]*4 for c in black['channels'] if c['scope']=='team')
    out=root/'checks/all_skill_preaudit'
    write_json(out/'audit.json',dict(version=VERSION,published=False,sourceSha256=file_hash(library_path),counts=dict(counts),cards=audit))
    header=['# 全量技能数值估值预审计','',f'日期：2026-12-04；规则：`{VERSION}`。','',
        '依据：[技能数值估值输入采用标准](技能数值估值输入采用标准.md)。逐项机器数据：[audit.json](checks/all_skill_preaudit/audit.json)。','',
        '覆盖冻结目录全部 235 张卡：138 张角色升级、61 张阵营、36 张解锁。仅复核既有配对测量与配置，不重跑战斗、不发布数据库、不启动训练。', '',
        '本次修正：本次卡直接描述决定归属线索，关联前置/技能组描述只作背景；团队触发不等于团队受益。狂人++旋转归个人，团队全部置零。自动文字判定仍属预审计，不能替代逐条目标选择器与运行时机制认证。','',
        '直接描述保留 {name}/{effect%} 等占位符；完整引用链见 remaining_metric_reviews.json。以下四维为绝对比例、相对比例、绝对有效位、相对有效位；每侧九项共 36 维，本报告列出 72 个收益维度，质量/身份 10 维由编码器另行生成。', '',
        '所有记录正式采用资格均保持关闭。解锁卡只生成审计预览，不扩展正式输入范围；缺测卡保留缺测状态。名义护甲恢复缺失仍按缺失，不回退实际增甲。','',
        '|统计项|数量|','|---|---|']+[f'|{dict(hero="角色升级卡",camp="阵营卡",unlock="解锁卡",measured="有测量记录",missingMeasurement="缺测",scope_self="个人归属",scope_team="团队归属",scope_unresolved="归属未决",enabledChannels="预览采用的指标通道",maskedChannels="屏蔽或缺失的指标通道",needsReview="有待办的卡片").get(k,k)}|{v}|' for k,v in counts.items()]+['', '有待办的 230 张包含相关性待核查、样本不足、归属未决或解锁卡接入范围限制，并非 230 张均有数值错误。全部卡仍需正式认证。','', '以下逐项列出原始比例与过滤后输入；原始负值保留用于审计。','']
    (root/'全量技能数值估值预审计.md').write_text('\n'.join(header+details),encoding='utf-8')
    print(json.dumps(dict(counts),ensure_ascii=True))


if __name__=='__main__':main()
