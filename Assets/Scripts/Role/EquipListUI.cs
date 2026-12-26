using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;

public class EquipListUI : MonoBehaviour
{
    [Header("UI 引用")]
    public Text titleText;
    public Transform contentRoot;
    public GameObject equipItemPrefab;
    public Button closeBtn;

    private Action<EquipmentData> onEquipAction;
    private Action onUnequipAction;

    // ==========================================
    // Unity Lifecycle
    // ==========================================

    private void Start()
    {
        if (closeBtn) closeBtn.onClick.AddListener(ClosePanel);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    public void OpenList(EquipmentType typeToFilter, EquipmentData currentEquipped, Action<EquipmentData> onEquip, Action onUnequip)
    {
        gameObject.SetActive(true);
        onEquipAction = onEquip;
        onUnequipAction = onUnequip;

        string typeName = typeToFilter switch
        {
            EquipmentType.Weapon => "刀刃淬炼",
            EquipmentType.Armor => "护具内衬",
            EquipmentType.Valve => "气阀组件",
            _ => "随身遗物"
        };
        if (titleText) titleText.text = $"选择{typeName}";

        foreach (Transform child in contentRoot)
        {
            Destroy(child.gameObject);
        }

        PlayerProfile profile = GameManager.Instance.playerProfile;

        if (currentEquipped != null)
        {
            bool canUnequip = typeToFilter != EquipmentType.Weapon;
            CreateItemNode(currentEquipped, true, canUnequip);
        }

        foreach (var equip in profile.storageEquipments)
        {
            if (equip.equipType == typeToFilter)
            {
                CreateItemNode(equip, false, true);
            }
        }
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void CreateItemNode(EquipmentData data, bool isEquipped, bool canUnequip)
    {
        GameObject go = Instantiate(equipItemPrefab, contentRoot);
        EquipItemUI itemUI = go.GetComponent<EquipItemUI>();

        if (itemUI != null)
        {
            itemUI.Setup(data, isEquipped, canUnequip,
                (clickedData) => { onEquipAction?.Invoke(clickedData); ClosePanel(); },
                (clickedData) => { onUnequipAction?.Invoke(); ClosePanel(); });
        }
    }

    private void ClosePanel()
    {
        gameObject.SetActive(false);
    }
}