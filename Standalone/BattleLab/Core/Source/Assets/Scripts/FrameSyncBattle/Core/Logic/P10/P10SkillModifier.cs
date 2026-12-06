using System.Collections.Generic;

namespace FrameSyncBattle
{
    //选择器的修改器
    public class P10TargetSelectModifier
    {
        //选择器非无限距离时(不为0) 增强选择器半径
        public float AddRadius;
        //选择器非无限数量时(不为0) 增加选择器的选择数量
        public int AddCount;
    }

    public struct P10MissileBuffAdd
    {
        public string ReplaceKey;
        public string BuffId;
        public float Time;
    }

    //子弹对象的修改器
    public class P10MissileModifier
    {
        //追加命中附加Buff
        public List<P10MissileBuffAdd> HitBuffs = new();
        //子弹命中伤害倍率调整 如果子弹本身没有伤害则不会生效
        public int DamagePropAdd;
        //子弹命中MP倍率调整（仅 EffectType == MPU 时生效）
        public int MPUsePropAdd;
        //子弹命中护甲倍率调整（仅 EffectType == ARM 时生效）
        public int ArmorPropAdd;

        public void AppendBuff(P10MissileBuffAdd newBuff)
        {
            if (!string.IsNullOrEmpty(newBuff.ReplaceKey))
            {
                //同样有ReplaceKey的进行替换 相当于可以升级
                for (int i = HitBuffs.Count - 1; i >= 0; i--)
                {
                    if (HitBuffs[i].ReplaceKey == newBuff.ReplaceKey)
                    {
                        HitBuffs[i] = newBuff;
                        return;
                    }
                }
            }
            HitBuffs.Add(newBuff);
        }

        public void AppendDamageProp(int propPct)
        {
            this.DamagePropAdd += propPct;
        }

        public void AppendMPUseProp(int propPct)
        {
            this.MPUsePropAdd += propPct;
        }

        public void AppendArmorProp(int propPct)
        {
            this.ArmorPropAdd += propPct;
        }
    }

    
    /**这个类作为局内技能强化对象*/
    public class P10SkillModifier
    {
        //TODO 其他修改比如冷却 耗蓝 施法距离等
        public P10MissileModifier MissileModifier = new P10MissileModifier();
        public P10TargetSelectModifier TargetSelectModifier = new P10TargetSelectModifier();
    }
}