using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 第 5 步必经「熄炉营地」控制器（对应 UI_Contract_M1 第 5.3 节 & 6-1A K1 投火点种）。
/// </summary>
public class CampfireUIManager : MonoBehaviour
{
    [Header("常规休整动作（单选其一）")]
    public Button restHealBtn;
    public Button upgradeSkillBtn;
    public Button drinkWaterBtn;

    [Header("K1 投火点种（首通后永久解锁显现）")]
    public Button k1EmberSacrificeBtn;
    public GameObject k1ChoicePanel;
    public Button k1OptionABtn;
    public Button k1OptionBBtn;
    public Text k1OptionALabel;
    public Text k1OptionBLabel;

    [Header("残炉双态与营地 NPC 短句")]
    public GameObject stoveLitVisual;
    public GameObject stoveUnlitVisual;
    public Text campNpcLineText;
    public Button leaveCampBtn;

    [Header("P2-B 场景化顶栏与旧底板收起")]
    public InRunTopBarUI inRunTopBar;
    public Button quickLeaveBtn;
    public GameObject legacyBackdropToHide;
    public GameObject legacyVisualAreaToHide;

    private StageNodeMapData currentStage;
    private RunFlowManager runFlow;
    private bool actionTaken = false;
    private bool currentCanShowK1 = false;
    private string completedActionKey = "";

    public void Hide()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopAmbienceLoop(0.5f);
            AudioManager.Instance.SetBgmContextDucking(1.0f, 0.4f);
        }
        gameObject.SetActive(false);
    }

    public void ShowCampfire(StageNodeMapData stage, bool canShowK1, RunFlowManager flow)
    {
        currentStage = stage;
        runFlow = flow;
        actionTaken = false;
        completedActionKey = "";
        currentCanShowK1 = canShowK1;

        gameObject.SetActive(true);
        if (k1ChoicePanel != null) k1ChoicePanel.SetActive(false);
        if (legacyBackdropToHide != null) legacyBackdropToHide.SetActive(false);
        if (legacyVisualAreaToHide != null) legacyVisualAreaToHide.SetActive(false);
        if (inRunTopBar != null)
        {
            if (inRunTopBar.gameObject != gameObject) inRunTopBar.gameObject.SetActive(true);
            inRunTopBar.Refresh();
        }
        SetStoveLit(false);
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.Default);
            AudioManager.Instance.SetBgmContextDucking(0.28f, 0.6f);
        }

        if (campNpcLineText != null)
        {
            string fallback = canShowK1
                ? "牢煤：「你要投火？那随便你。」"
                : "牢煤：「火还暖着……嘶，这灰真痒。」";
            campNpcLineText.text = runFlow != null
                ? runFlow.GetFormattedDialogueLine("DLG-NPC05-CAMP", canShowK1 ? 1 : 0, fallback)
                : fallback;
        }

        BindActions(canShowK1);
        RefreshButtons(canShowK1);
    }

    private void BindActions(bool canShowK1)
    {
        if (restHealBtn != null)
        {
            restHealBtn.onClick.RemoveAllListeners();
            restHealBtn.onClick.AddListener(() =>
            {
                if (actionTaken) return;
                actionTaken = true;
                completedActionKey = "REST";
                runFlow.ExecuteCampfireRestHeal(currentStage);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCampfireIgniteSound();
                SetStoveLit(true);
                RefreshButtons(canShowK1);
            });
        }

        if (upgradeSkillBtn != null)
        {
            upgradeSkillBtn.onClick.RemoveAllListeners();
            upgradeSkillBtn.onClick.AddListener(() =>
            {
                if (actionTaken || currentStage == null || runFlow == null) return;
                // P1-Batch2 + P2-B：隐藏营地主面板防穿透，复用统一自选淬招弹窗；升级成功接展示卡
                gameObject.SetActive(false);
                runFlow.PresentSkillUpgradePicker(currentStage.campfireUpgradeCoalCost, (upgraded, msg, upgradedSlot) =>
                {
                    if (upgraded)
                    {
                        actionTaken = true;
                        completedActionKey = "UPGRADE";
                        if (AudioManager.Instance != null) AudioManager.Instance.PlayCampfireIgniteSound();
                        SetStoveLit(true);
                        if (campNpcLineText != null && !string.IsNullOrEmpty(msg))
                            campNpcLineText.text = msg;

                        if (upgradedSlot != null && upgradedSlot.skillData != null)
                        {
                            LootRevealPayload payload = LootRevealPayload.FromSkill(
                                upgradedSlot.skillData, upgradedSlot.level, "炉边淬招",
                                $"已升至 Lv.{upgradedSlot.level}", runFlow.GetStatusDatabasePublic());
                            runFlow.ShowLootReveal(payload, () =>
                            {
                                gameObject.SetActive(true);
                                RefreshButtons(canShowK1);
                            });
                            return;
                        }
                    }
                    gameObject.SetActive(true);
                    RefreshButtons(canShowK1);
                });
            });
        }

        if (drinkWaterBtn != null)
        {
            drinkWaterBtn.onClick.RemoveAllListeners();
            drinkWaterBtn.onClick.AddListener(() =>
            {
                if (actionTaken) return;
                if (runFlow.ExecuteCampfireDrinkWater(currentStage))
                {
                    actionTaken = true;
                    completedActionKey = "WATER";
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayWaterDrinkSound();
                    SetStoveLit(true);
                    RefreshButtons(canShowK1);
                }
            });
        }

        if (k1EmberSacrificeBtn != null)
        {
            k1EmberSacrificeBtn.gameObject.SetActive(canShowK1);
            k1EmberSacrificeBtn.onClick.RemoveAllListeners();
            k1EmberSacrificeBtn.onClick.AddListener(OpenK1SacrificeChoices);
        }

        if (leaveCampBtn != null)
        {
            leaveCampBtn.onClick.RemoveAllListeners();
            leaveCampBtn.onClick.AddListener(() =>
            {
                Hide();
                runFlow.AdvanceStepAfterNonCombatNode();
            });
        }

        if (quickLeaveBtn != null)
        {
            quickLeaveBtn.onClick.RemoveAllListeners();
            quickLeaveBtn.onClick.AddListener(() =>
            {
                Hide();
                runFlow.AdvanceStepAfterNonCombatNode();
            });
        }
    }

    private void OpenK1SacrificeChoices()
    {
        if (actionTaken || currentStage == null) return;
        if (k1ChoicePanel == null || currentStage.k1SacrificeOptions == null || currentStage.k1SacrificeOptions.Count == 0)
        {
            actionTaken = true;
            completedActionKey = "K1";
            runFlow.ExecuteK1EmberSacrifice(new K1SacrificeOption());
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDistantSwordResonanceSound();
            SetStoveLit(true);
            RefreshButtons(false);
            return;
        }

        k1ChoicePanel.SetActive(true);
        var optA = currentStage.k1SacrificeOptions[0];
        var optB = currentStage.k1SacrificeOptions.Count > 1 ? currentStage.k1SacrificeOptions[1] : optA;

        if (k1OptionALabel != null) k1OptionALabel.text = optA.label;
        if (k1OptionBLabel != null) k1OptionBLabel.text = optB.label;

        if (k1OptionABtn != null)
        {
            k1OptionABtn.onClick.RemoveAllListeners();
            k1OptionABtn.onClick.AddListener(() => ConfirmK1Choice(optA));
        }
        if (k1OptionBBtn != null)
        {
            k1OptionBBtn.onClick.RemoveAllListeners();
            k1OptionBBtn.onClick.AddListener(() => ConfirmK1Choice(optB));
        }
    }

    private void ConfirmK1Choice(K1SacrificeOption opt)
    {
        if (actionTaken || runFlow == null) return;
        if (k1ChoicePanel != null) k1ChoicePanel.SetActive(false);

        // P1-Batch3 #5-F3：弃器投炉改为自选弹窗（先隐营地主面板防穿透，取消不耗行动权不点炉）
        if (opt != null && opt.sacrificeType == K1SacrificeType.DestroyRelicOrDowngradeSkill)
        {
            gameObject.SetActive(false);
            runFlow.PresentK1SacrificePicker(opt, (confirmed, msg) =>
            {
                gameObject.SetActive(true);
                if (confirmed)
                {
                    actionTaken = true;
                    completedActionKey = "K1";
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayDistantSwordResonanceSound();
                    SetStoveLit(true);
                    if (campNpcLineText != null && !string.IsNullOrEmpty(msg)) campNpcLineText.text = msg;
                    RefreshButtons(false);
                }
                else
                {
                    RefreshButtons(currentCanShowK1);
                }
            });
            return;
        }

        actionTaken = true;
        completedActionKey = "K1";
        runFlow.ExecuteK1EmberSacrifice(opt);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDistantSwordResonanceSound();
        SetStoveLit(true);
        if (campNpcLineText != null) campNpcLineText.text = "余烬种燃起，镇岁剑发出低沉一鸣。";
        RefreshButtons(false);
    }

    private void SetStoveLit(bool lit)
    {
        if (stoveLitVisual != null) stoveLitVisual.SetActive(lit);
        if (stoveUnlitVisual != null) stoveUnlitVisual.SetActive(!lit);
        if (lit && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayAmbienceLoop(AudioManager.Instance.campfireLoopClip, 0.6f, 0.60f);
        }
        GameManager.Instance?.SetStageVisualMode(GameManager.StageVisualMode.CampfireLaomei, campfireLit: lit);
    }

    private void RefreshButtons(bool canShowK1)
    {
        var profile = GameManager.Instance?.playerProfile;
        if (inRunTopBar != null) inRunTopBar.Refresh();

        if (restHealBtn != null)
        {
            string baseLabel = profile != null && currentStage != null
                ? $"烤火喘息（回+{Mathf.Max(5, Mathf.RoundToInt(profile.GetFinalMaxLife() * currentStage.campfireHealPct))}HP·修满护甲）"
                : "烤火喘息";
            if (completedActionKey == "REST")
                SMDButtonVisualStyle.Apply(restHealBtn, SMDButtonVisualState.Completed, "✓ 已完成 · 烤火喘息");
            else if (actionTaken)
                SMDButtonVisualStyle.Apply(restHealBtn, SMDButtonVisualState.Unavailable, baseLabel);
            else
                SMDButtonVisualStyle.Apply(restHealBtn, SMDButtonVisualState.Available, baseLabel);
        }

        if (upgradeSkillBtn != null)
        {
            int coalCost = currentStage != null ? currentStage.campfireUpgradeCoalCost : 0;
            string baseLabel = $"炉边淬招（{coalCost}黑炭自选升阶）";
            bool hasUpgradeable = runFlow != null && runFlow.HasUpgradeableDeckSkill(profile);
            bool enoughCoal = profile != null && profile.totalGold >= coalCost;

            if (completedActionKey == "UPGRADE")
                SMDButtonVisualStyle.Apply(upgradeSkillBtn, SMDButtonVisualState.Completed, "✓ 已完成 · 炉边淬招");
            else if (actionTaken)
                SMDButtonVisualStyle.Apply(upgradeSkillBtn, SMDButtonVisualState.Unavailable, baseLabel);
            else if (!hasUpgradeable)
                SMDButtonVisualStyle.Apply(upgradeSkillBtn, SMDButtonVisualState.Unavailable, $"{baseLabel} <color=#D93829>已满阶</color>");
            else if (!enoughCoal)
                SMDButtonVisualStyle.Apply(upgradeSkillBtn, SMDButtonVisualState.Unavailable, $"{baseLabel} <color=#D93829>差 {coalCost - (profile != null ? profile.totalGold : 0)} 炭</color>");
            else
                SMDButtonVisualStyle.Apply(upgradeSkillBtn, SMDButtonVisualState.Available, baseLabel);
        }

        if (drinkWaterBtn != null)
        {
            string baseLabel = profile != null && currentStage != null
                ? $"饮水调息（耗1水回+{Mathf.Max(10, Mathf.RoundToInt(profile.GetFinalMaxLife() * currentStage.campfireWaterHealPct))}HP·修满甲·集中）"
                : "饮水调息";
            bool hasWater = profile != null && profile.cleanWater >= 1;

            if (completedActionKey == "WATER")
                SMDButtonVisualStyle.Apply(drinkWaterBtn, SMDButtonVisualState.Completed, "✓ 已完成 · 饮水调息");
            else if (actionTaken)
                SMDButtonVisualStyle.Apply(drinkWaterBtn, SMDButtonVisualState.Unavailable, baseLabel);
            else if (!hasWater)
                SMDButtonVisualStyle.Apply(drinkWaterBtn, SMDButtonVisualState.Unavailable, $"{baseLabel} <color=#D93829>净水不足</color>");
            else
                SMDButtonVisualStyle.Apply(drinkWaterBtn, SMDButtonVisualState.Available, baseLabel);
        }

        if (k1EmberSacrificeBtn != null)
        {
            if (completedActionKey == "K1")
            {
                k1EmberSacrificeBtn.gameObject.SetActive(true);
                SMDButtonVisualStyle.Apply(k1EmberSacrificeBtn, SMDButtonVisualState.Completed, "✓ 已完成 · 投火点种");
            }
            else
            {
                k1EmberSacrificeBtn.gameObject.SetActive(canShowK1);
                if (canShowK1)
                {
                    SMDButtonVisualStyle.Apply(
                        k1EmberSacrificeBtn,
                        actionTaken ? SMDButtonVisualState.Unavailable : SMDButtonVisualState.Primary,
                        "投火点种");
                }
            }
        }

        if (leaveCampBtn != null)
        {
            if (actionTaken)
                SMDButtonVisualStyle.Apply(leaveCampBtn, SMDButtonVisualState.Primary, "离开营地 · 迎战关底");
            else
                SMDButtonVisualStyle.Apply(leaveCampBtn, SMDButtonVisualState.Available, "直接离开");
        }

        if (quickLeaveBtn != null)
        {
            quickLeaveBtn.gameObject.SetActive(!actionTaken);
            if (!actionTaken) SMDButtonVisualStyle.Apply(quickLeaveBtn, SMDButtonVisualState.Available, "直接离开");
        }
    }
}
