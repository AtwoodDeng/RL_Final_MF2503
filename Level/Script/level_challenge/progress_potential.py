"""Wave-progress potential. Single implementation for both observation and reward.

The encoder and the reward tracker must call this function rather than each
computing wave progress separately, so that "the critic can represent the
potential" is a structural property instead of something a test has to defend.

Measured on 1,160 real episodes (667501 x 500, 661301 x 500, 664111 x 160):
``totalWaves`` never changed inside an episode (constant 50 / 30 / 32) and the
largest observed ``waveIndex`` was 48 / 28 / 30. The runtime denominator is
therefore safe; if a future stage does vary it, the reward must abort instead
of silently producing a negative shaping term.
"""

EPS = 1e-6


def wave_process(progress):
    """Return ``(p, wave)`` for the current public snapshot.

    ``p = clamp(waveIndex / totalWaves, 0, 1 - EPS)``.
    Returns ``(None, None)`` when progress is not visible so that callers can
    fail closed; never falls back to ``0.0``, which would be indistinguishable
    from a real "wave 0 of N" state.
    """
    if not isinstance(progress, dict):
        return None, None
    wave = progress.get('waveIndex')
    total = progress.get('totalWaves')
    if type(wave) is not int or type(total) is not int or total <= 0 or wave < 0:
        return None, None
    return min(wave / float(total), 1.0 - EPS), wave