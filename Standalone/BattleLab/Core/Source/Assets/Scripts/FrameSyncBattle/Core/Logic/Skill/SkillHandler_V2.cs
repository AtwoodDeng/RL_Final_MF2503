using System;

namespace FrameSyncBattle
{
    /// <summary>
    /// 针对SkillHandler的更新版本
    /// 这个版本将不再同时对所有技能进行更新，而是只对当前活跃的技能进行更新
    /// </summary>
    public class SkillHandler_V2 : SkillHandler
    {

        public SkillHandler_V2(FsUnitLogic owner) : base(owner)
        {

        }


        override public void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            {
                ProcessSkillsCoolDown(battle, entity, deltaTime, cmd);
                ProcessPassiveSkill(battle, entity, deltaTime, cmd);
            }
        }

        public override void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            castSkill.LogicFrame(battle, cmd);
        }
    }
}