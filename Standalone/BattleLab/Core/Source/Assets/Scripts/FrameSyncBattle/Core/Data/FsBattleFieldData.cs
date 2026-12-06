using System;
using UnityEngine;
using Game.Hotfix;
using System.Collections.Generic;

namespace FrameSyncBattle
{

    public class BattleLayoutData
    {
        public List<BattleLayoutRowData> battleLayoutRowData;

        public FsAnglePoint EventObjPoint;

        /// <summary>
        /// 策划在 FsBattleLocationUnity 中配置的物品掉落点（Transform 引用烘焙而来）。
        /// 索引与场景中配置的掉落点顺序一致。
        /// </summary>
        public List<FsAnglePoint> ItemDropPoints;

        /// <summary>
        /// 对决组 Base 侧队形（以 0,0,0 为中心配置，品红表示）。
        /// 嵌套列表按单位个数选队形：[0]=1 个、[1]=2 个、[2]=3 个，共 6 个位置。
        /// 应用到每个对决组锚点时：世界位置 = AnchorBasePos + offset。
        /// </summary>
        public List<List<Vector3>> ConfrontationBaseFormations;

        /// <summary>
        /// 对决组 Derived 侧队形（以 0,0,0 为中心配置，紫色表示）。
        /// 嵌套列表按单位个数选队形：[0]=1 个、[1]=2 个、[2]=3 个，共 6 个位置。
        /// 应用到每个对决组锚点时：世界位置 = AnchorBasePos + offset。
        /// </summary>
        public List<List<Vector3>> ConfrontationDerivedFormations;
    }

    public class BattleLayoutRowData
    {
        public BattleUnitTeam Team;

        public BattlePositionRow RowPosition;
        public BattleRowType RowType;

        public int UnitCount;
        public Vector3 CenterPosition;
        public Vector3[] LocalPositions;

        public float length;
        public float width;


        /// <summary>
        /// 获得单位的local坐标位置，注意这里的索引从1 开始
        /// </summary>
        /// <param name="index"></param>
        /// <param name="totalCount"></param>
        /// <returns></returns>
        public static Vector3 GetAutoLocalPositionByIndex(int index, int totalCount, float length)
        {
            if (totalCount <= 0) return Vector3.zero;
            float unitLength = length / (totalCount + 1);
            float offset = 0.5f * length;
            return new Vector3( 0 ,  ( index  ) * unitLength - offset , 0 );
        }

        /// <summary>
        /// 获得单位的世界坐标，注意这里的索引从1 开始
        /// </summary>
        /// <param name="index"></param>
        /// <param name="totalCount"></param>
        /// <returns></returns>
        public Vector3 GetWorldPositionByIndex( int index , int totalCount = 1 )
        {
            if (RowType == BattleRowType.FixedLocation)
            {
                if ( (index - 1) >= 0 && (index - 1) < LocalPositions.Length)
                {
                    return CenterPosition + LocalPositions[index-1];
                }
            }
            else if (RowType == BattleRowType.Auto)
            {
                return CenterPosition + GetAutoLocalPositionByIndex(index, totalCount, length);
            }
            return CenterPosition;
        }


        public Vector3 GetRandLocalPositionByIndex( int index )
        {
            UnityEngine.Random.InitState(index);

            float randWidth = UnityEngine.Random.Range(-width * 0.5f, width * 0.5f) * 0.9f;
            float randLength = UnityEngine.Random.Range(-length * 0.5f, length * 0.5f) * 0.9f;

            return new Vector3( randWidth , 0, randLength);
        }

        public Vector3 GetRandPositionByIndex( int index )
        {
            return CenterPosition + GetRandLocalPositionByIndex(index);
        }

        public Vector3 GetCenterPosition()
        {
            return CenterPosition;
        }
    }

}