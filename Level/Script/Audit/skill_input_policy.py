"""Auditable scope and weak-channel masks. Raw measurements remain untouched."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import re

VERSION='description_scope_weak_channels_v4_pending_both'


def score(record,scope,metric):
    m=record['gainRatios'][scope][metric]
    return m['relative'] if m['relative'] is not None else m['absolute']


def apply_policy(record, text, configs, direct_text=None):
    scopes=('self','team');metrics=list(record['gainRatios']['self'])
    masks={s:{m:dict(include=True,reason='通过输入过滤') for m in metrics} for s in scopes}
    total={s:score(record,s,'totalDps') for s in scopes}
    beneficiary_text=direct_text if direct_text is not None else text
    # A team event in a condition is not a team recipient. Ancestor descriptions
    # are background, not evidence of what this upgrade changes.
    beneficiary_text=re.sub(r'友方[^，。；]*?(?:时|后|每次造成伤害)[，,]?', '', beneficiary_text)
    team_benefit=bool(re.search(r'全队|全体友方|友方全体|所有友方|全体的友方|友方单位的大招|友方角色的普通攻击|使目标获得|友方前排|友方.*(?:恢复|获得|提高|增加)',beneficiary_text))
    # Listening to a team event does not itself make a self buff a team benefit.
    team_condition=bool(re.search(r'\[TRI\]\{[^{}]*#(?:31|32|33)#',configs))
    own_benefit=bool(re.search(r'自身|自己|\{name\}|本角色|本人',beneficiary_text))
    personal=not team_benefit and (own_benefit or not team_condition)
    scope='unresolved'
    if record['ownerKind']=='camp':scope='team'
    elif all(v is not None for v in total.values()):
        if personal and total['team']<total['self']:scope='self'
        elif team_benefit and total['team']>=total['self']:scope='team'
    for s in scopes:
        if scope in scopes and s!=scope:
            for m in metrics:masks[s][m]=dict(include=False,reason=f'归属判定为 {scope}，此侧全部屏蔽')
    explicit={
        'totalDps':True,'physical':bool(re.search('物理|物伤',text)),
        'magic':bool(re.search('法术|魔法',text)), 'attack':'普通攻击' in text,
        'ultimate':bool(re.search('大招|终极',text)), 'passive':bool(re.search('被动|追击',text)),
        'dot':bool(re.search('流血|木马|中毒|持续伤害',text)),
        'nominalHeal':bool(re.search('治疗|恢复.*生命|回血',text)),
        'nominalArmor':bool(re.search('获得.*护甲|提供.*护甲|护甲.*提高',text))}
    for s in scopes:
        maximum=max([0.]+[score(record,s,m) for m in metrics if score(record,s,m) is not None and record['metricRelevance'].get(m,{}).get('include') is True])
        for m in metrics:
            value=score(record,s,m)
            if masks[s][m]['include'] and not explicit[m] and value is not None and 0<=value<=maximum*.1:
                masks[s][m]=dict(include=False,reason='描述未明确涉及，提升不超过本侧最大正提升的 10%',threshold=maximum*.1,score=value)
    if record['card']=='SEL4_bear_fin_r1':
        for s in scopes:
            for m in metrics:
                if m not in ('totalDps','physical','ultimate'):
                    masks[s][m]=dict(include=False,reason='用户明确指定仅保留总 DPS、物理、大招；不冒称均为低于 10%')
    if record['card']=='SEL4_nurse_pasv_I_r1':
        for s in scopes:
            for m in metrics:
                value=score(record,s,m)
                if value is not None and value<=0:
                    masks[s][m]=dict(include=False,reason='用户指定此卡的负收益及零收益通道屏蔽')
    for s in scopes:
        for m in metrics:
            ratios=record['gainRatios'][s][m]
            if any(ratios.get(field) is not None and ratios[field]<0 for field in ('absolute','relative')):
                masks[s][m]=dict(include=False,reason='全局规则：任一提升比例为负，该侧该指标的数值和有效位全部屏蔽')
    record['inputMasks']=masks
    record['inputPolicy']=dict(version=VERSION,selectedScope=scope,comparison=total,
        scopeReviewPending=scope=='unresolved',
        effectiveScopes=list(scopes) if scope=='unresolved' else [scope],
        scopeDisposition='归属待复核，暂按个人＋团队双侧处理' if scope=='unresolved' else '归属已初判',
        score='relative_ratio_else_absolute_ratio',teamBenefitText=team_benefit,teamTrigger=team_condition,
        personalBenefitText=own_benefit,beneficiaryDescription=beneficiary_text,
        threshold='unmentioned nonnegative gain <= 10% of max positive relevant gain in same scope')
    return record
