from Prepare.freeze_mechanism_schema import declare_converter_vocabulary


def test_unsampled_alias_branch_is_declared_without_replacing_observed_values():
    vocabulary = dict(nodeKinds={'SelectionIdentity'}, edgeKinds=set(), categories={})
    declare_converter_vocabulary(vocabulary)
    entry = vocabulary['categories']['selectionMembershipMode']
    entry['sources'].add('observed source')
    declare_converter_vocabulary(vocabulary)
    assert vocabulary['nodeKinds'] == {'SelectionIdentity', 'SelectionMembershipRule'}
    assert vocabulary['edgeKinds'] == {'matchesPickedSelection', 'matchesPickedSelectionInverse'}
    assert entry['kinds'] == {'SelectionMembershipRule'}
    assert entry['values'] == {'AnyOf'}
    assert 'observed source' in entry['sources']
