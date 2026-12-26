using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// HUB-01 歇炭栈有限局外成长树资产（对应 hub_upgrades.json）
/// </summary>
[CreateAssetMenu(fileName = "HubUpgradeTree_M1", menuName = "SwordMaster/M1/Hub Upgrade Tree")]
public class HubUpgradeTreeData : ScriptableObject
{
    public List<HubUpgradeNode> upgrades = new List<HubUpgradeNode>();

    public HubUpgradeNode GetById(string id)
    {
        if (string.IsNullOrEmpty(id) || upgrades == null) return null;
        return upgrades.Find(u => u != null && u.id == id);
    }
}
