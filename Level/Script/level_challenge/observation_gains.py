"""V8: paired incremental gains / root and predecessor total DPS; no baseline inputs."""
import math
from .observation_database import DatabaseEncoder, SCOPES
from .config import digest

METRICS = ('totalDps','physical','magic','attack','ultimate','passive','dot','nominalHeal','nominalArmor')
WIDTH = 2 * len(METRICS) * 4 + 10
VERSION = 'level_skill_gain_reference_v9'
NETWORK = 'minimal_events_gain_candidate_v9'
DATABASE_VERSION = 'skill_gain_reference_v4'


def gain_values(record, scope, metric):
    if record.get('inputMasks',{}).get(scope,{}).get(metric,{}).get('include') is False:
        return [0.] * 4
    review = record.get('metricRelevance', {}).get(metric, {})
    # Unknown relevance is missing evidence, not a measured zero gain.
    if review.get('include') is not True or not review.get('reason'):
        return [0.] * 4
    m = record.get('gainRatios', {}).get(scope, {}).get(metric)
    if m is None:
        return [0.] * 4
    values, valid = [], []
    for field in ('absolute','relative'):
        v = m.get(field)
        if v is None:
            values.append(0.); valid.append(0.)
        else:
            if isinstance(v, bool) or not isinstance(v, (int,float)) or not math.isfinite(v):
                raise ValueError('Invalid gain ratio')
            if m.get(field+'N') != record['pairedN']:
                raise ValueError('Incomplete paired gain denominator coverage')
            values.append(v); valid.append(1.)
    # Also enforce at the encoding boundary, even if an old record lacks masks.
    if any(v<0 for v in values):
        return [0.] * 4
    return values + valid


class GainEncoder(DatabaseEncoder):
    database_version, version, network = DATABASE_VERSION, VERSION, NETWORK
    metrics, width = METRICS, WIDTH

    def __init__(self, base, library, mode):
        if library.get('supportValuation')!='nominal_heal_and_preapplication_armor_v1':
            raise ValueError('Nominal support valuation required')
        super().__init__(base, library, mode)
        self.schema['skillDamageInput'].update(
            fields=['absoluteRatio','relativeRatio','absoluteValid','relativeValid'],
            ratioDefinition='increment_over_root_and_parent_total_dps_v1',
            normalization='identity_fraction',relevance='explicit_include_and_reason_required')
        self.schema['skillDamageInput']['inputPolicyVersion']=library.get('inputPolicyVersion','unfiltered')
        self.schema['fingerprint']=digest({k:v for k,v in self.schema.items() if k!='fingerprint'})

    def metric_vector(self, record):
        if record.get('ratioDefinition') != 'increment_over_root_and_parent_total_dps_v1':
            raise ValueError('Gain denominator definition mismatch')
        selected=record.get('inputPolicy',{}).get('selectedScope')
        return [v for scope in SCOPES for metric in METRICS
                for v in ([0.]*4 if (record['ownerKind']=='camp' and scope=='self')
                          or (selected in SCOPES and selected!=scope)
                          else gain_values(record,scope,metric))]

    def has_metrics(self, vector):
        return any(vector[2::4]) or any(vector[3::4])
