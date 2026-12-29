using System;

/// <summary>
/// 2A 敌方全明牌意图分类
/// </summary>
public enum EnemyIntentType
{
    None = 0,
    Attack = 1,
    HeavyAttack = 2,
    BossUltimate = 3,
    Defend = 4,
    Buff = 5,
    Debuff = 6,
    Charge = 7,
    RepairArmor = 8,
    Dodge = 9
}

/// <summary>
/// 2A 防守截招打击条判定结果
/// </summary>
public enum InterceptResult
{
    None = 0,
    MissOrTimeout = 1,
    SteadyGuard = 2,
    PerfectIntercept = 3
}

/// <summary>
/// 打击条双运行模式：进攻无常规超时（5A），截招短窗口（2A）
/// </summary>
public enum HitBarMode
{
    Attack = 0,
    Intercept = 1
}

/// <summary>
/// 2A 防守截招打击条动态配置
/// </summary>
[Serializable]
public struct InterceptBarConfig
{
    public float windowDuration;
    public float centerAxis;
    public float steadyWidth;
    public float perfectWidth;
    public bool isBossUltimate;
    public string bannerLabel;
}

/// <summary>
/// 2A 回合初推送给 UI 的敌方明牌意图快照
/// </summary>
[Serializable]
public class EnemyIntentData
{
    public EnemyIntentType intentType = EnemyIntentType.None;
    public SkillSlot mainSkill;
    public SkillSlot subSkill;
    public int estimatedDamagePerHit;
    public int hitTimes = 1;
    public int estimatedDefendOrRepair;
    public string displayTitle;
    public string subTagText;
    public bool isBossUltimate;
    public bool forcesIntercept;
    public int bossChargeStage;

    public bool IsOffensive =>
        intentType == EnemyIntentType.Attack ||
        intentType == EnemyIntentType.HeavyAttack ||
        intentType == EnemyIntentType.BossUltimate;

    public string GetFormattedValueText()
    {
        if (IsOffensive)
        {
            return hitTimes > 1 ? $"{estimatedDamagePerHit}×{hitTimes}" : estimatedDamagePerHit.ToString();
        }
        if (intentType == EnemyIntentType.Defend || intentType == EnemyIntentType.RepairArmor)
        {
            return estimatedDefendOrRepair > 0 ? $"+{estimatedDefendOrRepair}" : displayTitle;
        }
        return displayTitle;
    }
}
