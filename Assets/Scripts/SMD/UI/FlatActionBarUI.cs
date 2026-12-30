using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// B-UI-1 底部 ~114 px 扁平直选操作栏控制器（对应 UI_Contract_M1 第 3.1 节）：
/// 横排 4~5 固定招式大键 + 剑心洞察 / 结束回合 / 净水应急 / 快捷物；
/// 进入打击条或敌方回合时原地隐藏，与 HitBarManager 互斥翻转。
/// </summary>
public class FlatActionBarUI : MonoBehaviour
{
    [Header("决策态主面板")]
    public GameObject decisionPanelRoot;

    [Header("4~5 固定扁平招式槽")]
    public FlatSkillSlotUI[] skillSlots = new FlatSkillSlotUI[5];

    [Header("可选体力圆点预览容器")]
    public RoleInfoUI staminaDisplayUI;

    [Header("底部功能条")]
    public Button hyperSenseBtn;
    public Text hyperSenseCountText;
    public GameObject hyperSenseActiveGlow;

    public Button endTurnBtn;
    public Text endTurnLabel;

    public Button useWaterBtn;
    public Text waterCountText;

    public Button quickItemBtn;
    public Image quickItemIcon;
    public Text quickItemCountText;

    public Button retreatBtn;

    [Header("长按半透明详情贴士")]
    public GameObject detailTooltipRoot;
    public Text detailTitleText;
    public Text detailBodyText;

    private BattleManager battleManager;
    private SkillSlot currentQuickItem;
    private bool listenersBound = false;

    private void EnsureListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (hyperSenseBtn != null) hyperSenseBtn.onClick.AddListener(OnHyperSenseClicked);
        if (endTurnBtn != null) endTurnBtn.onClick.AddListener(OnEndTurnClicked);
        if (useWaterBtn != null) useWaterBtn.onClick.AddListener(OnUseWaterClicked);
        if (quickItemBtn != null) quickItemBtn.onClick.AddListener(OnQuickItemClicked);
        if (retreatBtn != null) retreatBtn.onClick.AddListener(OnRetreatClicked);
    }

    public void ShowDecisionBar(BattleManager bm)
    {
        EnsureListeners();
        battleManager = bm;
        if (decisionPanelRoot != null) decisionPanelRoot.SetActive(true);
        if (detailTooltipRoot != null) detailTooltipRoot.SetActive(false);

        RefreshSlots();
        RefreshUtilityButtons();
    }

    public void HideDecisionBar()
    {
        if (decisionPanelRoot != null) decisionPanelRoot.SetActive(false);
        if (detailTooltipRoot != null) detailTooltipRoot.SetActive(false);
        SMDDetailTooltipPanel.HideActive();
        if (staminaDisplayUI != null) staminaDisplayUI.SetPendingStamina(0);
    }

    public void RefreshSlots()
    {
        if (battleManager == null || battleManager.playerEntity == null) return;
        BattleEntity player = battleManager.playerEntity;

        var activeDeck = new List<SkillSlot>();
        currentQuickItem = null;

        if (player.runtimeSkills != null)
        {
            foreach (var slot in player.runtimeSkills)
            {
                if (slot == null || slot.skillData == null) continue;
                if (slot.skillData.skillType == SkillType.Item)
                {
                    if (currentQuickItem == null && slot.quantity > 0) currentQuickItem = slot;
                }
                else
                {
                    activeDeck.Add(slot);
                }
            }
        }

        bool isOnslaught = player.activeStatuses.ContainsKey(StatusType.Onslaught);

        for (int i = 0; i < skillSlots.Length; i++)
        {
            if (skillSlots[i] == null) continue;
            if (i < activeDeck.Count)
            {
                SkillSlot slot = activeDeck[i];
                int cost = battleManager.GetActualSkillCost(player, slot);
                bool usable = cost <= player.currentStamina && (!isOnslaught || slot.skillData.skillType == SkillType.Attack);
                bool activeStance = player.activeDefendInterceptSlot == slot;
                skillSlots[i].Bind(slot, cost, usable, activeStance, OnSlotTapped, OnSlotLongPressStart, OnSlotLongPressEnd);
            }
            else
            {
                skillSlots[i].Bind(null, 0, false, false, null, (System.Action<SkillSlot, RectTransform>)null, null);
            }
        }

        RefreshUtilityButtons();
    }

    public void RefreshUtilityButtons()
    {
        if (battleManager == null || battleManager.playerEntity == null) return;
        var player = battleManager.playerEntity;

        if (hyperSenseCountText != null)
            hyperSenseCountText.text = $"{battleManager.currentHyperSenseCount}/{player.GetFinalHyperSenseLimit()}";
        if (hyperSenseBtn != null)
            hyperSenseBtn.interactable = battleManager.currentHyperSenseCount > 0 && !player.isHyperSenseActiveThisTurn;
        if (hyperSenseActiveGlow != null)
            hyperSenseActiveGlow.SetActive(player.isHyperSenseActiveThisTurn);

        if (endTurnLabel != null)
            endTurnLabel.text = player.isStanceInterceptReady ? "迎击" : "结束回合";

        int waterCount = GameManager.Instance != null && GameManager.Instance.playerProfile != null
            ? GameManager.Instance.playerProfile.cleanWater
            : 0;
        if (waterCountText != null) waterCountText.text = waterCount.ToString();
        if (useWaterBtn != null) useWaterBtn.interactable = waterCount > 0;

        if (quickItemBtn != null)
        {
            bool hasItem = currentQuickItem != null && currentQuickItem.quantity > 0;
            quickItemBtn.gameObject.SetActive(hasItem);
            if (hasItem)
            {
                if (quickItemIcon != null && currentQuickItem.skillData.skillIcon != null)
                    quickItemIcon.sprite = currentQuickItem.skillData.skillIcon;
                if (quickItemCountText != null)
                    quickItemCountText.text = currentQuickItem.quantity.ToString();
            }
        }

        // Boss 战强制禁用撤退按钮（隐患 #3）
        if (retreatBtn != null)
            retreatBtn.interactable = !battleManager.IsCurrentBattleBoss();
    }

    private void OnSlotTapped(SkillSlot slot)
    {
        battleManager?.ExecutePlayerSkillV2(slot);
    }

    private void OnSlotLongPressStart(SkillSlot slot, RectTransform slotRect)
    {
        if (slot == null || slot.skillData == null) return;
        int cost = battleManager != null ? battleManager.GetActualSkillCost(battleManager.playerEntity, slot) : slot.skillData.GetStaminaCost(slot.level);
        if (staminaDisplayUI != null)
            staminaDisplayUI.SetPendingStamina(cost);

        SMDTooltipPayload payload = SMDTooltipFormatter.BuildSkillPayload(
            slot.skillData, slot.level, cost, battleManager != null ? battleManager.statusDatabase : null);

        var tooltip = SMDDetailTooltipPanel.EnsureOrGetInstance();
        if (tooltip != null && payload != null)
        {
            if (detailTooltipRoot != null) detailTooltipRoot.SetActive(false);
            tooltip.Show(payload, slotRect);
            return;
        }

        // 旧版内嵌浮窗兼容回退
        if (detailTooltipRoot == null) return;
        detailTooltipRoot.SetActive(true);
        if (detailTitleText != null) detailTitleText.text = payload != null ? payload.title : $"{slot.skillData.skillName} (Lv.{slot.level})";
        if (detailBodyText != null) detailBodyText.text = payload != null ? payload.body : slot.skillData.description;
    }

    private void OnSlotLongPressEnd()
    {
        SMDDetailTooltipPanel.HideActive();
        if (detailTooltipRoot != null) detailTooltipRoot.SetActive(false);
        if (staminaDisplayUI != null) staminaDisplayUI.SetPendingStamina(0);
    }

    private void OnHyperSenseClicked()
    {
        battleManager?.UseHyperSense();
        RefreshUtilityButtons();
    }

    private void OnEndTurnClicked()
    {
        battleManager?.PlayerEndTurnV2();
    }

    private void OnUseWaterClicked()
    {
        battleManager?.PlayerUseEmergencyWaterV2();
    }

    private void OnQuickItemClicked()
    {
        if (currentQuickItem != null) battleManager?.ExecutePlayerSkillV2(currentQuickItem);
    }

    private void OnRetreatClicked()
    {
        if (battleManager != null && battleManager.IsCurrentBattleBoss()) return;
        HideDecisionBar();
        GameManager.Instance?.OnBattleRetreat();
    }
}
