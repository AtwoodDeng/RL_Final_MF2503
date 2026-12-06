using System;
using System.Collections.Generic;
using FrameSyncBattle;

namespace P10Battle.Harness
{
    public static class V3PropertyValidation
    {
        // Exact P10Ext.GetAttrPropertyTypeFromExcelId domain; unknown IDs otherwise
        // fall through to Defend, which is unsafe for model feature projection.
        private static readonly HashSet<int> SupportedIds = new(new[] {
            1,2,3,4,6,7,8,9,10,11,12,13,14,15,16,17,19,20,21,22,23,24,25,26,27,28,77,80,81,82,83,84,85 });

        public static void ValidateDirectPmo(string config)
        {
            if (string.IsNullOrEmpty(config) || !config.StartsWith("[PMO]", StringComparison.Ordinal)) return;
            var entries = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10PropertyModifyConfigTag);
            if (entries == null || entries.Length == 0) throw new InvalidOperationException("Malformed PMO");
            foreach (var entry in entries)
            {
                var parts = P10ConfigUtils.Split2ConfigProperty(entry);
                if (parts.Length != 3 || !int.TryParse(parts[0], out int id) || !SupportedIds.Contains(id))
                    throw new InvalidOperationException("Unknown/malformed PMO property ID");
                if (!int.TryParse(parts[1], out int op) || op < 0 || op > 5 || !int.TryParse(parts[2], out _))
                    throw new InvalidOperationException("Malformed PMO operation/value");
            }
        }
    }
}
