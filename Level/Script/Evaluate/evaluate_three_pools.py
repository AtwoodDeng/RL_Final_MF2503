"""S21 pool validation and one-shot report evaluation; importing starts no battles.

A receipt directory belongs to one experiment. Receipts are never retried, even
on failure: a crash cannot prove that the held-out pool was not inspected.
"""
import copy
import json
import os
from pathlib import Path

from level_challenge.config import digest, file_hash


class ReportAlreadyConsumed(RuntimeError):
    """The experiment's report slot has already been reserved."""


def roster_identity(team):
    """Hero multiset, independent of aliases, placement, levels and stars."""
    units = team.get('playerUnits', [])
    active = [u for u in units if u.get('isEnabled', True)]
    if not active or any('unitId' not in u for u in active):
        raise ValueError('Every referenced team needs an active playerUnits roster')
    return tuple(sorted(str(u['unitId']) for u in active))


def _integer(value, name):
    if not isinstance(value, int) or isinstance(value, bool):
        raise ValueError(f'{name} must be an integer')
    return value


def case_identity(case, teams, stage_id):
    """Semantic identity, never the caller's caseId or teamId label."""
    stage = case.get('stageId', stage_id)
    if stage != stage_id:
        raise ValueError('Case stageId differs from manifest stageId')
    team = case.get('teamId')
    if team not in teams:
        raise ValueError(f'Unknown teamId: {team!r}')
    seed = _integer(case.get('seed'), 'seed')
    wave = _integer(case.get('waveSeed', seed), 'waveSeed')
    return stage, roster_identity(teams[team]), seed, wave


def validate_pool_manifest(manifest):
    """Validate train/select/report separation and return the input manifest.

    Train may repeat cases over sampling rounds. Select uses training rosters
    with new seeds; report uses new rosters and seeds. Both RNG seed channels
    are checked across pools, including cross-channel reuse. IDs are labels,
    so relabeling a team or case cannot hide overlap.
    """
    if not isinstance(manifest, dict):
        raise ValueError('Manifest must be an object')
    stage = _integer(manifest.get('stageId'), 'stageId')
    if stage <= 0:
        raise ValueError('stageId must be positive')
    teams = manifest.get('teams')
    if not isinstance(teams, dict) or not teams:
        raise ValueError('Manifest needs teams')
    identities, rosters, seeds = {}, {}, {}
    for pool in ('train', 'select', 'report'):
        cases = manifest.get(pool)
        if not isinstance(cases, list) or not cases:
            raise ValueError(f'{pool} must be a nonempty case list')
        identities[pool], rosters[pool], seeds[pool] = set(), set(), set()
        labels = set()
        for case in cases:
            if not isinstance(case, dict):
                raise ValueError(f'{pool} case must be an object')
            identity = case_identity(case, teams, stage)
            if pool != 'train' and identity in identities[pool]:
                raise ValueError(f'Duplicate {pool} case identity')
            label = case.get('caseId')
            if pool != 'train' and label is not None:
                if not isinstance(label, str) or not label or label in labels:
                    raise ValueError(f'Duplicate or invalid {pool} caseId')
                labels.add(label)
            identities[pool].add(identity)
            rosters[pool].add(identity[1])
            seeds[pool].update(identity[2:])
    if not rosters['select'] <= rosters['train']:
        raise ValueError('Select rosters must be drawn from train')
    for left, right in (('train', 'select'), ('train', 'report'), ('select', 'report')):
        if identities[left] & identities[right]:
            raise ValueError(f'{left}/{right} case identities overlap')
        if seeds[left] & seeds[right]:
            raise ValueError(f'{left}/{right} seeds overlap')
    if rosters['report'] & (rosters['train'] | rosters['select']):
        raise ValueError('Report rosters overlap train/select')
    # Reject non-JSON and non-finite content before it can become a receipt.
    json.dumps(manifest, allow_nan=False)
    return manifest


def _persist(stream, receipt):
    stream.seek(0)
    json.dump(receipt, stream, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False)
    stream.truncate()
    stream.flush()
    os.fsync(stream.fileno())


def evaluate_report_once(receipt_dir, manifest, arm, init_seed, checkpoint, evaluator):
    """Reserve, evaluate and persist one report for (stage, arm, init_seed).

    ``evaluator`` is a zero-argument callable returning JSON-serializable rows.
    It must use the supplied frozen manifest/checkpoint. Full manifest content
    and checkpoint SHA-256 are recorded before invocation and rechecked after.
    Exclusive file creation provides cross-process/thread exclusion. Existing,
    failed, running and even truncated receipts all reject subsequent calls.
    This guarantees at-most-once invocation, not successful delivery after a
    process crash; a crash permanently consumes the slot. Keep this directory
    for the entire experiment and do not delete receipts to retry a report.
    """
    frozen = copy.deepcopy(manifest)
    validate_pool_manifest(frozen)
    if not isinstance(arm, str) or not arm:
        raise ValueError('arm must be nonempty')
    _integer(init_seed, 'init_seed')
    if not callable(evaluator):
        raise ValueError('evaluator must be callable')
    checkpoint = Path(checkpoint).resolve(strict=True)
    identity = dict(stageId=frozen['stageId'], arm=arm, initSeed=init_seed)
    receipt = dict(version=1, **identity, status='running', manifest=frozen,
                   manifestSha256=digest(frozen),
                   checkpoint=dict(path=str(checkpoint), sha256=file_hash(checkpoint)))
    directory = Path(receipt_dir)
    directory.mkdir(parents=True, exist_ok=True)
    path = directory / (digest(identity) + '.json')
    try:
        stream = path.open('x', encoding='utf-8')
    except FileExistsError as exc:
        raise ReportAlreadyConsumed(f'Report already consumed: {path}') from exc
    with stream:
        _persist(stream, receipt)
        try:
            if digest(manifest) != receipt['manifestSha256'] or file_hash(checkpoint) != receipt['checkpoint']['sha256']:
                raise ValueError('Frozen manifest or checkpoint changed before evaluation')
            rows = evaluator()
            if digest(manifest) != receipt['manifestSha256'] or file_hash(checkpoint) != receipt['checkpoint']['sha256']:
                raise ValueError('Frozen manifest or checkpoint changed during evaluation')
            # Validate before updating status, including generators/nonfinite rows.
            json.dumps(rows, allow_nan=False)
            receipt.update(status='completed', rows=rows, rowsSha256=digest(rows))
            _persist(stream, receipt)
            return rows
        except BaseException as exc:
            receipt.pop('rows', None)
            receipt.pop('rowsSha256', None)
            receipt.update(status='failed', error=f'{type(exc).__name__}: {exc}')
            _persist(stream, receipt)
            raise
