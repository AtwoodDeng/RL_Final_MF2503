using System;

namespace FrameSyncBattle
{
    /// <summary>
    /// 战斗经验数据
    /// 存储每个波次对应的经验值数组
    /// </summary>
    public class BattleExpData
    {
        /// <summary>
        /// 配置Key
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// 配置Id
        /// </summary>
        public long Id { get; set; }

        /// <summary>
        /// 描述
        /// </summary>
        public string Desc { get; set; }

        /// <summary>
        /// 经验值数组，索引0-30对应Value0-Value30
        /// </summary>
        public float[] Values { get; set; }

        /// <summary>
        /// 额外波次经验值数组（超过31波时使用，用#分割）
        /// </summary>
        public float[] ValuesExtra { get; set; }

        /// <summary>
        /// 根据波次索引获取经验值
        /// index 0-30: 从Values数组读取
        /// index > 30: 从ValuesExtra数组读取（index - 31作为索引）
        /// </summary>
        public float GetExpByWaveIndex(int waveIndex)
        {
            if (waveIndex < 0)
                return 0;

            if (waveIndex < Values.Length)
                return Values[waveIndex];

            // index > 30, 从ValuesExtra读取
            int extraIndex = waveIndex - Values.Length;
            if (extraIndex < ValuesExtra.Length)
                return ValuesExtra[extraIndex];

            // 超出范围返回0
            return 0f;
        }

        /// <summary>
        /// 创建BattleExpData
        /// </summary>
        public static BattleExpData Create(long id, string key, string desc, float[] values, float[] valuesExtra)
        {
            return new BattleExpData
            {
                Id = id,
                Key = key,
                Desc = desc,
                Values = values,
                ValuesExtra = valuesExtra ?? Array.Empty<float>()
            };
        }
    }
}
