# PVP RL 训练结果

> 生成时间：2026-11-27 16:22

运行目录：D:\Unity\Silence\game_p10\game_p10\Research\PVP\results\_local\20261127_162120_account_early10\raw\training

```json
{
  "status": "complete",
  "updates": 10,
  "seconds": 83.03200000000652,
  "latest": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\results\\_local\\20261127_162120_account_early10\\raw\\training\\checkpoints\\update_000010_1795767754434897300",
  "best": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\results\\_local\\20261127_162120_account_early10\\raw\\training\\checkpoints\\update_000005_1795767731849497200",
  "evaluation": {
    "current": {
      "valid": 64,
      "wins": 27.0,
      "win_rate": 0.421875,
      "ci95": [
        0.3086959366145158,
        0.5439018794747275
      ],
      "expected": 64
    },
    "random": {
      "valid": 64,
      "wins": 13.0,
      "win_rate": 0.203125,
      "ci95": [
        0.12273302562695812,
        0.3171386755121659
      ],
      "expected": 64,
      "paired_current_gain": 18,
      "paired_current_loss": 4
    },
    "fixed_template": {
      "valid": 64,
      "wins": 23.0,
      "win_rate": 0.359375,
      "ci95": [
        0.2528823053221461,
        0.48179376363849163
      ],
      "expected": 64,
      "paired_current_gain": 12,
      "paired_current_loss": 8
    },
    "previous_best": {
      "valid": 64,
      "wins": 28.0,
      "win_rate": 0.4375,
      "ci95": [
        0.32293817065427327,
        0.5591400822171212
      ],
      "expected": 64,
      "paired_current_gain": 8,
      "paired_current_loss": 9
    }
  },
  "evaluation_complete": true
}
```

本次使用独立对手阵容划分；尚未完成 Unity 保真对拍。微小胜率变化不视为显著提升。
