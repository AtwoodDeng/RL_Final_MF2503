using System;
using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{

    public class BuffHandler : IFsUnitLogicHandler
    {
        protected FsLinkedList<BuffBase> BuffList = new();
        protected Dictionary<string, BuffBase> BuffCacheMap = new();
        protected Dictionary<string, BuffBase> BuffUniqueCacheMap = new();
        protected Dictionary<BuffBase, FsBuffFxEntityLogic> BuffFxMap = new();
        public FsUnitLogic Owner { get; private set; }

        public BuffHandler(FsUnitLogic owner)
        {
            this.Owner = owner;
        }

        #region  Getter 

        public bool HasBuff( FsBattleLogic battle, string buffKey , FsUnitLogic source = null)
        {
            // 持续伤害等延迟结算会保留已退场单位的引用。退场后的 Handler 仍可被只读查询，
            // 但缓存已在 OnRemove 中释放；此时该单位应按“无 Buff”处理。
            if (BuffCacheMap == null)
                return false;

            var buffData = battle.DataService.GetBuffData(buffKey);
            string buffRuntimeKey = BuffBase.GetBuffRuntimeKey(buffData, source, null);

            return BuffCacheMap.ContainsKey(buffRuntimeKey);
        }

        public int GetBuffCount( FsBattleLogic battle, string buffKey , FsUnitLogic source = null)
        {
            if (BuffCacheMap == null)
                return 0;

            var buffData = battle.DataService.GetBuffData(buffKey);
            string buffRuntimeKey = BuffBase.GetBuffRuntimeKey(buffData, source, null);
            // UnityEngine.Debug.Log($"GetBuff Count Buff Key {buffRuntimeKey}");

            if (BuffCacheMap.TryGetValue(buffRuntimeKey, out var buffBase))
            {
                // UnityEngine.Debug.Log($"GetBuff Count Buff Key {buffRuntimeKey} Return Count {buffBase.Count}");
                return buffBase.Count;
            }
            return 0;
        }

        public int GetBuffCount()
        {
            return BuffList?.Count ?? 0;
        }

        /// <summary>
        /// 目标身上是否存在指定【独立组 UniqueId】的 Buff。
        /// Buff 的覆盖 / 叠层语义按独立组处理（同独立组 Id 的不同等级 Key 视为同一组），
        /// 因此该判定可一次覆盖某一类 Buff 的全部等级变体；独立组为空 / 未命中返回 false。
        /// </summary>
        public bool HasBuffUniqueId(string uniqueId)
        {
            if (BuffUniqueCacheMap == null || string.IsNullOrEmpty(uniqueId))
                return false;
            return BuffUniqueCacheMap.ContainsKey(uniqueId);
        }

        /// <summary>
        /// 目标身上指定【独立组 UniqueId】的 Buff 当前层数（**忽略施放者来源**）。
        /// 与 HasBuffUniqueId 同源：按独立组 Id 聚合，一次覆盖某一类 Buff 的全部等级变体。
        /// 因每次添加都会先移除同独立组的旧实例，一个独立组同时只存在一个 Buff，
        /// 故直接返回该实例的层数，不做跨施放者求和。独立组为空 / 未命中返回 0。
        /// </summary>
        public int GetBuffCountByUniqueId(string uniqueId)
        {
            if (BuffUniqueCacheMap == null || string.IsNullOrEmpty(uniqueId))
                return 0;
            return BuffUniqueCacheMap.TryGetValue(uniqueId, out var buffBase) ? buffBase.Count : 0;
        }

        /// <summary>
        /// 直接返回 Buff 链表首节点，供 UI 每帧只读遍历（避免 ForEachBuff 的委托与枚举器分配）。
        /// 调用方只能读取，不得在遍历中增删 Buff；Handler 已释放（单位退场）时返回 null。
        /// </summary>
        public LinkedListNode<BuffBase> FirstBuff => BuffList?.First;

        public void ForEachBuff( Action<BuffBase> action)
        {
            // OnRemove 会释放内部容器，但持续伤害的 Source、编辑器审计快照等仍可能短暂持有
            // 已退场单位。遍历接口在这个生命周期窗口内应返回空集合，而不是抛异常。
            if (BuffList == null || action == null)
                return;

            foreach (var buff in BuffList)
            {
                action(buff);
            }
        }

        #endregion

        // P10BattleUnit.Tag：怪物侧 101 普通 / 102 精英 / 103 BOSS。
        // P10UnitTag 定义在 Game.Hotfix 程序集，FrameSyncBattle 不能反向引用；这里只同步 BOSS 值。
        private const int BossUnitTag = 103;

        internal static int ResolveBossDisableDuration(BuffData data, int unitTag, int duration, float reduction)
        {
            if (unitTag != BossUnitTag || duration <= 0 || !(reduction > 0f)
                || (data.durationType != BuffDurationType.ByTime && data.durationType != BuffDurationType.ByTurn))
                return duration;

            if (data.TemplateKey != P10Buff_Stun.TemplateId && data.TemplateKey != Buff_Stun.TemplateId
                && data.TemplateKey != P10Buff_Disable.TemplateId)
                return duration;

            // 0 是无限期 Buff 的哨兵；100% 抗性直接跳过挂载，其他正时长至少保留一个计时单位。
            if (reduction >= 1f)
                return 0;
            return Math.Max(1, (int)Math.Round(duration * (1d - reduction)));
        }

        private void HandleAddRequest(FsBattleLogic battle, AddBuffRequest request)
        {
            FsUnitLogic source = request.Source;
            FsUnitLogic target = request.Target;
            BuffData data = battle.DataService.GetBuffData(request.BuffKey);
            string buffRuntimeKey = BuffBase.GetBuffRuntimeKey(data, request.Source , request.OtherSource);
            int layerIncrease = request.buffInfo.LayerIncrease + request.buffInfo.ExtraLayerIncrease;
            int maxLayerCount = request.buffInfo.MaxLayerCount + request.buffInfo.ExtraMaxLayerCount;
            int lastTimeReq = request.buffInfo.LastTime + request.buffInfo.ExtraLastTime;

            // 只折减本次请求；覆盖运算里的旧 Buff 剩余时间已经结算过。
            if (lastTimeReq > 0 && target.Data?.Tag == BossUnitTag)
            {
                var setting = battle.P10DataService?.GetBattleSetting();
                lastTimeReq = ResolveBossDisableDuration(data, target.Data.Tag, lastTimeReq,
                    setting?.BossDisableDurationReduction ?? 0f);
                if (lastTimeReq == 0)
                    return;
            }


            if (BuffCacheMap.ContainsKey(buffRuntimeKey))
            {
                BuffBase buffBase = BuffCacheMap[buffRuntimeKey];
                // BuffCoverOperate operate = buffBase.CoverCheck(source, target, data, request);
                BuffCoverOperate operate = BuffCoverOperate.GetOpaFromBuffData(data);
                if (operate.BuffCoverType == BuffCoverType.Ignore)
                    return;

                int count = operate.GetCoverCount(buffBase.Count, layerIncrease);
                count = Mathf.Clamp(count, 0, maxLayerCount);
                int increaseLayer = count - buffBase.Count;
                request.parentInfo.RecordCastCount(request.buffInfo.Index,request.BuffKey , increaseLayer);
                // 防御：infinite Buff（LastTime <= 0）的 GetRemainTime() 返回 int.MaxValue 作哨兵，
                // 参与 UseRemain/CombineRemainNew 会把 int.MaxValue 写回 LastTime（>0），导致 IsInfinite 丢失
                // （整场有效 Buff 被"同 Key 二次施放"打断成有限时长）。旧 Buff 与本次请求都为 infinite 时直接保持 infinite。
                var lastTime = (buffBase.IsInfinite && lastTimeReq <= 0)
                    ? lastTimeReq
                    : operate.GetCoverRemainTime(buffBase.LastTime, buffBase.GetRemainTime(), lastTimeReq);
                switch (operate.BuffCoverType)
                {
                    case BuffCoverType.UseOld:
                        buffBase.LastTime = lastTime;
                        buffBase.Refresh(battle, request, increaseLayer);
                        if ( count <= 0 )
                        {
                            RemoveBuff(battle,buffBase);
                        }
                        else
                        {
                            source?.EquipmentSets?.AfterBuff(request.skill, target, data);
                        }
                        break;
                    case BuffCoverType.UseNew:
                        RemoveBuff(battle,buffBase);
                        if ( count > 0 )
                            RealAddBuff(battle, buffRuntimeKey, request.OtherSource, source, target, data, count , lastTime , request );
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
            else
            {
                //无冲突 直接加新buff
                layerIncrease = Mathf.Clamp(layerIncrease,0,maxLayerCount);

                if ( layerIncrease > 0 )
                {
                    RealAddBuff(battle, buffRuntimeKey,
                        request.OtherSource, source, target, data, layerIncrease , lastTimeReq , request );
                }
            }
        }


        public void RemoveBuff(FsBattleLogic battle,BuffBase buffBase)
        {
            var r = BuffList.Remove(buffBase);
            if (!r) return;
            BuffCacheMap.Remove(buffBase.RuntimeKey);
            if(buffBase.UniqueId!=null)
                BuffUniqueCacheMap.Remove(buffBase.UniqueId);
            
            RemoveBuffFx(battle, buffBase);
            
            buffBase.SetDeAttach(battle);
        }

        private void RemoveBuffFx(FsBattleLogic battle, BuffBase buff)
        {
            if (BuffFxMap.TryGetValue(buff, out var buffFx))
            {
                battle.RemoveEntity(buffFx);
                BuffFxMap.Remove(buff);
            }
        }

        protected BuffBase RealAddBuff(FsBattleLogic battle, string buffRuntimeKey,
            IBuffSource other, FsUnitLogic source, FsUnitLogic target, BuffData data, int count , int lastTime , AddBuffRequest request)
        {
            //保持一类效果的唯一性
            var isUnique = !string.IsNullOrEmpty(data.UniqueId);

            if (isUnique)
            {
                if (BuffUniqueCacheMap.TryGetValue(data.UniqueId, out var exist))
                {
                    RemoveBuff(battle,exist);
                }
            }
            var buff = battle.DataService.CreateBuff(data);

            if ( buff == null )
            {
                FsDebug.LogError($"Fail On Create Buff {data.Id} ");
            }
            buff.UniqueId = data.UniqueId;
            buff.SetAttach(battle, buffRuntimeKey, other, source, target, data, count, lastTime , request );
            BuffCacheMap.Add(buffRuntimeKey, buff);
            if(isUnique)
                BuffUniqueCacheMap.Add(data.UniqueId,buff);
            BuffList.Add(buff);
            source?.EquipmentSets?.AfterBuff(request.skill, target, data);

            CreateBuffFxIfNeeded(battle, buff, data);
                 
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"添加 {buffRuntimeKey} 层数 {count}  持续时间 {lastTime} 来源 {source?.DisplayName??string.Empty} 目标 {target?.DisplayName??string.Empty} ");
#endif
            return buff;
        }

        private void CreateBuffFxIfNeeded(FsBattleLogic battle, BuffBase buff, BuffData data)
        {
            if (!string.IsNullOrEmpty(data.BodyFx))
            {
                var buffFx = battle.CreateBuffFx(Owner, buff);
                if (buffFx != null)
                {
                    BuffFxMap[buff] = buffFx;
                }
            }
        }

        public void AddBuff(FsBattleLogic battle, FsCmd cmd , FsBuffCastInfo parentInfo , FsBuffSingleCasterInfo buffInfo )
        {
            AddBuffRequest request = AddBuffRequest.Allocate();
            request.skill = buffInfo.SourceSkill;
            request.Source = buffInfo.Source;
            request.OtherSource = null;
            request.Target = this.Owner;
            request.BuffKey = buffInfo.FinalBuffKey;
            request.buffInfo = buffInfo;
            request.parentInfo = parentInfo;
            HandleAddRequest(battle, request);
            AddBuffRequest.Recycle(request);
        }

        public void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            ProcessEntityFrame(battle, entity, deltaTime, cmd);
        }

        public void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            ProcessFocusedEntityFrame(battle, entity, deltaTime, cmd);
        }

        public void OnDead(FsBattleLogic battle)
        {
            while( BuffList.Count > 0)
            {
                var buff = BuffList.First.Value;
                RemoveBuff(battle,buff);
            }

        }

        /// <summary>
        /// 移除所有Buff（与OnDead行为一致，逐个Remove并调用SetDeAttach）
        /// </summary>
        public void RemoveAllBuffs(FsBattleLogic battle)
        {
            while( BuffList.Count > 0)
            {
                var buff = BuffList.First.Value;
                RemoveBuff(battle,buff);
            }
        }

        public void OnRemove(FsBattleLogic battle)
        {
            // 允许重复清理；异步/延迟效果可能让退场链路再次触达同一个 Handler。
            BuffFxMap?.Clear();
            BuffFxMap = null;
            BuffList?.Clear();
            BuffList = null;
            BuffCacheMap?.Clear();
            BuffCacheMap = null;
            BuffUniqueCacheMap?.Clear();
            BuffUniqueCacheMap = null;

        }

        public virtual void ProcessEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            
        }

        public virtual void ProcessFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            var p = (battle, cmd);
            BuffList.RefForEach(ref p, (buff, param) =>
            {
                var (fsBattleLogic, fsCmd) = param;
                buff.LogicFrame(fsBattleLogic, fsCmd);
                if (buff.IsNeedToRemove())
                {
                    if ( !buff.SoftRemove())
                    {
                        RemoveBuff(fsBattleLogic,buff);
                    }
                }
            });
        }

        public virtual void OnTurnBegin(FsBattleLogic battle , FsCmd cmd )
        {
            BuffList.ForEach((buff) =>
            {
                buff.OnTurnBegin(battle, cmd);
            });
        }

        public virtual void OnTurnEnd(FsBattleLogic battle , FsCmd cmd )
        {
            BuffList.ForEach((buff) =>
            {
                buff.OnTurnEnd(battle, cmd);
            });
        }



    }
}
