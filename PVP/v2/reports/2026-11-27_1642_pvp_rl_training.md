# PVP RL 训练结果

> 生成时间：2026-11-27 16:42

运行目录：D:\Unity\Silence\game_p10\game_p10\Research\PVP\v2\results\_local\20261127_164052_stats_pca8_v2_early10\raw\training

```json
{
  "status": "complete",
  "updates": 10,
  "seconds": 99.46799999999348,
  "latest": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\v2\\results\\_local\\20261127_164052_stats_pca8_v2_early10\\raw\\training\\checkpoints\\update_000010_1795768971313117200",
  "best": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\v2\\results\\_local\\20261127_164052_stats_pca8_v2_early10\\raw\\training\\checkpoints\\update_000005_1795768948041926100",
  "evaluation": {
    "current": {
      "valid": 64,
      "wins": 41.0,
      "win_rate": 0.640625,
      "ci95": [
        0.5182062363615084,
        0.7471176946778538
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
      "paired_current_gain": 28,
      "paired_current_loss": 0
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
      "paired_current_gain": 21,
      "paired_current_loss": 3
    },
    "previous_best": {
      "valid": 64,
      "wins": 43.0,
      "win_rate": 0.671875,
      "ci95": [
        0.5499887622745426,
        0.7742960423291224
      ],
      "expected": 64,
      "paired_current_gain": 4,
      "paired_current_loss": 6
    }
  },
  "evaluation_complete": true
}
```

本次使用独立对手阵容划分；尚未完成 Unity 保真对拍。微小胜率变化不视为显著提升。
