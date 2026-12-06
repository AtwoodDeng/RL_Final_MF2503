using UnityEngine;

namespace FrameSyncBattle
{
    public class FsBattleSimulate
    {
        /// <summary>
        /// 进行一次录像模拟运行
        /// 立刻运行得到结果
        /// </summary>
        /// <param name="replay"></param>
        /// <param name="dataService"></param>
        /// <param name="p10DataService"></param>
        /// <returns></returns>
        public static int ReplaySimulate(FsBattleReplay replay,FsBattleDataService dataService,P10DataService p10DataService)
        {
            FsBattleLogic replayBattle = new FsBattleLogic();
            replayBattle.InitByReplay(replay);
            replayBattle.InitService(dataService, p10DataService);
            replayBattle.InitStartData(replay.StartData);
            replayBattle.StartBattle();
            
            //一个逻辑帧有一个cmd 所以也代表了整体模拟的帧数
            foreach (var cmd in replay.Cmds)
            {

                replayBattle.ReplayUpdate(replayBattle.GetFrameDeltaTime(cmd),cmd);
            }
            
            return replayBattle.WinTeam;
        }
    }
}