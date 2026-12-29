using System;
using UnityEngine;

/// <summary>
/// M1 战斗、双道资源与经济全局可配参数资产（对应 combat_math_config.json）。
/// 所有公式系数集中托管于此，供 T1 数值策划通过导表工具无损标定。
/// </summary>
[CreateAssetMenu(fileName = "CombatMathConfig", menuName = "SwordMaster/M1/Combat Math Config")]
public class CombatMathConfig : ScriptableObject
{
    private static CombatMathConfig cachedDefault;

    /// <summary>
    /// 当场景尚未拖绑资产时提供安全默认值，避免运行时空引用。
    /// </summary>
    public static CombatMathConfig RuntimeDefault
    {
        get
        {
            if (cachedDefault == null)
            {
                cachedDefault = CreateInstance<CombatMathConfig>();
                cachedDefault.hideFlags = HideFlags.HideAndDontSave;
            }
            return cachedDefault;
        }
    }

    [Header("基础四维成长系数")]
    public int hpPerVitality = 6;
    public int vitalityPerHpRecover = 4;
    public int endurancePerMaxStamina = 4;
    public int endurancePerStaminaRecover = 8;
    public int endurancePerDefendBonus = 4;
    public int baseMaxLoad = 10;
    public int loadPerEndurance = 3;

    [Header("体力方案 C（每回合固定重置 + 完美截招顺延）")]
    public bool useFixedTurnResetStamina = true;
    public int fixedTurnResetBaseStamina = 4;
    public int fixedTurnResetMaxOverflowStamina = 6;

    [Header("力量与伤害公式（消除旧双乘区二次方膨胀）")]
    [Tooltip("开启后使用单主乘区软衰减曲线，不再叠加 ⌊STR/4⌋ + 3%STR 双乘区")]
    public bool useSingleStrengthCurve = true;
    public float strengthFlatDivisor = 4f;
    [Tooltip("单乘区每点力量基础增伤系数")]
    public float strengthDamageScalePerPoint = 0.04f;
    [Tooltip("力量软上限递减因子（0=线性单乘区）")]
    public float strengthSoftCapFactor = 0.02f;

    [Header("打击条倍率与物理参数 (Level0..Level6)")]
    public float[] hitMultipliers = new float[7] { 0.5f, 1.0f, 1.25f, 1.5f, 1.85f, 2.25f, 3.0f };
    public float globalHitBarBaseSpeed = 95f;
    public float globalHitBarBaseSlowdown = 110f;
    public float mentalitySpeedReductionPerPoint = 0.025f;
    public float minSpeedMultiplier = 0.35f;

    [Header("负重分档与刹车/体力修正 (Light/Medium/Heavy/Extreme)")]
    public float loadLightRatioMax = 0.30f;
    public float loadMediumRatioMax = 1.00f;
    public float loadHeavyRatioMax = 1.50f;
    public float[] loadSlowdownMultipliers = new float[4] { 1.3f, 1.0f, 0.7f, 0.4f };
    public int[] loadStaminaCostMods = new int[4] { -1, 0, 1, 2 };

    [Header("5A 限时与 2A 防守截招参数")]
    [Tooltip("身中【急躁】时进攻打击条启用的限时（秒）；常规进攻无限时")]
    public float impatientAttackTimeLimit = 3.5f;
    public float defaultInterceptWindow = 1.6f;
    public float bossUltInterceptWindow = 1.8f;
    public float interceptMentalityBonusPerPoint = 0.02f;
    public float maxInterceptWindowBonus = 0.4f;
    [Range(0f, 1f)] public float perfectInterceptDamageMultiplier = 0f;
    [Range(0f, 1f)] public float steadyGuardExtraMitigationRatio = 0.5f;
    public int perfectInterceptStaminaGain = 1;
    public int perfectInterceptHeartFireGain = 15;
    public int perfectInterceptFurnaceGain = 15;
    public float defaultInterceptSteadyWidth = 36f;
    public float defaultInterceptPerfectWidth = 14f;

    [Header("剑心洞察 (Hyper-Sense 2.0)")]
    public int hyperSenseBaseLimit = 2;
    public int hyperSenseMentalityDivisor = 8;
    [Range(0.2f, 1f)] public float hyperSenseSpeedMultiplier = 0.60f;
    public float hyperSenseWidthBonus = 8f;
    public SectionLevel hyperSenseFlawSectionLevel = SectionLevel.Level4;
    public float hyperSenseFlawSectionWidth = 12f;

    [Header("内力道：心火 (0~100)")]
    public int heartFireMax = 100;
    public int heartFireBlazingThreshold = 40;
    public int heartFireOverloadThreshold = 80;
    public float heartFireBlazingDmgPct = 0.15f;
    public float heartFireBlazingHighSecWidth = 3f;
    public float heartFireOverloadDmgPct = 0.35f;
    public float heartFireOverloadSpeedPenalty = 25f;
    public int heartFireOverloadSelfHpDmg = 3;
    public float heartFireOverloadTakenDmgPct = 0.20f;

    [Header("蒸汽道：炉压 (0~100)")]
    public int furnacePressureMax = 100;
    public int furnaceFullThreshold = 40;
    public int furnaceOverheatThreshold = 100;
    public float furnaceFullSlowdownMult = 1.35f;
    public int furnaceFullArmorBreakBonus = 4;
    public int furnaceFullArmorRepairBonus = 3;
    public int furnaceOverheatScaldDmg = 4;
    public int furnaceOverheatResetValue = 30;
    public int furnaceOverheatLockTurns = 1;
    public int furnaceTakeHitPassiveGain = 10;

    [Header("双道混修联动：以气烧汽")]
    public int qiToFurnaceMinHeartFire = 40;
    public int qiToFurnaceHeartFireCost = 20;
    public int qiToFurnacePressureGain = 25;
    public int ventSteamHeartFireReduce = 25;
    public int blazeSteamMinHeartFire = 50;
    public int blazeSteamMinPressure = 50;
    public float blazeSteamDmgPct = 0.20f;

    [Header("净水应急与经济/据点规则 (4A)")]
    public int waterBattleHealHp = 8;
    public int waterBattleHeartFireReduce = 35;
    public int waterBattlePressureReduce = 35;
    [Range(0f, 1f)] public float coalRetainOnDeathBaseRate = 0.30f;
    [Range(0f, 1f)] public float coalRetainOnClearRate = 0.80f;
    [Range(0f, 1f)] public float waterRetainOnDeathRate = 1.00f;
    [Range(0f, 1f)] public float blacksmithDailyAwayChance = 0.16f;

    [Header("跨关乱入「哈得三友」动态缩放 (v1.19 · 关 1 / 关 2 / 关 3)")]
    [Tooltip("4A 悬赏节点触发哈得三友跨关乱入的默认概率")]
    [Range(0f, 1f)] public float defaultBountyGuestIntrusionChance = 0.25f;
    [Tooltip("2B 奇遇节点触发哈得三友跨关乱入的默认概率（P1-Batch3 已收口为 0.0）")]
    [Range(0f, 1f)] public float defaultEventGuestIntrusionChance = 0.0f;
    public float[] guestBossHpScaleByStage = new float[3] { 1.0f, 1.45f, 1.95f };
    public float[] guestBossArmorScaleByStage = new float[3] { 1.0f, 1.40f, 1.85f };
    public float[] guestBossDamageScaleByStage = new float[3] { 1.0f, 1.25f, 1.55f };
    public float[] guestBossRewardScaleByStage = new float[3] { 1.0f, 1.35f, 1.75f };

    [Header("P1-Batch3 周铁头反连走 & 步 3 进阶恶战运行态缩放 (#19/#20)")]
    public int blacksmithGuaranteedPresentVisits = 2;
    public bool blacksmithPreventConsecutiveAway = true;
    public float eliteCombatHpScale = 1.15f;
    public float eliteCombatArmorScale = 1.15f;
    public float eliteCombatDamageScale = 1.10f;

    public float GetGuestBossHpScale(int stageOrder) => GetStageArrayVal(guestBossHpScaleByStage, stageOrder, 1f);
    public float GetGuestBossArmorScale(int stageOrder) => GetStageArrayVal(guestBossArmorScaleByStage, stageOrder, 1f);
    public float GetGuestBossDamageScale(int stageOrder) => GetStageArrayVal(guestBossDamageScaleByStage, stageOrder, 1f);
    public float GetGuestBossRewardScale(int stageOrder) => GetStageArrayVal(guestBossRewardScaleByStage, stageOrder, 1f);

    private static float GetStageArrayVal(float[] arr, int stageOrder, float fallback)
    {
        if (arr == null || arr.Length == 0) return fallback;
        int idx = Mathf.Clamp(stageOrder - 1, 0, arr.Length - 1);
        return arr[idx] > 0f ? arr[idx] : fallback;
    }

    public float GetHitMultiplier(SectionLevel level)
    {
        if (hitMultipliers == null || hitMultipliers.Length < 7)
            return GlobalBattleRules.GetHitMultiplier(level);
        int idx = (int)level;
        if (idx >= 0 && idx < 7) return hitMultipliers[idx];
        return 1.0f;
    }

    public float GetLoadSlowdownMultiplier(GlobalBattleRules.LoadWeightState state)
    {
        int idx = Mathf.Clamp((int)state, 0, 3);
        if (loadSlowdownMultipliers != null && loadSlowdownMultipliers.Length == 4)
            return loadSlowdownMultipliers[idx];
        return 1.0f;
    }

    public int GetLoadStaminaCostMod(GlobalBattleRules.LoadWeightState state)
    {
        int idx = Mathf.Clamp((int)state, 0, 3);
        if (loadStaminaCostMods != null && loadStaminaCostMods.Length == 4)
            return loadStaminaCostMods[idx];
        return 0;
    }
}
