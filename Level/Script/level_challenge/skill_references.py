"""Offline benchmark references, deliberately separate from online value predictions.

Only the measured subject's total DPS is currently attributable. Unmeasured
damage axes and received armor are never substituted for source-attributed data.
"""
import argparse
import math
from datetime import date
from pathlib import Path
from .config import REPO, digest, file_hash, read_json, write_json

VERSION = 'skill_benchmark_reference_v1'
CHANNELS = ('totalSelfDps', 'physical', 'magic', 'holy', 'otherType',
            'attack', 'ultimate', 'passive', 'dot', 'otherSource', 'effectiveHeal', 'armorGiven')
QUALITY = ('logPairedN', 'uncertainty', 'uncertaintyValid', 'sceneMatch',
           'prerequisiteMatch', 'affectedFraction', 'measured', 'predicted')
WIDTH = 6 * len(CHANNELS) + len(QUALITY)


def channel_values(metric):
    if metric is None:
        return [0.] * 6
    baseline, delta, percent = metric['before'], metric['delta'], metric.get('gainPct')
    if any(isinstance(x, bool) or not isinstance(x, (int, float)) or not math.isfinite(x) for x in (baseline, delta)):
        raise ValueError('Nonfinite or invalid reference metric')
    if baseline < 0:
        raise ValueError('Negative damage baseline')
    relative_valid = baseline > 0 and percent is not None
    if relative_valid and (isinstance(percent, bool) or not isinstance(percent, (int, float)) or not math.isfinite(percent)):
        raise ValueError('Nonfinite or invalid relative gain')
    signed_log = lambda x: math.copysign(math.log1p(abs(x)), x)
    # Fixed units: 1 DPS; percentage is paired mean, not ratio of mean DPS.
    return [signed_log(baseline), signed_log(delta),
            math.tanh(percent / 100.) if relative_valid else 0., 1., 1., float(relative_valid)]


def reference_vector(record, *, compatible=False):
    """Caller must verify data/runtime/context/prerequisites before setting compatible.

    Exported benchmark eligibility alone is NOT compatibility with a live team.
    This function intentionally defaults to fully masked.
    """
    if not compatible or record is None:
        return [0.] * WIDTH
    values = []
    for channel in CHANNELS:
        values.extend(channel_values(record['channels'].get(channel)))
    # No CI estimate or source-to-live affected-count evidence in current exports.
    values.extend([math.log1p(record['pairedN']), 0., 0., 1., 1., 0., 1., 0.])
    return values


def build_references(latest, run_root, as_of):
    latest, run_root = Path(latest), Path(run_root)
    rows = read_json(latest)
    accepted, rejected, seen = [], [], set()
    for row in rows:
        card = row['card']
        if card in seen:
            raise ValueError(f'Duplicate card: {card}')
        seen.add(card)
        natural = row['natural']
        if row['status'] != 'fresh_10_lineups' or row['paired'] < 10 or natural['n'] != row['paired']:
            rejected.append(dict(card=card, reason='incomplete_paired_lineups'))
            continue
        # Run identifiers are single path components, never arbitrary source paths.
        run = row['run']
        if Path(run).name != run or '/' in run or '\\' in run or run in ('.', '..'):
            raise ValueError('Invalid evidence run identifier')
        manifest_path = run_root / run / 'config/manifest.json'
        manifest = read_json(manifest_path)
        age = (date.fromisoformat(as_of) - date.fromisoformat(manifest['prepared'][:10])).days
        if not 0 <= age <= 14:
            rejected.append(dict(card=card, reason='outside_14_day_window'))
            continue
        jobs = [job for job in manifest['jobs'] if job['card'] == card]
        if len({j['lineup'] for j in jobs}) != natural['n']:
            raise ValueError(f'Paired lineup metadata mismatch: {card}')
        contexts = []
        subjects = []
        for job in jobs:
            # Resolve within the archived run, independently of absolute historical paths.
            cfg_path = manifest_path.parent / (job['name'] + '.json')
            cfg = read_json(cfg_path)
            units = cfg.get('playerUnits', [])
            if units:
                subject = {k: units[0][k] for k in ('unitId', 'level', 'star')}
                subjects.append(subject)
            contexts.append(dict(lineup=job['lineup'], hero=job['hero'], allies=job['allies'],
                                 configSha256=file_hash(cfg_path),
                                 roster=[{k:u.get(k) for k in ('unitId','level','star','posRow','posIndex')} for u in units]))
        if subjects and any(s != subjects[0] for s in subjects):
            raise ValueError('Reference mixes subject levels/stars')
        channels = {channel: None for channel in CHANNELS}
        channels['totalSelfDps'] = natural['metrics']['selfDps']
        channel_values(channels['totalSelfDps'])
        record = dict(card=card, name=row['name'], parent=natural['parent'], pairedN=natural['n'],
                      scenario='natural', measuredAt=manifest['prepared'], channels=channels,
                      sourceRun=run, sourceManifestSha256=file_hash(manifest_path),
                      dataFingerprint=digest(manifest['tables']), harnessSha256=manifest['harness_sha256'],
                      runtimeClosureVerified=False, contexts=contexts,
                      subject=subjects[0] if subjects else None,
                      contextFingerprint=digest(contexts),
                      configuration=natural['configuration'],
                      onlineCompatibility='not_verified')
        accepted.append(record)
    payload = dict(version=VERSION, asOf=as_of, sourceSha256=file_hash(latest),
                   channels=list(CHANNELS), qualityFields=list(QUALITY), width=WIDTH,
                   normalization='signed_log1p_DPS_unit1__tanh_paired_fraction_v1',
                   trainingReady=False, records=accepted, rejected=rejected,
                   limitations=['totalSelfDps is subject DPS, not team DPS',
                                'No verified type/source damage split; missing channels are masked',
                                'Received armor is not source-attributed armorGiven',
                                'Requires runtime closure and live context/prerequisite matching before online use'])
    payload['fingerprint'] = digest(payload)
    return payload


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--latest', type=Path, default=REPO/'Docs/Analysis/Skill/Latest/hero_card_results.json')
    parser.add_argument('--runs', type=Path, default=REPO/'out/BattleLab/skill_gain/results/_local')
    parser.add_argument('--as-of', required=True, help='Explicit YYYY-MM-DD for reproducible freshness checks')
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    result = build_references(args.latest, args.runs, args.as_of)
    write_json(args.output, result)
    print(f"references={len(result['records'])} rejected={len(result['rejected'])} width={WIDTH} trainingReady=False")


if __name__ == '__main__':
    main()
