namespace FrameSyncBattle
{
    public class AnimationConstant
    {
        
        
        //角色单位的动画名
        /*
        public const string Idle = "Stand";
        public const string Stand = "Stand";
        public const string Death = "Death";
        public const string Move = "Move";
        public const string Attack = "Attack";
        */
        
        //P10项目的动画命名
        public const string Idle = "idle2";
        public const string Stand = "idle2";
        public const string Death = "dead";
        public const string Move = "run";
        public const string Attack = "attack";
        public const string SkillAttack = "attack2";
        public const string UnderHit = "underhit";

        //--

        //出生动画
        public const string Birth = "birth";

    }

    /// <summary>
    /// 逻辑层向表现层发起的"特效/演出"请求标识。
    ///
    /// 与 <see cref="AnimationConstant"/> 的区别：这里的值**不是 Spine 动画名**，
    /// 而是逻辑层想要的一个表现动作，由 View 层收到后自行解释
    /// （例如 OnHurtGlitch 不切动画，而是把受击故障材质强度拉满）。
    /// 逻辑层只允许引用本类中的常量，不允许反向引用 Unity 层的表现类型。
    /// </summary>
    public static class BattleEffectConstant
    {
        /// <summary>受击故障：FsSpinePlayer 收到后 glitchIntensity = 1f，不切动画。</summary>
        public const string OnHurtGlitch = "OnHurtGlitch";
    }

    public enum FsEntityType
    {
        /**场景*/
        Scene,
        /**辅助体*/
        Dummy,
        /**投射物*/
        Missile,
        /**单位*/
        Unit,
        /**特效*/
        Fx,
        /**状态栏*/
        StatusBar,
        /**buff特效*/
        BuffFx,
        /**属性修改特效（携带 FsUnitPropertyModify 数据给 View）*/
        StatBuffFx,
        TeamHost,

    }
    
}
