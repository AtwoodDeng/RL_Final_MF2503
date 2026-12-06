from concurrent.futures import ThreadPoolExecutor
import pytest
from level_challenge.run_budget import RunBudget, BudgetExceeded


def test_shared_atomic_and_persistent_limit(tmp_path):
    path = tmp_path/'budget.sqlite'
    limits = {'total':7, 'train':7, 'eval':4}
    budget = RunBudget(path, limits)
    def reserve(i):
        try:
            RunBudget(path, limits).reserve('train', {'i':i})
            return True
        except BudgetExceeded:
            return False
    with ThreadPoolExecutor(max_workers=8) as pool:
        assert sum(pool.map(reserve, range(30))) == 7
    assert RunBudget(path, limits).counts()['total'] == 7
    with pytest.raises(BudgetExceeded): budget.reserve('eval', {})
    with pytest.raises(ValueError): RunBudget(path, dict(limits, total=8))


def test_bucket_limit_does_not_steal_eval_reserve(tmp_path):
    budget = RunBudget(tmp_path/'b.sqlite', {'total':5, 'train':2, 'eval':3})
    for _ in range(2): budget.reserve('train', {})
    with pytest.raises(BudgetExceeded): budget.reserve('train', {})
    for _ in range(3): budget.reserve('eval', {})
    assert budget.counts() == {'total':5, 'train':2, 'eval':3}
