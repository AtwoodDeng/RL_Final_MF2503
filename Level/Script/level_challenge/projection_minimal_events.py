"""Public-only V4 projection. Missing quality is not a host-routing reason."""
import math
from . import normalization as n
from .schema_minimal_events import VERSION, VISIBILITY, KINDS
from .schema_v3 import HEROES, TARGET_TYPES
from .projection_minimal import attribute_level


def hot(value, values):
    n.enum(value, values)
    return [float(value == x) for x in values]


def scale(value):
    value=n.number(value)
    return math.copysign(math.log1p(abs(value)),value)


def rarity(value):
    if value is None:return [0.,0.]
    if type(value) is bool or n.number(value) not in range(1,7):raise ValueError('Invalid rarity')
    return [float(value)/6,1.]


def target(c):
    kind=n.enum(c['targetKind'],n.TARGETS);value=n.number(c['targetType'])
    if value != int(value):raise ValueError('Noninteger target category')
    key=f'{kind}:{int(value) if kind in ("Camp","Job") else 0}'
    return hot(c['directionType'],n.DIRECTIONS)+hot(key,TARGET_TYPES)


def histogram(values):
    if len(values)!=6 or any(type(v) is not int or v<0 for v in values):raise ValueError('Invalid reward rarity histogram')
    return [scale(v) for v in values]


def candidate_row(c, reward_rarities):
    return (hot(c['actionKind'],n.ACTIONS)+hot(c['category'],n.CATEGORIES)+target(c)+
            [float(i in n.slots(c['targets'])) for i in range(6)]+rarity(c['rarity'])+histogram(reward_rarities))


def effect_row(raw, registry):
    e=n.effect(raw)
    if e['kind'] not in KINDS:raise ValueError(f'Unregistered minimal effect: {e["kind"]}')
    if e['kind'] in ('SkillTemplate','SkillGrant') and not e['reference']:raise ValueError('Unresolved required skill')
    row=[1.]+hot(e['kind'],KINDS)
    for key,values in [('slot',n.SLOTS),('timing',n.TIMINGS),('condition',n.CONDITIONS),('scope',['Roster','TeamResource','Enemy'])]:
        row+=hot(e[key],values)
    targets=n.slots(e['targets'])
    # Global effects are not six copies of a unit bonus.
    row += [float(i in targets and e['scope']!='TeamResource') for i in range(6)]
    row += [float(e['detailsVisible']),scale(e['duration'])]
    if e['kind']=='PropertyModify':
        if not e['detailsVisible']:raise ValueError('Hidden property value')
        p=e['property'];unit=registry['units'][p]
        if type(raw['operation']) is not int or e['operation'] not in registry['operations']:raise ValueError('Unsupported operation')
        if e['level'] not in registry['levels']:raise ValueError('Unsupported calculation level')
        if e['scope']!=unit['scope']:raise ValueError('Property scope mismatch')
        # Team resource application ignores operation; retain operation tag but normalize its actual native delta.
        ratio=e['operation']==1 and e['scope']!='TeamResource'
        delta=e['value']/(1000 if ratio else unit['divisor'])
        row+=hot(p,n.PROPERTIES)+hot(e['operation'],[0,1])+hot(e['level'],[1,2])
        row += [0. if ratio else scale(delta),scale(delta) if ratio else 0.,0.]
    else:
        row += [0.]*(len(n.PROPERTIES)+4)+[0.,0.,scale(e['value'])]
    # Explicit presence, category and numeric channels, never skill keys/hashes.
    for key,values in n.CATEGORY_PARAMETERS.items():
        value=e['parameters'].get(key)
        row += [float(value is not None)]+([0.]*len(values) if value is None else hot(value,values))
    for key in n.NUMERIC_PARAMETERS:
        value=e['parameters'].get(key)
        if key=='rarity':row+=rarity(value)
        else:row += [scale(value) if value is not None else 0.,float(value is not None)]
    tags=e['parameters'].get('damageTags')
    row += [float(tags is not None)]+[float(bool(int(tags or 0)&(1<<i))) for i in range(n.TAG_BITS)]
    return row


def project(data, registry):
    s=data['semantic'];extra=data['minimalEvents']
    if data['schemaVersion']!=4 or s['version']!=VERSION or s['visibilityVersion']!=VISIBILITY:
        raise ValueError('Incompatible V4 public snapshot')
    if s['unsupported']:raise ValueError(f'Unsupported public snapshot: {s["unsupported"]}')
    if extra['version']!='minimal_typed_effects_v4' or extra['scoutFailureKeepsBanked'] is not True:
        raise ValueError('Scout settlement contract mismatch')
    phase=n.enum(s['eventPhase'],n.PHASES);ri=n.number(s['roundIndex']);rl=n.number(s['roundLimit'])
    if ri!=int(ri) or rl!=int(rl) or not 0<=ri<rl:raise ValueError('Invalid event round')
    risk=s['riskProbability']
    if phase=='ScoutDecision' and risk is None:raise ValueError('Missing public risk')
    if risk is not None and not 0<=n.number(risk)<=1:raise ValueError('Invalid risk probability')
    context=hot(phase,n.PHASES)+[scale(ri),1.,scale(rl),1.,n.number(risk) if risk is not None else 0.,float(risk is not None)]
    context+=target(s)+rarity(s['directionRarity'])+histogram(extra['bankedRewardRarities'])
    team=data['team'];slots=[u['slot'] for u in team]
    if len(team)!=6 or sorted(n.slots(slots))!=list(range(6)):raise ValueError('Six stable roster slots required')
    for u in team:
        if u['status']!='Valid' or u['unitId'] not in HEROES:raise ValueError('Unknown/missing hero')
        attribute_level(u['level'])
    masks=data['mask'];cards=s['candidates']
    if not 1<=len(masks)<=3 or len(cards)!=len(masks) or len(data['candidates'])!=len(masks) or len(extra['candidateRewardRarities'])!=len(cards):
        raise ValueError('Candidate capacity/alignment error')
    if not any(masks):raise ValueError('No legal action')
    expected={'StatChoice':{'ChooseCard'},'ComboDirection':{'ChooseDirection'},'ComboCard':{'ChooseCard'},
              'AdventureChoice':{'ChooseAdventure'},'ScoutDecision':{'StopScout','ContinueScout'}}[phase]
    candidates=[];effects=[]
    for i,(c,m) in enumerate(zip(cards,masks)):
        n.boolean(m);a=data['candidates'][i]
        if a['candidateIndex']!=i or n.boolean(a['selectable'])!=m:raise ValueError('Candidate mask mismatch')
        if c['actionKind'] not in expected:raise ValueError('Action/phase mismatch')
        candidates.append(candidate_row(c,extra['candidateRewardRarities'][i]))
        effects.append([effect_row(e,registry) for e in c['effects']])
    if phase=='ScoutDecision' and [c['actionKind'] for c in cards]!=['StopScout','ContinueScout']:
        raise ValueError('Scout action order mismatch')
    return dict(team=team,context=context,candidates=candidates,effects=effects,
                banked=[effect_row(e,registry) for e in s['banked']],mask=masks)
