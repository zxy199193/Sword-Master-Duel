using UnityEngine;

/// <summary>
/// 战斗状态 (Buff/Debuff/双道态势) 的静态数据配置类
/// </summary>
[CreateAssetMenu(fileName = "NewStatus", menuName = "SwordMaster/Status Data")]
public class StatusData : ScriptableObject
{
    [Header("稳定主键 (M1)")]
    public string id;

    [Header("Core Settings")]
    public StatusType statusType;
    public string statusName;
    public Sprite icon;

    [Header("M1 对称机制与回合结算参数")]
    public bool isNegative;
    [Tooltip("敌方身中此状态时，对其 2A 明牌意图伤害的百分比修正（负数降伤）")]
    public float enemyIntentDamagePctMod = 0f;
    [Tooltip("敌方身中此状态时，为我方 2A 防守截招完美区提供的加宽值")]
    public float playerInterceptWidthBonus = 0f;
    [Tooltip("回合初对基础 HP 的直接增减（负数如赤锈侵蚀 -4，无视护甲）")]
    public int turnStartHpDelta = 0;
    [Tooltip("回合末对护甲耐久的增减（负数如灼烧 -8）")]
    public int turnEndArmorDelta = 0;

    [Header("Details")]
    [TextArea]
    public string description;

    public string GetStableId() => string.IsNullOrEmpty(id) ? name : id;
}
