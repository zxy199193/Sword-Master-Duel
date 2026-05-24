using UnityEngine;
using UnityEngine.UI;
using System;

public class RoleSkillItemUI : MonoBehaviour
{
    [Header("UI 节点 - 基础信息")]
    public Text nameText;
    public Image iconImage;
    public Text descText;
    public Text levelText;

    [Header("UI 节点 - 角色界面")]
    public GameObject equippedBadge;
    public Button selectBtn;
    public Button unequipBtn;

    [Header("UI 节点 - 商店专属")]
    public Button buyBtn;
    public Text buyBtnText;
    public GameObject ownedBadge;

    [Header("UI 节点 - 动态属性展示")]
    public GameObject damageNode;
    public Text damageText;
    public GameObject defendNode;
    public Text defendText;
    public GameObject staminaPureNode;
    public Text staminaPureText;

    [Header("Stamina Icons Display (New)")]
    [Tooltip("体力图标预制体")]
    public GameObject staminaIconPrefab;
    [Tooltip("放置体力图标的指定容器节点")]
    public Transform staminaIconsContainer;
    [Tooltip("消耗体力为 0 时显示的文本节点 (如写有 '无消耗' 的 GameObject)")]
    public GameObject noStaminaCostNode;

    public GameObject hitAmendIconNode;
    public Text hitAmendIconText;
    public GameObject durationNode;
    public Text durationText;
    public GameObject quantityNode;
    public Text quantityText;

    [Header("迷你打击条配置")]
    public GameObject miniHitBarRoot;
    public GameObject miniSectionPrefab;

    // ==========================================
    // Public Methods - Setup
    // ==========================================

    /// <summary>角色界面使用</summary>
    public void Setup(SkillSlot skillSlot, bool isEquipped, bool canUnequip,
        Action<SkillSlot> onSelect, Action<SkillSlot> onUnequip)
    {
        PopulateBasicInfo(skillSlot);

        var tooltipTrigger = GetComponent<SkillTooltipTrigger>();
        if (tooltipTrigger != null) tooltipTrigger.BindSkill(skillSlot.skillData);

        // 隐藏商店专属节点
        if (buyBtn) buyBtn.gameObject.SetActive(false);
        if (ownedBadge) ownedBadge.SetActive(false);

        if (equippedBadge) equippedBadge.SetActive(isEquipped);

        if (isEquipped)
        {
            if (selectBtn) selectBtn.gameObject.SetActive(false);
            if (unequipBtn)
            {
                unequipBtn.gameObject.SetActive(true);
                unequipBtn.interactable = canUnequip;
                unequipBtn.onClick.RemoveAllListeners();
                if (canUnequip)
                    unequipBtn.onClick.AddListener(() => onUnequip?.Invoke(skillSlot));
            }
        }
        else
        {
            if (unequipBtn) unequipBtn.gameObject.SetActive(false);
            if (selectBtn)
            {
                selectBtn.gameObject.SetActive(true);
                selectBtn.onClick.RemoveAllListeners();
                selectBtn.onClick.AddListener(() => onSelect?.Invoke(skillSlot));
            }
        }
        ForceRebuildLayouts();
    }

    /// <summary>商店界面使用</summary>
    public void SetupForShop(SkillSlot skillSlot, int price, bool canAfford, bool isOwned,
        string btnText, Action<SkillSlot> onBuy)
    {
        PopulateBasicInfo(skillSlot);

        var tooltipTrigger = GetComponent<SkillTooltipTrigger>();
        if (tooltipTrigger != null) tooltipTrigger.BindSkill(skillSlot.skillData);

        // 隐藏角色界面专属节点
        if (equippedBadge) equippedBadge.SetActive(false);
        if (selectBtn) selectBtn.gameObject.SetActive(false);
        if (unequipBtn) unequipBtn.gameObject.SetActive(false);

        if (isOwned)
        {
            if (buyBtn) buyBtn.gameObject.SetActive(false);
            if (ownedBadge) ownedBadge.SetActive(true);
        }
        else
        {
            if (ownedBadge) ownedBadge.SetActive(false);
            if (buyBtn)
            {
                buyBtn.gameObject.SetActive(true);
                buyBtn.interactable = canAfford;
                if (buyBtnText) buyBtnText.text = price.ToString();
                buyBtn.onClick.RemoveAllListeners();
                buyBtn.onClick.AddListener(() => onBuy?.Invoke(skillSlot));
            }
        }
        ForceRebuildLayouts();
    }

    // ==========================================
    // Private Methods - UI Generation
    // ==========================================

    private int GetEffectiveLevel(SkillSlot slot)
    {
        if (slot.skillData.skillType == SkillType.Item) return slot.level;
        int effLevel = slot.level;
        if (GameManager.Instance != null && GameManager.Instance.playerProfile != null && GameManager.Instance.playerProfile.HasSkillUpgradeEffect())
        {
            effLevel++;
        }
        return Mathf.Min(effLevel, 3);
    }

    private int GetEffectiveCost(SkillSlot slot, int effLevel)
    {
        int cost = slot.skillData.GetStaminaCost(effLevel);
        if (slot.skillData.skillType != SkillType.Item && GameManager.Instance != null && GameManager.Instance.playerProfile != null && GameManager.Instance.playerProfile.HasSkillUpgradeEffect())
        {
            cost = Mathf.Max(0, cost - 1);
        }
        return cost;
    }

    private void PopulateBasicInfo(SkillSlot skillSlot)
    {
        if (nameText) nameText.text = skillSlot.skillData.skillName;
        if (iconImage) iconImage.sprite = skillSlot.skillData.skillIcon;
        if (descText) descText.text = skillSlot.skillData.description;

        int effLevel = GetEffectiveLevel(skillSlot);

        if (levelText)
        {
            levelText.gameObject.SetActive(skillSlot.skillData.skillType != SkillType.Item);
            levelText.text = "Lv." + effLevel;
        }

        HideAllDynamicNodes();

        switch (skillSlot.skillData.skillType)
        {
            case SkillType.Attack: SetupAttackSkill(skillSlot, effLevel); break;
            case SkillType.Defend: SetupDefendSkill(skillSlot, effLevel); break;
            case SkillType.Dodge: SetupDodgeSkill(skillSlot, effLevel); break;
            case SkillType.Special: SetupSpecialSkill(skillSlot, effLevel); break;
            case SkillType.Item: SetupItem(skillSlot); break;
        }

        DrawMiniHitBar(skillSlot, effLevel);
    }

    private void SetupAttackSkill(SkillSlot slot, int effLevel)
    {
        SetNodeText(damageNode, damageText, slot.skillData.GetBasicDamage(effLevel).ToString());
        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel));
    }

    private void SetupDefendSkill(SkillSlot slot, int effLevel)
    {
        SetNodeText(defendNode, defendText, slot.skillData.GetBasicDefend(effLevel).ToString());
        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel));
        SetNodeText(hitAmendIconNode, hitAmendIconText, $"+{slot.skillData.GetHitAmend(effLevel)}");
    }

    private void SetupDodgeSkill(SkillSlot slot, int effLevel)
    {
        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel));
        SetNodeText(hitAmendIconNode, hitAmendIconText, slot.skillData.GetHitAmend(effLevel).ToString());
    }

    private void SetupSpecialSkill(SkillSlot slot, int effLevel)
    {
        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel));
        int baseDur = slot.skillData.GetBaseDuration(effLevel);
        int extraDur = 0;

        if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            extraDur = Mathf.FloorToInt(GameManager.Instance.playerProfile.GetFinalMentality() / 6f);
        }

        SetNodeText(durationNode, durationText, Mathf.Max(1, baseDur + extraDur).ToString());
    }

    private void SetupItem(SkillSlot slot)
    {
        int maxCap = 2;
        if (GameManager.Instance != null && GameManager.Instance.playerProfile != null) maxCap = GameManager.Instance.playerProfile.GetMaxItemCapacity();
        SetNodeText(quantityNode, quantityText, $"{slot.quantity}/{maxCap}");
    }

    private void HideAllDynamicNodes()
    {
        if (damageNode) damageNode.SetActive(false);
        if (defendNode) defendNode.SetActive(false);
        if (staminaPureNode) staminaPureNode.SetActive(false);
        if (staminaIconsContainer) staminaIconsContainer.gameObject.SetActive(false);
        if (noStaminaCostNode) noStaminaCostNode.SetActive(false);
        if (hitAmendIconNode) hitAmendIconNode.SetActive(false);
        if (durationNode) durationNode.SetActive(false);
        if (quantityNode) quantityNode.SetActive(false);
    }

    private void SetNodeText(GameObject node, Text textComp, string value)
    {
        if (node != null && textComp != null)
        {
            node.SetActive(true);
            textComp.text = value;
        }
    }

    private void UpdateStaminaDisplay(int staminaCost)
    {
        if (staminaIconsContainer != null)
        {
            System.Collections.Generic.List<GameObject> toDestroy = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in staminaIconsContainer)
            {
                toDestroy.Add(child.gameObject);
            }
            foreach (GameObject go in toDestroy)
            {
                go.transform.SetParent(null);
                Destroy(go);
            }
        }

        if (staminaCost > 0)
        {
            if (staminaPureNode != null) staminaPureNode.SetActive(true);
            if (noStaminaCostNode != null) noStaminaCostNode.SetActive(false);

            if (staminaIconPrefab != null && staminaIconsContainer != null)
            {
                staminaIconsContainer.gameObject.SetActive(true);
                if (staminaPureText != null) staminaPureText.gameObject.SetActive(false);
                for (int i = 0; i < staminaCost; i++)
                {
                    Instantiate(staminaIconPrefab, staminaIconsContainer);
                }
            }
            else
            {
                if (staminaIconsContainer != null) staminaIconsContainer.gameObject.SetActive(false);
                if (staminaPureText != null)
                {
                    staminaPureText.gameObject.SetActive(true);
                    staminaPureText.text = staminaCost.ToString();
                }
            }
        }
        else
        {
            if (staminaPureNode != null) staminaPureNode.SetActive(true);
            if (staminaIconsContainer != null) staminaIconsContainer.gameObject.SetActive(false);

            if (noStaminaCostNode != null)
            {
                noStaminaCostNode.SetActive(true);
                if (staminaPureText != null) staminaPureText.gameObject.SetActive(false);
            }
            else
            {
                if (staminaPureText != null)
                {
                    staminaPureText.gameObject.SetActive(true);
                    staminaPureText.text = "无消耗";
                }
            }
        }
    }

    private void DrawMiniHitBar(SkillSlot slot, int effLevel)
    {
        if (miniHitBarRoot == null || miniSectionPrefab == null) return;

        if (slot.skillData.skillType != SkillType.Attack)
        {
            miniHitBarRoot.SetActive(false);
            return;
        }

        miniHitBarRoot.SetActive(true);
        foreach (Transform child in miniHitBarRoot.transform)
        {
            Destroy(child.gameObject);
        }

        HitBarConfig config = slot.skillData.GetLeveledHitBarConfig(effLevel);
        if (config.sections == null) return;

        float totalWidth = miniHitBarRoot.GetComponent<RectTransform>().rect.width;

        foreach (var section in config.sections)
        {
            GameObject go = Instantiate(miniSectionPrefab, miniHitBarRoot.transform);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2((section.width / 100f) * totalWidth, 0);
            rt.anchoredPosition = new Vector2((section.axisPosition / 100f) * totalWidth - (totalWidth / 2f), 0);

            Image img = go.GetComponent<Image>();
            if (img != null) img.color = GlobalBattleRules.GetSectionColor(section.level);
        }
    }

    private void ForceRebuildLayouts()
    {
        LayoutGroup[] childLayouts = GetComponentsInChildren<LayoutGroup>(true);
        for (int i = childLayouts.Length - 1; i >= 0; i--)
        {
            if (childLayouts[i] != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(childLayouts[i].GetComponent<RectTransform>());
            }
        }
        RectTransform rect = GetComponent<RectTransform>();
        if (rect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
        if (transform.parent != null)
        {
            RectTransform parentRect = transform.parent.GetComponent<RectTransform>();
            if (parentRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
                LayoutGroup parentLayout = transform.parent.GetComponent<LayoutGroup>();
                if (parentLayout != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
                }
            }
        }
    }

    private void OnEnable()
    {
        ForceRebuildLayouts();
    }
}