using Game.Hotfix;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    public struct FsWeightedItem
    {
        public FsBattleItem Item;
        public int Weight;
    }

    public class FsBattleMiningRewardData
    {
        public long Id;
        public List<FsWeightedItem>[] RarityItemList;

        public List<FsWeightedItem> GetItemListByRarity(BattleRarity rarity)
        {
            if (RarityItemList == null)
                return null;
            int index = (int)rarity - 1;
            if (index < 0 || index >= RarityItemList.Length)
                return null;
            return RarityItemList[index];
        }

    }
}
