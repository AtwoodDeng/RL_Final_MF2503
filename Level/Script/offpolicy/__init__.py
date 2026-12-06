"""Level-native off-policy agents (Masked Double DQN / QR-DQN).

Deliberately separate from ``level_challenge``: this package may only *read*
the encoder, bridge, router, reward and records modules, never the PPO policy,
environment or trainer. ``tests/test_isolation.py`` enforces that mechanically.

No SB3, no PVP code, no new third-party dependency.
"""

ALGO_VERSIONS = {
    'double_dqn': 'level_double_dqn_v1',
    'qr_dqn': 'level_qr_dqn_v1',
}
