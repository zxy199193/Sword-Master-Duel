using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

// ==========================================
// 核心枚举 (Enums) — 既有枚举值严格冻结，新条目仅在末尾追加以防 YAML 偏移
// ==========================================
public enum SkillType { Attack = 0, Defend = 1, Dodge = 2, Special = 3, Item = 4 }
public enum SkillPath { Basic = 0, InnerForce = 1, Steam = 2, Hybrid = 3 }
public enum SectionLevel { Level0 = 0, Level1 = 1, Level2 = 2, Level3 = 3, Level4 = 4, Level5 = 5, Level6 = 6, Level99 = 7 }

public enum StatusType
{
    Tension = 0, Focus = 1, Agile = 2, Gathering = 3, Dizzy = 4,
    Impatient = 5, Excited = 6, Tenacious = 7, Overdrawn = 8, Obscured = 9,
    Spikes = 10, Smoked = 11, Burn = 12, Clone = 13, FireEnchant = 14,
    Recover = 15, Paralyzed = 16, Frozen = 17, Insight = 18, Sharpened = 19,
    Lightweight = 20, Charging = 21, Exhausted = 22, Enraged = 23, Overclock = 24,
    Bloodlust = 25, Protection = 26, Cursed = 27, Poisoned = 28, UltInstinct = 29,
    Rebirth = 30, Oppression = 31, Drunk = 32, Onslaught = 33,
    // --- M1 融合版追加状态 ---
    HeartFireOverload = 34, // 心火过旺 (L1 锁名)
    Overheated = 35,        // 过热
    BlazeSteam = 36,        // 炽汽共鸣
    RedRust = 37,           // 赤锈侵蚀 (无视护甲持续侵蚀基础生命)
    ValveLocked = 38,       // 排汽锁闭 (下回合机械增压暂停)
    ExposedFlaw = 39        // 破绽暴露 (破甲打断蓄力/洞察显露)
}

public enum ShopCategory { Weapon, Armor, Accessory, Item, Valve }
public enum AttributeType { Vitality, Endurance, Strength, Mentality }

// ==========================================
// 核心数据结构 (Structs)
// ==========================================

[Serializable]
public struct HitSection
{
    [Tooltip("区间等级")]
    public SectionLevel level;
    [Tooltip("区间中轴线位置 (0-100)")]
    public float axisPosition;
    [Tooltip("区间宽度")]
    public float width;
}

[Serializable]
public struct HitBarConfig
{
    [Tooltip("滑块基础移动速度")]
    public float baseSpeed;
    [Tooltip("斩击后的基础减速度")]
    public float baseSlowdown;
    [Tooltip("操作倒计时 (秒；5A 规则下常规攻击填 0 表示无限时)")]
    public float actionTime;
    [Tooltip("区间列表 (从上层往下层配置，高等级放前面)")]
    public HitSection[] sections;
}

[Serializable]
public class NPCActionConfig
{
    public SkillSlot skillSlot;

    [Tooltip("4个阶段的权重：100~75%, 75~50%, 50~25%, 25~0%。填 -1 代表继承上一阶段的权重")]
    public int[] phaseWeights = new int[4] { 10, -1, -1, -1 };

    [Tooltip("2A 敌方明牌意图分类（留 None 时按 SkillType 自动推断）")]
    public EnemyIntentType intentType = EnemyIntentType.None;

    [Tooltip("是否为 Boss 蓄力必杀技（释放回合强制触发防守截招条）")]
    public bool isBossUltimate = false;
}

// ==========================================
// 多态技能特效 (Skill Effects) - 动态等级数组版
// ==========================================

[Serializable]
public abstract class SkillEffect
{
    public abstract void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel);

    public virtual int GetBaseDamageModifier(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        return 0;
    }

    public virtual int GetDefenseModifier(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel, SectionLevel? hitLevel)
    {
        return 0;
    }

    public virtual bool IsHarmfulToTarget() { return false; }

    public virtual void OnEvadeSuccess(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel) { }

    public virtual void OnPreDamageSettle(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel, float hitMultiplier, float weaponMultiplier) { }

    public virtual void OnAttackHit(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel, SectionLevel hitLevel) { }

    public virtual void OnBeingHit(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel, SectionLevel hitLevel) { }
}

[Serializable]
public class HealEffect : SkillEffect
{
    [Tooltip("各等级下回复的生命值 (请填入3个值)")]
    public int[] healAmounts = new int[3];

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, healAmounts.Length - 1));
        int finalHeal = healAmounts.Length > 0 ? healAmounts[idx] : 0;
        if (finalHeal <= 0) return;
        caster.currentBasicLife = Mathf.Min(caster.GetFinalMaxLife(), caster.currentBasicLife + finalHeal);
        caster.OnHpChanged?.Invoke();
        manager?.SpawnRecoverPopup(caster.isPlayer, $"<color=#F2C14E>+{finalHeal}</color>", true);
    }
}

[Serializable]
public class ArmorRepairEffect : SkillEffect
{
    public int amount;
    [Tooltip("可选：按等级配置修甲量 (若填非零则优先使用)")]
    public int[] repairAmounts = new int[3];
    [Tooltip("是否作用于自身（M1 机械修甲技能通常作用于自身）")]
    public bool applyToSelf = true;

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        BattleEntity recipient = applyToSelf ? caster : target;
        if (recipient == null) return;

        // 问心削弱（如 BS-02A 禁修壳）
        if (!recipient.isPlayer && recipient.isInquiryWeakened && recipient.roleData != null && recipient.roleData.inquiryDisablesRepair)
        {
            manager?.SpawnGeneralPopup(recipient.isPlayer, "<color=#D9822B>执念动摇·修壳受阻</color>");
            return;
        }

        int repairVal = amount;
        if (repairAmounts != null && repairAmounts.Length > 0)
        {
            int idx = Mathf.Clamp(skillLevel - 1, 0, repairAmounts.Length - 1);
            if (repairAmounts[idx] > 0) repairVal = repairAmounts[idx];
        }

        // M1 满压机械招式额外修甲
        if (caster.isPlayer && caster.IsFurnaceFullPressure() && !caster.IsValveLocked)
        {
            repairVal += CombatMath.ActiveConfig.furnaceFullArmorRepairBonus;
        }

        int maxDur = recipient.GetArmorMaxDurability();
        if (maxDur > 0 && repairVal > 0)
        {
            // P0-3(d): 单场累计修甲上限封顶为 floor(MaxArmor * 0.60f)，杜绝纯蒸汽无限叠壳死循环
            int maxBattleRepairCap = Mathf.FloorToInt(maxDur * 0.60f);
            int remainingRepairQuota = Mathf.Max(0, maxBattleRepairCap - recipient.battleArmorRepairedTotal);
            int missingArmor = Mathf.Max(0, maxDur - recipient.currentExtraLife);
            int actualRepair = Mathf.Min(repairVal, Mathf.Min(remainingRepairQuota, missingArmor));

            if (actualRepair > 0)
            {
                // M1 规则：蒸汽修甲允许将已破损护甲修复重生，但受单场 60% 累计上限约束
                recipient.currentExtraLife += actualRepair;
                recipient.battleArmorRepairedTotal += actualRepair;
                recipient.OnHpChanged?.Invoke();
                manager?.SpawnGeneralPopup(recipient.isPlayer, $"<color=#F2C14E>修甲 +{actualRepair}</color>");
            }
            else if (remainingRepairQuota <= 0)
            {
                manager?.SpawnGeneralPopup(recipient.isPlayer, "<color=#D9822B>本战修甲已达上限</color>");
            }
            else
            {
                manager?.SpawnGeneralPopup(recipient.isPlayer, "<color=#EAE6DC>护甲已满</color>");
            }
        }
        else
        {
            manager?.SpawnGeneralPopup(recipient.isPlayer, "<color=#D93829>无护甲可修</color>");
        }
    }
}

[Serializable]
public class RecoverStaminaEffect : SkillEffect
{
    [Tooltip("各等级下回复的体力值 (请填入3个值)")]
    public int[] staminaAmounts = new int[3];

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, staminaAmounts.Length - 1));
        int finalStamina = staminaAmounts.Length > 0 ? staminaAmounts[idx] : 0;
        if (finalStamina <= 0) return;
        caster.currentStamina = Mathf.Min(caster.GetFinalMaxStamina(), caster.currentStamina + finalStamina);
        caster.OnStaminaChanged?.Invoke();
        manager?.SpawnRecoverPopup(caster.isPlayer, $"<color=#F2C14E>+{finalStamina} 体力</color>", false);
    }
}

[Serializable]
public class RemoveStatusEffect : SkillEffect
{
    [Tooltip("是否移除自身状态？（默认勾选，否则为对手）")]
    public bool applyToSelf = true;
    [Tooltip("是否移除所有负面状态？")]
    public bool removeAllNegative;
    [Tooltip("如果是移除特定状态，请在这里列出")]
    public List<StatusType> specificTypes = new List<StatusType>();

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        BattleEntity actualTarget = applyToSelf ? caster : target;
        if (actualTarget == null) return;

        List<StatusType> toRemove = new List<StatusType>();
        if (removeAllNegative)
        {
            foreach (var key in actualTarget.activeStatuses.Keys.ToList())
            {
                if (GlobalBattleRules.IsNegativeStatus(key)) toRemove.Add(key);
            }
        }
        else if (specificTypes != null)
        {
            foreach (var type in specificTypes)
            {
                if (actualTarget.activeStatuses.ContainsKey(type)) toRemove.Add(type);
            }
        }

        foreach (var type in toRemove) actualTarget.RemoveStatus(type, false);

        if (toRemove.Count > 0)
        {
            manager?.SpawnGeneralPopup(actualTarget.isPlayer, "<color=#EAE6DC>调息净化</color>");
        }
    }
}

[Serializable]
public class DirectDamageEffect : SkillEffect
{
    [Tooltip("各等级下直接造成的伤害值 (请填入3个值)")]
    public int[] damageAmounts = new int[3];
    public override bool IsHarmfulToTarget() => true;

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, damageAmounts.Length - 1));
        int finalDamage = damageAmounts.Length > 0 ? damageAmounts[idx] : 0;

        if (manager != null && manager.currentExecutingSkill != null && manager.currentExecutingSkill.skillData != null)
        {
            if (manager.currentExecutingSkill.skillData.skillType == SkillType.Item)
            {
                if (caster.HasEquipEffect<GlobalBattleRules.ItemDamageBoostEquipEffect>(out var boostEffect))
                {
                    finalDamage += boostEffect.damageBoost;
                }
            }
        }

        bool hitLanded = target.TakeDamage(finalDamage);
        if (hitLanded)
        {
            target.PlayHitAnim();
            manager?.SpawnDamagePopup(target.isPlayer, finalDamage.ToString(), 2);
            if (target.currentBasicLife <= 0) target.PlayDieAnim();
        }
    }
}

[Serializable]
public class AttributeModifierEffect : SkillEffect
{
    public AttributeType targetAttribute;
    [Tooltip("各等级下本场战斗临时增加或减少的数值 (负数为Debuff，请填入3个值)")]
    public int[] modifierValues = new int[3];
    public bool applyToSelf = true;

    public override bool IsHarmfulToTarget() => !applyToSelf;

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, modifierValues.Length - 1));
        int finalValue = modifierValues.Length > 0 ? modifierValues[idx] : 0;
        BattleEntity actualTarget = applyToSelf ? caster : target;
        if (actualTarget == null || finalValue == 0) return;

        actualTarget.AddTempAttributeBonus(targetAttribute, finalValue);
        string sign = finalValue > 0 ? "+" : "";
        manager?.SpawnGeneralPopup(actualTarget.isPlayer, $"{targetAttribute} {sign}{finalValue}");
        Debug.Log($"[SkillEffect] 属性修正生效: {actualTarget.roleData?.roleName} {targetAttribute} {sign}{finalValue}");
    }
}

[Serializable]
public class HitBarInterferenceEffect : SkillEffect
{
    [Tooltip("各等级下缩小对方命中区间的宽度 (正数表示削减对方宽度 / 增大我方截招窗口)")]
    public float[] reduceWidthAmounts = new float[3];
    public override bool IsHarmfulToTarget() => true;

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, reduceWidthAmounts.Length - 1));
        float finalWidth = reduceWidthAmounts.Length > 0 ? reduceWidthAmounts[idx] : 0f;
        if (target == null || Mathf.Approximately(finalWidth, 0f)) return;

        target.tempHitWidthModifier -= finalWidth;
        if (!target.isPlayer)
        {
            // 2A 敌方受干扰时，转化为本回合我方截招完美区宽度加成
            target.AddStatus(StatusType.ExposedFlaw, 1, caster);
        }
        manager?.SpawnGeneralPopup(target.isPlayer, $"<color=#D9822B>招式受扰 -{finalWidth:F0}</color>");
        Debug.Log($"[SkillEffect] 打击条干扰生效: {target.roleData?.roleName} 判定宽度修正 -{finalWidth}");
    }
}

[Serializable]
public class ApplyStatusEffect : SkillEffect
{
    [Tooltip("要施加的状态类型")]
    public StatusType statusType;
    [Tooltip("各等级下的基础持续回合数 (请填入3个值)")]
    public int[] baseDurations = new int[3];
    [Tooltip("是否作用于自己？(勾选加给自己，否则加给目标)")]
    public bool applyToSelf;
    [Tooltip("是否忽略精神属性对持续时间的加成？(勾选后持续时间固定为配置值)")]
    public bool ignoreMentalityBonus;

    public override bool IsHarmfulToTarget() => !applyToSelf;

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, baseDurations.Length - 1));
        int currentBaseDuration = baseDurations.Length > 0 ? baseDurations[idx] : 1;

        // P0-3(f): 眩晕强制忽略精神延长（extraDuration = 0），防高精神连晕控死 Boss
        int extraDuration = (ignoreMentalityBonus || statusType == StatusType.Dizzy)
            ? 0
            : Mathf.FloorToInt(caster.GetFinalMentality() / 8f);
        int finalDuration = Mathf.Max(1, currentBaseDuration + extraDuration);

        BattleEntity actualTarget = applyToSelf ? caster : target;
        if (actualTarget == null) return;

        actualTarget.AddStatus(statusType, finalDuration, caster);
        string statusName = GlobalBattleRules.GetStatusDisplayName(statusType);

        actualTarget.OnStatusChanged?.Invoke();
        manager?.SpawnGeneralPopup(actualTarget.isPlayer, $"[{statusName}]");

        Debug.Log($"[SkillEffect] {caster.roleData?.roleName} 施放状态：{actualTarget.roleData?.roleName} 获得 [{statusName}] ({finalDuration}回合)");
    }
}

[Serializable]
public class CounterExtraDamageEffect : SkillEffect
{
    [Tooltip("各等级下，如果对方也攻击或蓄力，提升的基础伤害 (请填入3个值)")]
    public int[] extraDamages = new int[3];

    private bool IsOpponentAttackingOrCharging(BattleEntity caster, BattleManager manager)
    {
        if (manager == null) return false;
        if (caster.isPlayer && manager.useFusionModeV2 && manager.currentEnemyIntent != null)
        {
            return manager.currentEnemyIntent.IsOffensive || manager.currentEnemyIntent.intentType == EnemyIntentType.Charge;
        }
        SkillSlot opponentSkill = caster.isPlayer ? manager.currentEnemySkill : manager.currentPlayerSkill;
        return opponentSkill != null && opponentSkill.skillData != null && opponentSkill.skillData.skillType == SkillType.Attack;
    }

    public override int GetBaseDamageModifier(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (IsOpponentAttackingOrCharging(caster, manager))
        {
            int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, extraDamages.Length - 1));
            return extraDamages.Length > 0 ? extraDamages[idx] : 0;
        }
        return 0;
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (IsOpponentAttackingOrCharging(caster, manager))
        {
            manager?.SpawnGeneralPopup(target.isPlayer, "<color=#D93829>逆势拔刀!</color>");
        }
    }
}

[Serializable]
public class CriticalDefenseEffect : SkillEffect
{
    [Tooltip("各等级下，当对方打击条达到指定等级及以上或重击时，额外提升的防御力 (请填入3个值)")]
    public int[] extraDefends = new int[3];
    public SectionLevel minTriggerLevel = SectionLevel.Level3;

    public override int GetDefenseModifier(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel, SectionLevel? hitLevel)
    {
        bool trigger = (hitLevel.HasValue && hitLevel.Value >= minTriggerLevel) ||
                       (manager != null && manager.useFusionModeV2 && manager.currentEnemyIntent != null &&
                        (manager.currentEnemyIntent.intentType == EnemyIntentType.HeavyAttack || manager.currentEnemyIntent.isBossUltimate));
        if (trigger)
        {
            int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, extraDefends.Length - 1));
            int defBonus = extraDefends.Length > 0 ? extraDefends[idx] : 0;
            if (defBonus > 0)
            {
                manager?.SpawnGeneralPopup(defender.isPlayer, "<color=#F2C14E>要害硬顶!</color>");
            }
            return defBonus;
        }
        return 0;
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class SubSkillImmunityEffect : SkillEffect
{
    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        caster.isImmuneToSubSkills = true;
        manager?.SpawnGeneralPopup(caster.isPlayer, "<color=#EAE6DC>化劲退步</color>");
    }
}

[Serializable]
public class CounterStatusOnEvadeEffect : SkillEffect
{
    [Tooltip("闪避/完美截招成功后，给攻击方施加的状态")]
    public StatusType statusToApply = StatusType.Tension;
    [Tooltip("各等级下的状态持续回合数 (请填入3个值)")]
    public int[] durations = new int[3];

    public override void OnEvadeSuccess(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, durations.Length - 1));
        int dur = durations.Length > 0 ? durations[idx] : 0;
        if (dur > 0 && attacker != null)
        {
            attacker.AddStatus(statusToApply, dur, defender);
            string sName = GlobalBattleRules.GetStatusDisplayName(statusToApply);
            manager?.SpawnGeneralPopup(attacker.isPlayer, $"<color=#E88B2E>卸力破绽![{sName}]</color>");
        }
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class CounterAttackOnEvadeEffect : SkillEffect
{
    [Tooltip("闪避/完美截招成功后，反击的基础伤害 (请填入3个值)")]
    public int[] counterDamages = new int[3];

    public override void OnEvadeSuccess(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, counterDamages.Length - 1));
        int baseDmg = counterDamages.Length > 0 ? counterDamages[idx] : 0;

        if (baseDmg > 0 && attacker != null)
        {
            int finalDamage = Mathf.RoundToInt(baseDmg * CombatMath.CalculateAdditivePowerMultiplier(defender.GetFinalStrength(), defender));
            if (finalDamage < 1) finalDamage = 1;

            bool hitLanded = attacker.TakeDamage(finalDamage);
            if (hitLanded)
            {
                attacker.PlayHitAnim();
                manager?.SpawnHitEffect(attacker.transform);
                manager?.SpawnGeneralPopup(defender.isPlayer, "<color=#D93829>回风反斩!</color>");
                manager?.SpawnDamagePopup(attacker.isPlayer, finalDamage.ToString(), 2);
                if (attacker.currentBasicLife <= 0) attacker.PlayDieAnim();
            }
        }
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class AntiShieldDamageEffect : SkillEffect
{
    [Tooltip("各等级下，对护甲耐久造成的额外碎甲伤害 (请填入3个值)")]
    public int[] extraShieldDamages = new int[3];

    public override void OnPreDamageSettle(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel, float hitMultiplier, float weaponMultiplier)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, extraShieldDamages.Length - 1));
        int baseExtra = extraShieldDamages.Length > 0 ? extraShieldDamages[idx] : 0;

        if (caster.isPlayer && caster.IsFurnaceFullPressure() && !caster.IsValveLocked)
        {
            baseExtra += CombatMath.ActiveConfig.furnaceFullArmorBreakBonus;
        }

        if (baseExtra > 0 && target != null && target.currentExtraLife > 0)
        {
            if (target.activeStatuses.ContainsKey(StatusType.Clone)) return;

            int finalExtraDmg = Mathf.RoundToInt(baseExtra * weaponMultiplier * hitMultiplier);
            int actualDeduct = Mathf.Min(target.currentExtraLife, finalExtraDmg);

            target.DamageArmorOnly(actualDeduct, manager);
            manager?.SpawnGeneralPopup(target.isPlayer, $"<color=#E88B2E>碎甲 -{actualDeduct}</color>");
        }
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        // P1-Batch2：补齐 Item 消耗品（如 SK-ITM-04 碎铁钉）直投路径的碎甲效果
        bool isItemCast = manager != null &&
                          manager.currentExecutingSkill != null &&
                          manager.currentExecutingSkill.skillData != null &&
                          manager.currentExecutingSkill.skillData.skillType == SkillType.Item;
        if (!isItemCast || target == null || target.currentExtraLife <= 0) return;
        if (target.activeStatuses.ContainsKey(StatusType.Clone)) return;

        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, extraShieldDamages.Length - 1));
        int shred = extraShieldDamages.Length > 0 ? extraShieldDamages[idx] : 0;
        if (shred <= 0) return;

        int actual = Mathf.Min(target.currentExtraLife, shred);
        target.DamageArmorOnly(actual, manager);
        manager.SpawnGeneralPopup(target.isPlayer, $"<color=#E88B2E>碎甲 -{actual}</color>");
    }
}

[Serializable]
public class HeavyLoadExtraDamageEffect : SkillEffect
{
    [Tooltip("各等级下，超重或极重时增加的基础伤害 (请填入3个值)")]
    public int[] heavyLoadDamages = new int[3];

    public override int GetBaseDamageModifier(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        float ratio = caster.GetLoadRatio();
        if (ratio >= 0.7f)
        {
            int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, heavyLoadDamages.Length - 1));
            int bonus = heavyLoadDamages.Length > 0 ? heavyLoadDamages[idx] : 0;
            if (bonus > 0) manager?.SpawnGeneralPopup(caster.isPlayer, "<color=#E88B2E>重锋压斩!</color>");
            return bonus;
        }
        return 0;
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class ChargeAttackEffect : SkillEffect
{
    [Tooltip("各等级下，第一回合蓄力时使对方命中区间改变的宽度")]
    public float[] defenseWidthModifiers = new float[3];
    [Tooltip("各等级下，第一回合蓄力时赋予自身的临时架防减伤（如 SK-STM-08: 10/12/15）")]
    public int[] chargeDefendBonuses = new int[3];

    public int GetChargeDefendBonus(int skillLevel)
    {
        if (chargeDefendBonuses == null || chargeDefendBonuses.Length == 0) return 0;
        int idx = Mathf.Clamp(skillLevel - 1, 0, chargeDefendBonuses.Length - 1);
        return Mathf.Max(0, chargeDefendBonuses[idx]);
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class ApplyStatusOnHitLevelEffect : SkillEffect
{
    public StatusType statusType = StatusType.Dizzy;
    public SectionLevel minTriggerLevel = SectionLevel.Level3;
    public int[] durations = new int[3];

    public override void OnAttackHit(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel, SectionLevel hitLevel)
    {
        if (hitLevel >= minTriggerLevel && target != null)
        {
            int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, durations.Length - 1));
            int dur = durations.Length > 0 ? durations[idx] : 0;
            if (dur > 0)
            {
                target.AddStatus(statusType, dur, caster);
                string statusName = GlobalBattleRules.GetStatusDisplayName(statusType);
                target.OnStatusChanged?.Invoke();
                manager?.SpawnGeneralPopup(target.isPlayer, $"<color=#F2C14E>精准命中![{statusName}]</color>");
            }
        }
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class ApplyStatusOnBeingHitEffect : SkillEffect
{
    public StatusType statusType = StatusType.Focus;
    public int[] durations = new int[3];

    public override void OnBeingHit(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel, SectionLevel hitLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, durations.Length - 1));
        int dur = durations.Length > 0 ? durations[idx] : 0;
        if (dur > 0 && defender != null)
        {
            defender.AddStatus(statusType, dur, attacker);
            string statusName = GlobalBattleRules.GetStatusDisplayName(statusType);
            defender.OnStatusChanged?.Invoke();
            manager?.SpawnGeneralPopup(defender.isPlayer, $"<color=#EAE6DC>受击反制![{statusName}]</color>");
        }
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class DrainAttackerStaminaOnHitEffect : SkillEffect
{
    public int[] drainAmounts = new int[3];

    public override void OnBeingHit(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel, SectionLevel hitLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, drainAmounts.Length - 1));
        int drain = drainAmounts.Length > 0 ? drainAmounts[idx] : 0;
        if (drain <= 0 || attacker == null) return;

        int actual = Mathf.Min(drain, attacker.currentStamina);
        attacker.currentStamina -= actual;
        attacker.OnStaminaChanged?.Invoke();
        // 2A 同步挂 1 回合破绽以体现削弱敌势
        attacker.AddStatus(StatusType.ExposedFlaw, 1, defender);
        manager?.SpawnGeneralPopup(attacker.isPlayer, $"<color=#E88B2E>绞力锁兵! -{actual} 体力</color>");
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class CounterAttackOnDefendEffect : SkillEffect
{
    public int[] counterDamages = new int[3];

    public override void OnBeingHit(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel, SectionLevel hitLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, counterDamages.Length - 1));
        int baseDmg = counterDamages.Length > 0 ? counterDamages[idx] : 0;
        if (baseDmg <= 0 || attacker == null) return;

        int finalDamage = Mathf.RoundToInt(baseDmg * CombatMath.CalculateStrengthDamageMultiplier(defender.GetFinalStrength()));
        bool hitLanded = attacker.TakeDamage(finalDamage);
        if (hitLanded)
        {
            attacker.PlayHitAnim();
            manager?.SpawnHitEffect(attacker.transform);
            manager?.SpawnGeneralPopup(defender.isPlayer, "<color=#D93829>气阀反震!</color>");
            manager?.SpawnDamagePopup(attacker.isPlayer, finalDamage.ToString(), 2);
            if (attacker.currentBasicLife <= 0) attacker.PlayDieAnim();
        }
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class RestoreHyperSenseEffect : SkillEffect
{
    public int[] restoreAmounts = new int[3];

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (manager != null)
        {
            int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, restoreAmounts.Length - 1));
            int finalAmount = restoreAmounts.Length > 0 ? restoreAmounts[idx] : 0;
            manager.RestoreHyperSense(finalAmount);
            manager.SpawnGeneralPopup(caster.isPlayer, $"<color=#F2C14E>剑心洞察 +{finalAmount}</color>");
        }
    }
}

// ==========================================
// M1 新增双道多态技能特效
// ==========================================

[Serializable]
public class DualResourceShiftEffect : SkillEffect
{
    [Tooltip("各级心火变化值")]
    public int[] heartFireDeltas = new int[3];
    [Tooltip("各级炉压变化值")]
    public int[] furnaceDeltas = new int[3];

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (caster == null || !caster.isPlayer) return;
        int idx = Mathf.Clamp(skillLevel - 1, 0, 2);
        int hf = (heartFireDeltas != null && heartFireDeltas.Length > idx) ? heartFireDeltas[idx] : 0;
        int fp = (furnaceDeltas != null && furnaceDeltas.Length > idx) ? furnaceDeltas[idx] : 0;
        if (hf != 0) caster.ModifyHeartFire(hf, manager);
        if (fp != 0) caster.ModifyFurnacePressure(fp, manager);
    }
}

[Serializable]
public class VentSteamBurstEffect : SkillEffect
{
    [Tooltip("排汽降低的炉压量 (正数)")]
    public int[] pressureVentAmounts = new int[3] { 30, 35, 45 };
    [Tooltip("喷向对手的负面状态（默认烟幕或灼烧）")]
    public StatusType enemyDebuff = StatusType.Smoked;
    public int debuffDuration = 2;

    public override bool IsHarmfulToTarget() => true;

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (caster == null) return;
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, pressureVentAmounts.Length - 1));
        int ventAmt = pressureVentAmounts.Length > 0 ? pressureVentAmounts[idx] : 30;
        if (caster.isPlayer)
        {
            // M-03: 若当前招式已标记 isSteamVentSkill，则炉压与【泄汽平心】已在 ProcessDualPathOnSkillCast 单入口扣减，此处仅播排汽 VFX，严禁二次扣减
            bool deductedOnCast = manager != null &&
                                  manager.currentExecutingSkill != null &&
                                  manager.currentExecutingSkill.skillData != null &&
                                  manager.currentExecutingSkill.skillData.isSteamVentSkill;
            if (!deductedOnCast)
            {
                caster.ModifyFurnacePressure(-ventAmt, manager);
                if (caster.heartFire > 0)
                {
                    caster.ModifyHeartFire(-CombatMath.ActiveConfig.ventSteamHeartFireReduce, manager);
                    manager?.SpawnGeneralPopup(caster.isPlayer, "<color=#EAE6DC>泄汽平心!</color>");
                }
            }
            if (manager != null && manager.playerVisualController != null)
            {
                manager.playerVisualController.PlaySteamVentBurst();
            }
        }
        if (target != null && debuffDuration > 0)
        {
            target.AddStatus(enemyDebuff, debuffDuration, caster);
            manager?.SpawnGeneralPopup(target.isPlayer, $"<color=#EAE6DC>热汽喷涌[{GlobalBattleRules.GetStatusDisplayName(enemyDebuff)}]</color>");
        }
    }
}

[Serializable]
public class BlazeSteamFinisherEffect : SkillEffect
{
    [Tooltip("每消耗 10 点总双道资源提供的额外基础伤害")]
    public float[] bonusDamagePer10Resource = new float[3] { 2f, 3f, 4f };
    [Tooltip("额外碎甲值")]
    public int[] extraArmorBreaks = new int[3] { 6, 9, 12 };
    [Tooltip("固定消耗心火量（非清空余量）")]
    public int heartFireCost = 40;
    [Tooltip("固定消耗炉压量（非清空余量）")]
    public int furnacePressureCost = 40;

    public override int GetBaseDamageModifier(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (caster == null || !caster.isPlayer) return 0;
        int totalRes = caster.heartFire + caster.furnacePressure;
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, bonusDamagePer10Resource.Length - 1));
        float per10 = bonusDamagePer10Resource.Length > 0 ? bonusDamagePer10Resource[idx] : 2f;
        return Mathf.RoundToInt((totalRes / 10f) * per10);
    }

    public override void OnPreDamageSettle(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel, float hitMultiplier, float weaponMultiplier)
    {
        if (target == null || target.currentExtraLife <= 0) return;
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, extraArmorBreaks.Length - 1));
        int extraBreak = extraArmorBreaks.Length > 0 ? extraArmorBreaks[idx] : 6;
        if (caster.IsBlazeSteamActive()) extraBreak = Mathf.RoundToInt(extraBreak * 1.5f);
        target.DamageArmorOnly(Mathf.Min(target.currentExtraLife, extraBreak), manager);
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (caster != null && caster.isPlayer)
        {
            int hfSpend = Mathf.Min(caster.heartFire, Mathf.Max(0, heartFireCost));
            int fpSpend = Mathf.Min(caster.furnacePressure, Mathf.Max(0, furnacePressureCost));
            if (hfSpend > 0) caster.ModifyHeartFire(-hfSpend, manager);
            if (fpSpend > 0) caster.ModifyFurnacePressure(-fpSpend, manager);
            manager?.SpawnGeneralPopup(caster.isPlayer, "<color=#F2C14E>炽汽爆燃!</color>");
        }
    }
}

// ==========================================
// P1-Batch1 新增 5 个多态技能特效
// ==========================================

[Serializable]
public class OverloadVentBonusEffect : SkillEffect
{
    [Tooltip("施放瞬间心火过旺(>=80)时额外增加的基础伤害")]
    public int[] bonusDamages = new int[3] { 4, 5, 6 };
    [Tooltip("施放瞬间心火过旺(>=80)时首次命中额外回复的生命值")]
    public int[] bonusHeals = new int[3] { 5, 6, 8 };

    public override int GetBaseDamageModifier(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (caster == null || !caster.wasHeartFireOverloadedAtCastStart) return 0;
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, bonusDamages.Length - 1));
        return bonusDamages.Length > 0 ? bonusDamages[idx] : 0;
    }

    public override void OnAttackHit(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel, SectionLevel hitLevel)
    {
        if (caster == null || !caster.wasHeartFireOverloadedAtCastStart || caster.overloadVentHealedThisCast) return;
        caster.overloadVentHealedThisCast = true;
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, bonusHeals.Length - 1));
        int healAmt = bonusHeals.Length > 0 ? bonusHeals[idx] : 0;
        if (healAmt <= 0) return;

        int oldHp = caster.currentBasicLife;
        caster.currentBasicLife = Mathf.Min(caster.GetFinalMaxLife(), caster.currentBasicLife + healAmt);
        int gained = caster.currentBasicLife - oldHp;
        caster.OnHpChanged?.Invoke();
        if (gained > 0)
            manager?.SpawnRecoverPopup(caster.isPlayer, $"<color=#F2C14E>归烬回血 +{gained}</color>", true);
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class HealOnEvadeEffect : SkillEffect
{
    [Tooltip("完美截招/闪避成功时回复的基础生命值")]
    public int[] healAmounts = new int[3] { 4, 6, 8 };

    public override void OnEvadeSuccess(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel)
    {
        if (defender == null) return;
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, healAmounts.Length - 1));
        int healAmt = healAmounts.Length > 0 ? healAmounts[idx] : 0;
        if (healAmt <= 0) return;

        int oldHp = defender.currentBasicLife;
        defender.currentBasicLife = Mathf.Min(defender.GetFinalMaxLife(), defender.currentBasicLife + healAmt);
        int gained = defender.currentBasicLife - oldHp;
        defender.OnHpChanged?.Invoke();
        manager?.SpawnRecoverPopup(defender.isPlayer, $"<color=#F2C14E>饮锋回息 +{gained}</color>", true);
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class UnlockValveAndShredOnBlockEffect : SkillEffect
{
    [Tooltip("稳挡/受击/完美截招时碎敌甲量")]
    public int[] shredAmounts = new int[3] { 6, 8, 10 };
    [Tooltip("施加给敌方的状态回合数")]
    public int[] statusDurations = new int[3] { 1, 1, 2 };
    public StatusType statusToApply = StatusType.Tension;

    private void TriggerEffect(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel)
    {
        if (defender == null) return;
        bool hadLock = defender.valveLockedTurns > 0 ||
                       defender.activeStatuses.ContainsKey(StatusType.ValveLocked) ||
                       defender.activeStatuses.ContainsKey(StatusType.Overheated);

        defender.valveLockedTurns = 0;
        defender.RemoveStatus(StatusType.ValveLocked, false);
        defender.RemoveStatus(StatusType.Overheated, false);

        SkillSlot stanceSlot = defender.activeDefendInterceptSlot;
        if (hadLock && stanceSlot != null && stanceSlot.skillData != null)
        {
            int fpBack = stanceSlot.skillData.GetFurnacePressureDelta(skillLevel);
            if (fpBack > 0) defender.ModifyFurnacePressure(fpBack, manager);
        }

        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, shredAmounts.Length - 1));
        int shred = shredAmounts.Length > 0 ? shredAmounts[idx] : 0;
        int dIdx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, statusDurations.Length - 1));
        int dur = statusDurations.Length > 0 ? statusDurations[dIdx] : 0;

        if (attacker != null)
        {
            if (shred > 0 && attacker.currentExtraLife > 0)
            {
                int actual = Mathf.Min(attacker.currentExtraLife, shred);
                attacker.DamageArmorOnly(actual, manager);
                manager?.SpawnGeneralPopup(attacker.isPlayer, $"<color=#E88B2E>泄锁碎甲 -{actual}</color>");
            }
            if (dur > 0)
            {
                attacker.AddStatus(statusToApply, dur, defender);
            }
        }

        manager?.SpawnGeneralPopup(defender.isPlayer, hadLock
            ? "<color=#F2C14E>回炉泄锁!</color>"
            : "<color=#F2C14E>泄锁震甲!</color>");
    }

    public override void OnBeingHit(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel, SectionLevel hitLevel)
    {
        TriggerEffect(defender, attacker, manager, skillLevel);
    }

    public override void OnEvadeSuccess(BattleEntity defender, BattleEntity attacker, BattleManager manager, int skillLevel)
    {
        TriggerEffect(defender, attacker, manager, skillLevel);
    }

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel) { }
}

[Serializable]
public class ShedArmorIgniteEffect : SkillEffect
{
    public int armorStep = 4;
    public int[] heartFirePerStep = new int[3] { 6, 7, 8 };
    public int[] nextAtkBonusPerStep = new int[3] { 2, 3, 3 };
    public float maxNextAtkBonus = 18f;
    public int zeroArmorBaseHeartFire = 15;

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        if (caster == null) return;
        int idx = Mathf.Clamp(skillLevel - 1, 0, 2);
        int step = Mathf.Max(1, armorStep);
        int hfRate = (heartFirePerStep != null && heartFirePerStep.Length > idx) ? heartFirePerStep[idx] : 6;
        int dmgRate = (nextAtkBonusPerStep != null && nextAtkBonusPerStep.Length > idx) ? nextAtkBonusPerStep[idx] : 2;
        int cap = Mathf.RoundToInt(Mathf.Max(0f, maxNextAtkBonus));

        int shedArmor = Mathf.Max(0, caster.currentExtraLife);
        int hfGain;
        int atkBonus = 0;

        if (shedArmor > 0)
        {
            caster.DamageArmorOnly(shedArmor, manager);
            int steps = shedArmor / step;
            hfGain = steps * hfRate;
            atkBonus = Mathf.Min(cap, steps * dmgRate);
            if (hfGain <= 0) hfGain = zeroArmorBaseHeartFire;
        }
        else
        {
            int levelFloorBonus = skillLevel >= 3 ? 7 : (skillLevel == 2 ? 3 : 0);
            hfGain = zeroArmorBaseHeartFire + levelFloorBonus;
        }

        if (caster.isPlayer && hfGain > 0)
            caster.ModifyHeartFire(hfGain, manager);
        if (atkBonus > 0)
            caster.tempNextAttackBonusDamage += atkBonus;

        int focusTurns = skillLevel >= 3 ? 2 : 1;
        caster.AddStatus(StatusType.Focus, focusTurns, caster);

        string bonusText = atkBonus > 0 ? $" 下刀+{atkBonus}" : "";
        manager?.SpawnGeneralPopup(caster.isPlayer, $"<color=#D93829>卸甲焚锋! 心火+{hfGain}{bonusText}</color>");
        Debug.Log($"<color=#D93829>[卸甲焚锋] 烧甲 {shedArmor} → 心火 +{hfGain}，下次攻击基伤 +{atkBonus}，集中 {focusTurns} 回合！</color>");
    }
}

[Serializable]
public class AddCleanWaterEffect : SkillEffect
{
    public int[] waterAmounts = new int[3] { 1, 1, 1 };

    public override void Execute(BattleEntity caster, BattleEntity target, BattleManager manager, int skillLevel)
    {
        int idx = Mathf.Clamp(skillLevel - 1, 0, Mathf.Max(0, waterAmounts.Length - 1));
        int gain = waterAmounts.Length > 0 ? waterAmounts[idx] : 1;
        if (gain <= 0) return;

        if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            GameManager.Instance.playerProfile.cleanWater += gain;
            if (GameManager.Instance.RunSave != null)
                GameManager.Instance.RunSave.runCleanWaterEarned += gain;
            GameManager.Instance.NotifyRunCurrencyOrProgressChanged();
        }
        manager?.SpawnRecoverPopup(caster == null || caster.isPlayer, $"<color=#EAE6DC>净水 +{gain}</color>", false);
    }
}

// ==========================================
// 全局战斗规则 (Global Rules)
// ==========================================
public static class GlobalBattleRules
{
    public static float GetHitMultiplier(SectionLevel level)
    {
        var cfg = CombatMath.ActiveConfig;
        if (cfg != null && cfg.hitMultipliers != null && cfg.hitMultipliers.Length >= 7)
        {
            int i = (int)level;
            if (i >= 0 && i < 7) return cfg.hitMultipliers[i];
        }
        switch (level)
        {
            case SectionLevel.Level0: return 0.5f;
            case SectionLevel.Level1: return 1.0f;
            case SectionLevel.Level2: return 1.25f;
            case SectionLevel.Level3: return 1.5f;
            case SectionLevel.Level4: return 1.85f;
            case SectionLevel.Level5: return 2.25f;
            case SectionLevel.Level6: return 3.0f;
            default: return 1.0f;
        }
    }

    /// <summary>
    /// 严守 L1 四色发光规范（旧铜褐 / 琥珀暖橘 / 暗红炭火 / 熔铜亮黄 / 惨白炽芯），彻底禁用赛博青蓝/霓虹紫。
    /// </summary>
    public static Color GetSectionColor(SectionLevel level)
    {
        switch (level)
        {
            case SectionLevel.Level1: return new Color(0.55f, 0.36f, 0.22f); // 旧铜褐
            case SectionLevel.Level2: return new Color(0.85f, 0.51f, 0.17f); // 琥珀暖橘
            case SectionLevel.Level3: return new Color(0.91f, 0.37f, 0.15f); // 炽橘
            case SectionLevel.Level4: return new Color(0.85f, 0.22f, 0.16f); // 暗红炭火
            case SectionLevel.Level5: return new Color(0.95f, 0.76f, 0.31f); // 熔铜亮黄
            case SectionLevel.Level6: return new Color(0.96f, 0.93f, 0.86f); // 惨白炽芯
            default:                  return new Color(0.24f, 0.23f, 0.22f); // 煤灰遮蔽区
        }
    }

    public static Color InterceptSteadyColor => new Color(0.85f, 0.51f, 0.17f);  // 琥珀暖橘（稳挡区）
    public static Color InterceptPerfectColor => new Color(0.95f, 0.76f, 0.31f); // 熔铜亮黄（完美截招区）

    public static bool IsNegativeStatus(StatusType type)
    {
        switch (type)
        {
            case StatusType.Tension:
            case StatusType.Dizzy:
            case StatusType.Impatient:
            case StatusType.Burn:
            case StatusType.Paralyzed:
            case StatusType.Frozen:
            case StatusType.Spikes:
            case StatusType.Smoked:
            case StatusType.Exhausted:
            case StatusType.Overdrawn:
            case StatusType.Cursed:
            case StatusType.Poisoned:
            case StatusType.Obscured:
            case StatusType.Overheated:
            case StatusType.RedRust:
            case StatusType.ValveLocked:
            case StatusType.ExposedFlaw:
                return true;
            default:
                return false;
        }
    }

    public static string GetStatusDisplayName(StatusType type)
    {
        switch (type)
        {
            case StatusType.Tension: return "紧张";
            case StatusType.Focus: return "集中";
            case StatusType.Agile: return "灵动";
            case StatusType.Gathering: return "聚气";
            case StatusType.Dizzy: return "眩晕";
            case StatusType.Impatient: return "急躁";
            case StatusType.Excited: return "亢奋";
            case StatusType.Tenacious: return "坚挺";
            case StatusType.Overdrawn: return "透支";
            case StatusType.Obscured: return "遮蔽";
            case StatusType.Spikes: return "钉刺";
            case StatusType.Smoked: return "烟幕";
            case StatusType.Burn: return "灼烧";
            case StatusType.Clone: return "分身";
            case StatusType.FireEnchant: return "附火";
            case StatusType.Recover: return "恢复";
            case StatusType.Paralyzed: return "麻痹";
            case StatusType.Frozen: return "滞重";
            case StatusType.Insight: return "看破";
            case StatusType.Sharpened: return "锐化";
            case StatusType.Lightweight: return "轻盈";
            case StatusType.Charging: return "蓄力";
            case StatusType.Exhausted: return "虚脱";
            case StatusType.Enraged: return "狂暴";
            case StatusType.Overclock: return "超频";
            case StatusType.Bloodlust: return "血战";
            case StatusType.Protection: return "加护";
            case StatusType.Cursed: return "诅咒";
            case StatusType.Poisoned: return "赤锈毒";
            case StatusType.UltInstinct: return "明镜";
            case StatusType.Rebirth: return "重生";
            case StatusType.Oppression: return "威压";
            case StatusType.Drunk: return "醉酒";
            case StatusType.Onslaught: return "猛攻";
            case StatusType.HeartFireOverload: return "心火过旺";
            case StatusType.Overheated: return "过热";
            case StatusType.BlazeSteam: return "炽汽";
            case StatusType.RedRust: return "赤锈侵蚀";
            case StatusType.ValveLocked: return "排汽锁闭";
            case StatusType.ExposedFlaw: return "破绽暴露";
            default: return type.ToString();
        }
    }

    public static float globalHitBarBaseSpeed => CombatMath.ActiveConfig.globalHitBarBaseSpeed;
    public static float globalHitBarBaseSlowdown => CombatMath.ActiveConfig.globalHitBarBaseSlowdown;

    public enum LoadWeightState { Light = 0, Medium = 1, Heavy = 2, Extreme = 3 }

    // ==========================================
    // 装备专属机制 (Equip Effects) — 既有值 0..5 严格冻结，末尾追加 6..13
    // ==========================================
    public enum EquipTriggerTiming
    {
        OnBattleStart = 0,
        OnAttackHit = 1,
        OnDefendHit = 2,
        OnVictory = 3,
        OnEvade = 4,
        OnTakeAttackSkillDamage = 5,
        // --- M1 追加时机 ---
        OnPerfectIntercept = 6,
        OnSteadyGuard = 7,
        OnTurnStart = 8,
        OnTurnEnd = 9,
        OnHeartFireOverload = 10,
        OnOverheat = 11,
        OnBlazeSteam = 12,
        OnWaterUsed = 13,
        // --- P1-Batch1 追加时机 ---
        OnHyperSense = 14
    }

    [Serializable]
    public abstract class EquipEffect
    {
        [Tooltip("该效果在什么时候触发？")]
        public EquipTriggerTiming triggerTiming;

        public abstract int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager);
    }

    [Serializable]
    public class ConditionalDamageEquipEffect : EquipEffect
    {
        [Header("触发区间 (包含)")]
        public SectionLevel targetLevelMin;
        public SectionLevel targetLevelMax;

        [Header("效果")]
        public int damageModifier;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (hitLevel == null) return 0;
            int actual = (int)hitLevel.Value;
            if (actual >= (int)targetLevelMin && actual <= (int)targetLevelMax)
            {
                return damageModifier;
            }
            return 0;
        }
    }

    [Serializable]
    public class ApplyStatusEquipEffect : EquipEffect
    {
        [Header("状态设定")]
        public StatusType statusType;
        public int duration;
        public bool applyToSelf = true;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            BattleEntity target = applyToSelf ? wearer : opponent;
            if (target == null) return 0;
            target.AddStatus(statusType, duration, wearer);
            manager?.SpawnGeneralPopup(target.isPlayer, $"[{GetStatusDisplayName(statusType)}]");
            return 0;
        }
    }

    [Serializable]
    public class StatusImmunityEquipEffect : EquipEffect
    {
        public StatusType immuneStatus;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class RewardModifierEquipEffect : EquipEffect
    {
        public bool isGold;
        public int bonusAmount;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => bonusAmount;
    }

    [Serializable]
    public class SkillTypeModifierEquipEffect : EquipEffect
    {
        public SkillType targetSkillType;
        public int bonusValue;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => bonusValue;
    }

    [Serializable]
    public class ExtraHitSectionEquipEffect : EquipEffect
    {
        public SectionLevel sectionLevel = SectionLevel.Level1;
        public float axisPosition = 50f;
        public float width = 10f;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class SkillUpgradeEquipEffect : EquipEffect
    {
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class RecoverStaminaOnEvadeEquipEffect : EquipEffect
    {
        public int recoverAmount = 2;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (wearer == null || recoverAmount <= 0) return 0;
            var cfg = CombatMath.ActiveConfig;
            if (wearer.isPlayer && cfg != null && cfg.useFixedTurnResetStamina)
            {
                wearer.pendingNextTurnBonusStamina += recoverAmount;
                manager?.SpawnRecoverPopup(wearer.isPlayer, $"<color=#F2C14E>下回体力 +{recoverAmount}</color>", false);
                return 0;
            }
            wearer.currentStamina = Mathf.Min(wearer.currentStamina + recoverAmount, wearer.GetFinalMaxStamina());
            wearer.OnStaminaChanged?.Invoke();
            manager?.SpawnRecoverPopup(wearer.isPlayer, $"<color=#F2C14E>回体 +{recoverAmount}</color>", false);
            return 0;
        }
    }

    [Serializable]
    public class ApplyStatusOnEvadeEquipEffect : EquipEffect
    {
        public StatusType statusType = StatusType.Agile;
        public int duration = 1;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            wearer.AddStatus(statusType, duration, wearer);
            manager?.SpawnGeneralPopup(wearer.isPlayer, $"<color=#EAE6DC>截招反制![{GetStatusDisplayName(statusType)}]</color>");
            return 0;
        }
    }

    [Serializable]
    public class FirstDamageImmunityEquipEffect : EquipEffect
    {
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ThornsEquipEffect : EquipEffect
    {
        public int reflectDamage = 2;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (opponent == null) return 0;
            bool hitLanded = opponent.TakeDamage(reflectDamage);
            if (hitLanded)
            {
                opponent.PlayHitAnim();
                manager?.SpawnHitEffect(opponent.transform, SectionLevel.Level1);
                manager?.SpawnGeneralPopup(wearer.isPlayer, "<color=#D93829>反伤!</color>");
                manager?.SpawnDamagePopup(opponent.isPlayer, reflectDamage.ToString(), 2);
                if (opponent.currentBasicLife <= 0) opponent.PlayDieAnim();
            }
            return 0;
        }
    }

    [Serializable]
    public class ReduceDebuffDurationEquipEffect : EquipEffect
    {
        public int reduceTurns = 1;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ApplyStatusOnLowHealthEquipEffect : EquipEffect
    {
        public float hpThresholdPercent = 30f;
        public StatusType statusType = StatusType.Tenacious;
        public int duration = 1;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ItemCapacityEquipEffect : EquipEffect
    {
        public int extraCapacity = 1;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ModifyHitSectionWidthEquipEffect : EquipEffect
    {
        public SectionLevel targetLevel = SectionLevel.Level3;
        public float extraWidth = 5f;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class DirectBasicLifeDamageEquipEffect : EquipEffect
    {
        public SectionLevel minLevel = SectionLevel.Level3;
        public SectionLevel maxLevel = SectionLevel.Level6;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class DoubleDamageOnDefendEquipEffect : EquipEffect
    {
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class MissDamageEquipEffect : EquipEffect
    {
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ReduceSpecialSkillCostEquipEffect : EquipEffect
    {
        public int costReduction = 1;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class SubSkillDamageBoostEquipEffect : EquipEffect
    {
        public int damageBoost = 3;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ItemDamageBoostEquipEffect : EquipEffect
    {
        public int damageBoost = 5;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class RestoreHpOnBattleStartEquipEffect : EquipEffect
    {
        public int restoreAmount = 3;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (wearer == null || restoreAmount <= 0) return 0;
            int oldHp = wearer.currentBasicLife;
            wearer.currentBasicLife = Mathf.Min(wearer.currentBasicLife + restoreAmount, wearer.GetFinalMaxLife());
            int hpGained = wearer.currentBasicLife - oldHp;
            if (hpGained > 0)
            {
                wearer.OnHpChanged?.Invoke();
                manager?.SpawnRecoverPopup(wearer.isPlayer, $"<color=#F2C14E>生命 +{hpGained}</color>", true);
            }
            return 0;
        }
    }

    [Serializable]
    public class FirstAttackSkillCostReductionEquipEffect : EquipEffect
    {
        public int costReduction = 2;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class PoisonEnhanceEquipEffect : EquipEffect
    {
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ConsecutiveHitDamageEquipEffect : EquipEffect
    {
        public int bonusPerHit = 1;
        public int maxBonusCap = 0;
        public bool halveOnMiss = false;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    // ==========================================
    // P1-Batch1 新增 9 个多态装备词条
    // ==========================================

    [Serializable]
    public class BloodTemperFireEquipEffect : EquipEffect
    {
        public int selfHpLoss = 3;
        public int heartFireGain = 25;
        public SectionLevel extraSectionLevel = SectionLevel.Level4;
        public float extraSectionWidth = 6f;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (wearer == null || !wearer.isPlayer) return 0;
            int actualLoss = Mathf.Min(Mathf.Max(0, selfHpLoss), Mathf.Max(0, wearer.currentBasicLife - 1));
            if (actualLoss > 0)
            {
                wearer.TakeDamage(actualLoss, ignoreShield: true, ignoreClone: true);
            }
            if (heartFireGain != 0) wearer.ModifyHeartFire(heartFireGain, manager);
            wearer.bloodTemperActiveThisTurn = true;
            wearer.bloodTemperSectionLevel = extraSectionLevel;
            wearer.bloodTemperSectionWidth = extraSectionWidth > 0f ? extraSectionWidth : 6f;
            manager?.SpawnGeneralPopup(true, $"<color=#D93829>以血淬火 -{actualLoss}HP · 心火+{heartFireGain}</color>");
            return 0;
        }
    }

    [Serializable]
    public class EmergencyHealAndCleanseEquipEffect : EquipEffect
    {
        public float hpThresholdPercent = 50f;
        public int healAmount = 12;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ArmorBreakPowerBoostEquipEffect : EquipEffect
    {
        public float damageBonusMultiplier = 0.40f;
        public int perfectInterceptHeartFireBonus = 10;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class ArmorBreakOnHitLevelEquipEffect : EquipEffect
    {
        public SectionLevel minLevel = SectionLevel.Level3;
        public int extraArmorBreak = 4;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (!hitLevel.HasValue || hitLevel.Value < minLevel || opponent == null || opponent.currentExtraLife <= 0 || extraArmorBreak <= 0)
                return 0;
            int actual = Mathf.Min(opponent.currentExtraLife, extraArmorBreak);
            opponent.DamageArmorOnly(actual, manager);
            manager?.SpawnGeneralPopup(opponent.isPlayer, $"<color=#E88B2E>利锋碎甲 -{actual}</color>");
            return 0;
        }
    }

    [Serializable]
    public class BonusDamageVsStatusEquipEffect : EquipEffect
    {
        public StatusType targetStatus = StatusType.Smoked;
        public int bonusDamage = 4;
        public bool alsoMatchObscured = true;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (opponent == null || bonusDamage == 0) return 0;
            bool matched = opponent.activeStatuses.ContainsKey(targetStatus) ||
                           (alsoMatchObscured && opponent.activeStatuses.ContainsKey(StatusType.Obscured));
            return matched ? bonusDamage : 0;
        }
    }

    [Serializable]
    public class RecoverStaminaInstantEquipEffect : EquipEffect
    {
        public int recoverAmount = 1;
        public int maxUsesPerBattle = 0;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (wearer == null || recoverAmount <= 0) return 0;
            if (!wearer.TryConsumeEquipBattleUse(this, maxUsesPerBattle)) return 0;
            wearer.currentStamina = Mathf.Min(wearer.currentStamina + recoverAmount, wearer.GetFinalMaxStamina());
            wearer.OnStaminaChanged?.Invoke();
            manager?.SpawnRecoverPopup(wearer.isPlayer, $"<color=#F2C14E>回体 +{recoverAmount}</color>", false);
            return 0;
        }
    }

    [Serializable]
    public class OverheatBombEnemyEquipEffect : EquipEffect
    {
        public int directDamage = 18;
        public int armorBreak = 12;
        public StatusType burnStatus = StatusType.Burn;
        public int burnTurns = 2;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (opponent == null) return 0;
            if (directDamage > 0)
            {
                opponent.TakeDamage(directDamage, ignoreShield: true, ignoreClone: false);
                manager?.SpawnDamagePopup(opponent.isPlayer, directDamage.ToString(), 2);
            }
            if (armorBreak > 0 && opponent.currentExtraLife > 0)
            {
                opponent.DamageArmorOnly(Mathf.Min(opponent.currentExtraLife, armorBreak), manager);
            }
            if (burnTurns > 0)
            {
                opponent.AddStatus(burnStatus, burnTurns, wearer);
            }
            manager?.SpawnHitEffect(opponent.transform, SectionLevel.Level4);
            if (opponent.currentBasicLife <= 0) opponent.PlayDieAnim();
            return 0;
        }
    }

    [Serializable]
    public class ExtraLootDraftEquipEffect : EquipEffect
    {
        public int extraDraftCount = 1;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => extraDraftCount;
    }

    [Serializable]
    public class ArmorRepairEquipEffect : EquipEffect
    {
        public int repairAmount = 2;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (wearer == null || repairAmount <= 0) return 0;
            int maxDur = wearer.GetArmorMaxDurability();
            if (maxDur <= 0) return 0;

            int cap = Mathf.FloorToInt(maxDur * 0.60f);
            int quota = Mathf.Max(0, cap - wearer.battleArmorRepairedTotal);
            int missing = Mathf.Max(0, maxDur - wearer.currentExtraLife);
            int actual = Mathf.Min(repairAmount, Mathf.Min(quota, missing));
            if (actual > 0)
            {
                wearer.currentExtraLife += actual;
                wearer.battleArmorRepairedTotal += actual;
                wearer.OnHpChanged?.Invoke();
                manager?.SpawnGeneralPopup(wearer.isPlayer, $"<color=#F2C14E>回汽补甲 +{actual}</color>");
            }
            return 0;
        }
    }

    [Serializable]
    public class HyperSenseLimitEquipEffect : EquipEffect
    {
        public int extraLimit = 1;
        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager) => 0;
    }

    [Serializable]
    public class DualResourceEquipEffect : EquipEffect
    {
        [Tooltip("触发时心火增减")]
        public int heartFireDelta = 0;
        [Tooltip("触发时炉压增减")]
        public int furnacePressureDelta = 0;

        public override int Execute(BattleEntity wearer, BattleEntity opponent, SectionLevel? hitLevel, BattleManager manager)
        {
            if (wearer == null || !wearer.isPlayer) return 0;
            if (heartFireDelta != 0) wearer.ModifyHeartFire(heartFireDelta, manager);
            if (furnacePressureDelta != 0) wearer.ModifyFurnacePressure(furnacePressureDelta, manager);
            return 0;
        }
    }
}
