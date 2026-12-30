using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M1 纯数据结构与枚举定义集合（非 ScriptableObject 辅助类型）。
/// 5 个 ScriptableObject 资产类已严格按 Unity 序列化规则独立拆分为同名文件：
/// StageNodeMapData.cs / HubUpgradeTreeData.cs / DialogueSequenceData.cs / EncounterEventData.cs / SMDContentRegistry.cs。
/// </summary>

/// <summary>
/// 1A 单关 6 步节点类型
/// </summary>
public enum StageNodeType
{
    NormalCombat = 0,
    EliteCombat = 1,
    BountyCombat = 2,
    Event = 3,
    Merchant = 4,
    Campfire = 5,
    BossCombat = 6,
    FinalBossCombat = 7
}

/// <summary>
/// K1 熄炉营地投火点种牺牲类型
/// </summary>
public enum K1SacrificeType
{
    MaxHpPercent = 0,
    DestroyRelicOrDowngradeSkill = 1,
    CoalAndHealForfeit = 2
}

[Serializable]
public class K1SacrificeOption
{
    public K1SacrificeType sacrificeType = K1SacrificeType.MaxHpPercent;
    public int value = 18;
    public string label = "灼骨点种：放弃营地休整，本局最大生命 -18%";
}

[Serializable]
public class StageStepConfig
{
    [Range(1, 6)] public int stepIndex = 1;
    public bool isBranching = false;
    public StageNodeType nodeTypeA = StageNodeType.NormalCombat;
    public StageNodeType nodeTypeB = StageNodeType.Event;
    public List<string> enemyPoolIdsA = new List<string>();
    public List<string> enemyPoolIdsB = new List<string>();
    public List<string> eventPoolIdsB = new List<string>();
    [Tooltip("可选：覆写本步触发「哈得三友」跨关乱入概率（< 0 使用 CombatMathConfig 默认值）")]
    public float guestIntrusionChanceOverride = -1f;
    public int rewardCoalMin = 20;
    public int rewardCoalMax = 30;
    public int rewardWater = 0;
}

public enum HubCurrencyType
{
    BlackCoal = 0,
    CleanWater = 1
}

public enum HubUpgradeEffectType
{
    BonusMaxHp = 0,
    BonusVitality = 1,
    BonusEndurance = 2,
    BonusStrength = 3,
    BonusMentality = 4,
    BonusHyperSense = 5,
    BonusWaterCapacity = 6,
    BonusWaterHeal = 7,
    BonusCoalRetainRate = 8,
    BonusInitArmorDurability = 9,
    UnlockPoolSkill = 10,
    UnlockPoolEquip = 11
}

[Serializable]
public class HubUpgradeNode
{
    public string id;
    [Tooltip("NPC-01 (周铁头/阿炭) 或 NPC-02 (姜婆)")]
    public string npcId = "NPC-01";
    public string upgradeName;
    [TextArea] public string description;
    public HubCurrencyType currencyType = HubCurrencyType.BlackCoal;
    public int maxLevel = 3;
    public int[] costsPerLevel = new int[3] { 40, 80, 140 };
    public HubUpgradeEffectType effectType = HubUpgradeEffectType.BonusMaxHp;
    public float[] valuesPerLevel = new float[3] { 10f, 10f, 15f };
    public string unlockAssetId;
    public string prerequisiteUpgradeId;

    public int GetCostForNextLevel(int currentLevel)
    {
        if (costsPerLevel == null || currentLevel < 0 || currentLevel >= costsPerLevel.Length) return 9999;
        return costsPerLevel[currentLevel];
    }

    public float GetTotalValueAtLevel(int currentLevel)
    {
        if (valuesPerLevel == null || currentLevel <= 0) return 0f;
        float sum = 0f;
        int count = Mathf.Min(currentLevel, valuesPerLevel.Length);
        for (int i = 0; i < count; i++) sum += valuesPerLevel[i];
        return sum;
    }
}

[Serializable]
public class DialogueLineEntry
{
    public string speakerId;
    public string speakerName;
    [TextArea] public string text;
    public Sprite portraitOverride;
}

[Serializable]
public class DialogueChoiceEntry
{
    public string choiceText;
    [Tooltip("需要解锁的跨轮回线索 ID；留空表示默认可选")]
    public string requiredClueId;
    [Tooltip("若为战前问心对话，勾选代表该选项触发问心成功削弱")]
    public bool isInquirySuccess;
    public string grantClueId;
    public int coalDelta;
    public int waterDelta;
    public int hpDelta;
    public int mentalityDelta = 0;
    public bool grantNextBattleFocus = false;
    public int fallbackWaterCost = 0;
    public bool fallbackRareRelicIfValveEquipped = false;
    public string rewardAssetId;
    [TextArea] public string resultLine;
    [NonSerialized] public SMDTooltipPayload runtimeTooltipPayload;
    [NonSerialized] public SMDButtonVisualState runtimeVisualState = SMDButtonVisualState.Available;
    [NonSerialized] public bool runtimeForceNonInteractable = false;
}

public enum DialogueTriggerContext
{
    PreBossInquiry = 0,
    HubNormalClearHint = 1,
    HubBlacksmithAway = 2,
    HubBlacksmithDeparted = 3,
    EventEncounter = 4,
    EndingChoice = 5
}
