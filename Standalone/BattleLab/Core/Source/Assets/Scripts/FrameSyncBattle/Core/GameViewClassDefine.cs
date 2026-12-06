using System;
using UnityEngine;

namespace FrameSyncBattle
{
    //这个大类用来定义逻辑层对引擎渲染层的一些操作接口 纯逻辑运行时这些接口应该都是空实现的版本

    #region 播放动画
    
    public struct PlayAnimParam
    {
        public float Speed;
        public string Animation;
        public float NormalizedTime;
        public bool Loop;
        public bool IgnoreRepeat;

        public bool IsEffect;

        public PlayAnimParam(string animation,bool loop = false,float normalizedTime = 0f,float speed = 1f,bool ignoreRepeat = false,bool isEffect = false)
        {
            Speed = speed;
            Animation = animation;
            NormalizedTime = normalizedTime;
            IgnoreRepeat = ignoreRepeat;
            Loop = loop;
            IsEffect = isEffect;
        }

        public PlayAnimParam(PlayAnimParam other)
        {
            Speed = other.Speed;
            Animation = other.Animation;
            NormalizedTime = other.NormalizedTime;
            IgnoreRepeat = other.IgnoreRepeat;
            Loop = other.Loop;
            IsEffect = other.IsEffect;
        }
        public static PlayAnimParam Null = new PlayAnimParam();

        public bool IsValid()
        {
            return !string.IsNullOrEmpty(Animation);
        }

        public override string ToString()
        {
            return $"A({Animation}), Loop({Loop}) Spd({Speed.ToString("00.0")}) IgnRep({IgnoreRepeat}) ";
        }

    }

    
    /// <summary>
    /// 可以播放动画的接口
    /// </summary>
    public interface IFsAnimationPlayable
    {
        public void Play(PlayAnimParam animParam);
        public void UpdatePlaySpeed(float speed);
    }


    #endregion
    
    public interface IFsEntityView
    {
        
    }

    
    
    
}