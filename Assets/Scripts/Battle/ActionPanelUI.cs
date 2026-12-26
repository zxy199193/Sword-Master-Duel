using UnityEngine;
using UnityEngine.UI;
using System;

public class ActionPanelUI : MonoBehaviour
{
    [Header("UI References - Categories")]
    public Button attackBtn;
    public Button defendBtn;
    public Button specialBtn;
    public Button itemBtn;
    public Button retreatBtn;

    [Header("UI References - Controls")]
    public Button readyButton;
    public Button skipButton;
    public SkillListUI skillListUI;

    [Header("UI References - Selection Display")]
    public GameObject selectionNode;
    public Text selectionText;

    [Header("Core References")]
    public BattleManager battleManager;

    // 改为 SkillSlot
    private SkillSlot selectedMainAction;
    private SkillSlot selectedSubAction;

    private void Start()
    {
        attackBtn.onClick.AddListener(() => OpenSkillList(SkillType.Attack));
        defendBtn.onClick.AddListener(() => OpenSkillList(SkillType.Defend, SkillType.Dodge));
        specialBtn.onClick.AddListener(() => OpenSkillList(SkillType.Special));
        itemBtn.onClick.AddListener(() => OpenSkillList(SkillType.Item));

        readyButton.onClick.AddListener(OnReadyClicked);
        retreatBtn.onClick.AddListener(OnRetreatClicked);

        InitializeSkipButton();
    }

    public void ShowPanel()
    {
        gameObject.SetActive(true);
        selectedMainAction = null;
        selectedSubAction  = null;

        // 修复基线隐患 #3：空安全校验 + 覆盖 isBoss / isFinalBoss / Boss archetype
        bool isBoss = battleManager != null && battleManager.IsCurrentBattleBoss();
        if (retreatBtn != null) retreatBtn.interactable = !isBoss;

        // 猛攻判定：只能使用攻击招式，防御、闪避、特殊、道具等无法使用
        bool isOnslaught = battleManager != null && battleManager.playerEntity != null && 
                           battleManager.playerEntity.activeStatuses.ContainsKey(StatusType.Onslaught);
        
        if (defendBtn != null) defendBtn.interactable = !isOnslaught;
        if (specialBtn != null) specialBtn.interactable = !isOnslaught;
        if (itemBtn != null) itemBtn.interactable = !isOnslaught;

        // 清除待用体力预览
        RefreshPendingStaminaDisplay();
        UpdateSelectionDisplay();
        CheckReadyButtonState();
    }

    private void OpenSkillList(params SkillType[] typesToOpen)
    {
        var playerSkills     = battleManager.playerEntity.runtimeSkills;
        int availableStamina = battleManager.playerEntity.currentStamina;

        bool isOpeningMainAction = Array.Exists(typesToOpen, t => t == SkillType.Attack || t == SkillType.Defend || t == SkillType.Dodge);

        // 修复基线隐患 #7：统一走 BattleManager.GetActualSkillCost()，计入状态/负重/装备修正
        if (isOpeningMainAction && selectedSubAction != null)
        {
            availableStamina -= battleManager.GetActualSkillCost(battleManager.playerEntity, selectedSubAction);
        }
        else if (!isOpeningMainAction && selectedMainAction != null)
        {
            availableStamina -= battleManager.GetActualSkillCost(battleManager.playerEntity, selectedMainAction, selectedSubAction);
        }

        skillListUI.OpenList(playerSkills, battleManager.playerEntity, availableStamina, 
        (chosenSlot) =>
        {
            if (chosenSlot.skillData.skillType == SkillType.Attack  ||
                chosenSlot.skillData.skillType == SkillType.Defend  ||
                chosenSlot.skillData.skillType == SkillType.Dodge)
            {
                selectedMainAction = chosenSlot;
            }
            else
            {
                selectedSubAction = chosenSlot;
            }

            // 选完技能后立刻刷新体力预览
            RefreshPendingStaminaDisplay();
            UpdateSelectionDisplay();
            CheckReadyButtonState();

        }, 
        (canceledSlot) =>
        {
            if (selectedMainAction == canceledSlot) selectedMainAction = null;
            if (selectedSubAction == canceledSlot) selectedSubAction = null;

            // 撤销后刷新体力预览
            RefreshPendingStaminaDisplay();
            UpdateSelectionDisplay();
            CheckReadyButtonState();
        },
        selectedMainAction, selectedSubAction, battleManager, typesToOpen);
    }

    private void UpdateSelectionDisplay()
    {
        if (selectionNode == null || selectionText == null) return;

        if (selectedMainAction == null && selectedSubAction == null)
        {
            selectionNode.SetActive(false);
            return;
        }

        selectionNode.SetActive(true);
        string displayText = "";

        // 加上 .skillData 才能读到名字
        if (selectedSubAction != null && selectedMainAction != null)
        {
            displayText = $"{selectedSubAction.skillData.skillName} + {selectedMainAction.skillData.skillName}";
        }
        else if (selectedSubAction != null)
        {
            displayText = selectedSubAction.skillData.skillName;
        }
        else if (selectedMainAction != null)
        {
            displayText = selectedMainAction.skillData.skillName;
        }

        selectionText.text = displayText;
    }

    private void InitializeSkipButton()
    {
        if (skipButton == null)
        {
            Transform t = transform.Find("SkipButton");
            if (t == null) t = transform.Find("BtnSkip");
            if (t == null) t = transform.Find("skipButton");
            if (t != null)
            {
                skipButton = t.GetComponent<Button>();
            }
        }

        if (skipButton == null && readyButton != null)
        {
            // 动态克隆 readyButton 作为 skipButton
            GameObject skipGo = Instantiate(readyButton.gameObject, readyButton.transform.parent);
            skipGo.name = "SkipButton";
            skipButton = skipGo.GetComponent<Button>();
            
            // 修改文字为“跳过”
            Text txt = skipButton.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.text = "跳过";
            }
            
            // 清除克隆过来的监听器，绑定新监听器
            skipButton.onClick.RemoveAllListeners();
        }

        if (skipButton != null)
        {
            skipButton.onClick.AddListener(OnSkipClicked);
            skipButton.gameObject.SetActive(false); // 默认隐藏
        }
    }

    private bool HasAnyUsableMainSkill()
    {
        if (battleManager == null || battleManager.playerEntity == null) return false;

        var player = battleManager.playerEntity;
        int availableStamina = player.currentStamina;

        if (selectedSubAction != null)
        {
            availableStamina -= battleManager.GetActualSkillCost(player, selectedSubAction);
        }

        bool isOnslaught = player.activeStatuses.ContainsKey(StatusType.Onslaught);

        foreach (var slot in player.runtimeSkills)
        {
            if (slot == null || slot.skillData == null) continue;

            SkillType type = slot.skillData.skillType;
            if (type == SkillType.Attack || type == SkillType.Defend || type == SkillType.Dodge)
            {
                int actualCost = battleManager.GetActualSkillCost(player, slot, selectedSubAction);
                bool isNoStamina = (actualCost > availableStamina);
                bool isSkillOnslaughtRestricted = isOnslaught && (type != SkillType.Attack);

                if (!isNoStamina && !isSkillOnslaughtRestricted)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private void CheckReadyButtonState()
    {
        bool hasUsableMain = HasAnyUsableMainSkill();
        if (hasUsableMain)
        {
            if (readyButton != null) readyButton.gameObject.SetActive(true);
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            
            if (readyButton != null)
            {
                readyButton.interactable = (selectedMainAction != null);
            }
        }
        else
        {
            if (readyButton != null) readyButton.gameObject.SetActive(false);
            if (skipButton != null)
            {
                skipButton.gameObject.SetActive(true);
                skipButton.interactable = true;
            }
            // 无法使用主技能时强制将主技能设为 null
            selectedMainAction = null;
        }
    }

    private void OnReadyClicked()
    {
        // 点击"准备完成"后，清除待用预览（体力将在 BattleManager 中真实扣除，届时 OnStaminaChanged 会刷新图标）
        battleManager.playerInfoUI.SetPendingStamina(0);
        battleManager.OnPlayerActionConfirmed(selectedMainAction, selectedSubAction);
    }

    private void OnSkipClicked()
    {
        // 创建一个临时的“力竭/空过”技能
        SkillSlot skipSlot = GetSkipSkillSlot();
        
        // 点击“跳过”后，清除待用预览，并以“空过技能”作为主招式确认行动
        battleManager.playerInfoUI.SetPendingStamina(0);
        
        // 隐藏当前面板
        gameObject.SetActive(false);
        
        battleManager.OnPlayerActionConfirmed(skipSlot, selectedSubAction);
    }

    private SkillData cachedSkipSkillData;

    private void OnDestroy()
    {
        if (cachedSkipSkillData != null)
        {
            Destroy(cachedSkipSkillData);
            cachedSkipSkillData = null;
        }
    }

    private SkillSlot GetSkipSkillSlot()
    {
        if (cachedSkipSkillData == null)
        {
            cachedSkipSkillData = ScriptableObject.CreateInstance<SkillData>();
            cachedSkipSkillData.skillName = "力竭/空过";
            cachedSkipSkillData.description = "体力不足无法出招，露出巨大防守空隙。";
            cachedSkipSkillData.skillType = SkillType.Defend;
            cachedSkipSkillData.staminaCosts = new int[] { 0, 0, 0 };
            cachedSkipSkillData.basicDamages = new float[] { 0, 0, 0 };
            cachedSkipSkillData.basicDefends = new float[] { 0, 0, 0 };
            cachedSkipSkillData.hitAmends = new float[] { 20f, 20f, 20f };
        }

        return new SkillSlot { skillData = cachedSkipSkillData, level = 1 };
    }

    private void OnRetreatClicked()
    {
        if (battleManager != null && battleManager.IsCurrentBattleBoss())
        {
            Debug.LogWarning("[ActionPanelUI] Boss 战禁止撤退！");
            return;
        }
        Debug.Log("<color=orange>玩家选择了撤退！</color>");
        battleManager.playerInfoUI.SetPendingStamina(0);
        gameObject.SetActive(false);
        GameManager.Instance.OnBattleRetreat();
    }

    // ==========================================
    // 待用体力预览
    // ==========================================

    /// <summary>
    /// 根据当前已选主/副技能，计算合计体力消耗并推送给玩家体力条
    /// </summary>
    private void RefreshPendingStaminaDisplay()
    {
        if (battleManager == null || battleManager.playerInfoUI == null) return;

        int totalCost = 0;

        if (selectedMainAction != null)
            totalCost += battleManager.GetActualSkillCost(battleManager.playerEntity, selectedMainAction, selectedSubAction);

        if (selectedSubAction != null)
            totalCost += battleManager.GetActualSkillCost(battleManager.playerEntity, selectedSubAction);

        battleManager.playerInfoUI.SetPendingStamina(totalCost);
    }
}