using UnityEngine;
using System.Collections.Generic;
using static GlobalBattleRules;

#if UNITY_EDITOR
using UnityEditor;
using System;
using System.Linq;
#endif

// 注意：既有枚举值 0/1/2 严格冻结，仅在末尾追加 Valve = 3（气阀组件）以防旧 .asset YAML 错位！
public enum EquipmentType { Weapon = 0, Armor = 1, Accessory = 2, Valve = 3 }
public enum ItemQuality { Common, Rare, Epic, Legendary }

[CreateAssetMenu(fileName = "NewEquipment", menuName = "SwordMaster/Equipment Data")]
public class EquipmentData : ScriptableObject
{
    [Header("稳定主键与流派归属 (M1)")]
    public string id;
    public SkillPath pathTag = SkillPath.Basic;
    [Tooltip("装备后是否触发主角 MC-01_arm_diff 护臂差分（Valve 气阀与 Steam 类默认生效）")]
    public bool enablesArmDiff = false;

    [Header("基础信息")]
    public string equipName;
    [TextArea] public string description;
    public Sprite icon;
    public EquipmentType equipType;
    public ItemQuality quality = ItemQuality.Common;

    [Header("通用属性")]
    public int weight = 5;
    public int price = 100;

    [Header("静态属性加成 (佩戴即生效；M1 护甲破损不中途扣除静态属性)")]
    public int bonusLife = 0;
    public int bonusStamina = 0;
    public int bonusVitality = 0;
    public int bonusEndurance = 0;
    public int bonusStrength = 0;
    public int bonusMentality = 0;

    [Header("刀刃淬炼(武器)专属属性")]
    public float atkFactor = 1.0f;

    [Header("护具内衬(防具)专属属性")]
    public int durability = 0;

    [Header("气阀组件(Valve)专属属性 (M1)")]
    [Tooltip("扩展炉压上限")]
    public int maxFurnacePressureBonus = 0;
    [Tooltip("额外刹车减速度倍率加成（如 0.15 = +15%）")]
    public float slowdownBonusMultiplier = 0f;
    [Tooltip("【以气引炉】额外转化炉压加成")]
    public int qiToFurnaceBonus = 0;

    [Header("动态战斗效果 (序列化多态)")]
    [SerializeReference]
    public List<EquipEffect> equipEffects = new List<EquipEffect>();

    public string GetStableId() => string.IsNullOrEmpty(id) ? name : id;

    /// <summary>
    /// M6-v1.19 锁定红线：全游主角唯一外观差分开关就是 MC-01_arm_diff 护臂。
    /// 护具内衬（Armor）绝不更换主角素体，亦不单独触发护臂差分。
    /// </summary>
    public bool TriggersSteamArmDiff()
    {
        if (equipType == EquipmentType.Armor) return false;
        return enablesArmDiff || equipType == EquipmentType.Valve || pathTag == SkillPath.Steam || pathTag == SkillPath.Hybrid;
    }
}

// ==========================================
// 编辑器扩展面板
// ==========================================
#if UNITY_EDITOR
[CustomEditor(typeof(EquipmentData))]
public class EquipmentDataEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EquipmentData data = (EquipmentData)target;
        
        GUILayout.Space(15);
        GUILayout.Label("Add Equipment Effect", EditorStyles.boldLabel);

        var types = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsSubclassOf(typeof(EquipEffect)) && !t.IsAbstract);

        foreach (var type in types)
        {
            if (GUILayout.Button("Add " + type.Name))
            {
                Undo.RecordObject(data, "Add Equip Effect");
                data.equipEffects.Add((EquipEffect)Activator.CreateInstance(type));
                EditorUtility.SetDirty(data);
            }
        }
    }
}
#endif
