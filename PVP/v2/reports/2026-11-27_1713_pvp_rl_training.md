# PVP RL 训练结果

> 生成时间：2026-11-27 17:13

运行目录：D:\Unity\Silence\game_p10\game_p10\Research\PVP\v2\results\_local\20261127_170933_stats_pca8_v2_recovery50\raw\training

```json
{
  "status": "complete",
  "updates": 50,
  "seconds": 222.7970000000205,
  "latest": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\v2\\results\\_local\\20261127_170933_stats_pca8_v2_recovery50\\raw\\training\\checkpoints\\update_000050_1795770789034477100",
  "best": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\v2\\results\\_local\\20261127_170152_stats_pca8_v2_resume50\\raw\\training\\checkpoints\\update_000015_1795770179849823300",
  "evaluation": {
    "current": {
      "valid": 64,
      "wins": 40.0,
      "win_rate": 0.625,
      "ci95": [
        0.5025015331382642,
        0.7333419611189468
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
      "paired_current_loss": 1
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
      "paired_current_loss": 4
    },
    "previous_best": {
      "valid": 64,
      "wins": 46.0,
      "win_rate": 0.71875,
      "ci95": [
        0.598658376004965,
        0.8140677389451542
      ],
      "expected": 64,
      "paired_current_gain": 1,
      "paired_current_loss": 7
    }
  },
  "evaluation_complete": true
}
```

本次使用独立对手阵容划分；尚未完成 Unity 保真对拍。微小胜率变化不视为显著提升。
