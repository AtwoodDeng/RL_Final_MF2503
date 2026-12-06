using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10 事件结算的统一日志（"一行一次结算"）。
    ///
    /// 行格式（字段顺序固定、单行、禁止换行，供日志分析脚本按前后缀解析）：
    /// <code>
    /// ★★★【事件结算】机制=&lt;Mechanism&gt; 事件Id=&lt;EventId&gt; 事件Key=&lt;DR Key，可空&gt; 波次=&lt;WaveIndex+1&gt;/&lt;TotalWave&gt; 轮次=&lt;Round&gt;/&lt;Total&gt; 选择=&lt;choice&gt; 效果=&lt;effect&gt; 目标=&lt;targets&gt; 详情=&lt;detail&gt;
    /// </code>
    ///
    /// 约定：
    /// - 机制：取 <see cref="P10BattleEventMechanismType"/> 的枚举名（Fight 事件对应 <c>Battle</c>），拿不到时由调用方给中文短名；
    /// - 选择：Stat = <c>slot=N key=SS_x</c>；二选一 = <c>left|right</c> / <c>cancel|confirm</c>；确认类 = <c>pickup|confirm</c>；Fight = <c>fight</c>；
    /// - 效果：PMO → <c>属性名+数值</c> 列表；DMG → <c>伤害 +N</c> / <c>治疗 +N</c>；掉落 → <c>掉落: itemId×N</c>；技能 → <c>获得技能 key</c>；Buff → <c>Buff key×场数</c>；
    ///   多段效果用 <c>;</c> 连接，总长超过 240 字符截断并追加 <c>…</c>；
    /// - 目标：<c>全体</c> / <c>玩家N人(id1,id2,id3)</c> / <c>无目标</c>；Fight = <c>怪物组Id=N/Boss=否</c>；
    /// - 详情：原始配置串或 Id 串（不做解析），可空；
    /// - 数字一律 <see cref="CultureInfo.InvariantCulture"/>；本类**不引用 UnityEngine**（Core 纯逻辑）。
    ///
    /// 说明：已存在的 ★★★【P10属性修改】/【掉落物品】等明细日志保留不动，本类是"结算摘要"层。
    /// </summary>
    public static class P10EventSettleLog
    {
        /// <summary>行前缀（与既有 ★★★ 日志同族，便于一把 grep）。</summary>
        public const string Tag = "★★★【事件结算】";

        /// <summary>效果段最大长度（超过则截断加 …）。</summary>
        public const int MaxEffectLength = 240;

        /// <summary>目标单位列表最多展示的个数。</summary>
        public const int MaxTargetsListed = 3;

        /// <summary>"全体"目标文本（团队向/全队 PMO 等无具体单位集合时使用）。</summary>
        public const string TargetsAll = "全体";

        /// <summary>"无目标"目标文本。</summary>
        public const string TargetsNone = "无目标";

        #region Report

        /// <summary>
        /// 输出一行事件结算日志。字段顺序固定，见类注释。
        /// </summary>
        /// <param name="waveIndex">波次下标（0 基，内部会 +1 输出成 1 基）</param>
        /// <param name="totalWave">本局总波次（未知传 0）</param>
        /// <param name="round">当前轮次（1 基；单次事件传 1）</param>
        /// <param name="totalRound">总轮次（单次事件传 1）</param>
        public static void Report(
            FsBattleLogic battle,
            string mechanism,
            int eventId,
            string eventKey,
            int waveIndex,
            int totalWave,
            int round,
            int totalRound,
            string choice,
            string effect,
            string targets,
            string detail)
        {
            if (battle == null)
                return;
            // 回放校验会重跑同一场战斗：不重复落结算日志（否则同一帧会出现两份）
            if (battle.IsReplayMode)
                return;

            var sb = new StringBuilder(320);
            sb.Append(Tag);
            sb.Append("机制=").Append(Text(mechanism));
            sb.Append(" 事件Id=").Append(Int(eventId));
            sb.Append(" 事件Key=").Append(Text(eventKey));
            sb.Append(" 波次=").Append(Int(waveIndex >= 0 ? waveIndex + 1 : 0)).Append('/').Append(Int(totalWave));
            sb.Append(" 轮次=").Append(Int(Math.Max(1, round))).Append('/').Append(Int(Math.Max(1, totalRound)));
            sb.Append(" 选择=").Append(Text(choice));
            sb.Append(" 效果=").Append(Truncate(Text(effect), MaxEffectLength));
            sb.Append(" 目标=").Append(Text(targets));
            sb.Append(" 详情=").Append(Text(detail));

            FsBattleLog.Log(battle, sb.ToString(), BattleLogType.EventSettle);
        }

        /// <summary>
        /// Report 的便捷重载：波次/总波次直接从 <paramref name="wave"/> + <c>battle.ProcessorHelper.TotalWave</c> 取。
        /// </summary>
        public static void ReportForWave(
            FsBattleLogic battle,
            IWaveData wave,
            string mechanism,
            int eventId,
            string eventKey,
            int round,
            int totalRound,
            string choice,
            string effect,
            string targets,
            string detail)
        {
            int waveIndex = wave != null ? wave.WaveIndex : -1;
            int totalWave = battle != null && battle.ProcessorHelper != null ? battle.ProcessorHelper.TotalWave : 0;
            Report(battle, mechanism, eventId, eventKey, waveIndex, totalWave, round, totalRound, choice, effect, targets, detail);
        }

        /// <summary>
        /// 机制名：优先取事件波的 <see cref="P10BattleEventMechanismType"/> 枚举名；波数据缺失时用 <paramref name="fallback"/>。
        /// </summary>
        public static string MechanismOf(IWaveData wave, string fallback = "")
        {
            var p10Wave = wave as WaveData_P10BattleEvent;
            return p10Wave != null ? p10Wave.MechanismType.ToString() : (fallback ?? string.Empty);
        }

        #endregion

        #region PMO（属性修改）

        /// <summary>属性修改配置 → <c>属性名+数值</c> 列表（逗号分隔）；空配置返回空串。</summary>
        public static string DescribePmo(FsUnitPropertyModifyConfig config)
        {
            if (config.modifiers == null || config.modifiers.Length == 0)
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < config.modifiers.Length; i++)
            {
                var part = DescribePmoModifier(config.modifiers[i]);
                if (string.IsNullOrEmpty(part))
                    continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(part);
            }
            return sb.ToString();
        }

        /// <summary>单条属性修改 → <c>属性名+数值</c>。</summary>
        public static string DescribePmoModifier(FsUnitPropertyModify modifier)
        {
            return PmoText(modifier.Property, modifier.OpType, modifier.Value);
        }

        /// <summary>
        /// 属性修改的原始配置串（<c>[PMO]{...}</c> 内层或整串）→ 描述；解析失败返回空串（绝不抛）。
        /// </summary>
        public static string DescribePmoConfig(string effectConfig)
        {
            if (string.IsNullOrEmpty(effectConfig))
                return string.Empty;

            try
            {
                return DescribePmo(FsUnitPropertyModifyConfig.Parse(effectConfig));
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string PmoText(FsUnitPropertyType property, NumericOperation op, int value)
        {
            string name = PropertyName(property);
            if (string.IsNullOrEmpty(name))
                name = property.ToString();

            // Add / CounterAdd / LevelScale 视为"加算"，Pct / CounterPct 视为"百分比"；
            // 百分比数值为千分制，展示时 /10 转百分数（与 P10Ext.TranslatePropertyModify 的 Value*0.1f 一致）。
            bool pct = op == NumericOperation.Pct || op == NumericOperation.CounterPct
                || (op == NumericOperation.Add && P10Ext.IsPropertyValueDisplayedAsPercent(property, op));
            int shown = pct ? (int)System.Math.Round(value * 0.1) : value;
            return pct ? $"{name}{Signed(shown)}%" : $"{name}{Signed(shown)}";
        }

        /// <summary>属性名（复用 P10BattleText 表）；未配置时返回空串，由调用方回退枚举名。</summary>
        public static string PropertyName(FsUnitPropertyType property)
        {
            try
            {
                var battleCfg = Cfg.Ins != null ? Cfg.Ins.Battle : null;
                if (battleCfg == null || battleCfg.BattleText == null)
                    return string.Empty;
                return battleCfg.BattleText.GetPropertyNameByType(property) ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        #endregion

        #region DMG（伤害/治疗）

        /// <summary>伤害/治疗配置 → <c>伤害 +350</c> / <c>治疗 +350</c>（<c>DmgCnt&gt;1</c> 时追加 <c>×N</c>）。</summary>
        public static string DescribeDmg(P10DamageProp dmg)
        {
            if (dmg == null)
                return string.Empty;

            // VarPct 为千分制倍率：负 = 回血（对友方治疗），正 = 造成伤害（见 FsP10BattleEventData.cs:89/134 注释）
            string kind = dmg.VarPct < 0 ? "治疗" : "伤害";
            var sb = new StringBuilder(24);
            sb.Append(kind).Append(' ');
            // VarPct 为千分制倍率（100%=1000），展示 /10 成百分数，避免与"90%实际只有9%"混淆
            sb.Append(Signed((int)System.Math.Round(Math.Abs(dmg.VarPct) * 0.1))).Append('%');
            if (dmg.DmgCnt > 1)
                sb.Append('×').Append(Int(dmg.DmgCnt));
            return sb.ToString();
        }

        #endregion

        #region 掉落 / 技能 / Buff

        /// <summary>掉落池 Id（未解析具体物品）→ <c>掉落: dropId=1001</c>。</summary>
        public static string DescribeDrop(int dropId)
        {
            return dropId > 0 ? $"掉落: dropId={Int(dropId)}" : string.Empty;
        }

        /// <summary>已确定的物品列表 → <c>掉落: 1001×2,1002×1</c>（最多 <paramref name="maxEntries"/> 项，其余折叠）。</summary>
        public static string DescribeDropItems(IEnumerable<FsBattleItem> items, int maxEntries = 4)
        {
            return DescribeItems("掉落", items, maxEntries);
        }

        /// <summary>
        /// 通用物品列表 → <c>&lt;label&gt;: 1001×2,1002×1</c>（最多 <paramref name="maxEntries"/> 项，其余折叠）。
        /// 空列表/无有效物品返回空串。供掉落/隐藏掉落等不同标签复用。
        /// </summary>
        public static string DescribeItems(string label, IEnumerable<FsBattleItem> items, int maxEntries = 4)
        {
            if (items == null)
                return string.Empty;

            var sb = new StringBuilder();
            int shown = 0, total = 0;
            foreach (var item in items)
            {
                if (item.itemId <= 0 || item.count <= 0)
                    continue;
                total++;
                if (shown >= maxEntries)
                    continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(Int(item.itemId)).Append('×').Append(Int(item.count));
                shown++;
            }

            if (sb.Length == 0)
                return string.Empty;

            if (total > shown)
                sb.Append(",…");

            return (string.IsNullOrEmpty(label) ? string.Empty : label + ": ") + sb;
        }

        /// <summary>技能 Key（可带名字）→ <c>获得技能 SS_x</c> / <c>获得技能 SS_x(火球)</c>。</summary>
        public static string DescribeSkill(string skillKey, string skillName = null)
        {
            if (string.IsNullOrEmpty(skillKey))
                return string.Empty;
            return string.IsNullOrEmpty(skillName)
                ? $"获得技能 {Text(skillKey)}"
                : $"获得技能 {Text(skillKey)}({Text(skillName)})";
        }

        /// <summary>单个 Buff Key → <c>Buff key</c>。</summary>
        public static string DescribeBuff(string buffKey)
        {
            return string.IsNullOrEmpty(buffKey) ? string.Empty : $"Buff {Text(buffKey)}";
        }

        /// <summary>[EADD] 追加敌方配置 → <c>追加怪 781101018#4,781101018#6</c>（站位 0 显示 auto）。</summary>
        public static string DescribeEnemyAdd(P10EnemyAddConfig config)
        {
            if (config == null || config.entries == null || config.entries.Length == 0)
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < config.entries.Length; i++)
            {
                var entry = config.entries[i];
                if (entry == null || entry.MonsterId <= 0)
                    continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(Text(entry.MonsterId.ToString()));
                sb.Append('#').Append(entry.Slot > 0 ? Int(entry.Slot) : "auto");
            }

            return sb.Length == 0 ? string.Empty : "追加怪 " + sb;
        }

        /// <summary>Buff 配置 → <c>Buff key×场数,...</c>（Battles&lt;=1 时省略 <c>×N</c>）。</summary>
        public static string DescribeBuff(P10BBufConfig config)
        {
            if (config == null || config.entries == null || config.entries.Length == 0)
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < config.entries.Length; i++)
            {
                var entry = config.entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.BuffKey))
                    continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append("Buff ").Append(Text(entry.BuffKey));
                if (entry.Battles > 1)
                    sb.Append('×').Append(Int(entry.Battles));
            }
            return sb.ToString();
        }

        #endregion

        #region 目标 / 拼接

        /// <summary>单位集合 → <c>玩家N人(id1,id2,id3)</c>；空集合 → <c>无目标</c>。</summary>
        public static string DescribeTargets(IEnumerable<FsUnitLogic> units)
        {
            if (units == null)
                return TargetsNone;

            var sb = new StringBuilder();
            int count = 0;
            foreach (var unit in units)
            {
                if (unit == null)
                    continue;
                count++;
                if (count > MaxTargetsListed)
                    continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(Text(unit.Data != null ? unit.Data.Id : unit.HeroId.ToString(CultureInfo.InvariantCulture)));
            }

            if (count == 0)
                return TargetsNone;

            var head = $"玩家{Int(count)}人";
            if (sb.Length == 0)
                return head;
            // 超过 MaxTargetsListed 时列表只展示前 3 个，追加 … 表示省略
            return count > MaxTargetsListed ? $"{head}({sb}…)" : $"{head}({sb})";
        }

        /// <summary>多段效果拼接：跳过空段、用 <c>;</c> 连接；总数超过 <see cref="MaxEffectLength"/> 截断加 …。</summary>
        public static string Join(params string[] parts)
        {
            if (parts == null || parts.Length == 0)
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (string.IsNullOrEmpty(part))
                    continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(part);
            }

            return Truncate(sb.ToString(), MaxEffectLength);
        }

        /// <summary>超长截断（保留前 <paramref name="max"/> 个字符 + <c>…</c>）。</summary>
        public static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            if (max <= 0 || text.Length <= max)
                return text;
            return text.Substring(0, max) + "…";
        }

        #endregion

        #region 基础格式化

        /// <summary>单行化：去 \r / \n（避免一行变多行），去首尾空白。</summary>
        public static string Text(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            if (text.IndexOf('\r') >= 0)
                text = text.Replace("\r\n", " ").Replace('\r', ' ');
            if (text.IndexOf('\n') >= 0)
                text = text.Replace('\n', ' ');

            return text.Trim();
        }

        /// <summary>InvariantCulture 整数。</summary>
        public static string Int(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>带符号整数（正数补 +，负数用 -）。</summary>
        public static string Signed(int value)
        {
            return value >= 0
                ? "+" + value.ToString(CultureInfo.InvariantCulture)
                : value.ToString(CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
