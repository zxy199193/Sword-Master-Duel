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

    public void ShowCampfire(StageNodeMapData stage, bool canShowK1, RunFlowManager flow)
    {
        currentStage = stage;
        runFlow = flow;
        actionTaken = false;

        gameObject.SetActive(true);
        if (k1ChoicePanel != null) k1ChoicePanel.SetActive(false);
        SetStoveLit(false);

        if (campNpcLineText != null)
            campNpcLineText.text = canShowK1
                ? "牢煤：「你要投火？那随便你。」"
                : "牢煤：「火还暖着……嘶，这灰真痒。」";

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
                if (actionTaken) return;
                if (runFlow.ExecuteCampfireUpgradeRandomOrFirstSkill(currentStage))
                {
                    actionTaken = true;
                    SetStoveLit(true);
                    RefreshButtons(canShowK1);
                }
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
        actionTaken = true;
        if (k1ChoicePanel != null) k1ChoicePanel.SetActive(false);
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
        if (restHealBtn != null) restHealBtn.interactable = !actionTaken;
        if (upgradeSkillBtn != null)
            upgradeSkillBtn.interactable = !actionTaken && profile != null && currentStage != null && profile.totalGold >= currentStage.campfireUpgradeCoalCost;
        if (drinkWaterBtn != null)
            drinkWaterBtn.interactable = !actionTaken && profile != null && profile.cleanWater >= 1;
        if (k1EmberSacrificeBtn != null)
            k1EmberSacrificeBtn.interactable = !actionTaken && canShowK1;
    }
}
