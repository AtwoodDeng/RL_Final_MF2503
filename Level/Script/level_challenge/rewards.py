class IncompleteEpisode(RuntimeError):
    pass

def terminal_reward(message):
    summary = message["data"]["summary"]
    if summary.get("timedOut") or not summary.get("completed") or summary.get("errors"):
        raise IncompleteEpisode(f"Not a game terminal: {summary.get('exitReason')}")
    if summary.get("winTeam") not in (1, 2):
        raise IncompleteEpisode("Missing winner")
    return float(summary["winTeam"] == 1)
