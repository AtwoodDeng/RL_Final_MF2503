"""Pure S21 pool/receipt tests: no model, bridge or battle execution."""
import copy
import json
from concurrent.futures import ThreadPoolExecutor
from threading import Barrier, Event

import pytest

from Evaluate.evaluate_three_pools import (ReportAlreadyConsumed, evaluate_report_once,
                                           validate_pool_manifest)


@pytest.fixture
def manifest():
    return dict(stageId=667301, teams={
        'train': {'playerUnits': [{'unitId': '1'}, {'unitId': '2'}]},
        'new': {'playerUnits': [{'unitId': '3'}, {'unitId': '4'}]},
    }, train=[dict(teamId='train', seed=11, waveSeed=12)],
       select=[dict(caseId='s', teamId='train', seed=21, waveSeed=22)],
       report=[dict(caseId='r', teamId='new', seed=31, waveSeed=32)])


@pytest.fixture
def checkpoint(tmp_path):
    path = tmp_path / 'model.zip'
    path.write_bytes(b'frozen model')
    return path


def test_select_shares_train_rosters_and_train_can_repeat(manifest):
    manifest['train'].append(dict(manifest['train'][0], round=2))
    assert validate_pool_manifest(manifest) is manifest


@pytest.mark.parametrize('left,right', [('train', 'select'), ('train', 'report'), ('select', 'report')])
def test_reject_seed_overlap_even_cross_channel(manifest, left, right):
    manifest[right][0]['waveSeed'] = manifest[left][0]['seed']
    with pytest.raises(ValueError, match='seeds overlap'):
        validate_pool_manifest(manifest)


def test_relabeling_roster_does_not_hide_report_overlap(manifest):
    manifest['teams']['new']['playerUnits'] = [dict(unitId=2, level=50), dict(unitId=1, star=5)]
    with pytest.raises(ValueError, match='Report rosters'):
        validate_pool_manifest(manifest)


def test_select_must_use_training_rosters(manifest):
    manifest['select'][0]['teamId'] = 'new'
    with pytest.raises(ValueError, match='Select rosters'):
        validate_pool_manifest(manifest)


@pytest.mark.parametrize('pool', ['select', 'report'])
def test_relabeling_case_does_not_hide_duplicates(manifest, pool):
    alias = 'alias'
    manifest['teams'][alias] = copy.deepcopy(manifest['teams'][manifest[pool][0]['teamId']])
    manifest[pool].append(dict(manifest[pool][0], teamId=alias, caseId='renamed'))
    with pytest.raises(ValueError, match='case identity'):
        validate_pool_manifest(manifest)


@pytest.mark.parametrize('change', ['empty', 'unknown', 'stage', 'seed'])
def test_bad_cases_rejected(manifest, change):
    if change == 'empty':
        manifest['report'] = []
    elif change == 'unknown':
        manifest['report'][0]['teamId'] = 'missing'
    elif change == 'stage':
        manifest['report'][0]['stageId'] = 1
    else:
        manifest['report'][0]['seed'] = True
    with pytest.raises(ValueError):
        validate_pool_manifest(manifest)


def test_receipt_freezes_manifest_and_checkpoint(tmp_path, manifest, checkpoint):
    directory = tmp_path / 'receipts'
    rows = [{'caseId': 'r', 'winFlag': True}]
    assert evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, lambda: rows) == rows
    receipt = json.loads(next(directory.glob('*.json')).read_text())
    assert receipt['status'] == 'completed'
    assert receipt['manifest'] == manifest
    assert receipt['checkpoint']['path'] == str(checkpoint.resolve())
    assert len(receipt['checkpoint']['sha256']) == 64
    assert receipt['rows'] == rows
    checkpoint.write_bytes(b'another checkpoint')
    with pytest.raises(ReportAlreadyConsumed):
        evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, lambda: pytest.fail('rerun'))
    # Separate arms are independent slots, not a global checkpoint lock.
    evaluate_report_once(directory, manifest, 'C1', 7, checkpoint, lambda: rows)


def test_failure_consumes_slot(tmp_path, manifest, checkpoint):
    def fail():
        raise RuntimeError('evaluation failed')
    directory = tmp_path / 'receipts'
    with pytest.raises(RuntimeError, match='evaluation failed'):
        evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, fail)
    assert json.loads(next(directory.glob('*.json')).read_text())['status'] == 'failed'
    with pytest.raises(ReportAlreadyConsumed):
        evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, lambda: [])


@pytest.mark.parametrize('target', ['manifest', 'checkpoint'])
def test_mutation_detected_and_consumes_slot(tmp_path, manifest, checkpoint, target):
    def mutate():
        if target == 'manifest':
            manifest['report'][0]['seed'] = 999
        else:
            checkpoint.write_bytes(b'changed')
        return []
    directory = tmp_path / 'receipts'
    with pytest.raises(ValueError, match='changed during evaluation'):
        evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, mutate)
    receipt = json.loads(next(directory.glob('*.json')).read_text())
    assert receipt['status'] == 'failed'
    assert receipt['manifest']['report'][0]['seed'] == 31
    with pytest.raises(ReportAlreadyConsumed):
        evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, lambda: [])


def test_concurrent_reservations_invoke_evaluator_once(tmp_path, manifest, checkpoint):
    barrier = Barrier(8)
    release = Event()
    calls = []
    def evaluate():
        calls.append(1)
        assert release.wait(5)
        return [{'winFlag': True}]
    def compete():
        barrier.wait(timeout=5)
        try:
            return evaluate_report_once(tmp_path / 'receipts', manifest, 'C0', 7, checkpoint, evaluate)
        except ReportAlreadyConsumed:
            release.set()
            return 'rejected'
    with ThreadPoolExecutor(max_workers=8) as executor:
        results = list(executor.map(lambda _: compete(), range(8)))
    assert calls == [1]
    assert results.count('rejected') == 7


def test_truncated_receipt_is_not_retried(tmp_path, manifest, checkpoint):
    directory = tmp_path / 'receipts'
    evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, lambda: [])
    next(directory.glob('*.json')).write_text('')
    with pytest.raises(ReportAlreadyConsumed):
        evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, lambda: pytest.fail('rerun'))


def test_invalid_manifest_does_not_reserve(tmp_path, manifest, checkpoint):
    manifest['report'] = []
    directory = tmp_path / 'receipts'
    with pytest.raises(ValueError):
        evaluate_report_once(directory, manifest, 'C0', 7, checkpoint, lambda: [])
    assert not directory.exists()
