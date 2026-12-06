from dataclasses import dataclass
from itertools import combinations
import math
import numpy as np


@dataclass(frozen=True)
class SearchResult:
    slots: tuple
    predicted_win_rate: float
    evaluations: int
    iterations: int


def search_lineup(row_types, scorer, seed=0, width=32, iterations=5, max_evaluations=4096):
    """Evaluate only complete legal lineups; never call a battle simulator."""
    if len(row_types) != 12 or any(x not in (1, 2) for x in row_types):
        raise ValueError('Expected 12 row types in {1, 2}')
    if min(width, iterations, max_evaluations) <= 0:
        raise ValueError('Search budgets must be positive')
    pools = {kind: [i for i, value in enumerate(row_types) if value == kind] for kind in (1, 2)}
    if any(len(pool) < 3 for pool in pools.values()):
        raise ValueError('Need at least three candidates per row')
    rng = np.random.default_rng(seed)
    initial = set()
    target = min(width, max_evaluations)
    # Bounded generation even if the caller requests more initial points than possible.
    for _ in range(target*50):
        initial.add(tuple(int(x) for kind in (1,2) for x in rng.choice(pools[kind], 3, replace=False)))
        if len(initial) == target:
            break
    cache = {}

    def score(new):
        new = sorted(set(new)-cache.keys())[:max_evaluations-len(cache)]
        if not new:
            return
        values = list(scorer(new))
        if len(values) != len(new) or any(not math.isfinite(v) or not 0 <= v <= 1 for v in values):
            raise ValueError('Scorer must return one finite probability per lineup')
        cache.update(zip(new, map(float, values)))

    score(initial)
    beam = sorted(cache, key=lambda row: (-cache[row], row))[:width]
    completed = 0
    for _ in range(iterations):
        if len(cache) >= max_evaluations:
            break
        old_best = cache[beam[0]]
        neighbors = set()
        for lineup in beam:
            for slot in range(6):
                for candidate in pools[1 if slot < 3 else 2]:
                    if candidate not in lineup:
                        changed = list(lineup); changed[slot] = candidate
                        neighbors.add(tuple(changed))
            for offset in (0,3):
                for first, second in combinations(range(offset, offset+3), 2):
                    changed = list(lineup); changed[first], changed[second] = changed[second], changed[first]
                    neighbors.add(tuple(changed))
        score(neighbors)
        beam = sorted(cache, key=lambda row: (-cache[row], row))[:width]
        completed += 1
        if cache[beam[0]] <= old_best:
            break
    best = beam[0]
    return SearchResult(best, cache[best], len(cache), completed)


class SearchPolicy:
    """Compatible with PairedEvaluator; compute a complete lineup once per episode."""
    def __init__(self, model, catalog, device='cpu', seed=0, log_path=None, **budget):
        self.model, self.catalog, self.device, self.seed = model, catalog, device, seed
        self.budget, self.current = budget, None
        self.log_path = log_path

    def select_action(self, obs, mask, case=None, state=None):
        from .network import NeuralScorer
        if state is None or case is None:
            raise ValueError('SearchPolicy requires the draft case and state')
        if state.draft_step == 0:
            self.current = search_lineup([self.catalog.chase_type(h.hero_id) for h in case.candidates],
                                        NeuralScorer(self.model, obs, self.device), self.seed, **self.budget)
            if self.log_path is not None:
                import json
                from pathlib import Path
                from dataclasses import asdict
                path = Path(self.log_path)
                path.parent.mkdir(parents=True, exist_ok=True)
                with path.open('a', encoding='utf-8') as f:
                    f.write(json.dumps(dict(case_id=case.case_id, **asdict(self.current)))+'\n')
        if self.current is None:
            raise ValueError('SearchPolicy must start from step zero')
        action = self.current.slots[state.draft_step]
        if not mask[action]:
            raise ValueError('Search produced an illegal action')
        return action
