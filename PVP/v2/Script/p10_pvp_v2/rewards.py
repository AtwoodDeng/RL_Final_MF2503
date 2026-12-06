from .schemas import BattleExecutionError

class TerminalReward:
    @staticmethod
    def compute(result):
        if not result.valid: raise BattleExecutionError('Invalid result cannot become training reward')
        return float(result.raw['winTeam']==1)
