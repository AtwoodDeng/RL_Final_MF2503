from p10_pvp_rl.evaluation import PairedEvaluator,BestModelSelector
from p10_pvp_rl.baselines import RandomLegalPolicy,FixedTemplatePolicy
from p10_pvp_rl.schemas import EvaluationResult

def test_evaluation_and_best(env):
    result=PairedEvaluator().evaluate({'current':FixedTemplatePolicy(),'random':RandomLegalPolicy()},env.sampler.cases[:3],env)
    assert result.complete and result.summary['current']['valid']==3
    assert BestModelSelector.compare(result)
    result.summary['previous_best']={'win_rate':1}
    assert not BestModelSelector.compare(result)
    result.complete=False; assert not BestModelSelector.compare(result)

def test_split_leakage(context):
    from dataclasses import replace
    from p10_pvp_rl.cases import CaseDataset
    import pytest
    c=context[3].cases[0]
    with pytest.raises(ValueError): CaseDataset([c,replace(c,case_id='other',split='test',battle_seed=999)])

def test_training_seed_does_not_change_fixed_dataset(context):
    from dataclasses import replace
    from p10_pvp_rl.cases import CaseDataset
    cfg,cat,_,_=context
    a=CaseDataset.generate(replace(cfg,seed=11,dataset_seed=123),cat)
    b=CaseDataset.generate(replace(cfg,seed=55,dataset_seed=123),cat)
    assert [c.to_dict() for c in a.cases]==[c.to_dict() for c in b.cases]
    c=CaseDataset.generate(replace(cfg,seed=11,dataset_seed=124),cat)
    assert [v.to_dict() for v in a.cases]!=[v.to_dict() for v in c.cases]
