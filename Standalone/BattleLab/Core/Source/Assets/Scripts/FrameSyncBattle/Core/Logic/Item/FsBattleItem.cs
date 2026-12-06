using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    public struct FsBattleItem
    {
        public int itemId;
        public int count;

        public FsBattleItem(int itemId, int count)
        {
            this.itemId = itemId;
            this.count = count;
        }

        public static FsBattleItem Parse( string config )
        {
            FsBattleItem data = new();
            var prr = P10ConfigUtils.Split2ConfigProperty(config);
            {
                data.itemId = int.Parse(prr[0]);
                data.count = int.Parse(prr[1]);
            }
            return data;
        }
    }

    public class FsBattleItemConfig
    {
        public Dictionary<int,FsBattleItem> items;


        public FsBattleItemConfig()
        {
            items = new Dictionary<int, FsBattleItem>();
        }

        public static FsBattleItemConfig Parse( List<FsWeightedItem> items )
        {
            FsBattleItemConfig data = new();

            data.items = new Dictionary<int, FsBattleItem>();
            for ( int i = 0 ; i < items.Count; ++ i )
            {
                var item = items[i].Item;
                data.items[item.itemId] = item;
            }

            return data;

        }

        public static FsBattleItemConfig Parse( string config )
        {
            FsBattleItemConfig data = new();
            var prr = P10ConfigUtils.Split2ConfigArray(config);
            
            data.items = new Dictionary<int,FsBattleItem>();
            for ( int i = 0; i < prr.Length; i++ )
            {
                var item = FsBattleItem.Parse(prr[i]);
                data.items[item.itemId] = item;
            }
            
            return data;
        }

        public FsBattleItem GetItem(int itemId)
        {
            if (items.TryGetValue(itemId, out var item))
            {
                return item;
            }
            return default;
        }

        public void AddItem(FsBattleItem item)
        {
            if ( items.ContainsKey(item.itemId) )
            {
                var oldItem = items[item.itemId];
                oldItem.count += item.count;
                items[item.itemId] = oldItem;
                return;
            }
            items[item.itemId] = item;
        }

        public void RemoveItem(int itemId)
        {
            if ( items.ContainsKey(itemId) )
            {
                items.Remove(itemId);
            }
        }

        public void AddItem( FsBattleItemConfig config )
        {
            foreach (var item in config.items)
            {
                AddItem(item.Value);
            }
        }

        public void Clear()
        {
            items.Clear();
        }
        


    }

}