import copy
import pytest
from Verify.verify_wide_table_runtime import compare


def fixture():
    items = [dict(id=id_, workbook='test.xlsx', sheet='Player', key=key, rowId=str(i),
                  field='field', observedSourceValue=value, expectedValue=value)
             for i, (id_, key, value) in enumerate([
                 ('T01', 'baseball', '[PMO]{15#3#200}'), ('T02', 'wither', 4),
                 ('T03', 'blue', '[DMO]{3#360|3#1#1024#240#0}')])]
    probe = dict(version='wide_table_runtime_probe_v1', parameter1024='TargetBadEffectKindCountGE2')
    for item in items:
        probe[item['key']] = dict(key=item['key'], rowCount=1, id=item['rowId'],
                                 tableValue=item['expectedValue'], coreValue=item['expectedValue'], isBad=True)
    return dict(items=items), probe


def test_runtime_must_match_source_and_parsed_core():
    plan, probe = fixture()
    assert all(x['status'] == 'PASS' for x in compare(plan, probe))
    for field, value in [('coreValue', '[PMO]{5#3#200}'), ('tableValue', None), ('id', 'wrong'), ('rowCount', 2)]:
        bad = copy.deepcopy(probe)
        bad['baseball'][field] = value
        assert compare(plan, bad)[0]['status'] == 'MISMATCH'


def test_buff_flag_and_parameter_name_are_required():
    plan, probe = fixture()
    probe['wither']['isBad'] = False
    probe['parameter1024'] = None
    result = compare(plan, probe)
    assert [x['status'] for x in result] == ['PASS', 'MISMATCH', 'MISMATCH']


def test_plan_order_does_not_change_identity_and_missing_or_extra_rows_fail():
    plan, probe = fixture()
    plan['items'].reverse()
    assert all(x['status'] == 'PASS' for x in compare(plan, probe))
    for items in [plan['items'][:2], plan['items'] + [plan['items'][0]],
                  [plan['items'][0]] * 3]:
        with pytest.raises(ValueError, match='exactly one'):
            compare(dict(items=items), probe)
