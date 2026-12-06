"""Account baselines that reject missing metadata instead of silently changing policy."""
import numpy as np


class MainRosterPolicy:
    def select_action(self, obs, mask, case, state):
        main = case.metadata.get('own_account', {}).get('main_hero_ids')
        if not isinstance(main, list) or len(main) != 6 or len(set(main)) != 6:
            raise ValueError('account_main requires six unique main_hero_ids')
        if not set(main).issubset({h.hero_id for h in case.candidates}):
            raise ValueError('Main roster is outside candidate pool')
        legal = [i for i in np.flatnonzero(mask) if case.candidates[i].hero_id in main]
        if not legal:
            raise ValueError('Main roster has no legal action for this slot')
        return min(legal, key=lambda i: case.candidates[i].hero_id)
