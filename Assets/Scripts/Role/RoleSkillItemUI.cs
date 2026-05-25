using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;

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
        Action<SkillSlot> onSelect, Action<SkillSlot> onUnequip, RoleData customRole = null)
    {
        PopulateBasicInfo(skillSlot, customRole);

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
        string btnText, Action<SkillSlot> onBuy, int reqDays = 0)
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
                buyBtn.interactable = true; // 保持可交互，以便捕获点击提示错误

                // 应用置灰视觉颜色
                ColorBlock defaultColors = buyBtn.colors;
                if (canAfford)
                {
                    buyBtn.colors = defaultColors;
                }
                else
                {
                    ColorBlock disabledBlock = defaultColors;
                    Color disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
                    disabledBlock.normalColor = disabledColor;
                    disabledBlock.highlightedColor = disabledColor;
                    disabledBlock.pressedColor = disabledColor;
                    disabledBlock.selectedColor = disabledColor;
                    buyBtn.colors = disabledBlock;
                }

                if (buyBtnText) buyBtnText.text = price.ToString();
                buyBtn.onClick.RemoveAllListeners();
                buyBtn.onClick.AddListener(() => {
                    if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
                    var profile = GameManager.Instance.playerProfile;

                    bool goldInsufficient = profile.totalGold < price;
                    bool daysInsufficient = profile.currentRestDays < reqDays;

                    // 道具需检查是否超过容量上限
                    bool isItem = skillSlot.skillData != null && skillSlot.skillData.skillType == SkillType.Item;
                    int currentCount = 0;
                    int maxCapacity = profile.GetMaxItemCapacity();
                    if (isItem)
                    {
                        foreach (var s in profile.equippedItems) { if (s != null && s.skillData == skillSlot.skillData) currentCount += s.quantity; }
                        foreach (var s in profile.storageSkillsAndItems) { if (s != null && s.skillData == skillSlot.skillData) currentCount += s.quantity; }
                    }
                    bool isFull = isItem && currentCount >= maxCapacity;

                    if (goldInsufficient || daysInsufficient || isFull)
                    {
                        string msg = "";
                        if (isFull) msg = "道具已满";
                        else if (goldInsufficient && daysInsufficient) msg = "剩余休息天数不足，金币不足";
                        else if (daysInsufficient) msg = "剩余休息天数不足";
                        else msg = "金币不足";

                        if (GameManager.Instance.restUIManager != null)
                        {
                            GameManager.Instance.restUIManager.ShowToast(msg);
                        }
                        else
                        {
                            Debug.LogWarning(msg);
                        }
                    }
                    else
                    {
                        onBuy?.Invoke(skillSlot);
                    }
                });
            }
        }
        ForceRebuildLayouts();
    }

    // ==========================================
    // Private Methods - UI Generation
    // ==========================================

    private int GetStrength(RoleData customRole)
    {
        if (customRole != null)
        {
            int str = customRole.strength;
            if (customRole.equippedWeapon != null) str += customRole.equippedWeapon.bonusStrength;
            if (customRole.equippedArmor != null) str += customRole.equippedArmor.bonusStrength;
            if (customRole.equippedAccessories != null)
            {
                foreach (var acc in customRole.equippedAccessories) if (acc != null) str += acc.bonusStrength;
            }
            return str;
        }
        else if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            return GameManager.Instance.playerProfile.GetFinalStrength();
        }
        return 0;
    }

    private int GetEndurance(RoleData customRole)
    {
        if (customRole != null)
        {
            int end = customRole.endurance;
            if (customRole.equippedWeapon != null) end += customRole.equippedWeapon.bonusEndurance;
            if (customRole.equippedArmor != null) end += customRole.equippedArmor.bonusEndurance;
            if (customRole.equippedAccessories != null)
            {
                foreach (var acc in customRole.equippedAccessories) if (acc != null) end += acc.bonusEndurance;
            }
            return end;
        }
        else if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            return GameManager.Instance.playerProfile.GetFinalEndurance();
        }
        return 0;
    }

    private int GetMentality(RoleData customRole)
    {
        if (customRole != null)
        {
            int men = customRole.mentality;
            if (customRole.equippedWeapon != null) men += customRole.equippedWeapon.bonusMentality;
            if (customRole.equippedArmor != null) men += customRole.equippedArmor.bonusMentality;
            if (customRole.equippedAccessories != null)
            {
                foreach (var acc in customRole.equippedAccessories) if (acc != null) men += acc.bonusMentality;
            }
            return men;
        }
        else if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            return GameManager.Instance.playerProfile.GetFinalMentality();
        }
        return 0;
    }

    private float GetWeaponAtkFactor(RoleData customRole)
    {
        if (customRole != null)
        {
            return customRole.equippedWeapon != null ? customRole.equippedWeapon.atkFactor : 1.0f;
        }
        else if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            return GameManager.Instance.playerProfile.GetWeaponAtkFactor();
        }
        return 1.0f;
    }

    private bool GetHasSkillUpgradeEffect(RoleData customRole)
    {
        if (customRole != null)
        {
            return false;
        }
        else if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            return GameManager.Instance.playerProfile.HasSkillUpgradeEffect();
        }
        return false;
    }

    private bool HasEquipEffect<T>(RoleData customRole, out T foundEffect) where T : GlobalBattleRules.EquipEffect
    {
        foundEffect = null;
        List<EquipmentData> equips = new List<EquipmentData>();
        if (customRole != null)
        {
            if (customRole.equippedWeapon != null) equips.Add(customRole.equippedWeapon);
            if (customRole.equippedArmor != null) equips.Add(customRole.equippedArmor);
            if (customRole.equippedAccessories != null)
            {
                foreach (var acc in customRole.equippedAccessories) if (acc != null) equips.Add(acc);
            }
        }
        else if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            PlayerProfile profile = GameManager.Instance.playerProfile;
            if (profile.equippedWeapon != null) equips.Add(profile.equippedWeapon);
            if (profile.equippedArmor != null) equips.Add(profile.equippedArmor);
            if (profile.equippedAccessories != null)
            {
                foreach (var acc in profile.equippedAccessories) if (acc != null) equips.Add(acc);
            }
        }

        foreach (var eq in equips)
        {
            if (eq == null || eq.equipEffects == null) continue;
            foreach (var effect in eq.equipEffects)
            {
                if (effect is T typedEffect)
                {
                    foundEffect = typedEffect;
                    return true;
                }
            }
        }
        return false;
    }

    private int GetEffectiveLevel(SkillSlot slot, RoleData customRole = null)
    {
        if (slot.skillData.skillType == SkillType.Item) return slot.level;
        int effLevel = slot.level;
        if (GetHasSkillUpgradeEffect(customRole))
        {
            effLevel++;
        }
        return Mathf.Min(effLevel, 3);
    }

    private int GetEffectiveCost(SkillSlot slot, int effLevel, RoleData customRole = null)
    {
        int cost = slot.skillData.GetStaminaCost(effLevel);
        if (slot.skillData.skillType != SkillType.Item)
        {
            if (GetHasSkillUpgradeEffect(customRole))
            {
                cost = Mathf.Max(0, cost - 1);
            }
            if (slot.skillData.skillType == SkillType.Special && HasEquipEffect<GlobalBattleRules.ReduceSpecialSkillCostEquipEffect>(customRole, out var reduceCostEff))
            {
                cost = Mathf.Max(0, cost - reduceCostEff.costReduction);
            }
        }
        return cost;
    }

    private void PopulateBasicInfo(SkillSlot skillSlot, RoleData customRole = null)
    {
        if (nameText) nameText.text = skillSlot.skillData.skillName;
        if (iconImage) iconImage.sprite = skillSlot.skillData.skillIcon;
        if (descText) descText.text = skillSlot.skillData.description;

        int effLevel = GetEffectiveLevel(skillSlot, customRole);

        if (levelText)
        {
            levelText.gameObject.SetActive(skillSlot.skillData.skillType != SkillType.Item);
            levelText.text = "Lv." + effLevel;
        }

        HideAllDynamicNodes();

        switch (skillSlot.skillData.skillType)
        {
            case SkillType.Attack: SetupAttackSkill(skillSlot, effLevel, customRole); break;
            case SkillType.Defend: SetupDefendSkill(skillSlot, effLevel, customRole); break;
            case SkillType.Dodge: SetupDodgeSkill(skillSlot, effLevel, customRole); break;
            case SkillType.Special: SetupSpecialSkill(skillSlot, effLevel, customRole); break;
            case SkillType.Item: SetupItem(skillSlot); break;
        }

        DrawMiniHitBar(skillSlot, effLevel);
    }

    private void SetupAttackSkill(SkillSlot slot, int effLevel, RoleData customRole)
    {
        float rawBaseDamage = slot.skillData.GetBasicDamage(effLevel);
        int str = GetStrength(customRole);
        int strengthFlatBonus = str / 4;               // 每4点力量 +1 基础伤害
        float strengthPercentBonus = 1f + 0.03f * str; // 每点力量 +3% 技能伤害
        float weaponFactor = GetWeaponAtkFactor(customRole);

        int modifiedDamage = Mathf.RoundToInt((rawBaseDamage + strengthFlatBonus) * weaponFactor * strengthPercentBonus);

        SetNodeText(damageNode, damageText, modifiedDamage.ToString());
        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel, customRole));
    }

    private void SetupDefendSkill(SkillSlot slot, int effLevel, RoleData customRole)
    {
        int baseDefend = Mathf.RoundToInt(slot.skillData.GetBasicDefend(effLevel));
        int end = GetEndurance(customRole);
        int modifiedDefend = baseDefend + (end / 4);

        SetNodeText(defendNode, defendText, modifiedDefend.ToString());
        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel, customRole));
        SetNodeText(hitAmendIconNode, hitAmendIconText, $"+{slot.skillData.GetHitAmend(effLevel)}");
    }

    private void SetupDodgeSkill(SkillSlot slot, int effLevel, RoleData customRole)
    {
        float hitAmend = slot.skillData.GetHitAmend(effLevel);
        int men = GetMentality(customRole);
        float modifiedHitAmend = hitAmend - Mathf.FloorToInt(men / 4f) * 3f;

        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel, customRole));
        SetNodeText(hitAmendIconNode, hitAmendIconText, modifiedHitAmend.ToString());
    }

    private void SetupSpecialSkill(SkillSlot slot, int effLevel, RoleData customRole)
    {
        UpdateStaminaDisplay(GetEffectiveCost(slot, effLevel, customRole));
        int baseDur = slot.skillData.GetBaseDuration(effLevel);
        int men = GetMentality(customRole);
        int extraDur = Mathf.FloorToInt(men / 6f);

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