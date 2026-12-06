using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using FrameSyncBattle;
using Game.Hotfix;
using UnityGameFramework.Runtime;

namespace P10Battle.Harness
{
    /// <summary>
    /// 独立包数据表加载器：直接读 Unity 生成的 *.bytes（格式：7bit 长度前缀 + 行字节）。
    /// 行类型按文件名推导为 Game.Hotfix.DR&lt;TableName&gt;，用 DataRowBase.ParseDataRow 反序列化，
    /// 再注册到探针垫片 StandaloneDataTables（供 Cfg.Ins 系列使用）。
    /// </summary>
    public static class StandaloneTableLoader
    {
        public sealed class LoadResult
        {
            public int TableCount;
            public int RowCount;
            public readonly List<string> LoadedTables = new List<string>();
            public readonly List<string> MissingTypes = new List<string>();
        }

        public static LoadResult LoadAll(string dataTableDir, bool verbose = false)
        {
            var result = new LoadResult();
            var asm = typeof(DRP10BattleUnit).Assembly;
            StandaloneDataTables.Clear();
            foreach (var file in Directory.GetFiles(dataTableDir, "*.bytes"))
            {
                var tableName = Path.GetFileNameWithoutExtension(file);
                var type = asm.GetType("Game.Hotfix.DR" + tableName);
                if (type == null || !typeof(DataRowBase).IsAssignableFrom(type))
                {
                    result.MissingTypes.Add(tableName);
                    continue;
                }
                Array rows;
                try
                {
                    rows = ParseRows(type, File.ReadAllBytes(file));
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException($"解析表 {tableName} 失败: {ex.Message}", ex);
                }
                StandaloneDataTables.Register(type, rows);
                result.TableCount++;
                result.RowCount += rows.Length;
                if (verbose)
                {
                    result.LoadedTables.Add($"{tableName}={rows.Length}");
                }
            }
            return result;
        }

        private static Array ParseRows(Type drType, byte[] bytes)
        {
            var listType = typeof(List<>).MakeGenericType(drType);
            var list = (IList)Activator.CreateInstance(listType);
            using (var ms = new MemoryStream(bytes))
            using (var br = new BinaryReader(ms, Encoding.UTF8))
            {
                while (ms.Position < ms.Length)
                {
                    var len = Read7BitEncodedInt32(br);
                    if (len < 0 || ms.Position + len > ms.Length)
                        throw new InvalidDataException($"非法行长度 {len} @{ms.Position - 1} / {ms.Length}");
                    var rowBytes = br.ReadBytes(len);
                    var row = (DataRowBase)Activator.CreateInstance(drType);
                    row.ParseDataRow(rowBytes, 0, rowBytes.Length, null);
                    list.Add(row);
                }
            }
            var arr = Array.CreateInstance(drType, list.Count);
            list.CopyTo(arr, 0);
            return arr;
        }

        private static int Read7BitEncodedInt32(BinaryReader br)
        {
            var result = 0;
            var shift = 0;
            while (shift < 35)
            {
                var b = br.ReadByte();
                result |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) return result;
                shift += 7;
            }
            throw new InvalidDataException("7bit 长度前缀非法");
        }

        public static P10DataCfgProvide BuildProvide()
        {
            return new P10DataCfgProvide
            {
                Units = StandaloneDataTables.Get<DRP10BattleUnit>(),
                Skillss = StandaloneDataTables.Get<DRP10BattleSkill>(),
                Buffs = StandaloneDataTables.Get<DRP10BattleBuff>(),
                Missiless = StandaloneDataTables.Get<DRP10BattleMissile>(),
                Movers = StandaloneDataTables.Get<DRP10BattleMover>(),
                skillSelections = StandaloneDataTables.Get<DRP10BattleSkillSelection>(),
                battleSettings = StandaloneDataTables.Get<DRP10BattleSetting>(),
                triggers = StandaloneDataTables.Get<DRP10BattleTrigger>(),
                battleText = StandaloneDataTables.Get<DRP10BattleText>(),
                adventures = StandaloneDataTables.Get<DRP10BattleAdventure>(),
                battleExps = StandaloneDataTables.Get<DRP10BattleExp>(),
                heroPropertyFilters = StandaloneDataTables.Get<DRP10BattleHeroPropertyFilter>(),
                propertySelections = StandaloneDataTables.Get<DRP10BattlePropertySelection>(),
                classSelections = StandaloneDataTables.Get<DRP10BattleClassSelection>(),
                jobSelections = StandaloneDataTables.Get<DRP10BattleJobSelection>(),
                miningRewards = StandaloneDataTables.Get<DRP10BattleMiningReward>(),
                skillParameters = StandaloneDataTables.Get<DRP10BattleSkillParameter>(),
                heroStarSkills = StandaloneDataTables.Get<DRHeroStarSkill>(),
                battleEventFights = StandaloneDataTables.Get<DRP10BattleEventFight>(),
                battleEventLoots = StandaloneDataTables.Get<DRP10BattleEventLoot>(),
                battleEventPacts = StandaloneDataTables.Get<DRP10BattleEventPact>(),
                battleEventScouts = StandaloneDataTables.Get<DRP10BattleEventScout>(),
                battleEventStats = StandaloneDataTables.Get<DRP10BattleEventStat>(),
                battleEventAdventures = StandaloneDataTables.Get<DRP10BattleEventAdventure>(),
                battleEventMinings = StandaloneDataTables.Get<DRP10BattleEventMining>(),
                battleEventCombos = StandaloneDataTables.Get<DRP10BattleEventCombo>(),
            };
        }

        /// <summary>初始化 Cfg.Ins 各子模块（与 Unity DataCfg.OnLoadCfg 对应，逐个 try 便于定位缺表）。</summary>
        public static void InitCfg(bool verbose = false)
        {
            Run("Cfg.Battle.Init", () => Cfg.Ins.Battle.Init(), verbose);
            Run("Cfg.HeroPropertyData.Init", () => Cfg.Ins.HeroPropertyData.Init(), verbose);
            Run("Cfg.P10BattleSkillParameterData.Init", () => Cfg.Ins.P10BattleSkillParameterData.Init(), verbose);
            Run("Cfg.P10BattleBuffData.Init", () => DataUtility.GetCfg.P10BattleBuffData.Init(), verbose);
        }

        private static void Run(string name, Action action, bool verbose)
        {
            try
            {
                action();
                if (verbose) Console.WriteLine($"[harness] {name} OK");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[harness][warn] {name} 失败（P2 数据补全前可忽略）: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }
}
