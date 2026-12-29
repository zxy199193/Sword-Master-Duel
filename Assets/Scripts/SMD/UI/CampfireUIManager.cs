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

    private StageNodeMapData currentStage;
    private RunFlowManager runFlow;
    private bool actionTaken = false;
    private bool currentCanShowK1 = false;

    public void ShowCampfire(StageNodeMapData stage, bool canShowK1, RunFlowManager flow)
    {
        currentStage = stage;
        runFlow = flow;
        actionTaken = false;
        currentCanShowK1 = canShowK1;

        gameObject.SetActive(true);
        if (k1ChoicePanel != null) k1ChoicePanel.SetActive(false);
        SetStoveLit(false);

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
                runFlow.ExecuteCampfireRestHeal(currentStage);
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
                // P1-Batch2：隐藏营地主面板防穿透，复用统一自选淬招弹窗；取消不扣炭不耗行动权
                gameObject.SetActive(false);
                runFlow.PresentSkillUpgradePicker(currentStage.campfireUpgradeCoalCost, (upgraded, msg) =>
                {
                    gameObject.SetActive(true);
                    if (upgraded)
                    {
                        actionTaken = true;
                        SetStoveLit(true);
                        if (campNpcLineText != null && !string.IsNullOrEmpty(msg))
                            campNpcLineText.text = msg;
                    }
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
                gameObject.SetActive(false);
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
            runFlow.ExecuteK1EmberSacrifice(new K1SacrificeOption());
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
        runFlow.ExecuteK1EmberSacrifice(opt);
        SetStoveLit(true);
        if (campNpcLineText != null) campNpcLineText.text = "余烬种燃起，镇岁剑发出低沉一鸣。";
        RefreshButtons(false);
    }

    private void SetStoveLit(bool lit)
    {
        if (stoveLitVisual != null) stoveLitVisual.SetActive(lit);
        if (stoveUnlitVisual != null) stoveUnlitVisual.SetActive(!lit);
    }

    private void RefreshButtons(bool canShowK1)
    {
        var profile = GameManager.Instance?.playerProfile;
        if (restHealBtn != null)
        {
            restHealBtn.interactable = !actionTaken;
            if (profile != null && currentStage != null)
            {
                int restHeal = Mathf.Max(5, Mathf.RoundToInt(profile.GetFinalMaxLife() * currentStage.campfireHealPct));
                SetButtonLabel(restHealBtn, $"烤火喘息（回+{restHeal}HP·修满护甲）");
            }
        }
        if (upgradeSkillBtn != null)
        {
            upgradeSkillBtn.interactable = !actionTaken && profile != null && currentStage != null &&
                                           profile.totalGold >= currentStage.campfireUpgradeCoalCost &&
                                           runFlow != null && runFlow.HasUpgradeableDeckSkill(profile);
            if (currentStage != null)
            {
                SetButtonLabel(upgradeSkillBtn, $"炉边淬招（{currentStage.campfireUpgradeCoalCost}黑炭自选升阶）");
            }
        }
        if (drinkWaterBtn != null)
        {
            drinkWaterBtn.interactable = !actionTaken && profile != null && profile.cleanWater >= 1;
            if (profile != null && currentStage != null)
            {
                int waterHeal = Mathf.Max(10, Mathf.RoundToInt(profile.GetFinalMaxLife() * currentStage.campfireWaterHealPct));
                SetButtonLabel(drinkWaterBtn, $"饮水调息（耗1水回+{waterHeal}HP·修满甲·集中）");
            }
        }
        if (k1EmberSacrificeBtn != null)
            k1EmberSacrificeBtn.interactable = !actionTaken && canShowK1;
    }

    private static void SetButtonLabel(Button btn, string label)
    {
        if (btn == null) return;
        Text txt = btn.GetComponentInChildren<Text>(true);
        if (txt != null) txt.text = label;
    }
}
