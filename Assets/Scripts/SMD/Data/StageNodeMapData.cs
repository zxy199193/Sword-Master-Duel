using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 1A 单关 6 步节点与营地/行商/Boss池配置（对应 stages.json）
/// </summary>
[CreateAssetMenu(fileName = "STG-01", menuName = "SwordMaster/M1/Stage Node Map Data")]
public class StageNodeMapData : ScriptableObject
{
    [Header("关卡锁定标识 (L1)")]
    public string stageId = "STG-01";
    public string stageName = "焦煤关";
    [Range(1, 4)] public int stageOrder = 1;
    public bool isFinalStage = false;

    [Header("关卡实机可读性表现配置 (M6-v1.19)")]
    [Tooltip("是否在背景与角色间开启轻度暖灰雾带：STG-01 为 true，STG-02 背雾够亮为 false（仅留脚底接触影）")]
    public bool enableStageMist = true;

    [Header("6 步节点配置")]
    public List<StageStepConfig> steps = new List<StageStepConfig>();

    [Header("关底 Boss 池与跨关乱入池")]
    [Tooltip("首达保底核心 Boss ID（如 STG-01=BS-01A, STG-02=BS-02A, STG-03=BS-03A, STG-04=BS-FINAL）")]
    public string guaranteedFirstBossId = "BS-01A";
    public List<string> bossPoolIds = new List<string>();
    [Tooltip("「哈得三友」跨关随机乱入候选池（留空时自动取 BS-EX01 / BS-EX02 / BS-EX03）")]
    public List<string> guestBossPoolIds = new List<string>();

    [Header("第 5 步：熄炉营地参数")]
    [Range(0.1f, 1f)] public float campfireHealPct = 0.35f;
    public int campfireUpgradeCoalCost = 35;
    [Range(0.1f, 1f)] public float campfireWaterHealPct = 0.50f;
    public StatusType campfireWaterBuffStatus = StatusType.Focus;
    public List<K1SacrificeOption> k1SacrificeOptions = new List<K1SacrificeOption>();

    [Header("第 4B 步：断剑道行商池")]
    public List<string> shopSkillPoolIds = new List<string>();
    public List<string> shopEquipPoolIds = new List<string>();
    public List<string> shopItemPoolIds = new List<string>();

    public StageStepConfig GetStep(int zeroBasedIndex)
    {
        if (steps == null || zeroBasedIndex < 0 || zeroBasedIndex >= steps.Count) return null;
        return steps[zeroBasedIndex];
    }
}
