from dataclasses import replace
import copy
import numpy as np
from p10_pvp_rl.schemas import DraftState,EquipmentSpec
from p10_pvp_rl.observation import SlimObservationEncoder

def test_shape_and_unselected_changes(context):
    _,_,vocab,ds=context; case=copy.deepcopy(ds.cases[0]); encoder=SlimObservationEncoder(vocab)
    a=encoder.encode(DraftState(case)); assert sum(x.size for x in a.values())==205
    assert encoder.observation_space().contains(a)
    case.candidates[5]=replace(case.candidates[5],level=40)
    b=encoder.encode(DraftState(case)); assert not np.array_equal(a['candidate_numeric'],b['candidate_numeric'])
    case.candidates[5]=replace(case.candidates[5],equipment=(EquipmentSpec(101,20),*case.candidates[5].equipment[1:]))
    c=encoder.encode(DraftState(case)); assert c['candidate_numeric'][5,2]!=b['candidate_numeric'][5,2]

def test_unknown_hero_rejected(context):
    import pytest
    _,_,vocab,ds=context; case=copy.deepcopy(ds.cases[0]); case.candidates[0]=replace(case.candidates[0],hero_id=999)
    with pytest.raises(KeyError): SlimObservationEncoder(vocab).encode(DraftState(case))
