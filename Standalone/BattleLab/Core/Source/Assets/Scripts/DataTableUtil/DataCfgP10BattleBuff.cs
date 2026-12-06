using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Game.Hotfix
{
    /// <summary>
    /// P10BattleBuff Buff 表解析。
    /// 主键 Key 为字符串(如 BUF_cat_magic_res)，供技能描述 {buffdesc} 占位符解析使用。
    /// </summary>
    public class DataCfgP10BattleBuff
    {
        // 索引: Key(string) -> DRP10BattleBuff
        private Dictionary<string, DRP10BattleBuff> _datas = new Dictionary<string, DRP10BattleBuff>();

        public void Init()
        {
            _datas.Clear();
            var dataTable = GameEntry.DataTable.GetDataTable<DRP10BattleBuff>();
            var rows = dataTable.GetAllDataRows();
            foreach (var row in rows)
            {
                if (string.IsNullOrEmpty(row.Key)) continue;
                if (!_datas.ContainsKey(row.Key))
                    _datas.Add(row.Key, row);
            }
        }

        /// <summary>
        /// 通过 Key(Buff 引用键)获取 Buff 数据行,可能为 null。
        /// </summary>
        public DRP10BattleBuff Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            _datas.TryGetValue(key, out var data);
            return data;
        }

        /// <summary>
        /// 通过 Key 获取 Buff 名称(对应 P10BattleBuff.Name)。
        /// </summary>
        public string GetName(string key)
        {
            var data = Get(key);
            return data == null ? string.Empty : data.Name;
        }

        /// <summary>
        /// 通过 Key 获取 Buff 描述(对应 P10BattleBuff.Desc)。
        /// </summary>
        public string GetDesc(string key)
        {
            var data = Get(key);
            return data == null ? string.Empty : data.Desc;
        }

        /// <summary>
        /// 通过 Key 获取 Buff 描述并经占位符替换：
        /// {effect}/{effect%} → EffectConfig 的 [DMG] VarPct 倍率 / [PMO] 修改值（{effect%} 为绝对值×0.1%）
        /// {duration} → Duration 千分之一(秒/轮) 除以 1000 显示为 秒/轮数
        /// {castrate} → CastPct 释放概率（原值；{castrate%} 为 ×0.1%）
        /// {maxlayer} → MaxLayer 最大层数
        /// </summary>
        /// <param name="unitName">宿主单位名（{name} 替换值）。传入非空时在末尾替换 {name}；为 null/空 时保留 {name} 原样。</param>
        public string GetTranslatedDesc(string key, string unitName = null)
        {
            var data = Get(key);
            if (data == null || string.IsNullOrEmpty(data.Desc)) return string.Empty;

            var desc = data.Desc;
            desc = ReplaceEffect(desc, data.EffectConfig);
            desc = ReplaceDuration(desc, data.Duration);
            desc = ReplaceCastrate(desc, data.CastPct);
            desc = desc.Replace("{maxlayer}", data.MaxLayer.ToString());

            // {name} 在末尾统一替换（unitName 非空时）；无单位上下文时保留 {name} 原样。
            if (!string.IsNullOrEmpty(unitName) && desc.Contains("{name}"))
                desc = desc.Replace("{name}", unitName);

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

        /// <summary>安全解析 int，失败返回 defaultValue。</summary>
        private static int SafeParseInt(string s, int defaultValue = 0)
        {
            return int.TryParse(s, out var v) ? v : defaultValue;
        }

        /// <summary>
        /// {effect}/{effect%}（第 1 项）与 {effect1~N}/{effect1~N%}（按 EffectConfig 的 '|' 分项索引）：
        /// [DMG] 取 VarPct(字段[1]) 倍率，[PMO] 取 Value(字段[2]) 修改值；{effectN%} 为绝对值×0.1%。
        /// </summary>
        private static string ReplaceEffect(string desc, string effectConfig)
        {
            // 先按 [DMG] 解析（VarPct），否则按 [PMO]（Value）
            var items = ParseTaggedConfig(effectConfig, "DMG");
            bool isDmg = items != null;
            if (items == null) items = ParseTaggedConfig(effectConfig, "PMO");
            if (items == null) return desc;

            for (int i = 0; i < items.Length; i++)
            {
                var parts = items[i].Split('#');
                int value = isDmg
                    ? (parts.Length > 1 ? SafeParseInt(parts[1]) : 0)      // DMG VarPct
                    : (parts.Length > 2 ? SafeParseInt(parts[2]) : 0);      // PMO Value
                string raw = value.ToString();
                string pct = Mathf.RoundToInt(Mathf.Abs(value) * 0.1f).ToString() + "%";
                string idx = (i + 1).ToString();
                if (i == 0)
                {
                    desc = desc.Replace("{effect}", raw);
                    desc = desc.Replace("{effect%}", pct);
                }
                desc = desc.Replace($"{{effect{idx}}}", raw);
                desc = desc.Replace($"{{effect{idx}%}}", pct);
            }
            return desc;
        }

        /// <summary>{duration}：Duration 千分之一(秒或轮) → 除以 1000 显示为 秒/轮数；整数省略小数位。</summary>
        private static string ReplaceDuration(string desc, int duration)
        {
            if (duration <= 0) return desc;
            float val = duration / 1000f;
            string s = Mathf.Approximately(val, Mathf.Round(val))
                ? ((int)Mathf.Round(val)).ToString()
                : val.ToString("0.#");
            return desc.Replace("{duration}", s);
        }

        /// <summary>{castrate}：CastPct 释放概率（原值）；{castrate%}：×0.1%。</summary>
        private static string ReplaceCastrate(string desc, int castPct)
        {
            desc = desc.Replace("{castrate}", castPct.ToString());
            desc = desc.Replace("{castrate%}", Mathf.RoundToInt(castPct * 0.1f).ToString() + "%");
            return desc;
        }
    }
}
