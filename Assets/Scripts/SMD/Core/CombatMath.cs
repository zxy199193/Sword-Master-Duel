using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// L1 锁定 ID 与中文名常量注册表（严禁改名，供运行时与 Editor 校验工具共用）
/// </summary>
public static class SMDL1Registry
{
    public const string HUB_ID = "HUB-01";
    public const string STG_01 = "STG-01";
    public const string STG_02 = "STG-02";
    public const string STG_03 = "STG-03";
    public const string STG_04 = "STG-04";
    public const string END_01 = "END-01";
    public const string PROP_01 = "PROP-01";
    public const string PROP_02 = "PROP-02";

    public const string MC_MALE = "MC-01M_v2";
    public const string MC_FEMALE = "MC-01F_v2";

    public const string NPC_BLACKSMITH = "NPC-01"; // 周铁头
    public const string NPC_JIANGPO = "NPC-02";    // 姜婆
    public const string NPC_ATAN = "NPC-03";       // 阿炭
    public const string NPC_XIAOYU = "NPC-04";     // 笑语 (4B 断剑道行商)
    public const string NPC_LAOMEI = "NPC-05";     // 牢煤 (5 熄炉营地守炉人)
    public const string NPC_JIARUI = "NPC-06";     // 葭瑞 (2B 废土奇遇彩蛋)

    public const string BS_01A = "BS-01A";
    public const string BS_01B = "BS-01B";
    public const string BS_01C = "BS-01C";
    public const string BS_02A = "BS-02A";
    public const string BS_02B = "BS-02B";
    public const string BS_02C = "BS-02C";
    public const string BS_03A = "BS-03A";
    public const string BS_03B = "BS-03B";
    public const string BS_03C = "BS-03C";
    public const string BS_FINAL = "BS-FINAL";

    // 跨关随机乱入彩蛋 Boss：「哈得三友」
    public const string BS_EX01 = "BS-EX01"; // 伟肚
    public const string BS_EX02 = "BS-EX02"; // 盈杯
    public const string BS_EX03 = "BS-EX03"; // 铁载

    /// <summary>
    /// 全部 17 项 L1 锁定专有名词（sync17.1 补齐第 17 词：良酝署 / 官酒库）
    /// </summary>
    public static readonly string[] LockedTerms = new string[]
    {
        "赤锈问剑", "赤锈", "黑炭", "净水", "镇岁剑", "断剑道",
        "歇炭栈", "余烬种", "残年", "巨剑残片", "长生铜壳", "心火过旺",
        "熄炉营地", "炉压", "过热", "剑心洞察", "良酝署 / 官酒库"
    };

    public static readonly Dictionary<string, string> LockedStageNames = new Dictionary<string, string>
    {
        { HUB_ID, "歇炭栈" },
        { STG_01, "焦煤关" },
        { STG_02, "铜雾关" },
        { STG_03, "断云关" },
        { STG_04, "天剑之下" }
    };

    /// <summary>
    /// 2 双主角 + 12 普通敌人 + 13 Boss（全游 25 敌 100% 锁名无空位）
    /// </summary>
    public static readonly Dictionary<string, string> LockedRoleNames = new Dictionary<string, string>
    {
        { MC_MALE, "拾铁的" },
        { MC_FEMALE, "拾铁的" },
        { "EN-01A", "提笼炭卒" },
        { "EN-01B", "铁锅炉卫" },
        { "EN-01C", "灰巾刀头" },
        { "EN-01D", "烟鼠" },
        { "EN-02A", "通管工" },
        { "EN-02B", "镇钟甲" },
        { "EN-02C", "试剑偶" },
        { "EN-02D", "雾影" },
        { "EN-03A", "戍关卒" },
        { "EN-03B", "玄铁卫" },
        { "EN-03C", "旧朝剑侍" },
        { "EN-03D", "暗哨" },
        { BS_01A, "炉首 · 庞三" },
        { BS_01B, "背窑老鬼" },
        { BS_01C, "监窑 · 炭娘" },
        { BS_02A, "沈匠 与 铜妻" },
        { BS_02B, "裂面炉傀" },
        { BS_02C, "司钟 · 铜祝" },
        { BS_03A, "秦老将" },
        { BS_03B, "铜骨骑将" },
        { BS_03C, "断臂残侍" },
        { BS_FINAL, "初代守剑 · 周铁" },
        { BS_EX01, "伟肚" },
        { BS_EX02, "盈杯" },
        { BS_EX03, "铁载" }
    };

    /// <summary>
    /// 全部 6 名 L1 锁定 NPC（据点 3 人 + 局内 3 人）
    /// </summary>
    public static readonly Dictionary<string, string> LockedNpcNames = new Dictionary<string, string>
    {
        { NPC_BLACKSMITH, "周铁头" },
        { NPC_JIANGPO, "姜婆" },
        { NPC_ATAN, "阿炭" },
        { NPC_XIAOYU, "笑语" },
        { NPC_LAOMEI, "牢煤" },
        { NPC_JIARUI, "葭瑞" }
    };

    public static readonly string[] CrossStageGuestBossIds = new string[]
    {
        BS_EX01, BS_EX02, BS_EX03
    };

    public static bool IsCrossStageGuestBossId(string id)
    {
        return id == BS_EX01 || id == BS_EX02 || id == BS_EX03;
    }

    public static bool IsLockedBossId(string id)
    {
        return id == BS_01A || id == BS_01B || id == BS_01C ||
               id == BS_02A || id == BS_02B || id == BS_02C ||
               id == BS_03A || id == BS_03B || id == BS_03C ||
               id == BS_FINAL || IsCrossStageGuestBossId(id);
    }
}

/// <summary>
/// 统一战斗数值计算层：消除 PlayerProfile / BattleEntity / OpponentInfoPanelUI 多处公式分叉，
/// 并接入 CombatMathConfig 单乘区力量曲线与双道资源加成。
/// </summary>
public static class CombatMath
{
    public static CombatMathConfig ActiveConfig
    {
        get
        {
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.combatMathConfig != null)
                    return GameManager.Instance.combatMathConfig;
                if (GameManager.Instance.contentRegistry != null && GameManager.Instance.contentRegistry.combatMathConfig != null)
                    return GameManager.Instance.contentRegistry.combatMathConfig;
            }
            return CombatMathConfig.RuntimeDefault;
        }
    }

    public static int CalculateMaxLoad(int finalEndurance)
    {
        var cfg = ActiveConfig;
        return cfg.baseMaxLoad + finalEndurance * cfg.loadPerEndurance;
    }

    public static GlobalBattleRules.LoadWeightState EvaluateLoadState(int currentLoad, int maxLoad)
    {
        var cfg = ActiveConfig;
        float ratio = maxLoad > 0 ? (float)currentLoad / maxLoad : 0f;
        if (ratio < cfg.loadLightRatioMax) return GlobalBattleRules.LoadWeightState.Light;
        if (ratio <= cfg.loadMediumRatioMax) return GlobalBattleRules.LoadWeightState.Medium;
        if (ratio <= cfg.loadHeavyRatioMax) return GlobalBattleRules.LoadWeightState.Heavy;
        return GlobalBattleRules.LoadWeightState.Extreme;
    }

    /// <summary>
    /// 统一四维与最大生命/体力汇总（静态属性不因护甲归零而中途突变，符合 GDD 3.5）。
    /// </summary>
    public static int CalculateRoleFinalVitality(RoleData role)
    {
        if (role == null) return 0;
        int total = role.vitality;
        AccumulateStaticEquipBonus(role.equippedWeapon, role.equippedArmor, role.equippedValve, role.equippedAccessories,
            e => total += e.bonusVitality);
        return total;
    }

    public static int CalculateRoleFinalEndurance(RoleData role)
    {
        if (role == null) return 0;
        int total = role.endurance;
        AccumulateStaticEquipBonus(role.equippedWeapon, role.equippedArmor, role.equippedValve, role.equippedAccessories,
            e => total += e.bonusEndurance);
        return total;
    }

    public static int CalculateRoleFinalStrength(RoleData role)
    {
        if (role == null) return 0;
        int total = role.strength;
        AccumulateStaticEquipBonus(role.equippedWeapon, role.equippedArmor, role.equippedValve, role.equippedAccessories,
            e => total += e.bonusStrength);
        return total;
    }

    public static int CalculateRoleFinalMentality(RoleData role)
    {
        if (role == null) return 0;
        int total = role.mentality;
        AccumulateStaticEquipBonus(role.equippedWeapon, role.equippedArmor, role.equippedValve, role.equippedAccessories,
            e => total += e.bonusMentality);
        return total;
    }

    public static int CalculateRoleMaxLife(RoleData role)
    {
        if (role == null) return 10;
        var cfg = ActiveConfig;
        int total = role.maxBasicLife + CalculateRoleFinalVitality(role) * cfg.hpPerVitality;
        AccumulateStaticEquipBonus(role.equippedWeapon, role.equippedArmor, role.equippedValve, role.equippedAccessories,
            e => total += e.bonusLife);
        return Mathf.Max(1, total);
    }

    public static int CalculateRoleMaxStamina(RoleData role)
    {
        if (role == null) return 5;
        var cfg = ActiveConfig;
        int div = Mathf.Max(1, cfg.endurancePerMaxStamina);
        int total = role.maxStamina + (CalculateRoleFinalEndurance(role) / div);
        AccumulateStaticEquipBonus(role.equippedWeapon, role.equippedArmor, role.equippedValve, role.equippedAccessories,
            e => total += e.bonusStamina);
        return Mathf.Max(1, total);
    }

    public static void AccumulateStaticEquipBonus(
        EquipmentData weapon, EquipmentData armor, EquipmentData valve, List<EquipmentData> accessories,
        Action<EquipmentData> visitor)
    {
        if (weapon != null) visitor(weapon);
        if (armor != null) visitor(armor);
        if (valve != null) visitor(valve);
        if (accessories != null)
        {
            for (int i = 0; i < accessories.Count; i++)
            {
                if (accessories[i] != null) visitor(accessories[i]);
            }
        }
    }

    /// <summary>
    /// 计算力量伤害倍率：开启单乘区软衰减后彻底消除旧版力量二次方膨胀。
    /// </summary>
    public static float CalculateStrengthDamageMultiplier(int finalStrength)
    {
        var cfg = ActiveConfig;
        int str = Mathf.Max(0, finalStrength);
        if (cfg.useSingleStrengthCurve)
        {
            float denom = 1f + str * Mathf.Max(0f, cfg.strengthSoftCapFactor);
            return 1f + (str * cfg.strengthDamageScalePerPoint) / denom;
        }
        return 1f + 0.03f * str;
    }

    public static int CalculateStrengthFlatBonus(int finalStrength)
    {
        var cfg = ActiveConfig;
        if (cfg.useSingleStrengthCurve) return 0; // 单乘区模式不再叠加固定值乘区
        return Mathf.FloorToInt(Mathf.Max(0, finalStrength) / Mathf.Max(1f, cfg.strengthFlatDivisor));
    }

    /// <summary>
    /// P0-3(c): ExposedFlaw（破绽暴露）统一易伤倍率（对齐 T1 84,000 场仿真模型 = 1.25x）。
    /// </summary>
    public const float ExposedFlawVulnerabilityMultiplier = 1.25f;

    /// <summary>
    /// 计算双道伤害总倍率（心火炽盛/过旺 + 炽汽共鸣）。
    /// </summary>
    public static float CalculateDualPathDamageMultiplier(BattleEntity attacker)
    {
        if (attacker == null || !attacker.isPlayer) return 1f;
        var cfg = ActiveConfig;
        float mult = 1f;
        if (attacker.heartFire >= cfg.heartFireOverloadThreshold)
            mult += cfg.heartFireOverloadDmgPct;
        else if (attacker.heartFire >= cfg.heartFireBlazingThreshold)
            mult += cfg.heartFireBlazingDmgPct;

        if (attacker.IsBlazeSteamActive())
            mult += cfg.blazeSteamDmgPct;

        return mult;
    }

    /// <summary>
    /// P0-3(a): 力量与双道乘区合入单一加法池：1 + (strengthMult - 1) + (dualPathMult - 1)。
    /// </summary>
    public static float CalculateAdditivePowerMultiplier(int finalStrength, BattleEntity attacker)
    {
        float strengthMult = CalculateStrengthDamageMultiplier(finalStrength);
        float dualPathMult = CalculateDualPathDamageMultiplier(attacker);
        return 1f + (strengthMult - 1f) + (dualPathMult - 1f);
    }

    /// <summary>
    /// 2A 敌方状态对称修正：计算敌方当前状态对其明牌意图伤害的百分比倍率。
    /// </summary>
    public static float CalculateEnemyStatusIntentDamageMultiplier(BattleEntity enemy, StatusDatabase statusDb)
    {
        if (enemy == null || enemy.activeStatuses == null || enemy.activeStatuses.Count == 0) return 1f;
        float mod = 1f;
        foreach (var kvp in enemy.activeStatuses)
        {
            StatusData sd = statusDb != null ? statusDb.GetStatus(kvp.Key) : null;
            if (sd != null && !Mathf.Approximately(sd.enemyIntentDamagePctMod, 0f))
            {
                mod += sd.enemyIntentDamagePctMod;
                continue;
            }
            // 默认对称兜底（表未填时依然生效）
            switch (kvp.Key)
            {
                case StatusType.Dizzy: mod -= 0.35f; break;
                case StatusType.Tension: mod -= 0.15f; break;
                case StatusType.Smoked: mod -= 0.15f; break;
                case StatusType.Frozen: mod -= 0.10f; break;
                case StatusType.ExposedFlaw: mod -= 0.10f; break;
            }
        }
        return Mathf.Clamp(mod, 0.25f, 2.0f);
    }

    /// <summary>
    /// 2A 敌方状态对我方防守截招「完美区」的加宽加成。
    /// </summary>
    public static float CalculateEnemyStatusInterceptWidthBonus(BattleEntity enemy, StatusDatabase statusDb)
    {
        if (enemy == null || enemy.activeStatuses == null || enemy.activeStatuses.Count == 0) return 0f;
        float bonus = 0f;
        foreach (var kvp in enemy.activeStatuses)
        {
            StatusData sd = statusDb != null ? statusDb.GetStatus(kvp.Key) : null;
            if (sd != null && !Mathf.Approximately(sd.playerInterceptWidthBonus, 0f))
            {
                bonus += sd.playerInterceptWidthBonus;
                continue;
            }
            switch (kvp.Key)
            {
                case StatusType.Tension: bonus += 8f; break;
                case StatusType.Smoked: bonus += 10f; break;
                case StatusType.Frozen: bonus += 6f; break;
                case StatusType.ExposedFlaw: bonus += 8f; break;
            }
        }
        return bonus;
    }

    public static float CalculateInterceptWindowDuration(BattleEntity player, bool isBossUltimate)
    {
        var cfg = ActiveConfig;
        float baseWin = isBossUltimate ? cfg.bossUltInterceptWindow : cfg.defaultInterceptWindow;
        if (player == null) return baseWin;
        float menBonus = Mathf.Min(cfg.maxInterceptWindowBonus, player.GetFinalMentality() * cfg.interceptMentalityBonusPerPoint);
        float total = baseWin + menBonus;
        if (player.activeStatuses.ContainsKey(StatusType.Impatient) && !player.isHyperSenseActiveThisTurn)
            total *= 0.7f;
        return Mathf.Max(0.8f, total);
    }
}
