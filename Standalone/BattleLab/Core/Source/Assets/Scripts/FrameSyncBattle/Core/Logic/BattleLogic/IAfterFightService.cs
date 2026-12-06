using System;

namespace FrameSyncBattle
{
    /// <summary>
    /// 战斗后服务接口
    /// 处理战斗胜利后的各种后处理逻辑（经验、升级等）
    /// </summary>
    public interface IAfterFightService
    {
        /// <summary>
        /// 初始化
        /// </summary>
        /// <param name="startData">初始化参数</param>
        void InitStartData(FsBattleStartData startData);

        /// <summary>
        /// 战斗胜利后的回调
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="waveData">当前波次数据</param>
        void OnAfterFight(FsBattleLogic battle, WaveData_Enemies waveData);
    }
}