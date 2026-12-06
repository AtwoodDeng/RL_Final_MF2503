using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public class P10TypeKeyFactory
    {
        public object Create(string key)
        {
            var map = AttributeTypeManager.GetAttributeBindTypes(typeof(P10TypeKeyAttribute));
            if(map.TryGetValue(key,out var type))
                return Activator.CreateInstance(type);
            return null;
        }
    }
    
    public class P10TypeKeyAttribute : TypeKeyAttribute
    {
        public P10TypeKeyAttribute(string mapKey) : base(mapKey)
        {
            
        }
    }

}