using System.Collections.Generic;
using UnityEngine;
using System;

public enum RoleArchetype
{
    Player = 0,
    Soldier = 1,
    Knight = 2,
    Swordsman = 3,
    Assassin = 4,
    Boss = 5,
    FinalBoss = 6,
    GuestBoss = 7 // 跨关乱入彩蛋 Boss（哈得三友：BS-EX01/02/03）
}

[Serializable]
public class SkillSlot
{
    public SkillData skillData;

    [Tooltip("该角色装配此招式的等级 (道具固定填1)")]
    [Range(1, 3)] public int level = 1;

    [Tooltip("持有数量 (仅道具/消耗品有效)")]
    public int quantity = 1;

    [HideInInspector] public SkillSlot sourceSlot; // 引用原始存档位，用于同步消耗
}

[CreateAssetMenu(fileName = "NewRole", menuName = "SwordMaster/Role Data")]
public class RoleData : ScriptableObject
{
    [Header("稳定主键与 L1 归属 (M1)")]
    public string id;
    public string stageId = "STG-01";
    public RoleArchetype archetype = RoleArchetype.Soldier;

    [Header("角色信息")]
    public string roleName;
    [TextArea] public string roleDescription;
    public Sprite roleModel;

    [Header("视觉与动画")]
    public RuntimeAnimatorController animatorController;

    [Header("基础属性")]
    public int maxBasicLife = 10;
    public int maxStamina = 5;
    public int vitality = 0;
    public int endurance = 0;
    public int strength = 0;
    public int mentality = 0;
    
    [Tooltip("每回合自动恢复体力")]
    public int staminaRecoverPerTurn = 2;

    [Header("敌方专属装备配置 (NPC有效)")]
    public EquipmentData equippedWeapon;
    public EquipmentData equippedArmor;
    public EquipmentData equippedValve;
    public List<EquipmentData> equippedAccessories = new List<EquipmentData>();

    [Header("AI 精准度偏差")]
    [Tooltip("AI QTE 反应时间宽容度 (秒)。值越小AI越精准(0即完美)，值越大容易偏离中心。")]
    public float aiReactionTolerance = 0.2f;

    [Tooltip("AI 打击条最多回弹次数 (0~N)。填 X 则随机回弹 0~X 次后出手，0 次表示不回弹直接出手。")]
    [Range(0, 10)] public int aiMaxBounces = 3;

    [Header("敌方战斗携带配置 (NPC专用)")]
    [Tooltip("NPC在战斗中装配的技能/道具与对应阶段权重")]
    public List<NPCActionConfig> npcSkills = new List<NPCActionConfig>();

    [Tooltip("4个阶段释放副技能的概率：100~75%, 75~50%, 50~25%, 25~0%。填 -1 代表继承上一阶段概率")]
    public float[] subSkillProbabilities = new float[4] { 0.5f, -1f, -1f, -1f };

    [Header("关卡与奖励设定")]
    [Tooltip("敌人强度等级(1~5)，对应 EnemyDifficultyDatabase 中的分级池，填完后记得将该敌人加入数据库对应等级")]
    [Range(1, 5)] public int difficultyLevel = 1;

    [Tooltip("是否为关底 Boss（开启后强制禁止撤退、切换 Boss BGM 与触发蓄力 VFX）")]
    public bool isBoss;
    [Tooltip("是否为唯一终局 Boss (BS-FINAL)")]
    public bool isFinalBoss;
    [Tooltip("是否为跨关随机乱入彩蛋 Boss（哈得三友：BS-EX01/02/03，按关序 1/2/3 动态缩放）")]
    public bool isCrossStageGuestBoss;
    [Tooltip("是否拥有战前问心环节 (BS-02A / BS-03A)")]
    public bool hasInquiry;

    [Header("Boss 视觉余量与 3 独立蓄力 VFX 挂点槽 (M6-v1.19)")]
    [Tooltip("受击/后仰整体偏移余量（1x 像素；如 BS-01A 需填 (-7, 0) 左移 6~8px 避免右侧出屏）")]
    public Vector2 hitShiftAllowance = Vector2.zero;
    [Tooltip("3 处独立蓄力 VFX 挂点槽名（如 BS-01A: mask_crack_vfx / chest_furnace_vfx / back_kiln_vfx）")]
    public string[] chargeVfxSlotNames = new string[3] { "mask_crack_vfx", "chest_furnace_vfx", "back_kiln_vfx" };

    [Header("Boss 蓄力与问心削弱参数 (M1)")]
    public int bossChargeCycleTurns = 3;
    public string bossUltimateSkillId;
    [Tooltip("破除 Boss 护甲耐久时是否打断其蓄力并挂【破绽暴露】")]
    public bool bossShieldBreakInterruptsCharge = true;
    [Range(0f, 1f)] public float inquiryWeakenedArmorPct = 0f;
    public bool inquiryDisablesRepair = false;
    public float inquiryInterceptBonusWidth = 0f;

    [Header("Boss 3回合固定脚本参数 (P1-Batch2)")]
    public bool useFixedBossPattern = false;
    public int bossChargeTriggersAfterCount = 1;
    public int bossRepairArmorThreshold = 14;
    public string bossChargeSkillId = "";
    public string bossRepairSkillId = "";
    public string bossPrimaryAttackSkillId = "";
    public string bossPhase2AttackSkillId = "";
    
    [Tooltip("击败该敌人可获得的黑炭(旧金币) / 净水 / 经验奖励")]
    public int goldReward = 50;
    public int waterReward = 0;
    public int expReward = 50;

    public string GetStableId() => string.IsNullOrEmpty(id) ? name : id;

    public bool IsAnyBoss => isBoss || isFinalBoss || isCrossStageGuestBoss ||
                             archetype == RoleArchetype.Boss || archetype == RoleArchetype.FinalBoss || archetype == RoleArchetype.GuestBoss;

    // ==========================================
    // 编辑器自动化：强制锁定数组长度并填充默认值
    // ==========================================
    private void OnValidate()
    {
        if (subSkillProbabilities == null || subSkillProbabilities.Length != 4)
        {
            float[] newArr = new float[4] { 0.5f, -1f, -1f, -1f };
            if (subSkillProbabilities != null)
            {
                for (int i = 0; i < Mathf.Min(subSkillProbabilities.Length, 4); i++)
                    newArr[i] = subSkillProbabilities[i];
            }
            subSkillProbabilities = newArr;
        }

        if (npcSkills != null)
        {
            foreach (var config in npcSkills)
            {
                if (config == null) continue;
                if (config.phaseWeights == null || config.phaseWeights.Length != 4)
                {
                    int[] newWeights = new int[4] { 10, -1, -1, -1 };
                    if (config.phaseWeights != null)
                    {
                        for (int i = 0; i < Mathf.Min(config.phaseWeights.Length, 4); i++)
                            newWeights[i] = config.phaseWeights[i];
                    }
                    config.phaseWeights = newWeights;
                }
            }
        }
    }
}
