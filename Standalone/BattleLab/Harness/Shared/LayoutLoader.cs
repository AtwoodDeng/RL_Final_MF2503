using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using FrameSyncBattle;
using UnityEngine;

namespace P10Battle.Harness
{
    /// <summary>布局加载：优先读 P4 导出的 layout JSON；缺失时构造 BattleJD 等价默认布局（2 队 × Front/Mid × 3 列）。</summary>
    public static class LayoutLoader
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            IncludeFields = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter(), new Vector3Converter() }
        };

        public static BattleLayoutData Load(string repoRoot, string layoutFile, out bool usedFallback)
        {
            usedFallback = false;
            var path = Path.IsPathRooted(layoutFile) ? layoutFile : Path.Combine(repoRoot, layoutFile);
            if (!File.Exists(path))
            {
                // 兼容：布局放在 BattleLab 生成目录下（out/BattleLab/<layoutFile>）
                var probePath = Path.Combine(repoRoot, "out/BattleLab", layoutFile);
                if (File.Exists(probePath)) path = probePath;
            }
            if (File.Exists(path))
            {
                var data = JsonSerializer.Deserialize<BattleLayoutData>(File.ReadAllText(path), Options);
                if (data != null && data.battleLayoutRowData != null && data.battleLayoutRowData.Count > 0)
                    return data;
            }
            usedFallback = true;
            return BuildDefaultLayout();
        }

        private static BattleLayoutData BuildDefaultLayout()
        {
            var data = new BattleLayoutData
            {
                battleLayoutRowData = new List<BattleLayoutRowData>(),
                EventObjPoint = new FsAnglePoint(new Vector3(0f, 0f, 0f), Vector3.zero),
                ItemDropPoints = new List<FsAnglePoint>(),
                ConfrontationBaseFormations = new List<List<Vector3>>(),
                ConfrontationDerivedFormations = new List<List<Vector3>>()
            };

            data.battleLayoutRowData.Add(MakeRow(BattleUnitTeam.Player, Game.Hotfix.BattlePositionRow.Front, new Vector3(-1.6f, 0.9f, 0f)));
            data.battleLayoutRowData.Add(MakeRow(BattleUnitTeam.Player, Game.Hotfix.BattlePositionRow.Mid, new Vector3(-1.6f, -0.9f, 0f)));
            data.battleLayoutRowData.Add(MakeRow(BattleUnitTeam.Enermy, Game.Hotfix.BattlePositionRow.Front, new Vector3(1.6f, 0.9f, 0f)));
            data.battleLayoutRowData.Add(MakeRow(BattleUnitTeam.Enermy, Game.Hotfix.BattlePositionRow.Mid, new Vector3(1.6f, -0.9f, 0f)));

            for (var count = 1; count <= 3; count++)
            {
                var formation = new List<Vector3>();
                for (var i = 1; i <= 6; i++) formation.Add(new Vector3(0f, 0f, 0f));
                data.ConfrontationBaseFormations.Add(formation);
                data.ConfrontationDerivedFormations.Add(new List<Vector3>(formation));
            }
            return data;
        }

        private static BattleLayoutRowData MakeRow(BattleUnitTeam team, Game.Hotfix.BattlePositionRow row, Vector3 center)
        {
            return new BattleLayoutRowData
            {
                Team = team,
                RowPosition = row,
                RowType = BattleRowType.Auto,
                UnitCount = 3,
                CenterPosition = center,
                LocalPositions = new Vector3[0],
                length = 3f,
                width = 1f
            };
        }
    }

    /// <summary>System.Text.Json 对 UnityEngine.Vector3（字段式 shim）的转换器。</summary>
    public sealed class Vector3Converter : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("Vector3 需要对象 {x,y,z}");
            float x = 0f, y = 0f, z = 0f;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject) break;
                if (reader.TokenType != JsonTokenType.PropertyName) continue;
                var name = reader.GetString();
                reader.Read();
                var v = reader.GetSingle();
                if (string.Equals(name, "x", StringComparison.OrdinalIgnoreCase)) x = v;
                else if (string.Equals(name, "y", StringComparison.OrdinalIgnoreCase)) y = v;
                else if (string.Equals(name, "z", StringComparison.OrdinalIgnoreCase)) z = v;
            }
            return new Vector3(x, y, z);
        }

        public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("x", value.x);
            writer.WriteNumber("y", value.y);
            writer.WriteNumber("z", value.z);
            writer.WriteEndObject();
        }
    }
}
