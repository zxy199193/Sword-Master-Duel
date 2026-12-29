#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;

namespace SMD.EditorTools
{
    // ==========================================
    // JSON DTO 包装结构（纯 Unity JsonUtility 兼容，零第三方依赖）
    // 严格对应 D:\SMD\docs\tech\DataSchema_M1.md
    // ==========================================

    [Serializable]
    public class CombatMathConfigDTO
    {
        public int hpPerVitality = 6;
        public int vitalityPerHpRecover = 4;
        public int endurancePerMaxStamina = 4;
        public int endurancePerStaminaRecover = 8;
        public int endurancePerDefendBonus = 4;
        public int baseMaxLoad = 10;
        public int loadPerEndurance = 3;

        public bool useFixedTurnResetStamina = true;
        public int fixedTurnResetBaseStamina = 4;
        public int fixedTurnResetMaxOverflowStamina = 6;

        public bool useSingleStrengthCurve = true;
        public float strengthFlatDivisor = 4f;
        public float strengthDamageScalePerPoint = 0.04f;
        public float strengthSoftCapFactor = 0.02f;

        public float[] hitMultipliers = new float[7] { 0.5f, 1.0f, 1.25f, 1.5f, 1.85f, 2.25f, 3.0f };
        public float globalHitBarBaseSpeed = 95f;
        public float globalHitBarBaseSlowdown = 110f;
        public float mentalitySpeedReductionPerPoint = 0.025f;
        public float minSpeedMultiplier = 0.35f;

        public float loadLightRatioMax = 0.30f;
        public float loadMediumRatioMax = 1.00f;
        public float loadHeavyRatioMax = 1.50f;
        public float[] loadSlowdownMultipliers = new float[4] { 1.3f, 1.0f, 0.7f, 0.4f };
        public int[] loadStaminaCostMods = new int[4] { -1, 0, 1, 2 };

        public float impatientAttackTimeLimit = 3.5f;
        public float defaultInterceptWindow = 1.6f;
        public float bossUltInterceptWindow = 1.8f;
        public float interceptMentalityBonusPerPoint = 0.02f;
        public float maxInterceptWindowBonus = 0.4f;
        public float perfectInterceptDamageMultiplier = 0f;
        public float steadyGuardExtraMitigationRatio = 0.5f;
        public int perfectInterceptStaminaGain = 1;
        public int perfectInterceptHeartFireGain = 15;
        public int perfectInterceptFurnaceGain = 15;
        public float defaultInterceptSteadyWidth = 36f;
        public float defaultInterceptPerfectWidth = 14f;

        public int hyperSenseBaseLimit = 2;
        public int hyperSenseMentalityDivisor = 8;
        public float hyperSenseSpeedMultiplier = 0.60f;
        public float hyperSenseWidthBonus = 8f;
        public int hyperSenseFlawSectionLevel = 4;
        public float hyperSenseFlawSectionWidth = 12f;

        public int heartFireMax = 100;
        public int heartFireBlazingThreshold = 40;
        public int heartFireOverloadThreshold = 80;
        public float heartFireBlazingDmgPct = 0.15f;
        public float heartFireBlazingHighSecWidth = 3f;
        public float heartFireOverloadDmgPct = 0.35f;
        public float heartFireOverloadSpeedPenalty = 25f;
        public int heartFireOverloadSelfHpDmg = 3;
        public float heartFireOverloadTakenDmgPct = 0.20f;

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

        public int qiToFurnaceMinHeartFire = 40;
        public int qiToFurnaceHeartFireCost = 20;
        public int qiToFurnacePressureGain = 25;
        public int ventSteamHeartFireReduce = 25;
        public int blazeSteamMinHeartFire = 50;
        public int blazeSteamMinPressure = 50;
        public float blazeSteamDmgPct = 0.20f;

        public int waterBattleHealHp = 8;
        public int waterBattleHeartFireReduce = 35;
        public int waterBattlePressureReduce = 35;
        public float coalRetainOnDeathBaseRate = 0.30f;
        public float coalRetainOnClearRate = 0.80f;
        public float waterRetainOnDeathRate = 1.00f;
        public float blacksmithDailyAwayChance = 0.16f;

        // M6-v1.19 哈得三友跨关乱入与关序缩放
        public float defaultBountyGuestIntrusionChance = 0.25f;
        public float defaultEventGuestIntrusionChance = 0.0f;
        public float[] guestBossHpScaleByStage = new float[3] { 1.0f, 1.45f, 1.95f };
        public float[] guestBossArmorScaleByStage = new float[3] { 1.0f, 1.40f, 1.85f };
        public float[] guestBossDamageScaleByStage = new float[3] { 1.0f, 1.25f, 1.55f };
        public float[] guestBossRewardScaleByStage = new float[3] { 1.0f, 1.35f, 1.75f };

        // P1-Batch3 周铁头反连走 & 步 3 进阶恶战缩放 (#19/#20)
        public int blacksmithGuaranteedPresentVisits = 2;
        public bool blacksmithPreventConsecutiveAway = true;
        public float eliteCombatHpScale = 1.15f;
        public float eliteCombatArmorScale = 1.15f;
        public float eliteCombatDamageScale = 1.10f;
    }

    [Serializable] public class StatusTableDTO { public List<StatusRowDTO> items = new List<StatusRowDTO>(); }

    [Serializable]
    public class StatusRowDTO
    {
        public string id;
        public string statusType;
        public string statusName;
        public bool isNegative;
        public float enemyIntentDamagePctMod;
        public float playerInterceptWidthBonus;
        public int turnStartHpDelta;
        public int turnEndArmorDelta;
        public string description;
    }

    [Serializable] public class SkillTableDTO { public List<SkillRowDTO> items = new List<SkillRowDTO>(); }

    [Serializable]
    public class HitSectionDTO
    {
        public string level = "Level1";
        public float axisPosition = 50f;
        public float width = 30f;
    }

    [Serializable]
    public class SkillEffectDTO
    {
        public string type;
        public string statusType;
        public string sectionLevel;
        public string attributeType;
        public int intValue;
        public int intValue2;
        public float floatValue;
        public bool boolValue;
        public bool boolValue2;
        public int[] intValues;
        public int[] intValues2;
        public float[] floatValues;
        public string[] statusTypes;
    }

    [Serializable]
    public class SkillRowDTO
    {
        public string id;
        public string skillName;
        public string description;
        public string skillType = "Attack";
        public string skillPath = "Basic";
        public string animationTriggerName = "Attack";
        public bool isConsumable;
        public bool isFreeUtility;
        public bool endsPlayerTurn;
        public bool triggersInterceptOnDefend;
        public bool isSteamVentSkill;
        public bool consumesBlazeSteam;
        public bool enablesArmDiff;
        public int price = 40;
        public int coalBoostCost = 0;
        public int[] staminaCosts = new int[3];
        public float[] basicDamages = new float[3];
        public float[] basicDefends = new float[3];
        public float[] hitAmends = new float[3];
        public int[] heartFireDeltas = new int[3];
        public int[] furnacePressureDeltas = new int[3];
        public float[] interceptSteadyWidths = new float[3];
        public float[] interceptPerfectWidths = new float[3];
        public int hitTimes = 1;
        public float hitBarActionTime = 0f;
        public List<HitSectionDTO> hitBarSections = new List<HitSectionDTO>();
        public List<SkillEffectDTO> effects = new List<SkillEffectDTO>();
    }

    [Serializable] public class EquipmentTableDTO { public List<EquipmentRowDTO> items = new List<EquipmentRowDTO>(); }

    [Serializable]
    public class EquipEffectDTO
    {
        public string type;
        public string triggerTiming = "OnBattleStart";
        public string statusType;
        public string skillType;
        public string sectionLevel;
        public string sectionLevelMin;
        public string sectionLevelMax;
        public int intValue;
        public int intValue2;
        public float floatValue;
        public float floatValue2;
        public bool boolValue;
    }

    [Serializable]
    public class EquipmentRowDTO
    {
        public string id;
        public string equipName;
        public string description;
        public string equipType = "Weapon";
        public string quality = "Common";
        public string pathTag = "Basic";
        public bool enablesArmDiff;
        public int weight = 5;
        public int price = 50;
        public int bonusLife;
        public int bonusStamina;
        public int bonusVitality;
        public int bonusEndurance;
        public int bonusStrength;
        public int bonusMentality;
        public float atkFactor = 1.0f;
        public int durability;
        public int maxFurnacePressureBonus;
        public float slowdownBonusMultiplier;
        public int qiToFurnaceBonus;
        public List<EquipEffectDTO> effects = new List<EquipEffectDTO>();
    }

    [Serializable] public class RoleTableDTO { public List<RoleRowDTO> items = new List<RoleRowDTO>(); }

    [Serializable]
    public class NPCSkillDTO
    {
        public string skillId;
        public int level = 1;
        public int quantity = 0;
        public int[] phaseWeights = new int[4] { 10, -1, -1, -1 };
        public string intentType = "None";
        public bool isBossUltimate = false;
    }

    [Serializable]
    public class RoleRowDTO
    {
        public string id;
        public string roleName;
        public string roleDescription;
        public string stageId = "STG-01";
        public string archetype = "Soldier";
        public bool isBoss;
        public bool isFinalBoss;
        public bool isCrossStageGuestBoss;
        public bool hasInquiry;
        public float hitShiftAllowanceX;
        public float hitShiftAllowanceY;
        public string[] chargeVfxSlotNames = new string[3] { "mask_crack_vfx", "chest_furnace_vfx", "back_kiln_vfx" };
        public int maxBasicLife = 40;
        public int maxStamina = 5;
        public int vitality;
        public int endurance;
        public int strength;
        public int mentality;
        public int staminaRecoverPerTurn = 2;
        public string equippedWeaponId;
        public string equippedArmorId;
        public string equippedValveId;
        public List<string> equippedAccessoryIds = new List<string>();
        public float aiReactionTolerance = 0.2f;
        public int aiMaxBounces = 2;
        public int difficultyLevel = 1;
        public int coalReward = 30;
        public int waterReward = 0;
        public int expReward = 20;
        public int bossChargeCycleTurns = 3;
        public string bossUltimateSkillId;
        public bool bossShieldBreakInterruptsCharge = true;
        public float inquiryWeakenedArmorPct;
        public bool inquiryDisablesRepair;
        public float inquiryInterceptBonusWidth;
        // P1-Batch2 Boss 3回合固定脚本参数
        public bool useFixedBossPattern = false;
        public int bossChargeTriggersAfterCount = 1;
        public int bossRepairArmorThreshold = 14;
        public string bossChargeSkillId = "";
        public string bossRepairSkillId = "";
        public string bossPrimaryAttackSkillId = "";
        public string bossPhase2AttackSkillId = "";
        public float[] subSkillProbabilities = new float[4] { 0.3f, -1f, -1f, -1f };
        public List<NPCSkillDTO> npcSkills = new List<NPCSkillDTO>();
    }

    [Serializable] public class StageTableDTO { public List<StageRowDTO> items = new List<StageRowDTO>(); }

    [Serializable]
    public class K1SacrificeOptionDTO
    {
        public string sacrificeType = "MaxHpPercent";
        public int value = 18;
        public string label;
    }

    [Serializable]
    public class StageStepDTO
    {
        public int stepIndex = 1;
        public bool isBranching;
        public string nodeTypeA = "NormalCombat";
        public string nodeTypeB = "Event";
        public List<string> enemyPoolIdsA = new List<string>();
        public List<string> enemyPoolIdsB = new List<string>();
        public List<string> eventPoolIdsB = new List<string>();
        public float guestIntrusionChanceOverride = -1f;
        public int rewardCoalMin = 20;
        public int rewardCoalMax = 30;
        public int rewardWater = 0;
    }

    [Serializable]
    public class StageRowDTO
    {
        public string stageId;
        public string stageName;
        public int stageOrder = 1;
        public bool isFinalStage;
        public bool enableStageMist = true;
        public string guaranteedFirstBossId;
        public List<string> bossPoolIds = new List<string>();
        public List<string> guestBossPoolIds = new List<string>();
        public float campfireHealPct = 0.35f;
        public int campfireUpgradeCoalCost = 35;
        public float campfireWaterHealPct = 0.50f;
        public string campfireWaterBuffStatus = "Focus";
        public List<K1SacrificeOptionDTO> k1SacrificeOptions = new List<K1SacrificeOptionDTO>();
        public List<string> shopSkillPoolIds = new List<string>();
        public List<string> shopEquipPoolIds = new List<string>();
        public List<string> shopItemPoolIds = new List<string>();
        public List<StageStepDTO> steps = new List<StageStepDTO>();
    }

    [Serializable] public class HubUpgradeTableDTO { public List<HubUpgradeRowDTO> items = new List<HubUpgradeRowDTO>(); }

    [Serializable]
    public class HubUpgradeRowDTO
    {
        public string id;
        public string npcId = "NPC-01";
        public string upgradeName;
        public string description;
        public string currencyType = "BlackCoal";
        public int maxLevel = 3;
        public int[] costsPerLevel;
        public string effectType = "BonusMaxHp";
        public float[] valuesPerLevel;
        public string unlockAssetId;
        public string prerequisiteUpgradeId;
    }

    [Serializable]
    public class EventsAndDialoguesTableDTO
    {
        public List<EncounterEventDTO> events = new List<EncounterEventDTO>();
        public List<DialogueSequenceDTO> dialogues = new List<DialogueSequenceDTO>();
    }

    [Serializable]
    public class DialogueLineDTO
    {
        public string speakerId;
        public string speakerName;
        public string text;
    }

    [Serializable]
    public class DialogueChoiceDTO
    {
        public string choiceText;
        public string requiredClueId;
        public bool isInquirySuccess;
        public string grantClueId;
        public int coalDelta;
        public int waterDelta;
        public int hpDelta;
        public int mentalityDelta;
        public bool grantNextBattleFocus;
        public int fallbackWaterCost;
        public bool fallbackRareRelicIfValveEquipped;
        public string rewardAssetId;
        public string resultLine;
    }

    [Serializable]
    public class DialogueSequenceDTO
    {
        public string id;
        public string speakerNpcOrRoleId;
        public string triggerContext = "PreBossInquiry";
        public string requiredClueId;
        public List<DialogueLineDTO> lines = new List<DialogueLineDTO>();
        public List<DialogueChoiceDTO> choices = new List<DialogueChoiceDTO>();
    }

    [Serializable]
    public class EncounterEventDTO
    {
        public string id;
        public string eventTitle;
        public string eventDescription;
        public bool isEasterEggNpcEvent;
        public int eventWeight = 25;
        public List<DialogueChoiceDTO> choices = new List<DialogueChoiceDTO>();
    }

    // ==========================================
    // 轻量 RFC-4180 CSV 解析器（支持 UTF-8 BOM、引号内逗号与换行）
    // ==========================================
    public static class SMDCsvParser
    {
        public static List<Dictionary<string, string>> Parse(string csvText)
        {
            var result = new List<Dictionary<string, string>>();
            if (string.IsNullOrEmpty(csvText)) return result;
            if (csvText[0] == '\uFEFF') csvText = csvText.Substring(1);

            var rows = SplitRows(csvText);
            if (rows.Count < 2) return result;

            var headers = rows[0];
            for (int h = 0; h < headers.Count; h++) headers[h] = headers[h].Trim();

            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                bool allEmpty = true;
                for (int c = 0; c < row.Count; c++)
                {
                    if (!string.IsNullOrWhiteSpace(row[c])) { allEmpty = false; break; }
                }
                if (allEmpty) continue;

                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int c = 0; c < headers.Count; c++)
                {
                    if (string.IsNullOrEmpty(headers[c])) continue;
                    dict[headers[c]] = c < row.Count ? row[c].Trim() : "";
                }
                result.Add(dict);
            }
            return result;
        }

        private static List<List<string>> SplitRows(string text)
        {
            var rows = new List<List<string>>();
            var currentRow = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else field.Append(ch);
                }
                else
                {
                    if (ch == '"') inQuotes = true;
                    else if (ch == ',') { currentRow.Add(field.ToString()); field.Clear(); }
                    else if (ch == '\r') { }
                    else if (ch == '\n')
                    {
                        currentRow.Add(field.ToString());
                        field.Clear();
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else field.Append(ch);
                }
            }

            if (field.Length > 0 || currentRow.Count > 0)
            {
                currentRow.Add(field.ToString());
                rows.Add(currentRow);
            }
            return rows;
        }
    }
}
#endif
