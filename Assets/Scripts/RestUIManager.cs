using UnityEngine;
using UnityEngine.UI;

public class RestUIManager : MonoBehaviour
{
    [Header("Shop Config")]
    public ShopConfig currentShopConfig;

    [Header("UI References - Player Status")]
    public Text hpText;
    public Text goldText;
    public Text attrPointsText;
    public Text daysText;

    [Header("UI References - Shop/Dojo Systems")]
    public ShopListUI shopListUI;
    public TravelMerchantUI travelMerchantUI;
    [Header("Shop Upgrade")]
    public Button shopUpgradeBtn;

    private ColorBlock? originalUpgradeBtnColors = null;

    [Header("UI References - Role System")]
    public Button openRolePanelBtn;
    public RoleUIManager roleUIManager;

    [Header("UI References - Main Menus")]
    public Button homeMenuBtn;
    public Button dojoMenuBtn;
    public Button shopMenuBtn;
    public Button tavernMenuBtn;
    public Button mountainMenuBtn;
    public Button boardMenuBtn;

    [Header("UI References - Panels")]
    public GameObject homePanel;
    public GameObject dojoPanel;
    public GameObject shopPanel;
    public GameObject tavernPanel;
    public GameObject mountainPanel;
    public GameObject boardPanel;
    public Button bgMaskBtn;

    [Header("UI References - Toast Tip Panel")]
    public GameObject tipPanel;
    public Text tipText;
    public CanvasGroup tipCanvasGroup;

    [Header("UI References - Panel Close Buttons")]
    public Button homeCloseBtn;
    public Button dojoCloseBtn;
    public Button shopCloseBtn;
    public Button tavernCloseBtn;
    public Button mountainCloseBtn;
    public Button boardCloseBtn;

    [Header("UI References - Home Actions")]
    public Button restBtn;
    public Button workoutBtn;

    [Header("UI References - Dojo Actions")]
    public Button learnSkillBtn;
    public Button upgradeSkillBtn;
    public Button masterSkillBtn;

    [Header("UI References - Shop Actions")]
    public Button buyWeaponBtn;
    public Button buyArmorBtn;
    public Button buyAccessoryBtn;
    public Button buyItemBtn;
    [Header("UI References - Travel Merchant")]
    public Button travelMerchantBtn;

    [Header("UI References - Tavern & Board")]
    public Button drinkBtn;
    public Button gatherInfoBtn; // “打听情报”按钮
    public Button feastBtn;      // “盛宴”按钮 (New)
    public GameObject gatherInfoConfirmPanel; // 打听情报确认面板 (可选)
    public Button gatherInfoConfirmBtn; // 确定按钮 (可选)
    public Button gatherInfoCancelBtn; // 取消按钮 (可选)
    public Button taskEasyBtn;
    public Button taskMediumBtn;
    public Button taskHardBtn;
    public Button taskExtremeBtn;

    [Header("UI References - Mountain Actions")]
    public Button waterfallBtn;
    public Button templeBtn;
    public Button timeStatueBtn;

    [Header("UI References - Task Board Rewards")]
    public Transform easyRewardParent;
    public Transform mediumRewardParent;
    public Transform hardRewardParent;
    public Transform extremeRewardParent;
    public GameObject rewardItemPrefab;

    [Header("UI References - Task Reward Tooltips")]
    public GameObject rewardTooltipPanel; // 背景挡板，点击关闭
    public Transform tooltipRoot; // 浮窗挂点 (已弃用，保留作Fallback)
    public Transform easyTooltipRoot;     // 简单难度浮窗挂点
    public Transform mediumTooltipRoot;   // 中等难度浮窗挂点
    public Transform hardTooltipRoot;     // 困难难度浮窗挂点
    public Transform extremeTooltipRoot;  // 极难难度浮窗挂点
    public GameObject shopEquipPrefab; // 从商店复用的预制体
    public GameObject shopSkillPrefab; // 从商店复用的预制体

    [Header("UI References - Flow Control")]
    public Button continueBtn;
    public RestTransitionUI transitionUI;

    // ==========================================
    // Unity Lifecycle
    // ==========================================

    private void Start()
    {
        RefreshPlayerStatusUI();

        if (openRolePanelBtn) openRolePanelBtn.onClick.AddListener(OnOpenRolePanelClicked);

        // Bind main menus
        if (homeMenuBtn) homeMenuBtn.onClick.AddListener(() => OpenPanel(homePanel));
        if (dojoMenuBtn) dojoMenuBtn.onClick.AddListener(() => OpenPanel(dojoPanel));
        if (shopMenuBtn) shopMenuBtn.onClick.AddListener(() => OpenPanel(shopPanel));
        if (tavernMenuBtn) tavernMenuBtn.onClick.AddListener(() => OpenPanel(tavernPanel));
        if (mountainMenuBtn) mountainMenuBtn.onClick.AddListener(() => OpenPanel(mountainPanel));
        if (boardMenuBtn) boardMenuBtn.onClick.AddListener(() => OpenPanel(boardPanel));

        // Bind actions
        if (restBtn) restBtn.onClick.AddListener(OnRestClicked);
        if (workoutBtn) workoutBtn.onClick.AddListener(OnWorkoutClicked);
        if (waterfallBtn) waterfallBtn.onClick.AddListener(OnWaterfallClicked);
        if (templeBtn) templeBtn.onClick.AddListener(OnTempleClicked);
        if (timeStatueBtn)
        {
            timeStatueBtn.onClick.AddListener(OnTimeStatueClicked);
        }

        // Fallback hierarchy search for feastBtn if null
        if (feastBtn == null && tavernPanel != null)
        {
            Button[] buttons = tavernPanel.GetComponentsInChildren<Button>(true);
            foreach (var btn in buttons)
            {
                if (btn.gameObject.name.Contains("Feast") || btn.gameObject.name.Contains("盛宴"))
                {
                    feastBtn = btn;
                    break;
                }
                Text txt = btn.GetComponentInChildren<Text>();
                if (txt != null && txt.text.Contains("盛宴"))
                {
                    feastBtn = btn;
                    break;
                }
            }
        }

        if (drinkBtn) drinkBtn.onClick.AddListener(OnDrinkClicked);
        if (feastBtn) feastBtn.onClick.AddListener(OnFeastClicked);
        if (gatherInfoBtn) gatherInfoBtn.onClick.AddListener(OnGatherInfoClicked);
        if (gatherInfoConfirmBtn) gatherInfoConfirmBtn.onClick.AddListener(() => {
            if (gatherInfoConfirmPanel) gatherInfoConfirmPanel.SetActive(false);
            ExecuteGatherInfo();
        });
        if (gatherInfoCancelBtn) gatherInfoCancelBtn.onClick.AddListener(() => {
            if (gatherInfoConfirmPanel) gatherInfoConfirmPanel.SetActive(false);
        });
        if (gatherInfoConfirmPanel) gatherInfoConfirmPanel.SetActive(false);
        if (rewardTooltipPanel != null) rewardTooltipPanel.SetActive(false);
        if (tipPanel != null) tipPanel.SetActive(false);
        
        if (taskEasyBtn) taskEasyBtn.onClick.AddListener(() => OnTaskDifficultyClicked(TaskDifficulty.Easy));
        if (taskMediumBtn) taskMediumBtn.onClick.AddListener(() => OnTaskDifficultyClicked(TaskDifficulty.Medium));
        if (taskHardBtn) taskHardBtn.onClick.AddListener(() => OnTaskDifficultyClicked(TaskDifficulty.Hard));
        if (taskExtremeBtn) taskExtremeBtn.onClick.AddListener(() => OnTaskDifficultyClicked(TaskDifficulty.Extreme));

        if (bgMaskBtn) bgMaskBtn.onClick.AddListener(CloseSubPanel);

        if (shopListUI) shopListUI.Init(currentShopConfig, this);

        if (learnSkillBtn) learnSkillBtn.onClick.AddListener(() => shopListUI.OpenLearnSkill());
        if (upgradeSkillBtn) upgradeSkillBtn.onClick.AddListener(() => shopListUI.OpenUpgradeSkill());
        if (masterSkillBtn) masterSkillBtn.onClick.AddListener(() => shopListUI.OpenMasterSkill());

        if (travelMerchantUI) travelMerchantUI.Init(this);
        if (travelMerchantBtn) travelMerchantBtn.onClick.AddListener(() => {
            if (travelMerchantUI) travelMerchantUI.OpenMerchant();
        });


        // 原有的分类按钮也全部指向统一商店的不同分类
        if (buyWeaponBtn) buyWeaponBtn.onClick.AddListener(() => shopListUI.OpenShop(ShopCategory.Weapon));
        if (buyArmorBtn) buyArmorBtn.onClick.AddListener(() => shopListUI.OpenShop(ShopCategory.Armor));
        if (buyAccessoryBtn) buyAccessoryBtn.onClick.AddListener(() => shopListUI.OpenShop(ShopCategory.Accessory));
        if (buyItemBtn) buyItemBtn.onClick.AddListener(() => shopListUI.OpenShop(ShopCategory.Item));
        if (shopUpgradeBtn) shopUpgradeBtn.onClick.AddListener(OnUpgradeShopClicked);

        if (continueBtn) continueBtn.onClick.AddListener(OnContinueClicked);
        
        if (homeCloseBtn) homeCloseBtn.onClick.AddListener(CloseSubPanel);
        if (dojoCloseBtn) dojoCloseBtn.onClick.AddListener(CloseSubPanel);
        if (shopCloseBtn) shopCloseBtn.onClick.AddListener(CloseSubPanel);
        if (tavernCloseBtn) tavernCloseBtn.onClick.AddListener(CloseSubPanel);
        if (mountainCloseBtn) mountainCloseBtn.onClick.AddListener(CloseSubPanel);
        if (boardCloseBtn) boardCloseBtn.onClick.AddListener(CloseSubPanel);

        if (roleUIManager) roleUIManager.OnCloseCallback += RefreshPlayerStatusUI;

        // Hide panels by default
        OpenPanel(null);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    public void ShowPanel()
    {
        gameObject.SetActive(true);
        RefreshPlayerStatusUI();
        OpenPanel(null);
    }

    public void ClosePanel()
    {
        gameObject.SetActive(false);
    }

    public void RefreshPlayerStatusUI()
    {
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        
        var profile = GameManager.Instance.playerProfile;

        if (hpText) hpText.text = $"{profile.currentHp}/{profile.GetFinalMaxLife()}";
        if (goldText) goldText.text = $"{profile.totalGold}";
        if (attrPointsText) attrPointsText.text = $"{profile.unallocatedPoints}";
        if (daysText) daysText.text = $"第{profile.currentRestDays}/{profile.maxRestDays}天";
        UpdateButtonsVisualState();
    }

    // ==========================================
    // Private Methods - Event Handlers
    // ==========================================

    public void CloseSubPanel()
    {
        OpenPanel(null);
    }

    private void OpenPanel(GameObject targetPanel)
    {
        if (bgMaskBtn) bgMaskBtn.gameObject.SetActive(targetPanel != null);

        if (homePanel) homePanel.SetActive(homePanel == targetPanel);
        if (dojoPanel) dojoPanel.SetActive(dojoPanel == targetPanel);
        if (shopPanel) shopPanel.SetActive(shopPanel == targetPanel);
        if (tavernPanel) tavernPanel.SetActive(tavernPanel == targetPanel);
        if (mountainPanel) mountainPanel.SetActive(mountainPanel == targetPanel);
        if (boardPanel) boardPanel.SetActive(boardPanel == targetPanel);

        if (targetPanel == boardPanel)
        {
            RefreshTaskBoardUI();
        }
    }

    private void OnContinueClicked()
    {
        ProceedToNextLevel();
    }

    private void ProceedToNextLevel()
    {
        ClosePanel();
        if (GameManager.Instance == null) return;

        // 若玩家是从关卡选择界面临时返回休息场景的，回到关卡界面而不推进关卡
        if (GameManager.Instance.isReturnedFromLevelSelect)
            GameManager.Instance.ReturnToLevelUIFromRest();
        else
            GameManager.Instance.EnterLevelNodeUIFromRest();
    }

    public void OnOpenRolePanelClicked()
    {
        CloseSubPanel();
        if (shopListUI) shopListUI.CloseList();
        if (travelMerchantUI) travelMerchantUI.CloseList();

        if (roleUIManager != null) roleUIManager.ShowPanel();
        else Debug.LogWarning("未绑定 RoleUIManager，无法打开角色面板！");
    }

    // ==========================================
    // Private Methods - Actions
    // ==========================================

    private void OnRestClicked()
    {
        var profile = GameManager.Instance.playerProfile;
        if (profile.currentRestDays >= 1)
        {
            int healAmount = Mathf.FloorToInt(profile.GetFinalMaxLife() * 0.4f);
            string desc = $"恢复了 {healAmount} 点生命值";

            if (transitionUI != null)
            {
                transitionUI.ShowTransition(desc, () =>
                {
                    profile.currentRestDays -= 1;
                    profile.currentHp = Mathf.Min(profile.currentHp + healAmount, profile.GetFinalMaxLife());
                    Debug.Log($"家里休息：消耗1天，恢复40%最大生命值 ({healAmount}点)。");
                    RefreshPlayerStatusUI();
                });
            }
            else
            {
                profile.currentRestDays -= 1;
                profile.currentHp = Mathf.Min(profile.currentHp + healAmount, profile.GetFinalMaxLife());
                RefreshPlayerStatusUI();
            }
        }
        else
        {
            ShowToast("剩余休息天数不足");
            Debug.Log("天数不足，无法休息！");
        }
    }

    private void OnWorkoutClicked()
    {
        var profile = GameManager.Instance.playerProfile;
        if (profile.currentRestDays >= 2)
        {
            string desc = "获得了 1 点自由属性点";
            if (transitionUI != null)
            {
                transitionUI.ShowTransition(desc, () =>
                {
                    profile.currentRestDays -= 2;
                    profile.unallocatedPoints += 1;
                    Debug.Log("家里锻炼：消耗2天，获得1点自由属性点。");
                    RefreshPlayerStatusUI();
                });
            }
            else
            {
                profile.currentRestDays -= 2;
                profile.unallocatedPoints += 1;
                RefreshPlayerStatusUI();
            }
        }
        else
        {
            ShowToast("剩余休息天数不足");
            Debug.Log("天数不足，无法锻炼！");
        }
    }

    private void OnDrinkClicked()
    {
        // 修复基线隐患 #8：清理空壳 TODO，改为实效小酌调息（回 20% 生命并附下场战斗集中状态）
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;
        bool daysIns = profile.currentRestDays < 1;
        bool goldIns = profile.totalGold < 20;
        if (daysIns || goldIns)
        {
            if (daysIns && goldIns) ShowToast("剩余休息天数不足，黑炭不足");
            else if (daysIns) ShowToast("剩余休息天数不足");
            else ShowToast("黑炭不足");
            return;
        }

        int healAmt = Mathf.Max(5, Mathf.FloorToInt(profile.GetFinalMaxLife() * 0.2f));
        System.Action applyDrink = () =>
        {
            profile.currentRestDays -= 1;
            profile.ConsumeGold(20);
            profile.currentHp = Mathf.Min(profile.GetFinalMaxLife(), profile.currentHp + healAmt);
            profile.hasCampfireFocusBuff = true;
            RefreshPlayerStatusUI();
            Debug.Log($"[RestUIManager] 栈中小酌：恢复 {healAmt} HP，下场战斗开局获得【集中】。");
        };

        if (transitionUI != null)
            transitionUI.ShowTransition($"饮罢热汤小酌：恢复 {healAmt} 点生命，下战心神【集中】", applyDrink);
        else
            applyDrink();
    }

    private void OnFeastClicked()
    {
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;
        bool daysIns = profile.currentRestDays < 1;
        bool goldIns = profile.totalGold < 50;
        if (daysIns || goldIns)
        {
            if (daysIns && goldIns) ShowToast("剩余休息天数不足，金币不足");
            else if (daysIns) ShowToast("剩余休息天数不足");
            else ShowToast("金币不足");
            Debug.Log("天数或金币不足，无法享用盛宴！");
            return;
        }

        if (transitionUI != null)
        {
            transitionUI.ShowTransition("饱餐一顿，活力倍增，不过似乎有点喝多了", () =>
            {
                profile.currentRestDays -= 1;
                profile.ConsumeGold(50);
                profile.currentHp = profile.GetFinalMaxLife();
                profile.hasFeastBuff = true;
                RefreshPlayerStatusUI();
                Debug.Log("享用盛宴：消耗1天，花费50金币，血量全满，开启盛宴Buff。");
            });
        }
        else
        {
            profile.currentRestDays -= 1;
            profile.ConsumeGold(50);
            profile.currentHp = profile.GetFinalMaxLife();
            profile.hasFeastBuff = true;
            RefreshPlayerStatusUI();
            Debug.Log("享用盛宴：消耗1天，花费50金币，血量全满，开启盛宴Buff。");
        }
    }

    private void OnGatherInfoClicked()
    {
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;

        if (profile.hasPurchasedOpponentInfo)
        {
            ShowToast("情报已获取");
            return;
        }

        if (gatherInfoConfirmPanel != null)
        {
            gatherInfoConfirmPanel.SetActive(true);
        }
        else
        {
            ExecuteGatherInfo();
        }
    }

    private void ExecuteGatherInfo()
    {
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;

        if (profile.hasPurchasedOpponentInfo)
        {
            ShowToast("情报已获取");
            return;
        }

        if (profile.totalGold >= 30)
        {
            if (transitionUI != null)
            {
                transitionUI.ShowTransition("已获取下一场决斗所有对手的情报信息", () =>
                {
                    profile.ConsumeGold(30);
                    profile.hasPurchasedOpponentInfo = true;
                    RefreshPlayerStatusUI();
                    Debug.Log("打听情报成功：消耗 30 金币，已获取下一场决斗所有对手的情报信息。");
                });
            }
            else
            {
                profile.ConsumeGold(30);
                profile.hasPurchasedOpponentInfo = true;
                RefreshPlayerStatusUI();
                Debug.Log("打听情报成功：消耗 30 金币，已获取下一场决斗所有对手的情报信息。");
            }
        }
        else
        {
            ShowToast("金币不足");
            Debug.Log("金币不足，无法打听情报！");
        }
    }

    private void OnTaskDifficultyClicked(TaskDifficulty difficulty)
    {
        if (GameManager.Instance == null) return;
        
        bool isCompleted = false;
        if (difficulty == TaskDifficulty.Easy && GameManager.Instance.isEasyTaskCompleted) isCompleted = true;
        else if (difficulty == TaskDifficulty.Medium && GameManager.Instance.isMediumTaskCompleted) isCompleted = true;
        else if (difficulty == TaskDifficulty.Hard && GameManager.Instance.isHardTaskCompleted) isCompleted = true;
        else if (difficulty == TaskDifficulty.Extreme && GameManager.Instance.isExtremeTaskCompleted) isCompleted = true;

        if (isCompleted)
        {
            ShowToast("已完成该任务，下次休息日刷新");
            return;
        }

        var profile = GameManager.Instance.playerProfile;
        if (profile.currentRestDays < 1)
        {
            ShowToast("剩余休息天数不足");
            Debug.Log("天数不足，无法接任务！");
            return;
        }

        string diffName = "";
        switch (difficulty)
        {
            case TaskDifficulty.Easy: diffName = "简单"; break;
            case TaskDifficulty.Medium: diffName = "中等"; break;
            case TaskDifficulty.Hard: diffName = "困难"; break;
            case TaskDifficulty.Extreme: diffName = "极难"; break;
        }

        if (transitionUI != null)
        {
            transitionUI.ShowTransition($"准备进行【{diffName}】任务...", () =>
            {
                GameManager.Instance.StartTaskBattle(difficulty);
            });
        }
        else
        {
            GameManager.Instance.StartTaskBattle(difficulty);
        }
    }

    private void OnWaterfallClicked()
    {
        var profile = GameManager.Instance.playerProfile;
        if (profile.currentRestDays < 1)
        {
            ShowToast("剩余休息天数不足");
            Debug.Log("天数不足，无法瀑布冥想！");
            return;
        }

        int hpCost = Mathf.FloorToInt(profile.GetFinalMaxLife() * 0.2f);

        if (profile.currentHp > hpCost)
        {
            if (transitionUI != null)
            {
                // 预先随机结果，以便在遮罩显示时告知玩家
                string resultDesc = "";
                System.Action effectCallback = null;

                int roll = Random.Range(0, 100);
                if (roll < 30)
                {
                    resultDesc = "瀑布冥想：什么也没发生...";
                    effectCallback = () => {
                        profile.currentRestDays -= 1;
                        profile.ConsumeHpSafely(hpCost);
                    };
                }
                else if (roll < 70) // 40%
                {
                    int attr = Random.Range(0, 4);
                    string attrName = "";
                    System.Action attrAction = null;
                    switch (attr)
                    {
                        case 0: attrName = "力量"; attrAction = () => profile.baseStrength += 1; break;
                        case 1: attrName = "活力"; attrAction = () => profile.vitality += 1; break;
                        case 2: attrName = "耐力"; attrAction = () => profile.endurance += 1; break;
                        case 3: attrName = "精神"; attrAction = () => profile.baseMentality += 1; break;
                    }
                    resultDesc = $"瀑布冥想：{attrName} +1";
                    effectCallback = () => {
                        profile.currentRestDays -= 1;
                        profile.ConsumeHpSafely(hpCost);
                        attrAction?.Invoke();
                    };
                }
                else if (roll < 90) // 20%
                {
                    var lv1Skills = GetUpgradableSkills(profile, 1);
                    if (lv1Skills.Count > 0)
                    {
                        var target = lv1Skills[Random.Range(0, lv1Skills.Count)];
                        resultDesc = $"瀑布冥想：[{target.skillData.skillName}] 升到了 Lv.2";
                        effectCallback = () => {
                            profile.currentRestDays -= 1;
                            profile.ConsumeHpSafely(hpCost);
                            target.level++;
                        };
                    }
                    else
                    {
                        resultDesc = "瀑布冥想：什么也没发生...";
                        effectCallback = () => {
                            profile.currentRestDays -= 1;
                            profile.ConsumeHpSafely(hpCost);
                        };
                    }
                }
                else // 10%
                {
                    var lv2Skills = GetUpgradableSkills(profile, 2);
                    if (lv2Skills.Count > 0)
                    {
                        var target = lv2Skills[Random.Range(0, lv2Skills.Count)];
                        resultDesc = $"瀑布冥想：[{target.skillData.skillName}] 升到了 Lv.3";
                        effectCallback = () => {
                            profile.currentRestDays -= 1;
                            profile.ConsumeHpSafely(hpCost);
                            target.level++;
                        };
                    }
                    else
                    {
                        resultDesc = "瀑布冥想：什么也没发生...";
                        effectCallback = () => {
                            profile.currentRestDays -= 1;
                            profile.ConsumeHpSafely(hpCost);
                        };
                    }
                }

                transitionUI.ShowTransition(resultDesc, () =>
                {
                    effectCallback?.Invoke();
                    RefreshPlayerStatusUI();
                });
            }
            else
            {
                // 无过渡逻辑（原逻辑）
                profile.currentRestDays -= 1;
                profile.ConsumeHpSafely(hpCost);
                
                int roll = Random.Range(0, 100);
                if (roll < 30) Debug.Log($"瀑布冥想：消耗1天、{hpCost}生命，什么也没发生...");
                else if (roll < 70) // 40%
                {
                    int attr = Random.Range(0, 4);
                    switch (attr)
                    {
                        case 0: profile.baseStrength += 1; break;
                        case 1: profile.vitality += 1; break;
                        case 2: profile.endurance += 1; break;
                        case 3: profile.baseMentality += 1; break;
                    }
                }
                else if (roll < 90) // 20%
                {
                    var lv1Skills = GetUpgradableSkills(profile, 1);
                    if (lv1Skills.Count > 0) lv1Skills[Random.Range(0, lv1Skills.Count)].level++;
                }
                else // 10%
                {
                    var lv2Skills = GetUpgradableSkills(profile, 2);
                    if (lv2Skills.Count > 0) lv2Skills[Random.Range(0, lv2Skills.Count)].level++;
                }
                RefreshPlayerStatusUI();
            }
        }
        else Debug.Log("生命体征过低，无法承受瀑布的冲击！");
    }

    private void OnTempleClicked()
    {
        var profile = GameManager.Instance.playerProfile;
        bool goldIns = profile.totalGold < 50;
        if (goldIns)
        {
            ShowToast("金币不足");
            Debug.Log("金币不足，无法访问遗忘神庙！");
            return;
        }

        int returnedPoints = profile.vitality + profile.endurance + profile.baseStrength + profile.baseMentality;
        string desc = $"遗忘神庙：洗去了凡尘的记忆。\n返还了 {returnedPoints} 点属性点！";

        if (transitionUI != null)
        {
            transitionUI.ShowTransition(desc, () =>
            {
                profile.ConsumeGold(50);
                profile.vitality = 0;
                profile.endurance = 0;
                profile.baseStrength = 0;
                profile.baseMentality = 0;
                profile.unallocatedPoints += returnedPoints;

                if (profile.currentHp > profile.GetFinalMaxLife())
                    profile.currentHp = profile.GetFinalMaxLife();
                if (profile.currentStamina > profile.GetFinalMaxStamina())
                    profile.currentStamina = profile.GetFinalMaxStamina();

                Debug.Log($"遗忘神庙：消耗50金币。返还 {returnedPoints} 点自由属性点。");
                RefreshPlayerStatusUI();
            });
        }
        else
        {
            profile.ConsumeGold(50);
            profile.vitality = 0;
            profile.endurance = 0;
            profile.baseStrength = 0;
            profile.baseMentality = 0;
            profile.unallocatedPoints += returnedPoints;

            if (profile.currentHp > profile.GetFinalMaxLife())
                profile.currentHp = profile.GetFinalMaxLife();
            if (profile.currentStamina > profile.GetFinalMaxStamina())
                profile.currentStamina = profile.GetFinalMaxStamina();

            RefreshPlayerStatusUI();
        }
    }



    private void OnTimeStatueClicked()
    {
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;

        if (profile.totalGold >= 50)
        {
            profile.ConsumeGold(50);
            GameManager.Instance.SaveSpecialGame();

            if (transitionUI != null)
            {
                transitionUI.ShowTransition("神像发出了神秘的光芒", () =>
                {
                    RefreshPlayerStatusUI();
                });
            }
            else
            {
                RefreshPlayerStatusUI();
            }
            Debug.Log("时光神像：消耗50金币完成特殊存档。");
        }
        else
        {
            ShowToast("金币不足");
            Debug.Log("金币不足，无法启用时光神像进行特殊存档！");
        }
    }

    private void UpdateTimeStatueButtonState()
    {
        if (timeStatueBtn == null) return;
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;

        bool hasGold = GameManager.Instance.playerProfile.totalGold >= 50;

        SetButtonVisualState(timeStatueBtn, hasGold);
    }

    private Coroutine currentToastCoroutine;

    public void ShowToast(string message)
    {
        if (tipPanel == null || tipText == null)
        {
            Debug.LogWarning("提示面板未绑定，提示内容：" + message);
            return;
        }

        tipText.text = message;
        tipPanel.SetActive(true);
        if (tipCanvasGroup != null)
        {
            tipCanvasGroup.alpha = 1f;
        }

        if (currentToastCoroutine != null) StopCoroutine(currentToastCoroutine);
        currentToastCoroutine = StartCoroutine(ToastRoutine());
    }

    private System.Collections.IEnumerator ToastRoutine()
    {
        // 出现 1 秒
        yield return new WaitForSeconds(1.0f);

        // 在 1 秒内淡出
        float elapsed = 0f;
        float duration = 1.0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            if (tipCanvasGroup != null)
            {
                tipCanvasGroup.alpha = Mathf.Clamp01(1f - (elapsed / duration));
            }
            yield return null;
        }

        if (tipCanvasGroup != null) tipCanvasGroup.alpha = 0f;
        if (tipPanel != null) tipPanel.SetActive(false);
    }

    private System.Collections.Generic.Dictionary<Button, ColorBlock> originalColors = new System.Collections.Generic.Dictionary<Button, ColorBlock>();

    private void SetButtonVisualState(Button btn, bool isConditionMet)
    {
        if (btn == null) return;

        if (!originalColors.ContainsKey(btn))
        {
            originalColors[btn] = btn.colors;
        }

        var defaultColors = originalColors[btn];
        if (isConditionMet)
        {
            btn.colors = defaultColors;
        }
        else
        {
            ColorBlock disabledBlock = defaultColors;
            Color disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f); // 半透明灰色
            disabledBlock.normalColor = disabledColor;
            disabledBlock.highlightedColor = disabledColor;
            disabledBlock.pressedColor = disabledColor;
            disabledBlock.selectedColor = disabledColor;
            btn.colors = disabledBlock;
        }
    }

    private void UpdateButtonsVisualState()
    {
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;

        // 1. restBtn: 1 day, 0 gold
        SetButtonVisualState(restBtn, profile.currentRestDays >= 1);

        // 2. workoutBtn: 2 days, 0 gold
        SetButtonVisualState(workoutBtn, profile.currentRestDays >= 2);

        // 3. waterfallBtn: 1 day, 0 gold
        SetButtonVisualState(waterfallBtn, profile.currentRestDays >= 1);

        // 4. templeBtn: 50 gold (no rest days)
        SetButtonVisualState(templeBtn, profile.totalGold >= 50);

        // 5. drinkBtn: 1 day, 20 gold
        SetButtonVisualState(drinkBtn, profile.currentRestDays >= 1 && profile.totalGold >= 20);

        // 5b. feastBtn: 1 day, 50 gold
        SetButtonVisualState(feastBtn, profile.currentRestDays >= 1 && profile.totalGold >= 50);

        // 6. gatherInfoBtn: 0 days, 30 gold
        bool infoAvail = profile.totalGold >= 30 && !profile.hasPurchasedOpponentInfo;
        SetButtonVisualState(gatherInfoBtn, infoAvail);

        // 7. tasks: 1 day, 0 gold
        bool easyAvail = profile.currentRestDays >= 1 && !GameManager.Instance.isEasyTaskCompleted;
        bool medAvail = profile.currentRestDays >= 1 && !GameManager.Instance.isMediumTaskCompleted;
        bool hardAvail = profile.currentRestDays >= 1 && !GameManager.Instance.isHardTaskCompleted;
        bool extAvail = profile.currentRestDays >= 1 && !GameManager.Instance.isExtremeTaskCompleted;

        SetButtonVisualState(taskEasyBtn, easyAvail);
        SetButtonVisualState(taskMediumBtn, medAvail);
        SetButtonVisualState(taskHardBtn, hardAvail);
        SetButtonVisualState(taskExtremeBtn, extAvail);

        UpdateTimeStatueButtonState();
        UpdateShopUpgradeButtonState();
    }

    private System.Collections.Generic.List<SkillSlot> GetUpgradableSkills(PlayerProfile profile, int levelReq)
    {
        var list = new System.Collections.Generic.List<SkillSlot>();
        if (profile.equippedAttackSkills != null) list.AddRange(profile.equippedAttackSkills);
        if (profile.equippedDefendSkills != null) list.AddRange(profile.equippedDefendSkills);
        if (profile.equippedSpecialSkills != null) list.AddRange(profile.equippedSpecialSkills);
        if (profile.storageSkillsAndItems != null) list.AddRange(profile.storageSkillsAndItems);

        list.RemoveAll(s => s == null || s.skillData == null || s.skillData.skillType == SkillType.Item || s.level != levelReq);
        return list;
    }

    private bool canHideTooltipThisFrame = false;

    private void ClearAllTooltips()
    {
        if (easyTooltipRoot != null) { foreach (Transform child in easyTooltipRoot) Destroy(child.gameObject); }
        if (mediumTooltipRoot != null) { foreach (Transform child in mediumTooltipRoot) Destroy(child.gameObject); }
        if (hardTooltipRoot != null) { foreach (Transform child in hardTooltipRoot) Destroy(child.gameObject); }
        if (extremeTooltipRoot != null) { foreach (Transform child in extremeTooltipRoot) Destroy(child.gameObject); }
        if (tooltipRoot != null) { foreach (Transform child in tooltipRoot) Destroy(child.gameObject); }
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
                        ClearAllTooltips();
                        canHideTooltipThisFrame = false;
                    }
                }
            }
        }
    }

    public void RefreshTaskBoardUI()
    {
        if (GameManager.Instance == null) return;

        SpawnTaskRewardItem(easyRewardParent, GameManager.Instance.taskEasyReward, easyTooltipRoot);
        SpawnTaskRewardItem(mediumRewardParent, GameManager.Instance.taskMediumReward, mediumTooltipRoot);
        SpawnTaskRewardItem(hardRewardParent, GameManager.Instance.taskHardReward, hardTooltipRoot);
        SpawnTaskRewardItem(extremeRewardParent, GameManager.Instance.taskExtremeReward, extremeTooltipRoot);

        // Keep them interactable to allow clicking and displaying toast
        if (taskEasyBtn) taskEasyBtn.interactable = true;
        if (taskMediumBtn) taskMediumBtn.interactable = true;
        if (taskHardBtn) taskHardBtn.interactable = true;
        if (taskExtremeBtn) taskExtremeBtn.interactable = true;
    }

    private void SpawnTaskRewardItem(Transform parent, LevelExtraRewardEntry entry, Transform targetTooltipRoot)
    {
        if (parent == null) return;

        // 清理旧内容
        foreach (Transform child in parent)
            Destroy(child.gameObject);

        if (entry == null || rewardItemPrefab == null) return;

        // 实例化并初始化
        GameObject go = Instantiate(rewardItemPrefab, parent);
        LevelRewardItemUI ui = go.GetComponent<LevelRewardItemUI>();
        if (ui != null)
            ui.Setup(entry, true, (e, b) => OnRewardItemClicked(e, targetTooltipRoot));
    }

    private void OnRewardItemClicked(LevelExtraRewardEntry entry, Transform targetTooltipRoot)
    {
        Transform activeRoot = targetTooltipRoot != null ? targetTooltipRoot : tooltipRoot;
        if (entry == null || rewardTooltipPanel == null || activeRoot == null) return;

        canHideTooltipThisFrame = false;
        rewardTooltipPanel.SetActive(true);
        StartCoroutine(EnableHideTooltipNextFrame());

        ClearAllTooltips();

        if (entry.rewardType == LevelExtraRewardEntry.RewardType.Equipment && entry.equipment != null)
        {
            if (shopEquipPrefab != null)
            {
                GameObject go = Instantiate(shopEquipPrefab, activeRoot);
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
                GameObject go = Instantiate(shopSkillPrefab, activeRoot);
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
                GameObject go = Instantiate(shopSkillPrefab, activeRoot);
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

    private System.Collections.IEnumerator EnableHideTooltipNextFrame()
    {
        yield return null;
        canHideTooltipThisFrame = true;
    }

    private bool IsPointerOverTooltip()
    {
        if (easyTooltipRoot != null && easyTooltipRoot.childCount > 0 && IsPointerOverObject(easyTooltipRoot.gameObject)) return true;
        if (mediumTooltipRoot != null && mediumTooltipRoot.childCount > 0 && IsPointerOverObject(mediumTooltipRoot.gameObject)) return true;
        if (hardTooltipRoot != null && hardTooltipRoot.childCount > 0 && IsPointerOverObject(hardTooltipRoot.gameObject)) return true;
        if (extremeTooltipRoot != null && extremeTooltipRoot.childCount > 0 && IsPointerOverObject(extremeTooltipRoot.gameObject)) return true;
        if (tooltipRoot != null && tooltipRoot.childCount > 0 && IsPointerOverObject(tooltipRoot.gameObject)) return true;
        return false;
    }

    private bool IsPointerOverObject(GameObject go)
    {
        if (go == null) return false;
        var ped = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
        ped.position = Input.mousePosition;
        var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, results);
        foreach (var r in results)
        {
            if (r.gameObject == go || r.gameObject.transform.IsChildOf(go.transform))
                return true;
        }
        return false;
    }

    private void UpdateShopUpgradeButtonState()
    {
        if (shopUpgradeBtn == null) return;
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;

        var profile = GameManager.Instance.playerProfile;
        if (profile.shopLevel >= 2)
        {
            shopUpgradeBtn.gameObject.SetActive(false);
        }
        else
        {
            shopUpgradeBtn.gameObject.SetActive(true);
            SetUpgradeButtonVisualState(profile.totalGold >= 100);
        }
    }

    private void SetUpgradeButtonVisualState(bool isConditionMet)
    {
        if (shopUpgradeBtn == null) return;

        if (originalUpgradeBtnColors == null)
        {
            originalUpgradeBtnColors = shopUpgradeBtn.colors;
        }

        var defaultColors = originalUpgradeBtnColors.Value;
        if (isConditionMet)
        {
            shopUpgradeBtn.colors = defaultColors;
        }
        else
        {
            ColorBlock disabledBlock = defaultColors;
            Color disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f); // 半透明灰色
            disabledBlock.normalColor = disabledColor;
            disabledBlock.highlightedColor = disabledColor;
            disabledBlock.pressedColor = disabledColor;
            disabledBlock.selectedColor = disabledColor;
            shopUpgradeBtn.colors = disabledBlock;
        }
    }

    private void OnUpgradeShopClicked()
    {
        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;

        if (profile.totalGold < 100)
        {
            ShowToast("金币不足");
            return;
        }

        if (transitionUI != null)
        {
            transitionUI.ShowTransition("商店中的商品种类增加了", () =>
            {
                if (profile.ConsumeGold(100))
                {
                    profile.shopLevel = 2;
                    GameManager.Instance.RefreshAllCategorizedShops(false);
                    GameManager.Instance.SaveGame();
                    RefreshPlayerStatusUI();
                }
            });
        }
        else
        {
            if (profile.ConsumeGold(100))
            {
                profile.shopLevel = 2;
                GameManager.Instance.RefreshAllCategorizedShops(false);
                GameManager.Instance.SaveGame();
                ShowToast("商店升级成功！商品种类增加了");
                RefreshPlayerStatusUI();
            }
        }
    }
}