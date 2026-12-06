using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Hotfix
{
    public class DicCache<T>
    {
        private readonly Dictionary<Vector2Int, T> _cacheDic = new Dictionary<Vector2Int, T>();
        public int Count => _cacheDic.Count;
        /// <summary>
        /// 直接获取字典，备用方法
        /// </summary>
        public Dictionary<Vector2Int, T> RawData => _cacheDic;

        public IEnumerable<Vector2Int> Keys => _cacheDic.Keys; 
        public IEnumerable<T> Values => _cacheDic.Values;

        private void Add(Vector2Int param, T value)
        {
            _cacheDic.Add(param, value);
        }

        public void Add(int param1, int param2, T value)
        {
            Add(new Vector2Int(param1, param2), value);
        }

        private bool TryGet(Vector2Int param, out T ret)
        {
            if (_cacheDic.TryGetValue(param, out ret))
            {
                return true;
            }
            ret = default;
            return false;
        }

        public bool TryGetValue(int param1, int param2, out T value)
        {
            return TryGet(new Vector2Int(param1, param2), out value);
        }

        public bool Remove(Vector2Int param)
        {
            return _cacheDic.Remove(param);
        }
        public bool Remove(int param1, int param2)
        {
            return Remove(new Vector2Int(param1, param2));
        }

        public void Set(int param1, int param2, T value)
        {
            _cacheDic[new Vector2Int(param1, param2)] = value;
        }
        public void Clear()
        {
            _cacheDic.Clear();
        }
    }
}

