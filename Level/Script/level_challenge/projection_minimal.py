"""Lossy, explicit percent projection; errors never become host fallback decisions."""
import math
from . import normalization as n
from .schema_v3 import HEROES, VISIBILITY

class OutOfScope(ValueError):
    def __init__(self, reason, detail=''):
        self.reason = reason
        super().__init__(f'{reason}: {detail}')

SUPPORTED_PROPERTIES = set(n.UNIT_PROPERTIES) - {'Level','Star','MoveSpeed','AttackRange'} | {'HpMax'}

def finite(value):
    return n.number(value)

def attribute_level(value):
    level = finite(value)
    if level < 1 or level != int(level):
        raise ValueError('Invalid base hero level')
    return level * (1 + .4 * max(0, math.floor(level/10)-1))

def validate_public(data):
    s = data['semantic']
    if data['schemaVersion'] != 3 or s['version'] != 'level_public_v3' or s['visibilityVersion'] != VISIBILITY:
        raise ValueError('Invalid public V3 snapshot')
    if s['unsupported']:
        raise ValueError(f"Malformed/unsupported public state: {s['unsupported']}")
    n.enum(s['eventPhase'], n.PHASES)
    mask = data['mask']
    if not 1 <= len(mask) <= 3 or len(s['candidates']) != len(mask) or len(data['candidates']) != len(mask):
        raise ValueError('Candidate capacity/alignment error')
    for i,(m,c) in enumerate(zip(mask,data['candidates'])):
        n.boolean(m)
        if c['candidateIndex'] != i or n.boolean(c['selectable']) != m:
            raise ValueError('Candidate/mask mismatch')
    if not any(mask):
        raise ValueError('No legal action')
    slots = [u['slot'] for u in data['team']]
    if len(slots) != 6 or sorted(n.slots(slots)) != list(range(6)):
        raise ValueError('V3 requires six stable roster slots')
    for u in data['team']:
        if u['status'] != 'Valid' or u['unitId'] not in HEROES:
            raise ValueError('Missing/unknown hero')
        attribute_level(u['level'])
    # Validate all active effects before returning any scope rejection. A damaged
    # later option must not be hidden by an earlier legitimate fallback reason.
    for c,m in zip(s['candidates'],mask):
        if not m: continue
        for e in c['effects']:
            if e['status'] not in ('Valid','Unsupported'):
                raise ValueError('Malformed required effect')
            n.enum(e['kind'], n.KINDS)
            if e['kind'] == 'PropertyModify':
                n.enum(e['property'], n.PROPERTIES)
                if type(e['operation']) is not int: raise ValueError('Invalid property operation type')
                n.enum(e['operation'], list(range(6)))
                if e['status'] != 'Valid': raise ValueError('Invalid property modifier')
            if e['kind'] in ('SkillTemplate','SkillGrant') and (e['status']!='Valid' or not e['reference']):
                raise ValueError('Unresolved required skill')
            for key in ('level','value','duration'): finite(e[key])
            n.slots(e['targets'])
            n.enum(e['timing'], n.TIMINGS); n.enum(e['condition'], n.CONDITIONS)
            n.enum(e['scope'], n.SCOPES); n.enum(e['slot'], n.SLOTS)
            n.boolean(e['detailsVisible'])
            for value in e['parameters'].values(): finite(value)
    return s

def project_candidate(c):
    rarity = c['rarity']
    if rarity is None or finite(rarity) not in range(1,7):
        raise OutOfScope('missing_real_rarity')
    result = [0.] * 35 + [float(rarity)]
    signatures = {}
    for e in c['effects']:
        kind = e['kind']
        if kind == 'None': continue
        if kind == 'TicketGain' and e['value'] == 0: continue
        if kind in ('SkillTemplate','SkillGrant'):
            if e['status'] != 'Valid' or not e['reference']:
                raise ValueError('Unresolved skill cannot be projected as no effect')
            continue  # explicitly authorized omission, not a parser failure
        if kind != 'PropertyModify':
            raise OutOfScope('non_property_effect', kind)
        if e['status'] != 'Valid':
            raise ValueError('Invalid property modifier')
        if e['property'] not in SUPPORTED_PROPERTIES or e['scope'] != 'Roster':
            raise OutOfScope('unsupported_property',e['property'])
        if e['operation'] != 1:
            raise OutOfScope('non_percent_property',str(e['operation']))
        if e['timing'] != 'Immediate' or e['condition'] != 'Always' or not e['detailsVisible']:
            raise OutOfScope('incompatible_modifiers','conditional/deferred/hidden')
        signature = (e['level'],tuple(sorted(e['targets'])))
        p = e['property']
        if p in signatures and signatures[p] != signature:
            raise OutOfScope('incompatible_modifiers',p)
        signatures[p] = signature
        result[n.PROPERTIES.index(p)] += finite(e['value'])/1000.
    return result

def project_decision(data):
    s = validate_public(data)
    rows, failures = [], []
    for c,legal in zip(s['candidates'],data['mask']):
        if not legal:
            rows.append([0.]*36); continue
        try: rows.append(project_candidate(c))
        except OutOfScope as exc:
            failures.append(exc); rows.append(None)
    if s['eventPhase'] == 'ScoutDecision': failures.append(OutOfScope('scout_state'))
    if failures:
        error = failures[0]
        error.reasons = sorted({e.reason for e in failures})
        raise error
    return rows
