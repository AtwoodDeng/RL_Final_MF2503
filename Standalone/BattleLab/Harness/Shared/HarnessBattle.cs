using System;
using System.Collections.Generic;
using System.Reflection;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    /// <summary>Harness 战斗：把 GameBlock 替换为无 UI 的 HeadlessEventBlock。</summary>
    public sealed class HarnessBattle : FsBattleLogic
    {
        public AutoResponder Responder { get; set; }
        public Action<FsCmd> AfterLogicFrame { get; set; }

        protected override void GameLogicFrame(FsCmd cmd)
        {
            base.GameLogicFrame(cmd);
            // Effects have passed the processor; capture before the next simulation frame.
            AfterLogicFrame?.Invoke(cmd);
        }

        public override void PopEventBlock(IFsBattleWaveProcessor processor)
        {
            GameBlock = new HeadlessEventBlock(processor, Responder);
            Responder.OnBlockStarted(this, processor);
        }

        public void ClearBlock()
        {
            GameBlock = null;
        }
    }

    /// <summary>无头交互块：按 AutoResponder 的策略在 DelayFrames 后返回选择码。</summary>
    public sealed class HeadlessEventBlock : IFsBattleGameBlock
    {
        private readonly IFsBattleWaveProcessor _processor;
        private readonly AutoResponder _responder;
        private FsGameBlockCallbackResult _result;
        private int _frames;
        private bool _started;

        public HeadlessEventBlock(IFsBattleWaveProcessor processor, AutoResponder responder)
        {
            _processor = processor;
            _responder = responder;
        }

        public int CheckBlock(FsBattleLogic battle, float deltaTime)
        {
            if (!_started)
            {
                _started = true;
                _processor.StartGameBlock(battle, this);
            }

            if (_result != null && _result.stopBlock)
            {
                _processor.FinishGameBlock(battle, this);
                return _result.GetBlockReturnValue();
            }

            if (_frames++ < _responder.DelayFrames) return 0;

            var code = _responder.Choose(battle, _processor);
            _responder.Record(battle, _processor, code);
            _result = FsGameBlockCallbackResult.StopBlock(code);
            // Unity 侧 UI 通过 FsBattleWave_FinishEventArgs 把 returnCode 回传给 Processor.OnFinishEvent；
            // 探针没有事件总线，这里用反射写入同一字段，保证 AfterResponse 分支与 Unity 一致。
            SetProcessorEventReturnCode(_processor, code);
            return 0;
        }

        private static void SetProcessorEventReturnCode(IFsBattleWaveProcessor processor, int code)
        {
            var t = processor != null ? processor.GetType() : null;
            while (t != null)
            {
                var field = t.GetField("eventReturnCode",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (field != null && field.FieldType == typeof(int))
                {
                    field.SetValue(processor, code);
                    return;
                }
                t = t.BaseType;
            }
        }

        public void BlockCallBack(FsGameBlockCallbackResult callback)
        {
            _result = callback;
        }
    }

    /// <summary>
    /// 自动应答策略。
    ///
    /// - 未配置 <c>selectionPolicy</c>：保持旧行为（firstOption 恒 code=1），兼容既有批量脚本；
    /// - 配置后：按 Core 的 <see cref="ISelectionPolicy"/> 选，returnCode 一律走
    ///   <see cref="FsSelectionCodec"/>（wireCode = 100 + payload），避免旧实现 "1 = 中间/右选项" 的歧义。
    /// </summary>
    public sealed class AutoResponder
    {
        private readonly BattleJsonConfig _config;
        private readonly ISelectionPolicy _policy;
        private FsSelectionContext _lastContext;
        private string _lastFallbackReason;
        private bool _skipDecisionLog;
        private bool _conservative;
        private P10PropertyAdventureData _pendingAdventure;
        private P10PropertyAdventureData _activeAdventure;
        public Func<FsBattleLogic, IFsBattleWaveProcessor, FsSelectionContext> ExternalContext { get; set; }
        public Func<FsBattleLogic, IFsBattleWaveProcessor, FsSelectionContext, int> ExternalChoose { get; set; }

        public int DelayFrames => _config.AutoRespond != null ? _config.AutoRespond.DelayFrames : 1;

        public sealed class BlockRecord
        {
            public int Frame { get; set; }
            public string Processor { get; set; }
            public int Code { get; set; }
            public string Policy { get; set; }
            public string Key { get; set; }
            public string Reason { get; set; }
        }

        public readonly System.Collections.Generic.List<BlockRecord> Records = new System.Collections.Generic.List<BlockRecord>();
        public readonly System.Collections.Generic.List<string> Warnings = new System.Collections.Generic.List<string>();

        public AutoResponder(BattleJsonConfig config)
        {
            _config = config;
            _policy = CreatePolicy(config, null);
        }

        public AutoResponder(BattleJsonConfig config, FsBattleLogic battle)
        {
            _config = config;
            _policy = CreatePolicy(config, battle);
            // 与 Unity 页面读取同一份预抽结果；事件在 PopEventBlock 之前发出。
            battle.LogicEventHandler.GRegist<GE_BattlePhase_AdventureEvent>(OnAdventure);
        }

        private void OnAdventure(GE_BattlePhase_AdventureEvent evt)
        {
            _pendingAdventure = evt.adventureData;
        }

        public bool PolicyEnabled
        {
            get { return _policy != null; }
        }

        public void OnBlockStarted(FsBattleLogic battle, IFsBattleWaveProcessor processor)
        {
            // 下一个非 Adventure 交互块不得继续使用上次冒险的候选。
            _activeAdventure = _pendingAdventure;
            _pendingAdventure = null;
            if (_config.AutoRespond == null) return;
            if (!string.Equals(_config.AutoRespond.Mode, "firstOption", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(_config.AutoRespond.Mode, "fixed", StringComparison.OrdinalIgnoreCase))
            {
                Warnings.Add($"unknown autoRespond.mode='{_config.AutoRespond.Mode}'，回退 firstOption");
            }
        }

        public int Choose(FsBattleLogic battle, IFsBattleWaveProcessor processor)
        {
            var name = processor != null ? processor.GetType().Name : string.Empty;
            var blockKey = GetBlockKey(processor);
            _lastContext = null;
            LastReason = null;
            _lastFallbackReason = null;
            _conservative = false;
            _skipDecisionLog = IsUiOnlyBlock(name, blockKey);

            if (ExternalContext != null && ExternalChoose != null)
            {
                var external = ExternalContext(battle, processor);
                if (external != null)
                {
                    _lastContext = external;
                    _skipDecisionLog = false;
                    var selected = ExternalChoose(battle, processor, external);
                    LastKey = FindOptionBySlot(external, FsSelectionCodec.Decode(external.Kind, selected))?.Key;
                    LastReason = "level external action";
                    return selected;
                }
                if (name == "FsBattleWave_P10BattleEvent_Mining_Processor" && blockKey == "P10BattleEvent_Mining_Block")
                {
                    // Core already generated and cached the seeded random rewards. UI reply only acknowledges.
                    LastReason = "level mining: Core seeded random settlement; acknowledgement only";
                    _skipDecisionLog = false;
                    _lastContext = BuildLogContext(battle, processor, name, blockKey);
                    return 100;
                }
            }

            if (_activeAdventure != null)
            {
                bool left = P10Ext.IsAdventureSkillObtainOptionAvailable(_activeAdventure, true);
                bool right = P10Ext.IsAdventureSkillObtainOptionAvailable(_activeAdventure, false);
                _lastContext = FsSelectionContextBuilder.FromBinary(battle, name, blockKey,
                    battle.CurrentWaveData is WaveData_P10BattleEvent wave ? wave.EventIndex.Value : 0);
                _lastContext.Options[0].Selectable = left;
                _lastContext.Options[1].Selectable = right;
                if (!left && !right)
                    _lastContext.Options.Add(new FsSelectionOption { Slot = 2, Key = "side:leave", Selectable = true });
                // 策略只在可用侧中选择（随机策略也遵守 Selectable）。两侧空时直接离开。
                int preferred = _policy == null ? LegacyChoose(name) : 100;
                string policyReason = null;
                if ((left || right) && _policy != null
                    && _policy.TryChoose(_lastContext, out var policyCode, out policyReason))
                    preferred = policyCode;
                int code = preferred == 100 && left ? 100
                    : preferred == 101 && right ? 101
                    : left ? 100 : right ? 101 : 102;
                LastKey = FindOptionBySlot(_lastContext, code - 100)?.Key;
                LastReason = code == 102 ? "Adventure 无可用选项，无代价离开"
                    : code != preferred ? "Adventure 原选项不可用，选择可用侧" : policyReason ?? "Adventure 保留原选择";
                _skipDecisionLog = false;
                return code;
            }

            if (_policy == null)
            {
                if (IsAllBegin(name))
                {
                    _skipDecisionLog = true;
                    return 0;
                }
                if (_config.LogDecisions && !_skipDecisionLog)
                {
                    _lastContext = BuildLogContext(battle, processor, name, blockKey);
                    _lastFallbackReason = "selectionPolicy 未配置（legacy AutoResponder）";
                }
                return LegacyChoose(name);
            }

            // AllBegin 没有 payload 语义，Unity 侧回 0。
            if (IsAllBegin(name))
            {
                _skipDecisionLog = true;
                return 0;
            }

            // Scout / Pact 走**保守方案**：Scout 停止（100）、Pact 拒绝（100）。
            // 这里显式登记而不是靠末尾兜底，原因有二：
            //   1) 让日志记成 policy=conservative，与"未适配 → fallback"区分开，随机覆盖率统计不会把它算进去；
            //   2) 以后有人把 Scout/Pact 接上随机时，会先撞到这行，必须显式改这里，而不是悄悄改了兜底行为。
            // 注意：仅策略路径生效；未配置 selectionPolicy 的 legacy 行为保持不变（见上方 LegacyChoose）。
            if (IsConservativeBlock(name, blockKey))
            {
                _conservative = true;
                // 不动 _skipDecisionLog：Scout/Pact 的 NextWaveBtn 之类仍是纯 UI 块，继续不写决策日志。
                _lastContext = BuildBaseContext(battle, processor, blockKey);
                _lastContext.Kind = FsSelectionKind.Confirm;   // 纯确认语义：Core 侧 100 = 停 / 拒
                LastReason = IsPactBlock(name, blockKey)
                    ? "conservative: Pact 拒绝（100）"
                    : "conservative: Scout 停止（100）";
                return FsSelectionCodec.Encode(FsSelectionKind.Confirm, 0);
            }

            // 三选一 / 多选：候选已由 Core 的 BeforePopGameBlock 写入缓存，可直接构建策略上下文。
            if (LooksLikeSelectBlock(name, blockKey) && TryBuildSelectionContext(battle, processor, blockKey, out var ctx))
            {
                if (_policy.TryChoose(ctx, out var code, out var reason) && code > 0)
                {
                    LastKey = ctx.GetOption(FsSelectionCodec.Decode(ctx.Kind, code))?.Key;
                    LastReason = reason;
                    _lastContext = ctx;
                    return code;
                }
                _lastContext = ctx;
                _lastFallbackReason = $"策略 {_policy.Name} 未表态（{reason ?? "null"}），回退 slot 0";
                Warnings.Add($"[{name}] 策略 {_policy.Name} 未表态（{reason ?? "null"}），回退 slot 0");
            }
            else if (_config.LogDecisions && !_skipDecisionLog)
            {
                // 二元/确认等非策略路由块：当前实现不构建候选（保持历史行为），这里只记录"回退"输入。
                _lastContext = BuildLogContext(battle, processor, name, blockKey);
                _lastFallbackReason = "非策略路由块（binary/confirm 等），回退 code=100";
            }

            // 二元/确认块：wire code 100 = 左/确认（payload 0）。
            return FsSelectionCodec.Encode(FsSelectionKind.Select, 0);
        }

        public string LastKey { get; private set; }
        public string LastReason { get; private set; }

        public void Record(FsBattleLogic battle, IFsBattleWaveProcessor processor, int code)
        {
            Records.Add(new BlockRecord
            {
                Frame = battle.FrameIndex,
                Processor = processor != null ? processor.GetType().Name : "<null>",
                Code = code,
                Policy = _conservative ? "conservative"
                    : LastReason == "level external action" ? "levelExternal" : (_policy != null ? _policy.Name : "legacy"),
                Key = LastKey,
                Reason = LastReason,
            });

            if (_config.LogDecisions && !_skipDecisionLog)
            {
                var record = BuildDecisionRecord(battle, processor, code);
                var line = FormatDecisionLine(record, _lastContext, processor);
                Console.WriteLine(line);
                FsBattleLog.Log(battle, line, BattleLogType.BattlePhase);
                if (battle.DecisionSink != null) battle.DecisionSink(record);
            }

            LastKey = null;
            LastReason = null;
            _lastContext = null;
            _lastFallbackReason = null;
            _conservative = false;
            _skipDecisionLog = false;
        }

        private FsPolicyDecisionRecord BuildDecisionRecord(FsBattleLogic battle, IFsBattleWaveProcessor processor, int code)
        {
            var ctx = _lastContext;
            var kind = ctx != null ? ctx.Kind : FsSelectionKind.Select;
            var slot = FsSelectionCodec.Decode(kind, code);
            var option = ctx != null ? FindOptionBySlot(ctx, slot) : null;

            var record = new FsPolicyDecisionRecord
            {
                SchemaVersion = 1,
                Frame = battle != null ? battle.FrameIndex : (ctx != null ? ctx.Frame : 0),
                EventId = ctx != null ? ctx.EventId : 0,
                RoundIndex = ctx != null ? ctx.RoundIndex : 0,
                BlockKey = ctx != null && ctx.BlockKey != null ? ctx.BlockKey : GetBlockKey(processor),
                Kind = kind,
                ChosenSlot = slot,
                ChosenKey = option != null ? option.Key : null,
                ChosenCode = code,
                PolicyName = _conservative ? "conservative"
                    : LastReason == "level external action" ? "levelExternal" : LastReason?.StartsWith("level mining:") == true ? "levelMiningRandom" : _policy == null ? "legacy"
                    : (_lastFallbackReason != null ? "fallback" : _policy.Name),
                Reason = LastReason ?? _lastFallbackReason,
                CandidateHash = FsPolicyDecisionRecord.ComputeCandidateHash(ctx != null ? ctx.Options : null),
            };
            if (ctx != null && ctx.Options != null)
            {
                for (var i = 0; i < ctx.Options.Count; i++) record.Options.Add(ctx.Options[i]);
            }
            return record;
        }

        private static FsSelectionOption FindOptionBySlot(FsSelectionContext ctx, int slot)
        {
            if (ctx == null || ctx.Options == null) return null;
            for (var i = 0; i < ctx.Options.Count; i++)
            {
                var opt = ctx.Options[i];
                if (opt != null && opt.Slot == slot) return opt;
            }
            return ctx.GetOption(slot);
        }

        private static string FormatDecisionLine(FsPolicyDecisionRecord record, FsSelectionContext ctx,
                                                 IFsBattleWaveProcessor processor)
        {
            var sb = new System.Text.StringBuilder(256);
            sb.Append("[PolicyDecision] frame=").Append(record.Frame);
            sb.Append(" kind=").Append(record.Kind);
            sb.Append(" block=").Append(record.BlockKey ?? "-");
            sb.Append(" processor=").Append(processor != null ? processor.GetType().Name : "-");
            sb.Append(" eventId=").Append(record.EventId);
            sb.Append(" round=").Append(record.RoundIndex);
            if (ctx != null)
            {
                sb.Append(" total=").Append(ctx.TotalCount);
                sb.Append(" wave=").Append(ctx.WaveIndex);
                sb.Append(" map=").Append(ctx.MapLevelId);
                sb.Append(" rarity=").Append(ctx.UsedRarity);
                sb.Append(" alive=").Append(ctx.AliveCount);
                sb.Append(" hp=").Append(ctx.AliveHpPct.ToString("0.###"));
                sb.Append(" selected=");
                AppendKeys(sb, ctx.SelectedSkillKeys);
            }
            sb.Append(" options=[");
            for (var i = 0; i < record.Options.Count; i++)
            {
                if (i > 0) sb.Append("; ");
                var opt = record.Options[i];
                if (opt == null) { sb.Append("null"); continue; }
                sb.Append(opt.Slot).Append(':').Append(opt.Key ?? "<null>")
                  .Append('(').Append(opt.CharacterId ?? "-")
                  .Append(",rar=").Append(opt.Rarity)
                  .Append(",sel=").Append(opt.Selectable ? "1" : "0");
                if (opt.Binary) sb.Append(",binary");
                sb.Append(')');
            }
            sb.Append("] => policy=").Append(record.PolicyName ?? "-");
            sb.Append(" code=").Append(record.ChosenCode);
            sb.Append(" slot=").Append(record.ChosenSlot);
            sb.Append(" key=").Append(record.ChosenKey ?? "-");
            sb.Append(" reason=").Append(record.Reason ?? "-");
            sb.Append(" candHash=").Append(record.CandidateHash);
            return sb.ToString();
        }

        private static void AppendKeys(System.Text.StringBuilder sb, string[] keys)
        {
            sb.Append('[');
            if (keys != null)
            {
                for (var i = 0; i < keys.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(keys[i] ?? "-");
                }
            }
            sb.Append(']');
        }

        private FsSelectionContext BuildLogContext(FsBattleLogic battle, IFsBattleWaveProcessor processor,
                                                   string processorName, string blockKey)
        {
            if (LooksLikeSelectBlock(processorName, blockKey) &&
                TryBuildSelectionContext(battle, processor, blockKey, out var ctx))
                return ctx;
            return BuildBaseContext(battle, processor, blockKey);
        }

        private static FsSelectionContext BuildBaseContext(FsBattleLogic battle, IFsBattleWaveProcessor processor,
                                                           string blockKey)
        {
            var eventId = 0L;
            var p10Wave = battle != null ? battle.CurrentWaveData as WaveData_P10BattleEvent : null;
            if (p10Wave != null) eventId = p10Wave.EventIndex.Value;
            return FsSelectionContextBuilder.FromCandidates(
                battle, processor != null ? processor.GetType().Name : null, blockKey,
                0, 1, eventId, 0, null);
        }

        private int LegacyChoose(string processorName)
        {
            // 保留历史 payload 1（slot 1 / 右选项），但统一成合法 wire code 101。
            // Adventure 严格匹配 100/101/102，裸 1 会导致交互不断重弹。
            if (IsAllBegin(processorName)) return 0;
            var mode = _config.AutoRespond != null ? _config.AutoRespond.Mode : "firstOption";
            if (string.Equals(mode, "fixed", StringComparison.OrdinalIgnoreCase))
            {
                var code = _config.AutoRespond.FixedCode > 0 ? _config.AutoRespond.FixedCode : 1;
                // 旧配置中的裸 payload 保持选择语义；已编码回码及刷新 666 原样保留。
                return code < FsSelectionCodec.PayloadBase
                    ? FsSelectionCodec.Encode(FsSelectionKind.Select, code)
                    : code;
            }
            return FsSelectionCodec.Encode(FsSelectionKind.Select, 1);
        }

        private bool TryBuildSelectionContext(FsBattleLogic battle, IFsBattleWaveProcessor processor, string blockKey,
                                              out FsSelectionContext ctx)
        {
            ctx = null;
            List<IWeightIdItem> items;
            if (!BattleEventUtility.TryGetEventResultFromCache(0, 0, out items) || items == null || items.Count == 0)
                return false;

            var keys = new List<string>(items.Count);
            var characterIds = new List<string>(items.Count);
            var rarities = new List<int>(items.Count);
            var layers = new List<int>(items.Count);
            var logicTypes = new List<int>(items.Count);

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i] as BattleSkillSelectionItem;
                if (item == null)
                {
                    keys.Add(items[i]?.ToString() ?? string.Empty);
                    characterIds.Add(null);
                    rarities.Add(0);
                    layers.Add(0);
                    logicTypes.Add(0);
                    continue;
                }

                var ss = battle.DataService != null ? battle.DataService.GetSkillSelectionData(item) : null;
                keys.Add(item.SkillSelectionKey);
                characterIds.Add(item.characterId);
                rarities.Add(ss != null ? (int)ss.Rarity : 0);
                layers.Add(ss != null ? ss.Layer : 0);
                logicTypes.Add(ss != null ? (int)ss.LogicType : item.SkillLogicType);
            }

            var eventId = 0L;
            var p10Wave = battle.CurrentWaveData as WaveData_P10BattleEvent;
            if (p10Wave != null) eventId = p10Wave.EventIndex.Value;

            var usedRarity = (int)BattleEventUtility.GetUpgradeSelectionCache().Rarity;
            ctx = FsSelectionContextBuilder.FromCandidates(
                battle, processor?.GetType().Name, blockKey, 0, 1, eventId, usedRarity,
                keys, characterIds, rarities, layers, logicTypes);
            return ctx.Options.Count > 0;
        }

        private static ISelectionPolicy CreatePolicy(BattleJsonConfig config, FsBattleLogic battle)
        {
            var p = config.SelectionPolicy;
            if (p == null) return null;

            var name = (p.Name ?? "first").Trim().ToLowerInvariant();
            switch (name)
            {
                case "first":
                case "firstoption":
                    return new FsFixedPolicy(0);
                case "fixed":
                    return new FsFixedPolicy(p.FixedCode);
                case "rarityfirst":
                    return new FsRarityFirstPolicy();
                case "herofirst":
                    return new FsHeroFirstPolicy(p.HeroIds ?? Array.Empty<int>());
                case "seededrandom":
                case "random":
                    return new FsSeededRandomPolicy(battle?.RandomSeed ?? 0, config.WaveSeed, p.Seed);
                case "realrandom":
                case "real":
                    // 真随机：不参与种子派生，同 seed 跑两次结果不同。用于观察"真随机分布"，不可复现。
                    return new FsRealRandomPolicy();
                default:
                    throw new InvalidOperationException(
                        $"未知 selectionPolicy.name='{p.Name}'（支持 first / fixed / rarityFirst / heroFirst / seededRandom / realRandom）");
            }
        }

        private static bool IsUiOnlyBlock(string processorName, string blockKey)
        {
            var text = (processorName ?? string.Empty) + "|" + (blockKey ?? string.Empty);
            return text.IndexOf("WaitNext", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("NextWaveBtn", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsAllBegin(string processorName)
        {
            return processorName != null && processorName.IndexOf("AllBegin", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsPactBlock(string processorName, string blockKey)
        {
            var text = (processorName ?? string.Empty) + "|" + (blockKey ?? string.Empty);
            return text.IndexOf("Pact", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Scout / Pact 的保守方案块。
        ///
        /// 只按名字匹配是无奈但安全的：Pact 的 Processor 没有覆写 GetEventBlockKey，
        /// 反射拿到的是基类默认 "EventBlock"，无法用块键区分；而这两个事件的处理器各自只有一个决策块，
        /// 名字匹配不会误伤其它事件（Adventure 在上面的分支已提前返回）。
        /// </summary>
        private static bool IsConservativeBlock(string processorName, string blockKey)
        {
            var text = (processorName ?? string.Empty) + "|" + (blockKey ?? string.Empty);
            return text.IndexOf("Scout", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("Pact", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool LooksLikeSelectBlock(string processorName, string blockKey)
        {
            var text = (processorName ?? string.Empty) + "|" + (blockKey ?? string.Empty);
            return text.IndexOf("Stat", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("Upgrade", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("SkillSelection", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("SelectUpgrade", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetBlockKey(IFsBattleWaveProcessor processor)
        {
            if (processor == null) return null;
            try
            {
                var method = processor.GetType().GetMethod("GetEventBlockKey",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (method != null && method.GetParameters().Length == 0)
                    return method.Invoke(processor, null) as string;
            }
            catch
            {
                // 反射失败不影响应答：退化为按 Processor 名路由。
            }
            return null;
        }
    }
}
