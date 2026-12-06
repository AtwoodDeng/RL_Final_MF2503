using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 负面效果种类的显式映射。只用于种类计数，不改变 Buff 的并存/叠层/覆盖规则。
    /// 不从名称、等级后缀或 UniqueId 推断种类：Blue A/B/C 共用 UniqueId，但必须算三种。
    /// 新增等级/强化变体时需同步登记；未登记的独立旧 Buff 按完整 Key 回退。
    /// </summary>
    public static class FsBuffEffectKind
    {
        private static readonly Dictionary<string, string> Kinds = CreateKinds();

        private static Dictionary<string, string> CreateKinds()
        {
            var kinds = new Dictionary<string, string>(StringComparer.Ordinal);
            Add(kinds, "blue_defect_A", "BUF_blue_A", "BUF_blue_A_pow");
            Add(kinds, "blue_defect_B", "BUF_blue_B", "BUF_blue_B_pow");
            Add(kinds, "blue_defect_C", "BUF_blue_C", "BUF_blue_C_pow");
            Add(kinds, "blue_defect_D", "BUF_blue_D", "BUF_blue_D_pow");
            Add(kinds, "blue_fin", "BUF_blue_fin", "BUF_blue_fin_lv2", "BUF_blue_fin_lv3",
                "BUF_blue_fin_lv4", "BUF_blue_fin_lv5", "BUF_blue_fin_lv6");
            Add(kinds, "bleeding", "BUF_black_bleeding", "BUF_black_bleeding_lv2",
                "BUF_black_bleeding_lv3", "BUF_black_bleeding_lv4", "BUF_black_bleeding_lv5",
                "BUF_black_bleeding_lv6", "bleeding", "bleeding2", "bleeding3");
            Add(kinds, "cat_magic_res", "BUF_cat_magic_res", "BUF_cat_magic_res_lv2",
                "BUF_cat_magic_res_lv3", "BUF_cat_magic_res_lv4", "BUF_cat_magic_res_lv5");
            Add(kinds, "yellow_lighting", "BUF_yellow_lighting", "BUF_yellow_lighting_lv2",
                "BUF_yellow_lighting_lv3", "BUF_yellow_lighting_lv4", "BUF_yellow_lighting_lv5");
            Add(kinds, "stun", "BUF_repair_stun", "BUF_repair_stun_fin", "common_stun");
            Add(kinds, "nurse_poison", "BUF_nurse_poison", "BUF_nurse_poison_lv2",
                "BUF_nurse_poison_lv3", "BUF_nurse_poison_lv4");
            Add(kinds, "nurse_deep_poison", "BUF_nurse_deep_poison", "BUF_nurse_deep_poison_lv2",
                "BUF_nurse_deep_poison_lv3", "BUF_nurse_deep_poison_lv4", "BUF_nurse_deep_poison_lv5");
            Add(kinds, "nurse_heat_virus", "BUF_nurse_heat_virus");
            Add(kinds, "malicious_code", "BUF_CSL_Heal_MaliciousCode");
            Add(kinds, "worm", "BUF_CSL_Heal_Worm");

            // Cached.tsv 中旧测试角色仍可能使用的负面效果；显式登记，不依赖命名推断。
            Add(kinds, "legacy_physics_def_down", "green_phy_def_dec", "nurse_phy_def_dec", "nurse_phy_def_dec2");
            Add(kinds, "legacy_attack_down", "nurse_atk_dec");
            Add(kinds, "legacy_physics_vulnerability", "nurse_phy_pct_dec", "nurse_phy_pct_dec2");
            Add(kinds, "legacy_critical_vulnerability", "nurse_cri_def_dec");
            // 此项实际为 DIS 状态，不与同名的属性减益合并。
            Add(kinds, "legacy_boss_disable", "boss_phy_pct_dec");
            return kinds;
        }

        private static void Add(Dictionary<string, string> kinds, string kind, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (string.IsNullOrEmpty(key) || kinds.ContainsKey(key))
                    throw new InvalidOperationException("Duplicate or empty Buff effect kind key: " + key);
                kinds.Add(key, "kind:" + kind);
            }
        }

        public static bool HasExplicitKind(string buffKey)
        {
            return !string.IsNullOrEmpty(buffKey) && Kinds.ContainsKey(buffKey);
        }

        public static string GetKind(string buffKey)
        {
            if (string.IsNullOrEmpty(buffKey))
                throw new ArgumentException("Buff effect kind requires a non-empty configuration Key.", nameof(buffKey));
            return Kinds.TryGetValue(buffKey, out var kind) ? kind : "key:" + buffKey;
        }
    }
}
