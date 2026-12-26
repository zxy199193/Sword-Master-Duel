using UnityEngine;
using System.Collections.Generic;
using System.Linq;

#if UNITY_EDITOR
using UnityEditor;
using System;
#endif

[CreateAssetMenu(fileName = "NewSkill", menuName = "SwordMaster/Skill Data")]
public class SkillData : ScriptableObject
{
    [Header("稳定主键与双道定位 (M1)")]
    public string id;
    public SkillPath skillPath = SkillPath.Basic;
    [Tooltip("是否为不结束回合的免费/低耗辅助招式")]
    public bool isFreeUtility = false;
    [Tooltip("施放后是否自动结束玩家本回合（如架招/闪反姿态、终结技）")]
    public bool endsPlayerTurn = false;
    [Tooltip("防守/闪反招式是否在敌攻时触发 2A 防守截招打击条")]
    public bool triggersInterceptOnDefend = false;
    [Tooltip("是否为排汽散热技（自动触发【泄汽平心】混修联动）")]
    public bool isSteamVentSkill = false;
    [Tooltip("是否为炽汽共鸣终结技（双耗心火与炉压触发高倍破壳）")]
    public bool consumesBlazeSteam = false;
    [Tooltip("装备该招式是否触发 MC-01_arm_diff 护臂（Steam/Hybrid 自动生效）")]
    public bool enablesArmDiff = false;

    [Header("Basic Info")]
    public string skillName;
    [TextArea] public string description;
    public Sprite skillIcon;
    public SkillType skillType;
    public string animationTriggerName = "Attack";

    [Header("Combat Stats (代表1级、2级、3级)")]
    public int[] staminaCosts = new int[3];
    public float[] basicDamages = new float[3];
    public float[] basicDefends = new float[3];
    public float[] hitAmends = new float[3];

    [Header("双道资源与 2A 截招参数 (代表1级、2级、3级)")]
    [Tooltip("可选加炭增压黑炭消耗；触发【以气引炉】时自动豁免黑炭")]
    public int coalBoostCost = 0;
    public int[] heartFireDeltas = new int[3];
    public int[] furnacePressureDeltas = new int[3];
    public float[] interceptSteadyWidths = new float[3] { 36f, 40f, 44f };
    public float[] interceptPerfectWidths = new float[3] { 14f, 16f, 18f };

    [Header("Item Properties")]
    public bool isConsumable;
    public int price = 100;

    [Header("Hit Bar Settings")]
    public int hitTimes = 1;
    public HitBarConfig hitBarConfig;

    [Header("Skill Effects")]
    public GameObject castEffectPrefab;
    public AudioClip castSoundEffect;
    [SerializeReference] public List<SkillEffect> effects = new List<SkillEffect>();

    // ==========================================
    // Public Methods
    // ==========================================

    public string GetStableId() => string.IsNullOrEmpty(id) ? name : id;

    public bool TriggersSteamArmDiff()
    {
        return enablesArmDiff || skillPath == SkillPath.Steam || skillPath == SkillPath.Hybrid;
    }

    public int GetStaminaCost(int level)
    {
        if (staminaCosts == null || staminaCosts.Length == 0) return 0;
        if (skillType == SkillType.Item) return staminaCosts[0];
        int idx = Mathf.Clamp(level - 1, 0, staminaCosts.Length - 1);
        return staminaCosts[idx];
    }

    public float GetBasicDamage(int level)
    {
        if (skillType == SkillType.Item || basicDamages == null || basicDamages.Length == 0) return 0;
        int idx = Mathf.Clamp(level - 1, 0, basicDamages.Length - 1);
        return basicDamages[idx];
    }

    public float GetBasicDefend(int level)
    {
        if (skillType == SkillType.Item || basicDefends == null || basicDefends.Length == 0) return 0;
        int idx = Mathf.Clamp(level - 1, 0, basicDefends.Length - 1);
        return basicDefends[idx];
    }

    public float GetHitAmend(int level)
    {
        if (skillType == SkillType.Item || hitAmends == null || hitAmends.Length == 0) return 0;
        int idx = Mathf.Clamp(level - 1, 0, hitAmends.Length - 1);
        return hitAmends[idx];
    }

    public int GetHeartFireDelta(int level)
    {
        if (heartFireDeltas == null || heartFireDeltas.Length == 0) return 0;
        int idx = Mathf.Clamp(level - 1, 0, heartFireDeltas.Length - 1);
        return heartFireDeltas[idx];
    }

    public int GetFurnacePressureDelta(int level)
    {
        if (furnacePressureDeltas == null || furnacePressureDeltas.Length == 0) return 0;
        int idx = Mathf.Clamp(level - 1, 0, furnacePressureDeltas.Length - 1);
        return furnacePressureDeltas[idx];
    }

    public float GetInterceptSteadyWidth(int level)
    {
        if (interceptSteadyWidths == null || interceptSteadyWidths.Length == 0)
            return CombatMath.ActiveConfig.defaultInterceptSteadyWidth;
        int idx = Mathf.Clamp(level - 1, 0, interceptSteadyWidths.Length - 1);
        float w = interceptSteadyWidths[idx];
        return w > 0f ? w : CombatMath.ActiveConfig.defaultInterceptSteadyWidth;
    }

    public float GetInterceptPerfectWidth(int level)
    {
        if (interceptPerfectWidths == null || interceptPerfectWidths.Length == 0)
            return CombatMath.ActiveConfig.defaultInterceptPerfectWidth;
        int idx = Mathf.Clamp(level - 1, 0, interceptPerfectWidths.Length - 1);
        float w = interceptPerfectWidths[idx];
        return w > 0f ? w : CombatMath.ActiveConfig.defaultInterceptPerfectWidth;
    }

    public int GetBaseDuration(int level)
    {
        if (effects == null || effects.Count == 0) return 0;
        var statusEffect = effects.OfType<ApplyStatusEffect>().FirstOrDefault();
        if (statusEffect != null && statusEffect.baseDurations != null && statusEffect.baseDurations.Length > 0)
        {
            int idx = Mathf.Clamp(level - 1, 0, statusEffect.baseDurations.Length - 1);
            return statusEffect.baseDurations[idx];
        }
        return 0;
    }

    public HitBarConfig GetLeveledHitBarConfig(int level)
    {
        HitBarConfig leveledConfig = hitBarConfig;
        if (hitBarConfig.sections == null)
        {
            leveledConfig.sections = new HitSection[0];
            return leveledConfig;
        }
        if (skillType != SkillType.Attack || level <= 1)
            return leveledConfig;

        leveledConfig.sections = new HitSection[hitBarConfig.sections.Length];
        for (int i = 0; i < hitBarConfig.sections.Length; i++)
        {
            HitSection section = hitBarConfig.sections[i];
            int newLevelInt = (int)section.level + (level - 1);
            section.level = (SectionLevel)Mathf.Clamp(newLevelInt, 0, 6);
            leveledConfig.sections[i] = section;
        }
        return leveledConfig;
    }

    public List<StatusType> GetRelatedStatuses()
    {
        List<StatusType> statuses = new List<StatusType>();
        if (effects == null) return statuses;

        foreach (var effect in effects)
        {
            if (effect is ApplyStatusEffect applyStatus)
            {
                if (!statuses.Contains(applyStatus.statusType)) statuses.Add(applyStatus.statusType);
            }
            else if (effect is ApplyStatusOnHitLevelEffect hitStatus)
            {
                if (!statuses.Contains(hitStatus.statusType)) statuses.Add(hitStatus.statusType);
            }
            else if (effect is ApplyStatusOnBeingHitEffect beingHitStatus)
            {
                if (!statuses.Contains(beingHitStatus.statusType)) statuses.Add(beingHitStatus.statusType);
            }
            else if (effect is CounterStatusOnEvadeEffect evadeStatus)
            {
                if (!statuses.Contains(evadeStatus.statusToApply)) statuses.Add(evadeStatus.statusToApply);
            }
            else if (effect is VentSteamBurstEffect ventEffect)
            {
                if (!statuses.Contains(ventEffect.enemyDebuff)) statuses.Add(ventEffect.enemyDebuff);
            }
            else if (effect is RemoveStatusEffect removeStatus)
            {
                if (removeStatus.removeAllNegative)
                {
                    var allNegative = new List<StatusType>
                    {
                        StatusType.Dizzy, StatusType.Impatient, StatusType.Overdrawn,
                        StatusType.Obscured, StatusType.Smoked, StatusType.Burn,
                        StatusType.Paralyzed, StatusType.Frozen, StatusType.RedRust
                    };
                    foreach (var s in allNegative)
                        if (!statuses.Contains(s)) statuses.Add(s);
                }
                else if (removeStatus.specificTypes != null)
                {
                    foreach (var s in removeStatus.specificTypes)
                        if (!statuses.Contains(s)) statuses.Add(s);
                }
            }
            else if (effect is ChargeAttackEffect)
            {
                if (!statuses.Contains(StatusType.Charging)) statuses.Add(StatusType.Charging);
            }
        }
        return statuses;
    }
}

// ==========================================
// 编辑器扩展面板
// ==========================================
#if UNITY_EDITOR
[CustomEditor(typeof(SkillData))]
public class SkillDataEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        SkillData skillData = (SkillData)target;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("快速添加技能特效", EditorStyles.boldLabel);

        var effectTypes = typeof(SkillEffect).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(SkillEffect)) && !t.IsAbstract);

        foreach (var type in effectTypes)
        {
            if (GUILayout.Button($"添加 {type.Name}"))
            {
                Undo.RecordObject(skillData, "Add Skill Effect");
                skillData.effects.Add((SkillEffect)Activator.CreateInstance(type));
                EditorUtility.SetDirty(skillData);
            }
        }
    }
}
#endif
