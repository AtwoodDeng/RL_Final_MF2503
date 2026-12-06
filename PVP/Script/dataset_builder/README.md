# 历史数据集生成

使用项目 `out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/dataset_builder/build_history.py`。

只导入有效历史训练链的 6,400 局，不启动战斗进程，不训练模型。每次创建独立实验记录及数据集版本；失败目录保留。本入口尚不支持新战斗生成、断点续建或全局调度，禁止把它当作并行模拟入口。

导入时验证原始 case_key、按各运行原配置重建完整请求并校验旧 cache_key，然后生成资源路径可迁移的新 request_key。复制冻结资源，按上下文隔离验证和测试；生成预测器特征及 DQN 单步轨迹分片。

发布后可运行 `Script/dataset_registry/verify.py "完整数据集路径"` 验证文件校验和与轨迹连续性。数据集内 README 说明用途与缺失内容。后续离线训练入口应先通过 registry.load 校验，再按 split 加载，不能绕过测试隔离。
