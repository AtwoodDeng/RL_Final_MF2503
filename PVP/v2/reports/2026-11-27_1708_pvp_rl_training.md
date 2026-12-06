# PVP RL 训练结果

> 生成时间：2026-11-27 17:08

运行目录：D:\Unity\Silence\game_p10\game_p10\Research\PVP\v2\results\_local\20261127_170152_stats_pca8_v2_resume50\raw\training

```json
{
  "status": "complete",
  "updates": 49,
  "seconds": 372.5779999999795,
  "latest": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\v2\\results\\_local\\20261127_170152_stats_pca8_v2_resume50\\raw\\training\\checkpoints\\update_000049_1795770478930893600",
  "best": "D:\\Unity\\Silence\\game_p10\\game_p10\\Research\\PVP\\v2\\results\\_local\\20261127_170152_stats_pca8_v2_resume50\\raw\\training\\checkpoints\\update_000015_1795770179849823300",
  "evaluation": {
    "current": {
      "valid": 64,
      "wins": 42.0,
      "win_rate": 0.65625,
      "ci95": [
        0.5340341181762038,
        0.7607702496453097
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
      "paired_current_gain": 30,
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
      "paired_current_gain": 22,
      "paired_current_loss": 3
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
      "paired_current_gain": 3,
      "paired_current_loss": 7
    }
  },
  "evaluation_complete": true
}
```

本次使用独立对手阵容划分；尚未完成 Unity 保真对拍。微小胜率变化不视为显著提升。
