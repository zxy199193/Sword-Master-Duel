using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// 关卡选择界面：显示 A、B 两组共6个敌人，及基础奖励和各组额外奖励。
/// 玩家点击"开始战斗（A组）"或"开始战斗（B组）"按钮进入对应战斗序列。
/// </summary>
public class LevelUIManager : MonoBehaviour
{
    // ==========================================
    // Inspector 绑定
    // ==========================================

    [Header("关卡标题")]
    public Text levelTitleText;

    [Header("A 组敌人展示（需绑定3个）")]
    public Image[] groupAIcons = new Image[3];
    public Text[]  groupANames = new Text[3];
    public Text[]  groupADescs = new Text[3];

    [Header("B 组敌人展示（需绑定3个）")]
    public Image[] groupBIcons = new Image[3];
    public Text[]  groupBNames = new Text[3];
    public Text[]  groupBDescs = new Text[3];

    [Header("开始战斗按钮")]
    public Button startBattleBtnA;   // 选 A 组
    public Button startBattleBtnB;   // 选 B 组

    [Header("基础奖励显示")]
    public Text baseGoldText;
    public Text baseExpText;

    [Header("额外奖励预制体（需挂 LevelRewardItemUI 脚本）")]
    public GameObject rewardItemPrefab;

    [Header("A 组额外奖励挂载节点")]
    public Transform groupARewardParent;

    [Header("B 组额外奖励挂载节点")]
    public Transform groupBRewardParent;

    [Header("奖励详情浮窗")]
    public GameObject rewardTooltipPanel; // 背景挡板，点击关闭
    public Transform tooltipRootA; // A组浮窗挂点
    public Transform tooltipRootB; // B组浮窗挂点
    public GameObject shopEquipPrefab; // 从商店复用的预制体
    public GameObject shopSkillPrefab; // 从商店复用的预制体

    [Header("返回休息场景")]
    [Tooltip("第一关时置灰不可点击；第二关起可点击返回休息场景")]
    public Button returnToRestBtn;

    [Header("角色面板")]
    public Button openRolePanelBtn;
    public RoleUIManager roleUIManager;
    public Text attrPointsText;

    [Header("剩余天数未用完提示面板")]
    public GameObject restDaysWarningPanel;
    public Text restDaysWarningText;
    public Button oneClickRestBtn;
    public Button returnToRestFromWarningBtn;
    public Button cancelRestWarningBtn;

    [Header("对手信息详情面板")]
    public OpponentInfoPanelUI opponentInfoPanel;

    [Header("对手信息按钮 - A组 (3个)")]
    public Button opponentInfoBtnA1;
    public Button opponentInfoBtnA2;
    public Button opponentInfoBtnA3;

    [Header("对手信息按钮 - B组 (3个)")]
    public Button opponentInfoBtnB1;
    public Button opponentInfoBtnB2;
    public Button opponentInfoBtnB3;

    [Header("对手信息按钮（0-2为A组，3-5为B组，可选备用）")]
    public Button[] opponentInfoButtons = new Button[6];
    private List<RoleData> currentGroupA;
    private List<RoleData> currentGroupB;

    private bool pendingGroupIsA;
    private bool canHideTooltipThisFrame = false;

    // ==========================================
    // Unity Lifecycle
    // ==========================================

    private void Start()
    {
        if (startBattleBtnA != null)
            startBattleBtnA.onClick.AddListener(() => OnStartBattleClicked(true));

        if (startBattleBtnB != null)
            startBattleBtnB.onClick.AddListener(() => OnStartBattleClicked(false));

        if (openRolePanelBtn != null && roleUIManager != null)
        {
            openRolePanelBtn.onClick.AddListener(() => roleUIManager.ShowPanel());
            roleUIManager.OnCloseCallback += RefreshUnallocatedPoints;
        }

        if (returnToRestBtn != null)
            returnToRestBtn.onClick.AddListener(OnReturnToRestClicked);

        if (rewardTooltipPanel != null)
        {
            // 移除旧的背景按钮逻辑，改为 Update 全局检测
            rewardTooltipPanel.SetActive(false);
        }

        if (oneClickRestBtn != null)
            oneClickRestBtn.onClick.AddListener(OnConfirmOneClickRest);

        if (returnToRestFromWarningBtn != null)
            returnToRestFromWarningBtn.onClick.AddListener(OnReturnToRestClicked);

        if (cancelRestWarningBtn != null)
            cancelRestWarningBtn.onClick.AddListener(OnCancelWarningClicked);

        if (restDaysWarningPanel != null)
            restDaysWarningPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (roleUIManager != null)
        {
            roleUIManager.OnCloseCallback -= RefreshUnallocatedPoints;
        }
    }

    private void Update()
    {
        if (rewardTooltipPanel != null && rewardTooltipPanel.activeSelf)
        {
            if (Input.GetMouseButtonDown(0))
            {
                if (canHideTooltipThisFrame)
                {
                    if (!IsPointerOverTooltip())
                    {
                        rewardTooltipPanel.SetActive(false);
                        if (tooltipRootA != null) { foreach (Transform child in tooltipRootA) Destroy(child.gameObject); }
                        if (tooltipRootB != null) { foreach (Transform child in tooltipRootB) Destroy(child.gameObject); }
                        canHideTooltipThisFrame = false;
                    }
                }
            }
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// 由 GameManager.EnterLevelNodeUI() 调用，填充 A、B 两组数据并显示界面。
    /// </summary>
    public void UpdateAndShow(LevelData levelData,
                              List<RoleData> groupA, List<RoleData> groupB,
                              LevelExtraRewardEntry rewardA, LevelExtraRewardEntry rewardB)
    {
        gameObject.SetActive(true);

        currentGroupA = groupA;
        currentGroupB = groupB;

        // ── 关卡标题 ──
        if (levelTitleText != null)
        {
            int session = PlayerPrefs.GetInt("SwordMasterDuel_PlayCount", 1);
            if (GameManager.Instance != null && GameManager.Instance.allLevels != null)
            {
                int round = GameManager.Instance.currentMainLevelIndex + 1;
                bool isLastLevel = GameManager.Instance.currentMainLevelIndex == GameManager.Instance.allLevels.Count - 1;
                if (isLastLevel)
                {
                    levelTitleText.text = $"第{session}届  最终决赛";
                }
                else
                {
                    levelTitleText.text = $"第{session}届  第{round}轮";
                }
            }
            else
            {
                levelTitleText.text = $"第{session}届  第{levelData.levelTitle}轮";
            }
        }

        // ── A / B 组敌人 ──
        RefreshEnemyGroup(groupA, groupAIcons, groupANames, groupADescs);
        RefreshEnemyGroup(groupB, groupBIcons, groupBNames, groupBDescs);

        // ── 基础奖励 ──
        if (baseGoldText != null) baseGoldText.text = $"{levelData.baseGoldReward}";
        if (baseExpText  != null) baseExpText.text  = $"{levelData.baseExpReward}";

        // ── A / B 组额外奖励（实例化预制体）──
        SpawnRewardItem(groupARewardParent, rewardA, true);
        SpawnRewardItem(groupBRewardParent, rewardB, false);

        // ── 返回休息按钮：第一关置灰 ──
        if (returnToRestBtn != null)
            returnToRestBtn.interactable = GameManager.Instance.currentMainLevelIndex > 0;

        // ── 刷新未分配属性点 ──
        RefreshUnallocatedPoints();

        // ── 设置对手详情按钮 ──
        SetupOpponentButtons();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void RefreshEnemyGroup(List<RoleData> enemies,
                                   Image[] icons, Text[] names, Text[] descs)
    {
        for (int i = 0; i < 3; i++)
        {
            bool hasEnemy = enemies != null && i < enemies.Count && enemies[i] != null;

            if (icons != null && icons.Length > i && icons[i] != null)
            {
                icons[i].gameObject.SetActive(hasEnemy);
                if (hasEnemy) icons[i].sprite = enemies[i].roleModel;
            }
            if (names != null && names.Length > i && names[i] != null)
            {
                names[i].gameObject.SetActive(hasEnemy);
                if (hasEnemy) names[i].text = enemies[i].roleName;
            }
            if (descs != null && descs.Length > i && descs[i] != null)
            {
                descs[i].gameObject.SetActive(hasEnemy);
                if (hasEnemy) descs[i].text = enemies[i].roleDescription;
            }
        }
    }

    /// <summary>
    /// 清空父节点下的旧预制体，然后实例化一个新的奖励 Item。
    /// </summary>
    private void SpawnRewardItem(Transform parent, LevelExtraRewardEntry entry, bool isGroupA)
    {
        if (parent == null || rewardItemPrefab == null) return;

        // 清理旧内容
        foreach (Transform child in parent)
            Destroy(child.gameObject);

        if (entry == null) return;

        // 实例化并初始化
        GameObject go = Instantiate(rewardItemPrefab, parent);
        LevelRewardItemUI ui = go.GetComponent<LevelRewardItemUI>();
        if (ui != null)
            ui.Setup(entry, isGroupA, OnRewardItemClicked);
    }

    private void OnRewardItemClicked(LevelExtraRewardEntry entry, bool isGroupA)
    {
        Debug.Log($"点击了额外奖励图标: isGroupA={isGroupA}, 物品名={entry?.GetDisplayName()}");
        
        if (entry == null) 
        {
            Debug.LogWarning("点击失败：entry 为空");
            return;
        }
        
        if (rewardTooltipPanel == null) 
        {
            Debug.LogWarning("点击失败：rewardTooltipPanel 未在面板赋值！");
            return;
        }

        Transform targetRoot = isGroupA ? tooltipRootA : tooltipRootB;
        if (targetRoot == null) 
        {
            Debug.LogWarning($"点击失败：{(isGroupA ? "tooltipRootA" : "tooltipRootB")} 未在面板赋值！");
            return;
        }

        Debug.Log("正常弹出奖励浮窗");
        canHideTooltipThisFrame = false;
        rewardTooltipPanel.SetActive(true);
        StartCoroutine(EnableHideTooltipNextFrame());

        if (tooltipRootA != null) { foreach (Transform child in tooltipRootA) Destroy(child.gameObject); }
        if (tooltipRootB != null) { foreach (Transform child in tooltipRootB) Destroy(child.gameObject); }

        if (entry.rewardType == LevelExtraRewardEntry.RewardType.Equipment && entry.equipment != null)
        {
            if (shopEquipPrefab != null)
            {
                GameObject go = Instantiate(shopEquipPrefab, targetRoot);
                EquipItemUI equipUI = go.GetComponent<EquipItemUI>();
                if (equipUI != null)
                {
                    equipUI.Setup(entry.equipment, false, false, null, null);
                    if (equipUI.selectBtn != null) equipUI.selectBtn.gameObject.SetActive(false);
                    if (equipUI.unequipBtn != null) equipUI.unequipBtn.gameObject.SetActive(false);
                    if (equipUI.buyBtn != null) equipUI.buyBtn.gameObject.SetActive(false);
                    if (equipUI.ownedBadge != null) equipUI.ownedBadge.SetActive(false);
                }
            }
        }
        else if (entry.rewardType == LevelExtraRewardEntry.RewardType.Item && entry.item != null)
        {
            if (shopSkillPrefab != null)
            {
                GameObject go = Instantiate(shopSkillPrefab, targetRoot);
                RoleSkillItemUI skillUI = go.GetComponent<RoleSkillItemUI>();
                if (skillUI != null)
                {
                    SkillSlot fakeSlot = new SkillSlot { skillData = entry.item, level = 1, quantity = entry.quantity };
                    skillUI.Setup(fakeSlot, false, false, null, null);
                    if (skillUI.selectBtn != null) skillUI.selectBtn.gameObject.SetActive(false);
                    if (skillUI.unequipBtn != null) skillUI.unequipBtn.gameObject.SetActive(false);
                    if (skillUI.buyBtn != null) skillUI.buyBtn.gameObject.SetActive(false);
                    if (skillUI.ownedBadge != null) skillUI.ownedBadge.SetActive(false);
                }
            }
        }
        else if (entry.rewardType == LevelExtraRewardEntry.RewardType.Skill && entry.skill != null)
        {
            if (shopSkillPrefab != null)
            {
                GameObject go = Instantiate(shopSkillPrefab, targetRoot);
                RoleSkillItemUI skillUI = go.GetComponent<RoleSkillItemUI>();
                if (skillUI != null)
                {
                    SkillSlot fakeSlot = new SkillSlot { skillData = entry.skill, level = entry.skillLevel, quantity = entry.quantity };
                    skillUI.Setup(fakeSlot, false, false, null, null);
                    if (skillUI.selectBtn != null) skillUI.selectBtn.gameObject.SetActive(false);
                    if (skillUI.unequipBtn != null) skillUI.unequipBtn.gameObject.SetActive(false);
                    if (skillUI.buyBtn != null) skillUI.buyBtn.gameObject.SetActive(false);
                    if (skillUI.ownedBadge != null) skillUI.ownedBadge.SetActive(false);
                }
            }
        }
    }

    private void OnStartBattleClicked(bool isGroupA)
    {
        var profile = GameManager.Instance.playerProfile;
        bool isFirstLevel = GameManager.Instance != null && GameManager.Instance.currentMainLevelIndex == 0;
        if (profile != null && profile.currentRestDays > 0 && !isFirstLevel)
        {
            if (restDaysWarningPanel != null)
            {
                pendingGroupIsA = isGroupA;
                restDaysWarningPanel.SetActive(true);
                if (restDaysWarningText != null)
                {
                    restDaysWarningText.text = $"休息日还剩{profile.currentRestDays}天，是否选择睡觉然后开始决斗？";
                }
            }
            else
            {
                Debug.LogWarning($"当前仍有 {profile.currentRestDays} 天休息时间未消耗！但 LevelUIManager 未绑定 restDaysWarningPanel。强制返回休息场景以消耗天数。");
                OnReturnToRestClicked();
            }
        }
        else
        {
            GameManager.Instance.SelectGroupAndStartCombat(isGroupA);
        }
    }

    private void OnConfirmOneClickRest()
    {
        if (restDaysWarningPanel != null)
            restDaysWarningPanel.SetActive(false);

        var profile = GameManager.Instance.playerProfile;
        int remainingDays = profile.currentRestDays;
        
        if (remainingDays > 0)
        {
            int healAmountPerDay = Mathf.FloorToInt(profile.GetFinalMaxLife() * 0.4f);
            int totalHeal = healAmountPerDay * remainingDays;
            
            profile.currentRestDays = 0;
            profile.currentHp = Mathf.Min(profile.currentHp + totalHeal, profile.GetFinalMaxLife());
            
            Debug.Log($"一键休息：消耗了{remainingDays}天，恢复了{totalHeal}点生命。");
        }

        GameManager.Instance.SelectGroupAndStartCombat(pendingGroupIsA);
    }

    private void OnCancelWarningClicked()
    {
        if (restDaysWarningPanel != null)
            restDaysWarningPanel.SetActive(false);
    }

    private void OnReturnToRestClicked()
    {
        if (restDaysWarningPanel != null)
            restDaysWarningPanel.SetActive(false);

        gameObject.SetActive(false);
        GameManager.Instance.EnterRestFromLevelUI();
    }

    // ==========================================
    // Tooltip Helpers
    // ==========================================

    private IEnumerator EnableHideTooltipNextFrame()
    {
        yield return null;
        canHideTooltipThisFrame = true;
    }

    private bool IsPointerOverTooltip()
    {
        if (tooltipRootA != null && tooltipRootA.childCount > 0 && IsPointerOverObject(tooltipRootA.gameObject)) return true;
        if (tooltipRootB != null && tooltipRootB.childCount > 0 && IsPointerOverObject(tooltipRootB.gameObject)) return true;
        return false;
    }

    private bool IsPointerOverObject(GameObject target)
    {
        if (target == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);

        foreach (var result in results)
        {
            Transform t = result.gameObject.transform;
            if (t == target.transform || t.IsChildOf(target.transform))
                return true;
        }
        return false;
    }

    public void RefreshUnallocatedPoints()
    {
        if (attrPointsText != null && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            attrPointsText.text = $"{GameManager.Instance.playerProfile.unallocatedPoints}";
        }
    }

    private void SetupOpponentButtons()
    {
        if (opponentInfoButtons == null || opponentInfoButtons.Length != 6)
        {
            opponentInfoButtons = new Button[6];
        }

        if (opponentInfoBtnA1 != null) opponentInfoButtons[0] = opponentInfoBtnA1;
        if (opponentInfoBtnA2 != null) opponentInfoButtons[1] = opponentInfoBtnA2;
        if (opponentInfoBtnA3 != null) opponentInfoButtons[2] = opponentInfoBtnA3;
        if (opponentInfoBtnB1 != null) opponentInfoButtons[3] = opponentInfoBtnB1;
        if (opponentInfoBtnB2 != null) opponentInfoButtons[4] = opponentInfoBtnB2;
        if (opponentInfoBtnB3 != null) opponentInfoButtons[5] = opponentInfoBtnB3;

        bool hasPurchased = GameManager.Instance != null &&
                            GameManager.Instance.playerProfile != null &&
                            GameManager.Instance.playerProfile.hasPurchasedOpponentInfo;

        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            
            // A组
            bool isFallbackA = (opponentInfoButtons == null || opponentInfoButtons.Length <= idx || opponentInfoButtons[idx] == null);
            Button btnA = !isFallbackA
                ? opponentInfoButtons[idx]
                : (groupAIcons != null && idx < groupAIcons.Length && groupAIcons[idx] != null ? GetOrCreateButton(groupAIcons[idx]) : null);
                
            if (btnA != null)
            {
                btnA.onClick.RemoveAllListeners();
                bool hasEnemy = currentGroupA != null && idx < currentGroupA.Count && currentGroupA[idx] != null;
                if (isFallbackA)
                {
                    // Fallback button is the image itself. We don't hide the image, we just disable the button component.
                    btnA.enabled = hasEnemy && hasPurchased;
                }
                else
                {
                    btnA.gameObject.SetActive(hasEnemy && hasPurchased);
                }
                if (hasEnemy && hasPurchased)
                {
                    btnA.onClick.AddListener(() => OpenOpponentPanel(currentGroupA[idx]));
                }
            }
            
            // B组
            int bIdx = idx + 3;
            bool isFallbackB = (opponentInfoButtons == null || opponentInfoButtons.Length <= bIdx || opponentInfoButtons[bIdx] == null);
            Button btnB = !isFallbackB
                ? opponentInfoButtons[bIdx]
                : (groupBIcons != null && idx < groupBIcons.Length && groupBIcons[idx] != null ? GetOrCreateButton(groupBIcons[idx]) : null);
                
            if (btnB != null)
            {
                btnB.onClick.RemoveAllListeners();
                bool hasEnemy = currentGroupB != null && idx < currentGroupB.Count && currentGroupB[idx] != null;
                if (isFallbackB)
                {
                    // Fallback button is the image itself. We don't hide the image, we just disable the button component.
                    btnB.enabled = hasEnemy && hasPurchased;
                }
                else
                {
                    btnB.gameObject.SetActive(hasEnemy && hasPurchased);
                }
                if (hasEnemy && hasPurchased)
                {
                    btnB.onClick.AddListener(() => OpenOpponentPanel(currentGroupB[idx]));
                }
            }
        }
    }
    
    private Button GetOrCreateButton(Image img)
    {
        img.raycastTarget = true;
        Button btn = img.GetComponent<Button>();
        if (btn == null) btn = img.gameObject.AddComponent<Button>();
        return btn;
    }

    private void OpenOpponentPanel(RoleData role)
    {
        if (role == null) return;
        if (opponentInfoPanel != null)
        {
            opponentInfoPanel.Show(role);
        }
        else
        {
            Debug.LogWarning("未在 LevelUIManager 中配置 opponentInfoPanel 面板！");
        }
    }
}