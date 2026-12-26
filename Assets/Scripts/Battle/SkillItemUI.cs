using UnityEngine;
using UnityEngine.UI;
using System;

public class SkillItemUI : MonoBehaviour
{
    [Header("通用元素 (Common)")]
    public Text nameText;
    public Text levelText;
    public Text descriptionText;
    public Image skillIcon;
    public Button selectButton;
    public Button cancelButton;

    [Header("展示节点 (Dynamic Nodes)")]
    public GameObject damageNode;
    public Text damageText;

    public GameObject defendNode;
    public Text defendText;

    public GameObject staminaPureNode; // 统一的所有技能体力节点
    public Text staminaPureText;

    [Header("Stamina Icons Display (New)")]
    [Tooltip("体力图标预制体")]
    public GameObject staminaIconPrefab;
    [Tooltip("放置体力图标的指定容器节点")]
    public Transform staminaIconsContainer;
    [Tooltip("消耗体力为 0 时显示的文本节点 (如写有 '无消耗' 的 GameObject)")]
    public GameObject noStaminaCostNode;

    public GameObject hitAmendIconNode; // 命中修正节点
    public Text hitAmendIconText;

    public GameObject durationNode;    // 持续时间节点
    public Text durationText;

    public GameObject quantityNode;    // 道具数量
    public Text quantityText;

    [Header("迷你打击条 (Mini Hit Bar)")]
    public GameObject miniHitBarRoot;
    public GameObject miniSectionPrefab;

    private SkillSlot boundSlot;
    private BattleEntity boundCaster;
    private BattleManager boundManager;
    private Action<SkillSlot> onSelectedCallback;
    private Action<SkillSlot> onCanceledCallback;

    public void Init(SkillSlot slot, BattleEntity caster, Action<SkillSlot> onSelect, Action<SkillSlot> onCancel, bool isSelected, BattleManager manager = null, bool hideButtons = false)
    {
        boundSlot = slot;
        boundCaster = caster;
        boundManager = manager;
        onSelectedCallback = onSelect;
        onCanceledCallback = onCancel;
        SkillData skillData = slot.skillData;

        if (nameText != null) nameText.text = skillData.skillName;
        if (descriptionText != null) descriptionText.text = skillData.description;
        if (skillIcon != null) skillIcon.sprite = skillData.skillIcon;

        if (levelText != null)
        {
            levelText.gameObject.SetActive(skillData.skillType != SkillType.Item);
            levelText.text = $"Lv.{slot.level}";
        }

        if (hideButtons)
        {
            if (selectButton != null) selectButton.gameObject.SetActive(false);
            if (cancelButton != null) cancelButton.gameObject.SetActive(false);
        }
        else
        {
            if (selectButton != null)
            {
                selectButton.onClick.RemoveAllListeners();
                selectButton.onClick.AddListener(OnSelectClicked);
                selectButton.gameObject.SetActive(!isSelected);
            }

            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveAllListeners();
                cancelButton.onClick.AddListener(OnCancelClicked);
                cancelButton.gameObject.SetActive(isSelected);
            }
        }

        var tooltipTrigger = GetComponent<SkillTooltipTrigger>();
        if (tooltipTrigger != null) tooltipTrigger.BindSkill(skillData);

        // 默认以修正模式刷新
        RefreshStats(showModified: true);
    }

    /// <summary>
    /// 刷新技能数值显示。showModified=true 时显示经过属性修正的数值
    /// </summary>
    public void RefreshStats(bool showModified)
    {
        HideAllDynamicNodes();

        switch (boundSlot.skillData.skillType)
        {
            case SkillType.Attack:  SetupAttackSkill(showModified); break;
            case SkillType.Defend:  SetupDefendSkill(showModified); break;
            case SkillType.Dodge:   SetupDodgeSkill(showModified); break;
            case SkillType.Special: SetupSpecialSkill(showModified); break;
            case SkillType.Item:    SetupItem(); break;
        }
        ForceRebuildLayouts();
    }

    public void SetAvailable(bool isAvailable)
    {
        if (selectButton != null) selectButton.interactable = isAvailable;
        CanvasGroup cg = GetComponent<CanvasGroup>();
        if (cg == null) cg = gameObject.AddComponent<CanvasGroup>();
        cg.alpha = isAvailable ? 1f : 0.5f;
        cg.blocksRaycasts = isAvailable;
    }

    // ==========================================
    // Private Setup Methods
    // ==========================================

    private void SetupAttackSkill(bool showModified)
    {
        int baseDamage = Mathf.RoundToInt(boundSlot.skillData.GetBasicDamage(boundSlot.level));
        int staminaCost = Mathf.RoundToInt(boundSlot.skillData.GetStaminaCost(boundSlot.level));

        if (showModified && boundCaster != null)
        {
            float rawBaseDamage = boundSlot.skillData.GetBasicDamage(boundSlot.level);

            // 1. 力量加成（统一走 CombatMath 单乘区软衰减公式）
            int finalStr = boundCaster.GetFinalStrength();
            int strengthFlatBonus = CombatMath.CalculateStrengthFlatBonus(finalStr);
            float strengthPercentBonus = CombatMath.CalculateStrengthDamageMultiplier(finalStr);

            // 2. 武器攻击倍率
            float weaponFactor = 1.0f;
            if (boundCaster.isPlayer && GameManager.Instance != null)
            {
                var equip = GameManager.Instance.playerProfile.equippedWeapon;
                if (equip != null) weaponFactor = equip.atkFactor;
            }
            else
            {
                var equip = boundCaster.roleData?.equippedWeapon;
                if (equip != null) weaponFactor = equip.atkFactor;
            }

            // 磨刀石效果：锐化状态增加 0.5 倍率
            if (boundCaster.activeStatuses.ContainsKey(StatusType.Sharpened))
            {
                weaponFactor += 0.5f;
            }

            // 3. 装备提供的攻击类型加成 (Attack Type Bonus)
            int attackTypeBonus = 0;
            if (boundManager != null)
            {
                attackTypeBonus = boundManager.GetSkillTypeBonus(boundCaster, SkillType.Attack);
            }

            // 4. 状态增益 (Excited / Enraged / Drunk)
            int excitedBonus = boundCaster.activeStatuses.ContainsKey(StatusType.Excited) ? 6 : 0;
            int enragedBonus = boundCaster.activeStatuses.ContainsKey(StatusType.Enraged) ? 6 : 0;
            int drunkBonus = boundCaster.activeStatuses.ContainsKey(StatusType.Drunk) ? 4 : 0;
            int consecutiveHitBonus = boundCaster.consecutiveHitDamageBonus;

            // 5. 综合计算 (保留 float 精度到最后一步取整)
            float totalBaseDamage = rawBaseDamage + strengthFlatBonus + attackTypeBonus + excitedBonus + enragedBonus + drunkBonus + consecutiveHitBonus;
            int modifiedDamage = Mathf.RoundToInt(totalBaseDamage * weaponFactor * strengthPercentBonus);

            SetNodeText(damageNode, damageText, modifiedDamage.ToString());

            // 修正体力：走 GetActualSkillCost 逻辑
            if (boundManager != null)
                staminaCost = boundManager.GetActualSkillCost(boundCaster, boundSlot);
        }
        else
        {
            SetNodeText(damageNode, damageText, baseDamage.ToString());
        }

        UpdateStaminaDisplay(staminaCost);
        DrawMiniHitBar(boundSlot);
    }

    private void SetupDefendSkill(bool showModified)
    {
        int baseDefend = Mathf.RoundToInt(boundSlot.skillData.GetBasicDefend(boundSlot.level));
        int staminaCost = Mathf.RoundToInt(boundSlot.skillData.GetStaminaCost(boundSlot.level));

        if (showModified && boundCaster != null)
        {
            // 修正防御：基础防御 + 每4点耐力+1（防御技能效果）
            int modifiedDefend = baseDefend + (boundCaster.GetFinalEndurance() / 4);
            SetNodeText(defendNode, defendText, modifiedDefend.ToString());

            if (boundManager != null)
                staminaCost = boundManager.GetActualSkillCost(boundCaster, boundSlot);
        }
        else
        {
            SetNodeText(defendNode, defendText, baseDefend.ToString());
        }

        UpdateStaminaDisplay(staminaCost);
        SetNodeText(hitAmendIconNode, hitAmendIconText, $"+{boundSlot.skillData.GetHitAmend(boundSlot.level)}");
    }

    private void SetupDodgeSkill(bool showModified)
    {
        int staminaCost = boundSlot.skillData.GetStaminaCost(boundSlot.level);
        float hitAmend = boundSlot.skillData.GetHitAmend(boundSlot.level);

        if (showModified && boundCaster != null && boundManager != null)
        {
            staminaCost = boundManager.GetActualSkillCost(boundCaster, boundSlot);
            float agileBonus = boundCaster.activeStatuses.ContainsKey(StatusType.Agile) ? 6f : 0f;
            hitAmend = hitAmend - Mathf.FloorToInt(boundCaster.GetFinalMentality() / 4f) * 3f - agileBonus;
        }

        UpdateStaminaDisplay(staminaCost);
        SetNodeText(hitAmendIconNode, hitAmendIconText, hitAmend.ToString());
    }

    private void SetupSpecialSkill(bool showModified)
    {
        int staminaCost = boundSlot.skillData.GetStaminaCost(boundSlot.level);

        if (showModified && boundCaster != null && boundManager != null)
            staminaCost = boundManager.GetActualSkillCost(boundCaster, boundSlot);

        UpdateStaminaDisplay(staminaCost);

        int baseDur = boundSlot.skillData.GetBaseDuration(boundSlot.level);
        int extraDur = boundCaster != null ? Mathf.FloorToInt(boundCaster.GetFinalMentality() / 8f) : 0;
        int totalDur = Mathf.Max(1, baseDur + extraDur);
        SetNodeText(durationNode, durationText, totalDur.ToString());
    }

    private void SetupItem()
    {
        int maxCap = 2;
        if (GameManager.Instance != null && GameManager.Instance.playerProfile != null) maxCap = GameManager.Instance.playerProfile.GetMaxItemCapacity();
        SetNodeText(quantityNode, quantityText, $"{boundSlot.quantity}/{maxCap}");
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
        if (miniHitBarRoot) miniHitBarRoot.SetActive(false);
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

    private void SetNodeText(GameObject node, Text textComp, string value)
    {
        if (node != null && textComp != null)
        {
            node.SetActive(true);
            textComp.text = value;
        }
    }

    private void DrawMiniHitBar(SkillSlot slot)
    {
        if (miniHitBarRoot == null || miniSectionPrefab == null) return;
        miniHitBarRoot.SetActive(true);
        foreach (Transform child in miniHitBarRoot.transform) { Destroy(child.gameObject); }

        HitBarConfig config = slot.skillData.GetLeveledHitBarConfig(slot.level);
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

    private void OnSelectClicked() => onSelectedCallback?.Invoke(boundSlot);
    private void OnCancelClicked() => onCanceledCallback?.Invoke(boundSlot);

    private void ForceRebuildLayouts()
    {
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(RebuildLayoutsRoutine());
        }
        else
        {
            RebuildLayoutsDirect();
        }
    }

    private void RebuildLayoutsDirect()
    {
        Canvas.ForceUpdateCanvases();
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
        Transform current = transform.parent;
        while (current != null)
        {
            RectTransform pRect = current.GetComponent<RectTransform>();
            if (pRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(pRect);
            }
            current = current.parent;
        }
    }

    private System.Collections.IEnumerator RebuildLayoutsRoutine()
    {
        RebuildLayoutsDirect();
        yield return null;
        RebuildLayoutsDirect();
    }

    private void OnEnable()
    {
        ForceRebuildLayouts();
    }
}