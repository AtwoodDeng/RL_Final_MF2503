"""Produce a read-only HTML review pack from a reproducible stratified sample."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import collections
import html
import json
import math
import random
import re
import statistics
from pathlib import Path
from level_challenge.config import REPO, file_hash, write_json
from level_challenge.observation_gains import METRICS, gain_values

NAMES=['总 DPS','物理伤害','魔法伤害','普攻','大招','被动','DOT','名义治疗','名义护甲']
HEROES={'1012002':'铃音','1011003':'绫濑杏','1012001':'斯卡雷特','1013001':'米卡','1012003':'夜刀璃',
        '1011006':'星野葵','1011007':'幽奈','1013002':'美久','1011005':'钢熊','1011004':'赤坂烈穗','1011001':'绫紫','1011002':'苍狼银介'}
CLASSES={1:'暴击体系',2:'大招体系',3:'治疗体系',4:'被动体系'}
QUALITY=['配对样本量 ln(1+n)','不确定度','不确定度有效','严格场景匹配','前置满足','受影响比例','实测标记','预测标记','角色卡','阵营卡']


def sample(release,seed=2026120401,extra_seed=2026120402,excluded=()):
    rng=random.Random(seed); selected=[]; all_camp=[]
    for owner,filename,field in [('hero','hero_cards.json','unitRef'),('camp','camp_cards.json','classType')]:
        rows=json.loads((release/filename).read_text(encoding='utf-8'))['records']
        groups=collections.defaultdict(list)
        for r in rows:
            if r.get('measurement') and r['key'] not in excluded:groups[r[field]].append(r)
        ids=sorted(groups,key=str);rng.shuffle(ids)
        for key in (ids[:10] if owner=='hero' else ids):
            candidates=sorted(groups[key],key=lambda r:r['key'])
            selected.extend([rng.choice(candidates)] if owner=='hero' else rng.sample(candidates,min(2,len(candidates))))
        if owner=='camp':all_camp=rows
    seen=set(excluded)|{r['key'] for r in selected}
    remaining=sorted([r for r in all_camp if r.get('measurement') and r['key'] not in seen],key=lambda r:r['key'])
    selected.extend(random.Random(extra_seed).sample(remaining,20-len(selected)))
    return selected


def main():
    parser=argparse.ArgumentParser();parser.add_argument('--round2',action='store_true');args=parser.parse_args()
    folder=REPO/'Analysis/Data/Latest/checks'/('manual_review_round2' if args.round2 else 'manual_review_20')
    source_path=folder/'selection_source.json'
    source=json.loads(source_path.read_text(encoding='utf-8'))
    annotations=json.loads((folder/'descriptions.json').read_text(encoding='utf-8'))
    gain_path=REPO/'Analysis/Data/Latest/derived/skill_gain_reference_v4_draft.json'
    library=json.loads(gain_path.read_text(encoding='utf-8'))
    refs={r['card']:r for r in library['records']}
    support_path=folder/'support_recheck.json'
    support={r['card']:r for r in json.loads(support_path.read_text(encoding='utf-8'))['records']} if support_path.exists() else {}
    armor_path=REPO/'Analysis/Data/Latest/derived/nominal_armor_recovered.json'
    armor=json.loads(armor_path.read_text())['cases'] if armor_path.exists() else {}
    release=(REPO/library['source']['reference']).parent
    assert [r['key'] for r in sample(release,source['seed'],source['extraCampSeed'],source.get('excluded',[]))]==[v['card']['key'] for v in source['items']]
    assert len(source['items'])==len(annotations)==20
    assert len({v['card']['unitRef'] for v in source['items'][:10]})==10
    assert len({v['card']['key'] for v in source['items'][10:]})==10
    e=lambda v:html.escape(str(v))
    def pct(v):return '缺失' if v is None else f'{100*v:+.5f}%'
    def fmt(v):return '['+', '.join(f'{x:.7g}' for x in v)+']'
    cards=[];sections=[];toc=[]
    for i,(item,note) in enumerate(zip(source['items'],annotations),1):
        card=item['card'];r=refs[card['key']];owner=card['ownerKind'];label=HEROES[card['unitRef']] if owner=='hero' else CLASSES[card['classType']]
        vector=[];tables=[]
        for s,scope in enumerate(('self','team')):
            lines=[]
            for j,(metric,name) in enumerate(zip(METRICS,NAMES)):
                values=gain_values(r,scope,metric);vector.extend(values)
                m=r['gainRatios'][scope][metric];review=r['metricRelevance'][metric]
                state=('采用（人工确认）' if review.get('source')=='user_review' else '采用（初审推断）') if review['include'] is True else '明确排除' if review['include'] is False else '待审核，屏蔽'
                if owner=='camp' and scope=='self':state='不适用，屏蔽'
                elif review['include'] is True and not any(values[2:]):state='相关，但名义数据/分母缺失'
                masking=r.get('inputMasks',{}).get(scope,{}).get(metric,{})
                if masking.get('include') is False:state='屏蔽：'+masking['reason']
                start=s*36+j*4
                lines.append(f'<tr><td>{start}–{start+3}</td><td>{name}</td><td>{pct(m["absolute"])}</td><td>{pct(m["relative"])}</td><td>{m["absoluteN"]}/{m["relativeN"]}</td><td>{state}</td><td><code>{fmt(values)}</code></td></tr>')
            tables.append(f'<h4>{"个人" if scope=="self" else "全队"}：{s*36}–{s*36+35} 维</h4><div class="scroll"><table><thead><tr><th>索引</th><th>指标</th><th>实测绝对比例</th><th>实测相对比例</th><th>有效样本 绝/相</th><th>当前采用规则</th><th>4 维编码预览</th></tr></thead><tbody>'+''.join(lines)+'</tbody></table></div>')
        present=any(vector[2::4]) or any(vector[3::4])
        quality=[math.log1p(r['pairedN']),0,0,0,1,0,1,0,int(owner=='hero'),int(owner=='camp')] if present else [0]*10
        vector.extend(quality);assert len(vector)==82
        assert all(math.isfinite(v) for v in vector)
        complete=r['pairedN']==r['plannedN']==30
        warnings=['全库未发布且本记录未认证：正式加载会拒绝，不存在正在使用的策略向量。',
                  '下面是按当前相关性规则计算的数值编码预览；假设前置满足、目标匹配及存活、benchmark 模式。未修改数据库资格。']
        if not complete:warnings.append(f'仅 {r["pairedN"]}/{r["plannedN"]} 对有效样本；即使发布标记变化，此记录仍不能通过 30 对样本门槛。')
        row=card['row']; config={k:row.get(k) for k in ('TemplateType','SkillRef','EffectConfig','TemplateTypeSec','SkillRefSec','EffectConfigSec','ParentSkill','ParentSelection')}
        enabled=[name for metric,name in zip(METRICS,NAMES) if r['metricRelevance'][metric]['include'] is True]
        relevance_details='<details><summary>逐指标相关性判定依据</summary><ul>'+''.join('<li><b>'+name+'</b>：'+e(r['metricRelevance'][metric].get('reason',''))+'</li>' for metric,name in zip(METRICS,NAMES))+'</ul></details>'
        review_status='当前已采用的相关性指标：'+ '、'.join(enabled)+'。其余指标仍按下表标注保留待审核状态；相关性确认不等于样本认证通过。'
        review_status+=' 本卡归属判定：'+r.get('inputPolicy',{}).get('selectedScope','未判定')+'；'+r.get('inputPolicy',{}).get('scopeDisposition','')+'；相关性通过后仍需通过归属、低值及人工规则过滤。'
        audit_section=''
        if r['card'] in support:
            audit=support[r['card']]; stats=audit['groups']['valid']['stats']
            checks=[]
            for scope,label2 in [('self','技能持有者提供'),('team','全队提供')]:
                for metric,label3 in [('nominalHeal','名义治疗/秒'),('effectiveHeal','有效治疗/秒'),('overheal','过量治疗/秒'),('armorGiven','提供护甲/秒')]:
                    b,a=stats['before'][scope][metric],stats['after'][scope][metric]
                    checks.append(f'<tr><td>{label2}</td><td>{label3}</td><td>{b:.6f}</td><td>{a:.6f}</td><td>{a-b:+.6f}</td></tr>')
                good=[p for p in audit['pairs'] if p['valid']]
                if all(p[side] in armor for p in good for side in ('before','after')):
                    b,a=[statistics.mean(armor[p[side]][scope] for p in good) for side in ('before','after')]
                    checks.append(f'<tr><td>{label2}</td><td><b>名义护甲/秒（新输入）</b></td><td>{b:.6f}</td><td>{a:.6f}</td><td>{a-b:+.6f}</td></tr>')
            explanation=('只有 7/30 对合格，23 对至少一侧施法周期不足；7 对中仅 6 对的无升级基线合格，因此绝对比例缺失。新增治疗技能累计名义治疗 17,380.103 点、有效治疗仅 10 点。队伍受到的生命损失约 1 点/秒，治疗需求远低于供给。这是旧有效治疗口径的受击压力问题。按用户最新要求，输入已改为名义治疗，不再以有效补血量评估。'
                         if owner=='hero' and r['subject']['unitId']=='1012002' else
                         '只有 18/30 对合格，12 对至少一侧施法周期不足。升级技能自身提供了 36,747 点护甲，但原有被动/大招合计少提供 7,706 点，净增 29,041 点；按 18 个样本各 240.0667 秒计，净增约 6.7206 护甲/秒。提供护甲不等于实际吸收伤害；低受击压力不能检验护甲的存活价值。')
            audit_section=f'<h3>回血/护甲独立复查</h3><div class="warning"><p>逐条重算 {audit["filesChecked"]} 份事件文件，hpAfter−hpBefore / armorAfter−armorBefore 与原汇总差异为 0。</p><p>{explanation}</p><p>下列为合格配对的原始速率。后面的比例仍按你确认的总 DPS 分母计算，不能理解为治疗或护甲自身增长率。个人通道指该角色作为来源向所有队友提供的量，不是自己收到的量。</p></div><table><tr><th>归属</th><th>指标</th><th>升级前</th><th>升级后</th><th>净增</th></tr>'+''.join(checks)+'</table><p>处理：相关性通道已启用供审核，但保留样本不完整、数据库未认证状态；需在足够且稳定的受击压力、施法持续和生存条件下重测。未重跑战斗，也未填补或替换原始数据。</p>'
        raw_desc=re.sub(r'<[^>]*>','',row['Desc'])
        details=[]
        for ref in item['refs']:
            details.append(f'<h4>{e(ref["Key"])} · {e(ref.get("Name",""))}</h4><p>{e(re.sub(r"<[^>]*>","",ref.get("Desc","")))}</p><pre>{e(json.dumps(ref,ensure_ascii=False,indent=2))}</pre>')
        checks=''.join(f'<label><input type="checkbox" data-review="{i}:{metric}"> {name}</label>' for metric,name in zip(METRICS,NAMES))
        cards.append(dict(index=i,key=r['card'],name=card['name'],owner=owner,ownerLabel=label,description=note['description'],
                          reviewNote=note['review'],pairedN=r['pairedN'],plannedN=r['plannedN'],prerequisites=r['prerequisites'],
                          formalInputAvailable=False,previewAssumptions=warnings,previewVector=vector,
                          gainRatios=r['gainRatios'],metricRelevance=r['metricRelevance'],inputMasks=r.get('inputMasks'),inputPolicy=r.get('inputPolicy'),sourceConfig=config))
        toc.append(f'<a href="#card{i}">{i:02d} · {e(label)} / {e(card["name"])}</a>')
        sections.append(f'''<article id="card{i}" data-search="{e(label+' '+card['name']+' '+r['card'])}">
<h2>{i:02d} · {e(card['name'])} <small>{e(label)}</small></h2>
<p class="key">{e(r['card'])} · 有效配对 {r['pairedN']}/{r['plannedN']} · {e(r['profile'])}</p>
<h3>完整描述（按冻结配置展开）</h3><p class="description">{e(note['description'])}</p>
<p><b>前置卡：</b>{e('、'.join(r['prerequisites']) or '无升级卡前置')}</p>
<p><b>测试主体：</b>{e(json.dumps(r.get('subject'),ensure_ascii=False) if owner=='hero' else '全队；个人通道不适用。阵营 ClassType='+str(card['classType'])+'，需求人数='+str(card['requiredCampCount']))}</p>
<div class="warning">{''.join('<p>'+e(w)+'</p>' for w in warnings)}</div>
<h3>描述与输入对应关系：供你审核</h3><p>{e(note['review'])}</p>
<p>{e(review_status)}下表同时保留被屏蔽指标的实测比例，便于继续审核。</p>
{relevance_details}
{audit_section}
{''.join(tables)}
<details><summary>72–81 维质量/归属标记及完整 82 维向量</summary><table><tbody>{''.join(f'<tr><td>{72+j}</td><td>{name}</td><td>{quality[j]:.7g}</td></tr>' for j,name in enumerate(QUALITY))}</tbody></table><pre>{e(fmt(vector))}</pre></details>
<p><b>属性屏蔽：</b>正式库当前无法加载；将来满足门槛且实际命中有效参考时，才屏蔽此候选全部 PropertyModify 输入。未命中保留属性输入。</p>
<details><summary>展开原始卡面、主副槽配置与关联技能/Buff 全字段</summary><p>{e(raw_desc)}</p><pre>{e(json.dumps(config,ensure_ascii=False,indent=2))}</pre>{''.join(details)}</details>
<div class="review"><h3>你的审核记录</h3><p>勾选建议保留的指标（只记录意见，不改变策略或数据库）：</p><div class="choices">{checks}</div><textarea data-review="{i}:notes" placeholder="例如：DOT 应保留；治疗通道应启用；描述或分母需要修正……"></textarea></div>
</article>''')
    payload=dict(kind='manual_review_only',seed=source['seed'],extraCampSeed=source['extraCampSeed'],
                 sampling='10 distinct heroes, one random measured card each; 2 random measured cards per available class, then 2 random remaining camp cards; incomplete samples retained',
                 excluded=source.get('excluded',[]),sourceSha256=file_hash(source_path),gainLibrarySha256=file_hash(gain_path),cards=cards)
    write_json(folder/'review_data.json',payload)
    style='''body{margin:0;background:#f3f5f8;color:#223047;font:15px/1.7 system-ui,"Microsoft YaHei",sans-serif}main{max-width:1200px;margin:auto;padding:28px}header,article{background:white;padding:28px;border-radius:14px;margin-bottom:24px;box-shadow:0 3px 18px #172b4d0a}h1{font-size:28px}h2{border-bottom:2px solid #e2e8f0;padding-bottom:12px}small{font-size:15px;color:#64748b}h3{font-size:18px;margin-top:25px}.key{color:#64748b}.description{font-size:17px;background:#f0f7ff;padding:18px;border-left:4px solid #3b82f6}.warning{background:#fff8e5;padding:10px 18px;border-radius:8px}.warning p{margin:5px 0}.scroll{overflow:auto}table{width:100%;border-collapse:collapse;font-size:13px}th,td{padding:9px;border:1px solid #dce3ed;text-align:left}th{background:#edf2f8}code{white-space:nowrap}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#f5f7fb;padding:16px;font-size:12px}details{margin:18px 0}summary{cursor:pointer;color:#245ab3}nav{display:grid;grid-template-columns:1fr 1fr;gap:7px}a{color:#245ab3;text-decoration:none}.toolbar{position:sticky;top:0;background:#e7eef9;padding:12px;z-index:2;display:flex;gap:10px;flex-wrap:wrap}input[type=search]{flex:1;min-width:180px;padding:10px}button{padding:9px 15px;border:0;border-radius:5px;background:#245ab3;color:white;cursor:pointer}.review{background:#f6f8fc;padding:15px;margin-top:20px}.choices{display:flex;gap:15px;flex-wrap:wrap}textarea{box-sizing:border-box;width:100%;height:90px;margin-top:15px;padding:10px}article{scroll-margin-top:80px}@media print{.toolbar,.review{display:none}article{break-before:page;box-shadow:none}body{background:white}main{padding:0}details{display:block}}'''
    script='''const fields=[...document.querySelectorAll('[data-review]')];
document.querySelector('#search').oninput=e=>{const q=e.target.value.toLowerCase();document.querySelectorAll('article').forEach(a=>a.hidden=!a.dataset.search.toLowerCase().includes(q))};
document.querySelector('#expand').onclick=()=>document.querySelectorAll('details').forEach(d=>d.open=true);
document.querySelector('#export').onclick=()=>{const values={};fields.forEach(f=>values[f.dataset.review]=f.type==='checkbox'?f.checked:f.value);const a=document.createElement('a');a.href=URL.createObjectURL(new Blob([JSON.stringify({source:'技能逐项审核',opinions:values},null,2)],{type:'application/json'}));a.download='技能输入审核意见.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000)};'''
    page=f'''<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>20 项技能描述与 V9 输入逐项审核</title><style>{style}</style></head><body><div class="toolbar"><input id="search" type="search" placeholder="搜索角色、技能名称或 Key"><button id="expand">展开全部配置</button><button id="export">下载审核意见</button></div><main><header><h1>20 项技能描述与 V9 输入逐项审核{' · 第二批' if args.round2 else ''}</h1>
<p>10 个不同角色各随机选 1 张技能卡；阵营技能共 10 张，覆盖暴击、大招、治疗、被动 4 类。不是 10 个不同阵营。保留随机抽到的不完整记录：{e('；'.join(c['name']+' '+str(c['pairedN'])+'/30' for c in cards if c['pairedN']!=30) or '无')}。</p>
<p>主随机种子 <code>{source["seed"]}</code>；阵营每类先随机抽至多 2 张，再用种子 <code>{source["extraCampSeed"]}</code> 从剩余卡补足 10 张。第二批排除第一批全部卡片。未按收益挑选，允许抽到同一技能簇的不同层级。采样只纳入已有实测记录的卡，不含无实测记录的阻塞项。</p>
<div class="warning"><b>请先区分“实测比例”和“正在使用的输入”：</b>数据库仍未发布，正式编码器会拒绝整库。本报告的 82 维是用于审核的编码预览，不是在线策略已接入的结果。描述展开和审核建议均不修改现有数据库。</div>
<p>本轮初审结合完整技能/Buff 引用、属性与伤害配置、带正负号的配对增量判断；手动确认优先。初审推断与已认证机制不同，未因数值偏低就直接删除 DOT。每项仍保留实测数据和配置供你审核。</p><h3>维度定义</h3><p>0–35 个人，36–71 全队；每组按总 DPS、物理、魔法、普攻、大招、被动、DOT、有效治疗、提供护甲排列，每项 4 维：<code>[绝对比例, 相对比例, 绝对有效, 相对有效]</code>。72–81 为质量与归属标记。0.5 表示 50%，没有 tanh 压缩。</p>
<p>绝对比例 = 本次指标增量 ÷ 无升级卡基础总 DPS；相对比例 = 本次指标增量 ÷ 已有全部前置技能簇的总 DPS。逐对计算后平均。个人和全队使用各自分母；名义治疗/名义护甲目前也除以总 DPS，并非自身指标增长率。缺失与明确屏蔽都编码为 0，但在表内分别注明原因。</p>
<p><b>本轮过滤：</b>个人描述且 TRI 无团队条件、团队总提升比例低于个人时，仅保留个人；团队受益描述且团队总提升比例不低于个人时，仅保留团队；不满足条件则保留未决状态。比较优先采用相对比例，缺失时用绝对比例。描述未提及且非负提升 ≤ 本侧相关指标最大正提升的 10% 时屏蔽；大耳刮子按人工白名单仅留总 DPS、物理、大招。所有卡的任一提升比例为负时，该侧该指标四维全部屏蔽；精准操作额外屏蔽零值。原始实测值仍在表中展示，不能据筛选后的正通道断言整卡没有负面代价。</p>
<p><b>本轮口径：</b>治疗使用名义治疗量（包含溢出），护甲使用应用前 FinalArmor 名义施加量，不使用实际补血、实际增甲或吸收伤害。本轮按相关性初审补取名义护甲日志；仍未恢复的名义护甲通道保持缺失，不用实际值代替。维数仍为 82，语义版本已升级为 V9，不能沿用旧 V8 模型。</p>
<p>展开后的文字保留主副槽、触发、目标、数值与持续时间；发现文案与配置可能不一致处，会在审核建议中指出。原始占位符描述与技能/Buff 全字段可展开核对。你的勾选和备注只存在当前页面，离开前请下载审核意见。</p><nav>{''.join(toc)}</nav></header>{''.join(sections)}<footer>来源哈希：{payload['sourceSha256']}<br>比例库哈希：{payload['gainLibrarySha256']}<br>数据快照：{e(str(release.relative_to(REPO)))}</footer></main><script>{script}</script></body></html>'''
    (folder/'report.html').write_text(page,encoding='utf-8')
    assert page.count('<article ')==20 and page.count('<tbody>')==60
    assert all(not re.search(r'\{[a-zA-Z]+',c['description']) for c in cards)
    print(json.dumps(dict(cards=len(cards),hero=len({c['ownerLabel'] for c in cards if c['owner']=='hero'}),report=str(folder/'report.html')),ensure_ascii=False))


if __name__=='__main__':main()
