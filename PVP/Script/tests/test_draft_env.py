import numpy as np
import pytest
from p10_pvp_rl.schemas import InvalidDraftAction

def test_six_legal_steps(env):
    env.reset(); counts=[]
    for step in range(6):
        mask=env.action_masks(); counts.append(int(mask.sum()))
        obs,r,done,truncated,info=env.step(int(np.flatnonzero(mask)[0]))
        assert done==(step==5); assert not truncated; assert r==(1. if done else 0.)
    assert counts==[6,5,4,6,5,4]; assert not env.action_masks().any()
    with pytest.raises(InvalidDraftAction): env.step(0)

def test_illegal_action_does_not_advance(env):
    env.reset()
    with pytest.raises(InvalidDraftAction): env.step(7)
    assert env.state.draft_step==0
    env.step(0)
    with pytest.raises(InvalidDraftAction): env.step(0)

def test_restore_pending_case(env):
    env.reset(); env.step(0); state=env.get_state(); obs=env.encoder.encode(env.state)
    env.reset(); restored=env.set_state(state)
    for k in obs: assert np.array_equal(obs[k],restored[k])

def test_compact_trajectory_retains_results_and_deduplicates_inputs(env,tmp_path):
    import json
    from dataclasses import replace
    from p10_pvp_rl.schemas import digest
    env.trajectory_path=tmp_path/'trajectories/worker_0.jsonl'
    case=env.sampler.cases[0]
    # Repeated input plus a different input with the same public identifier.
    for c in [case,case,replace(case,battle_seed=case.battle_seed+1)]:
        env.reset(options={'case':c})
        for _ in range(6):env.step(int(np.flatnonzero(env.action_masks())[0]))
    episodes=[json.loads(x) for x in env.trajectory_path.read_text().splitlines()]
    cases=[json.loads(x) for x in (tmp_path/'trajectory_cases/worker_0.jsonl').read_text().splitlines()]
    assert len(episodes)==3 and len(cases)==2
    lookup={x['case_key']:x['case'] for x in cases}
    assert episodes[0]['case_key']==episodes[1]['case_key']!=episodes[2]['case_key']
    for e in episodes:
        assert 'case' not in e and e['battle_result']['winTeam']==1 and e['reward']==1
        assert digest(lookup[e['case_key']])==e['case_key']
