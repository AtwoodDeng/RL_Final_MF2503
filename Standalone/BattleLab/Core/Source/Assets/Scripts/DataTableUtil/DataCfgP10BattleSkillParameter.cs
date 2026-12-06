using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Game.Hotfix
{
    /// <summary>
    /// P10BattleSkillParameter 技能参数表解析。
    /// 主键 Key 为字符串(如 SKI_idol_atk),HeroStarSkill 表的技能字段即引用此 Key。
    /// </summary>
    public class DataCfgP10BattleSkillParameter
    {
        // 索引: Key(string) -> DRP10BattleSkillParameter
        private Dictionary<string, DRP10BattleSkillParameter> _datas = new Dictionary<string, DRP10BattleSkillParameter>();

        // 技能类型名称 Language 表 ID: Other→200, Attack→201, Final→202, Passive→203, PassiveSkill→204, WorkSkill→205
        private static readonly long[] SkillTypeLanguageIds = { 201, 201, 202, 203, 204, 205 };
        // 技能类型名称缓存: type → 本地化名称
        private Dictionary<P10BattleSkillType, string> _skillTypeNameCache = new Dictionary<P10BattleSkillType, string>();

        public void Init()
        {
            _datas.Clear();
            var dataTable = GameEntry.DataTable.GetDataTable<DRP10BattleSkillParameter>();
            var rows = dataTable.GetAllDataRows();
            foreach (var row in rows)
            {
                if (string.IsNullOrEmpty(row.Key)) continue;
                if (!_datas.ContainsKey(row.Key))
                    _datas.Add(row.Key, row);
            }

            // 构建技能类型名称缓存
            _skillTypeNameCache.Clear();
            for (int i = 0; i < SkillTypeLanguageIds.Length; i++)
            {
                _skillTypeNameCache[(P10BattleSkillType)i] = DataUtility.GetCfg.LanguageData.GetStr(SkillTypeLanguageIds[i]);
            }
        }

        /// <summary>
        /// 通过 Key(技能引用键)获取技能参数行,可能为 null。
        /// </summary>
        public DRP10BattleSkillParameter Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            _datas.TryGetValue(key, out var data);
            return data;
        }

        /// <summary>
        /// 通过 Key 获取技能图标(对应 P10BattleSkillParameter.Icon)。
        /// Key 不存在或 Icon 为空时返回 null。
        /// </summary>
        public string GetIcon(string key)
        {
            var data = Get(key);
            return data == null ? null : data.Icon;
        }

        /// <summary>
        /// 通过 Key 获取技能名称(对应 P10BattleSkillParameter.Name)。
        /// </summary>
        public string GetName(string key)
        {
            var data = Get(key);
            return data == null ? string.Empty : data.Name;
        }

        /// <summary>
        /// 通过 Key 获取技能完整描述(对应 P10BattleSkillParameter.Desc)。
        /// </summary>
        public string GetDesc(string key)
        {
            var data = Get(key);
            return data == null ? string.Empty : data.Desc;
        }

        /// <summary>
        /// 通过 Key 获取技能简化描述(对应 P10BattleSkillParameter.BriefDesc)。
        /// 三选一卡面"简化描述"模式使用；未配置时返回空串，调用方回退完整 Desc。
        /// </summary>
        public string GetBriefDesc(string key)
        {
            var data = Get(key);
            return data == null ? string.Empty : data.BriefDesc;
        }

        /// <summary>
        /// 通过 Key 获取技能描述并经翻译规则解析占位符。
        /// 规则（详见 docs/desc/SkillDesc翻译规则.md）：
        ///   主动技能(type 1/2/4) → {dmg}/{dmg%}、{mpu}/{mpu%}、{arm}/{arm%}、{dmo}/{dmo1~3}、{buf}
        ///     及次子弹 B 变体 {dmgB}/{mpuB}/{armB}/{dmoB}/{dmoB1~3}/{buffB}、Sec 变体 {dmgSec}/{armSec}/{dmoSec}；
        ///   被动技能(type 3) → {pasveffect}/{pasveffect%}（DMO→A值/BUF→概率值/MPU·ARM→倍率值）、{buffdesc}；
        ///   通用 → {name}。
        /// 纯文本 desc 原样返回；配置串缺失/格式不符时跳过对应替换。
        /// 技能表描述**支持全部 Buff 占位符**（{buffname}/{buffdesc}/{buffcastrate} 及 B/Sec 变体）。
        /// 写死的数值请直接写字面文本（旧的 {num:dig}/{num:dig%} 已移除，不再替换）。
        /// </summary>
        /// <param name="unitName">宿主单位名（{name} 替换值）。传入非空时在末尾把 {name}（含嵌套 {buffdesc} 内容）替换为宿主名；为 null/空 时保留 {name} 原样。</param>
        public string GetParsedDesc(string key, string unitName = null)
        {
            var cfg = Get(key);
            if (cfg == null || string.IsNullOrEmpty(cfg.Desc))
                return string.Empty;

            return ParseDescTemplate(cfg.Desc, cfg, key, "Desc", true, unitName);
        }

        /// <summary>
        /// 通过 Key 获取技能简化描述(BriefDesc)并经翻译规则解析占位符。
        /// 占位符规则与 GetParsedDesc 完全一致（{dmg%}/{dmo%}/{effect%}/{buffname}/{buffdesc} 等），
        /// 只是模板取 P10BattleSkillParameter.BriefDesc。
        /// 未配置 BriefDesc 时返回空串，调用方回退 GetParsedDesc（完整描述）。
        /// </summary>
        /// <param name="unitName">宿主单位名（{name} 替换值）。</param>
        public string GetParsedBriefDesc(string key, string unitName = null)
        {
            var cfg = Get(key);
            if (cfg == null || string.IsNullOrEmpty(cfg.BriefDesc))
                return string.Empty;

            return ParseDescTemplate(cfg.BriefDesc, cfg, key, "BriefDesc", false, unitName);
        }

        /// <summary>
        /// 使用指定真实技能 Key 的技能参数，解析一段**外部描述模板**（Selection 卡面等）。
        /// 可解析技能自身的动态数值占位符，例如 {dmo%}、{effect%}、{effect2%}、{dmg%}。
        /// </summary>
        /// <param name="allowBuff">
        /// 是否允许替换 **Buff 家族占位符**（{buf}/{buffname}/{buffdesc}/{buffcastrate} 及 B/Sec/% 变体）。
        /// 默认 <c>false</c>：外部/Selection 模板**不允许直接书写** Buff 占位符，Buff 只能经
        /// {skilldesc}/{skilldescSec} 等引用技能描述间接展开（见 docs/desc/SkillSelectionDesc翻译规则.md §3.1）。
        /// 传 <c>true</c> 可恢复旧行为（仅用于确需在外部模板内联 Buff 的既有场景）。
        /// 未命中替换的 Buff token 会**原样保留**，由调用方做残留诊断。
        /// </param>
        public string ParseExternalDesc(string key, string desc, string unitName = null, bool allowBuff = false)
        {
            if (string.IsNullOrEmpty(desc))
                return string.Empty;

            var cfg = Get(key);
            if (cfg == null)
                return desc;

            return ParseDescTemplate(desc, cfg, key, "ExternalDesc", false, unitName, allowBuff);
        }

        /// <summary>
        /// 使用与完整 Desc 相同的翻译规则解析任意描述模板。
        /// RichText 标签（如 &lt;color&gt;）会原样保留，只替换技能占位符。
        /// </summary>
        /// <param name="allowBuff">是否允许替换 Buff 家族占位符，默认 true（技能表描述路径）。外部模板传 false。</param>
        private string ParseDescTemplate(string desc, DRP10BattleSkillParameter cfg, string key, string sourceName, bool writeDebugLog, string unitName = null, bool allowBuff = true)
        {
            if (string.IsNullOrEmpty(desc) || cfg == null)
                return string.Empty;

            if (writeDebugLog)
            {
                Debug.Log($"[GetParsedDesc] 入口 key={key} source={sourceName} type={cfg.SkillType} allowBuff={allowBuff} Desc='{desc}' tpl='{cfg.ActionTemplate}' AEC='{cfg.ActionEffectConfig}' DMG='{cfg.DamageCfg}' DMO='{cfg.DamageModifierCfg}' BUF='{cfg.BuffCfg}' DMGSec='{cfg.DamageCfgSec}' DMOSec='{cfg.DamageModifierCfgSec}' BUFSec='{cfg.BuffCfgSec}'");
            }

            // 被动(type 3) 与主动(type 1/2/4) 走不同占位符规则。
            if (cfg.SkillType == 3 || cfg.SkillType == 6)
                desc = ReplacePassiveDesc(desc, cfg, allowBuff);
            else
                desc = ReplaceActiveDesc(desc, cfg, allowBuff);

            // {name} 在末尾统一替换（unitName 非空时）：覆盖 desc 自身与嵌套 {buffdesc} 展开的文本。
            // 无单位上下文(unitName 为 null/空)时保留 {name} 原样，由外层按单位语境再替换。
            if (!string.IsNullOrEmpty(unitName) && desc.Contains("{name}"))
                desc = desc.Replace("{name}", unitName);

            if (writeDebugLog)
            {
                var leftover = new Regex(@"\{[^}]*\}").Match(desc);
                Debug.Log($"[GetParsedDesc] 出口 {key} source={sourceName} 残留占位符='{(leftover.Success ? leftover.Value : "无")}' 最终='{desc}'");
            }

            return desc;
        }

        private static readonly Regex TagConfigRegex = new Regex(@"^\[(.*?)\]\{(.*?)\}$");

        /// <summary>解析 [TAG]{content} 配置串，返回 '|' 分隔的项数组；config 为空/格式不匹配/tag 不符 → null。</summary>
        private static string[] ParseTaggedConfig(string config, string tag)
        {
            if (string.IsNullOrEmpty(config)) return null;
            var match = TagConfigRegex.Match(config);
            if (!match.Success || !match.Groups[1].Value.Equals(tag)) return null;
            return match.Groups[2].Value.Split('|');
        }

        /// <summary>安全解析 int，失败返回 defaultValue（UI 展示路径不因脏数据崩溃）。</summary>
        private static int SafeParseInt(string s, int defaultValue = 0)
        {
            return int.TryParse(s, out var v) ? v : defaultValue;
        }

        #region 主动技能翻译（type 1/2/4）

        /// <summary>
        /// 主动技能占位符替换：{dmg}/{dmg%}、{mpu}/{mpu%}、{arm}/{arm%}、{dmo}/{dmo1~3}、{buf}，
        /// 次子弹 B 变体 {dmgB}/{mpuB}/{armB}/{dmoB}/{dmoB1~3}/{buffB}，以及次子弹 Sec 变体
        /// {dmgSec}/{dmgSec%}/{dmgcntSec}、{armSec}/{armSec%}、{dmoSec}/{dmoSec1~3}、{buffnameSec}/{buffdescSec}/{buffcastrateSec}；
        /// BuffCfg 列同时支持 {buffname}/{buffdesc}/{buffcastrate}（主子弹）。
        /// </summary>
        /// <param name="allowBuff">
        /// false 时**跳过全部 Buff 家族占位符**（{buf}/{buffB}/{buffname}/{buffdesc}/{buffcastrate} 及 B/Sec/% 变体），
        /// 其余数值占位符照常替换——用于外部/Selection 模板（见 ParseExternalDesc）。
        /// </param>
        private static string ReplaceActiveDesc(string desc, DRP10BattleSkillParameter cfg, bool allowBuff = true)
        {
            desc = ReplaceDmg(desc, cfg.DamageCfg, "");                     // {dmg} {dmg%}
            desc = ReplaceMpuActive(desc, cfg.DamageCfg, "");               // {mpu} {mpu%}
            desc = ReplaceArmActive(desc, cfg.DamageCfg, "");               // {arm} {arm%} {arm1~N}
            desc = ReplaceDmoActive(desc, cfg.DamageModifierCfg, "");       // {dmo} {dmo1~3}
            if (allowBuff)
            {
                desc = ReplaceBufActive(desc, cfg.BuffCfg, "{buf}");            // {buf} {buf%}
                desc = ReplaceBuffDescPlaceholder(desc, cfg.BuffCfg);           // {buffname} {buffdesc}
                desc = ReplaceBuffCastRate(desc, cfg.BuffCfg);                  // {buffcastrate}
            }
            desc = ReplaceDmg(desc, cfg.DamageCfgSec, "B");                 // {dmgB} {dmgB%}
            desc = ReplaceMpuActive(desc, cfg.DamageCfgSec, "B");           // {mpuB} {mpuB%}
            desc = ReplaceArmActive(desc, cfg.DamageCfgSec, "B");           // {armB} {armB%} {armB1~N}
            desc = ReplaceDmoActive(desc, cfg.DamageModifierCfgSec, "B");   // {dmoB} {dmoB1~3}
            if (allowBuff)
                desc = ReplaceBufActive(desc, cfg.BuffCfgSec, "{buffB}");       // {buffB} {buffB%}

            // 次子弹 Sec 变体（与 B 变体同源，命名统一为 Sec 后缀）：
            // {dmgSec}/{dmgSec%}/{dmgcntSec}、{armSec}/{armSec%}、{dmoSec}/{dmoSec1~3}/{dmoSec1~3%}、
            // {buffnameSec}/{buffdescSec}/{buffcastrateSec}（BuffCfgSec 列）
            desc = ReplaceDmg(desc, cfg.DamageCfgSec, "Sec");                 // {dmgSec} {dmgSec%} {dmgcntSec}
            desc = ReplaceDmoActive(desc, cfg.DamageModifierCfgSec, "Sec");   // {dmoSec} {dmoSec1~3}
            desc = ReplaceArmActive(desc, cfg.DamageCfgSec, "Sec");           // {armSec} {armSec%} {armSec1~N}
            if (allowBuff)
            {
                desc = ReplaceBuffDescPlaceholder(desc, cfg.BuffCfgSec, "Sec");   // {buffnameSec} {buffdescSec}
                desc = ReplaceBuffCastRate(desc, cfg.BuffCfgSec, "Sec");          // {buffcastrateSec} {buffcastrateSec%}
            }
            return desc;
        }

        /// <summary>[DMG] 倍率值：{dmg} 原值(VarPct) 的**绝对值**，{dmg%} 为 |VarPct|×0.1%，{dmgcnt} 段数(DmgCnt)。suffix="B"/"Sec" 时替换 {dmgB}/{dmgcntB} / {dmgSec}/{dmgcntSec}。</summary>
        private static string ReplaceDmg(string desc, string dmgCfg, string suffix)
        {
            var items = ParseTaggedConfig(dmgCfg, "DMG");
            if (items == null) return desc;
            var parts = items[0].Split('#');
            int varPct = parts.Length > 1 ? SafeParseInt(parts[1]) : 0;
            int dmgCnt = parts.Length > 2 ? SafeParseInt(parts[2]) : 0;
            // 倍率取绝对值显示：VarPct 为负（如“降低/回复”类配置）时，方向由 desc 文案表达，数值不显示负号。
            int absVarPct = Math.Abs(varPct);
            desc = desc.Replace($"{{dmg{suffix}}}", absVarPct.ToString());
            desc = desc.Replace($"{{dmg{suffix}%}}", Mathf.RoundToInt(Mathf.Abs(varPct) * 0.1f).ToString() + "%");
            desc = desc.Replace($"{{dmgcnt{suffix}}}", dmgCnt.ToString());
            return desc;
        }

        /// <summary>
        /// [MPU]{BaseValuePropType#ValuePct#Tags}：
        /// {mpu} 显示最终基础回复值的配置量。
        /// FixedValue(10) 时战斗公式为 1000 * ValuePct * 0.001，因此最终就是 ValuePct。
        /// {mpu%} 保留倍率百分比表达（ValuePct * 0.1%）。
        /// suffix="B" 时支持 {mpuB}/{mpuB%}。
        /// </summary>
        private static string ReplaceMpuActive(string desc, string mpuCfg, string suffix)
        {
            var items = ParseTaggedConfig(mpuCfg, "MPU");
            if (items == null || items.Length == 0)
                return desc;

            var parts = items[0].Split('#');
            if (parts.Length < 2)
                return desc;

            int baseValuePropType = SafeParseInt(parts[0]);
            int valuePct = SafeParseInt(parts[1]);

            // 目前 FixedValue 是体系卡能量回复最常用的配置：
            // [MPU]{10#4#0} => 实际回复 4 点能量。
            // 其他基础属性类型下，没有战斗单位上下文无法在纯UI阶段求最终绝对值，
            // 因此 {mpu} 回退显示配置系数 valuePct（绝对值）。
            int displayValue = Math.Abs(valuePct);

            desc = desc.Replace($"{{mpu{suffix}}}", displayValue.ToString());
            desc = desc.Replace($"{{mpu{suffix}%}}", Mathf.RoundToInt(Math.Abs(valuePct) * 0.1f).ToString() + "%");
            return desc;
        }

        /// <summary>
        /// [ARM]{BaseValuePropType#ValuePct#Tags}：
        /// {arm} 显示护甲倍率配置量（ValuePct 绝对值），{arm%} 为 ValuePct × 0.1%。
        /// 主动技能的 [ARM] 与 [MPU] 一样写在 DamageCfg / DamageCfgSec 列（该列为通用效果配置列）。
        /// suffix="B" 时支持 {armB}/{armB%}，suffix="Sec" 时支持 {armSec}/{armSec%}；
        /// 多项配置（'|' 分隔）第 N 项 → {armN}/{armN%}（同理 {armB1}… / {armSec1}…）。
        /// </summary>
        private static string ReplaceArmActive(string desc, string armCfg, string suffix)
        {
            var items = ParseTaggedConfig(armCfg, "ARM");
            if (items == null || items.Length == 0)
                return desc;

            for (int i = 0; i < items.Length; i++)
            {
                var parts = items[i].Split('#');
                if (parts.Length < 2)
                    continue;

                // 倍率取绝对值显示（配置为负时方向由 desc 文案表达）
                int valuePct = Math.Abs(SafeParseInt(parts[1]));
                string valueStr = valuePct.ToString();
                string pctStr = Mathf.RoundToInt(valuePct * 0.1f).ToString() + "%";
                string idx = (i + 1).ToString();

                if (i == 0)
                {
                    desc = desc.Replace($"{{arm{suffix}}}", valueStr);
                    desc = desc.Replace($"{{arm{suffix}%}}", pctStr);
                }
                desc = desc.Replace($"{{arm{suffix}{idx}}}", valueStr);
                desc = desc.Replace($"{{arm{suffix}{idx}%}}", pctStr);
            }
            return desc;
        }

        /// <summary>[DMO] 项 2 字段 [target,valueA] / 5 字段 [target,type,paramX,valueA,valueB]：{dmo} 第1项 valueA，{dmo1~3} 第 N 项 valueA（取绝对值显示）。</summary>
        private static string ReplaceDmoActive(string desc, string dmoCfg, string suffix)
        {
            var items = ParseTaggedConfig(dmoCfg, "DMO");
            if (items == null) return desc;
            for (int i = 0; i < items.Length; i++)
            {
                var parts = items[i].Split('#');
                int valueA = 0;
                if (parts.Length == 2) valueA = SafeParseInt(parts[1]);
                else if (parts.Length == 5) valueA = SafeParseInt(parts[3]);
                // 数值取绝对值显示（配置为负时方向由 desc 文案表达）
                valueA = Math.Abs(valueA);
                string v = valueA.ToString();
                string pct = Mathf.RoundToInt(valueA * 0.1f).ToString() + "%";
                string idx = (i + 1).ToString();
                if (i == 0)
                {
                    desc = desc.Replace($"{{dmo{suffix}}}", v);
                    desc = desc.Replace($"{{dmo{suffix}%}}", pct);
                }
                desc = desc.Replace($"{{dmo{suffix}{idx}}}", v);
                desc = desc.Replace($"{{dmo{suffix}{idx}%}}", pct);
            }
            return desc;
        }

        /// <summary>[BUF] 项 2 字段 [buffKey,ValueA] / 4 字段 / 6 字段：{buf} 第1项 Modifier.ValueA（取绝对值显示）。placeholder 传 {buf} 或 {buffB}。</summary>
        private static string ReplaceBufActive(string desc, string bufCfg, string placeholder)
        {
            var items = ParseTaggedConfig(bufCfg, "BUF");
            if (items == null) return desc;
            var parts = items[0].Split('#');
            int valueA = 0;
            if (parts.Length == 2) valueA = SafeParseInt(parts[1]);
            else if (parts.Length == 4) valueA = SafeParseInt(parts[3]);
            else if (parts.Length == 6) valueA = SafeParseInt(parts[4]);
            valueA = Math.Abs(valueA);
            desc = desc.Replace(placeholder, valueA.ToString());
            desc = desc.Replace(placeholder.Replace("}", "%}"), Mathf.RoundToInt(valueA * 0.1f).ToString() + "%");
            return desc;
        }

        #endregion

        #region 被动技能翻译（type 3）

        /// <summary>
        /// 被动技能占位符替换：按 ActionTemplate 从 ActionEffectConfig 取 {pasveffect}/{pasveffect%}；
        /// act_buff/act_buff_dmg 额外解析 {buffdesc}（BUF 配置 buffKey → P10BattleBuff.Desc，多 buff 换行拼接去重）。
        /// </summary>
        /// <param name="allowBuff">false 时跳过 {buffdesc}/{buffname}/{buffcastrate}（外部/Selection 模板用）。</param>
        private static string ReplacePassiveDesc(string desc, DRP10BattleSkillParameter cfg, bool allowBuff = true)
        {
            switch (cfg.ActionTemplate)
            {
                case "act_mod_dmg":
                    desc = ReplacePassiveEffect(desc, cfg.ActionEffectConfig, "DMO"); // A值
                    break;
                case "act_property":
                case "act_team_property":
                    desc = ReplacePassiveEffect(desc, cfg.ActionEffectConfig, "PMO"); // 属性/团队属性修改值(流派技能)
                    break;
                case "act_buff":
                case "act_buff_dmg":
                    desc = ReplacePassiveEffect(desc, cfg.ActionEffectConfig, "BUF");  // 概率值
                    desc = ReplacePassiveEffect(desc, cfg.ActionEffectConfig, "BUFR");
                    if (allowBuff)
                    {
                        desc = ReplaceBuffCastRate(desc, cfg.ActionEffectConfig);          // {buffcastrate}
                        desc = ReplaceBuffDescPlaceholder(desc, cfg.ActionEffectConfig);
                    }
                    break;
                case "act_mp":
                    desc = ReplacePassiveEffect(desc, cfg.ActionEffectConfig, "MPU");  // 倍率值(ValuePct)
                    break;
                case "act_armor":
                    desc = ReplacePassiveEffect(desc, cfg.ActionEffectConfig, "ARM");  // 倍率值(ValuePct)
                    break;
                default:
                    // ActionTemplate 未覆盖时，按 AEC 内容自动识别 [BUFR]（随机 buff）
                    desc = ReplacePassiveEffect(desc, cfg.ActionEffectConfig, "BUFR");
                    if (allowBuff)
                    {
                        desc = ReplaceBuffCastRate(desc, cfg.ActionEffectConfig);
                        desc = ReplaceBuffDescPlaceholder(desc, cfg.ActionEffectConfig);
                    }
                    break;
            }
            return desc;
        }

        /// <summary>
        /// 从 AEC 指定标签取被动技能占位符值：
        /// 第 1 项 → {pasveffect}/{pasveffect%} + 别名 {effect}/{effect%}/{effect1}/{effect1%}；
        /// 第 N 项 → {effectN}/{effectN%}（流派技能 desc 用 {effect%}/{effect2%}... 约定，见 SkillDesc翻译规则.md）。
        /// DMO→valueA，BUF/BUFR→Modifier.ValueA(概率值)，MPU/ARM→ValuePct(倍率值)，PMO→value(字段[2])。
        /// </summary>
        private static string ReplacePassiveEffect(string desc, string aec, string tag)
        {
            var items = ParseTaggedConfig(aec, tag);
            if (items == null) return desc;

            for (int i = 0; i < items.Length; i++)
            {
                var parts = items[i].Split('#');
                // 数值取绝对值显示（配置为负时方向由 desc 文案表达）
                int value = Math.Abs(ParsePassiveValue(tag, parts));
                string valueStr = value.ToString();
                string pctStr = Mathf.RoundToInt(value * 0.1f).ToString() + "%";
                string idx = (i + 1).ToString();
                if (i == 0)
                {
                    desc = desc.Replace("{pasveffect}", valueStr);
                    desc = desc.Replace("{pasveffect%}", pctStr);
                    desc = desc.Replace("{effect}", valueStr);
                    desc = desc.Replace("{effect%}", pctStr);

                    // 标签专用别名。
                    // 例如 [MPU]{...} 除了兼容 {effect}/{pasveffect}，
                    // 也直接支持卡面文案中更直观的 {mpu}/{mpu%}。
                    if (tag == "MPU")
                    {
                        desc = desc.Replace("{mpu}", valueStr);
                        desc = desc.Replace("{mpu%}", pctStr);
                    }
                    else if (tag == "ARM")
                    {
                        desc = desc.Replace("{arm}", valueStr);
                        desc = desc.Replace("{arm%}", pctStr);
                    }
                }

                desc = desc.Replace("{effect" + idx + "}", valueStr);
                desc = desc.Replace("{effect" + idx + "%}", pctStr);

                // 同时支持多项形式：{mpu1}/{mpu2}、{arm1}/{arm2}。
                if (tag == "MPU")
                {
                    desc = desc.Replace("{mpu" + idx + "}", valueStr);
                    desc = desc.Replace("{mpu" + idx + "%}", pctStr);
                }
                else if (tag == "ARM")
                {
                    desc = desc.Replace("{arm" + idx + "}", valueStr);
                    desc = desc.Replace("{arm" + idx + "%}", pctStr);
                }
            }
            return desc;
        }

        /// <summary>按标签取单条配置项的值（无匹配返回 0）。</summary>
        private static int ParsePassiveValue(string tag, string[] parts)
        {
            switch (tag)
            {
                case "DMO":
                    if (parts.Length == 2) return SafeParseInt(parts[1]);
                    if (parts.Length == 5) return SafeParseInt(parts[3]);
                    return 0;
                case "BUF":
                case "BUFR":
                    if (parts.Length == 2) return SafeParseInt(parts[1]);
                    if (parts.Length == 4) return SafeParseInt(parts[3]);
                    if (parts.Length == 6) return SafeParseInt(parts[4]);
                    return 0;
                case "MPU":
                case "ARM":
                    return parts.Length > 1 ? SafeParseInt(parts[1]) : 0;
                case "PMO":
                    return parts.Length > 2 ? SafeParseInt(parts[2]) : 0;
            }
            return 0;
        }

        /// <summary>{buffcastrate}：BUF/BUFR 配置第 1 项施放概率（Modifier.ValueA，取绝对值显示）；{buffcastrate%} 为 ×0.1%。suffix="Sec" 时替换 {buffcastrateSec}/{buffcastrateSec%}（BuffCfgSec 次子弹）。</summary>
        private static string ReplaceBuffCastRate(string desc, string aec, string suffix = "")
        {
            var items = ParseTaggedConfig(aec, "BUF");
            if (items == null) items = ParseTaggedConfig(aec, "BUFR");
            if (items == null) return desc;
            var parts = items[0].Split('#');
            int valueA = 0;
            if (parts.Length == 2) valueA = SafeParseInt(parts[1]);
            else if (parts.Length == 4) valueA = SafeParseInt(parts[3]);
            else if (parts.Length == 6) valueA = SafeParseInt(parts[4]);
            valueA = Math.Abs(valueA);
            desc = desc.Replace($"{{buffcastrate{suffix}}}", valueA.ToString());
            desc = desc.Replace($"{{buffcastrate{suffix}%}}", Mathf.RoundToInt(valueA * 0.1f).ToString() + "%");
            return desc;
        }

        /// <summary>
        /// {buffdesc}（+可选 suffix）替换为 【Buff名】：Buff效果（按 buffKey 去重，多 buff 换行拼接）；
        /// {buffname}（+可选 suffix）替换为 Buff 名（多 buff 用 、 连接，**不加【】**）。
        /// suffix="Sec" 时替换 {buffdescSec}/{buffnameSec}（BuffCfgSec 次子弹），默认空串即主子弹/被动 {buffdesc}/{buffname}。
        /// </summary>
        private static string ReplaceBuffDescPlaceholder(string desc, string aec, string suffix = "")
        {
            var items = ParseTaggedConfig(aec, "BUF");
            if (items == null) items = ParseTaggedConfig(aec, "BUFR");
            if (items == null) return desc;

            var sbDesc = new System.Text.StringBuilder();
            var sbName = new System.Text.StringBuilder();
            var seen = new HashSet<string>();
            foreach (var item in items)
            {
                var parts = item.Split('#');
                var buffKey = parts.Length > 0 ? parts[0] : null;
                if (string.IsNullOrEmpty(buffKey) || !seen.Add(buffKey)) continue;
                var buffName = DataUtility.GetCfg.P10BattleBuffData.GetName(buffKey);
                var buffDesc = DataUtility.GetCfg.P10BattleBuffData.GetTranslatedDesc(buffKey);
                if (string.IsNullOrEmpty(buffName) && string.IsNullOrEmpty(buffDesc)) continue;
                if (sbDesc.Length > 0) sbDesc.Append("\n");
                sbDesc.Append(string.IsNullOrEmpty(buffName) ? buffDesc : $"【{buffName}】：{buffDesc}");
                if (sbName.Length > 0) sbName.Append("、");
                sbName.Append(buffName);
            }
            desc = desc.Replace($"{{buffdesc{suffix}}}", sbDesc.ToString());
            // {buffname} 只输出 Buff 名（多 buff 用 、 连接），不加【】——
            // 括号由表侧文案自行书写（当前 108 处配置均写 <color=...>{buffname}</color>，无【】）。
            desc = desc.Replace($"{{buffname{suffix}}}", sbName.ToString());
            return desc;
        }

        #endregion

        /// <summary>
        /// 通过 Key 获取技能类型(对应 P10BattleSkillParameter.SkillType,整数枚举)。
        /// Key 不存在时返回 0。
        /// </summary>
        public P10BattleSkillType GetSkillType(string key)
        {
            var data = Get(key);
            return data == null ? P10BattleSkillType.None : (P10BattleSkillType)Math.Clamp(data.SkillType,1,7);
        }

        public string GetSkillTypeName( string key )
        {
            var type = GetSkillType(key);
            return GetSkillTypeName(type);
        }

        /// <summary>
        /// 将 P10BattleSkillParameter.SkillType 整数枚举转为可显示的中文名。
        /// 枚举:0=其他,1=普通攻击,2=大招,3=被动,4=带技能的角色站位。
        /// </summary>
        public string GetSkillTypeName(P10BattleSkillType type)
        {
            if (type == P10BattleSkillType.TeamPassive) return "团队被动";
            if (type == P10BattleSkillType.TeamPassiveSkill) return "团队触发型被动";
            if (_skillTypeNameCache.TryGetValue(type, out var name))
                return name;
            return string.Empty;
        }
    }
}
