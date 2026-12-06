import math
import pytest
from level_challenge.skill_references import CHANNELS, WIDTH, channel_values, reference_vector, build_references
from level_challenge.config import write_json


def test_missing_zero_negative_and_paired_percentage():
    assert channel_values(None) == [0.] * 6
    zero = channel_values(dict(before=0., delta=3., gainPct=None))
    assert zero[3:] == [1, 1, 0]
    assert zero[1] > 0 and zero[2] == 0
    negative = channel_values(dict(before=10., delta=-3., gainPct=-25.))
    assert negative[1] < 0 and negative[2] == pytest.approx(math.tanh(-.25))
    with pytest.raises(ValueError):
        channel_values(dict(before=1, delta=float('nan'), gainPct=None))


def test_80_values_mask_unknown_axes_and_require_explicit_compatibility():
    record = dict(pairedN=10, channels={'totalSelfDps': dict(before=10, delta=2, gainPct=20)})
    assert WIDTH == 80
    assert reference_vector(record) == [0.] * WIDTH
    vector = reference_vector(record, compatible=True)
    assert len(vector) == WIDTH
    assert vector[6:72] == [0.] * 66
    assert vector[3:6] == [1, 1, 1]


def fixture(tmp_path):
    cfg = tmp_path/'runs/r/config'
    write_json(cfg/'job.json', {'units': []})
    write_json(cfg/'manifest.json', dict(prepared='2026-12-03T23:00:00+08:00', tables={'x': 'hash'},
        harness_sha256='hash', jobs=[dict(name='job', lineup=0, card='card', hero='green', allies=[])]))
    # Export requires actual evidence for ten distinct lineups.
    manifest = __import__('json').loads((cfg/'manifest.json').read_text())
    manifest['jobs'] = [dict(manifest['jobs'][0], lineup=i, name=f'job{i}') for i in range(10)]
    for i in range(10): write_json(cfg/f'job{i}.json', {'units': [], 'seed': i})
    write_json(cfg/'manifest.json', manifest)
    row = dict(card='card', name='name', status='fresh_10_lineups', paired=10, run='r',
        natural=dict(n=10, parent='base', configuration={}, metrics={'selfDps': dict(before=10, delta=2, gainPct=20)}))
    write_json(tmp_path/'latest.json', [row])
    return tmp_path/'latest.json', tmp_path/'runs', row


def test_export_freshness_partial_exclusion_and_traceability(tmp_path):
    latest, runs, row = fixture(tmp_path)
    output = build_references(latest, runs, '2026-12-04')
    assert len(output['records']) == 1 and not output['trainingReady']
    assert output['records'][0]['channels']['physical'] is None
    assert output['records'][0]['sourceManifestSha256']
    assert output == build_references(latest, runs, '2026-12-04')
    assert not build_references(latest, runs, '2026-12-18')['records']
    row['status'] = 'fresh_partial_not_prior_ready'
    write_json(latest, [row])
    assert not build_references(latest, runs, '2026-12-04')['records']
