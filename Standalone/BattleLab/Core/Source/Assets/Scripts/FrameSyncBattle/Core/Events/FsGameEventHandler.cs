using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    public interface IFsGameEvent{}
    public delegate void FsGameEventAction<in T>(T evt);
    
    public class FsGameEventHandler
    {
        protected Dictionary<string, FsGameEventActionBase> ListenersMap = new();
        protected delegate void FsGameEventActionBase(IFsGameEvent evt);
        public void Regist<T>(FsGameEventAction<T> action) where T : IFsGameEvent
        {
            var key = typeof(T).Name;
            //warp一次就为了统一调用有点傻逼 而且取消监听也不方便
            FsGameEventActionBase warp = evt =>
            {
                action.Invoke((T) evt);
            };
            if (ListenersMap.TryGetValue(key, out var exist))
            {
                var combine = Delegate.Combine(exist, warp) as FsGameEventActionBase;
                ListenersMap[key] = combine;
            }
            else
            {
                ListenersMap.Add(key, warp);
            }
        }
        public void Raise(IFsGameEvent evt)
        {
            var key = evt.GetType().Name;
            if (ListenersMap.TryGetValue(key, out var action))
            {
                action.Invoke(evt);
            }
        }
    }
}