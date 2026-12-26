using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 1A 单关 6 步断剑道节点选路界面控制器（对应 UI_Contract_M1 第 5.2 节）。
/// </summary>
public class StageRouteUIManager : MonoBehaviour
{
    [Header("关卡标题与状态栏")]
    public Text stageTitleText;
    public Text coalText;
    public Text waterText;
    public Text hpText;
    public Text armorText;

    [Header("6 步节点按钮 (A主路 / B分岔路)")]
    public Button[] stepButtonsA = new Button[6];
    public Button[] stepButtonsB = new Button[6];
    public Text[] stepLabelsA = new Text[6];
    public Text[] stepLabelsB = new Text[6];

    [Header("K1 余烬种槽")]
    public Image[] emberSeedIcons = new Image[3];

    [Header("S1 永久解锁后剑门二选一弹窗")]
    public GameObject swordGateChoicePanel;
    public Button enterSwordGateBtn;
    public Button stopAndClearBtn;

    private Action onEnterSwordGate;
    private Action onStopAndClear;

    public void ShowRoute()
    {
        gameObject.SetActive(true);
        if (swordGateChoicePanel != null) swordGateChoicePanel.SetActive(false);
        RefreshUI();
    }

    public void HideRoute()
    {
        gameObject.SetActive(false);
    }

    public void RefreshUI()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.RunSave == null || gm.RunFlow == null) return;

        StageNodeMapData stage = gm.RunFlow.GetCurrentStageMap();
        var profile = gm.playerProfile;

        if (stageTitleText != null)
            stageTitleText.text = stage != null ? $"第 {stage.stageOrder} 关 · {stage.stageName}" : "断剑道";
        if (coalText != null) coalText.text = profile.totalGold.ToString();
        if (waterText != null) waterText.text = profile.cleanWater.ToString();
        if (hpText != null) hpText.text = $"{profile.currentHp}/{profile.GetFinalMaxLife()}";
        if (armorText != null) armorText.text = profile.currentExtraLife.ToString();

        bool showSeeds = gm.MetaSave != null && (gm.MetaSave.hasNormalCleared || gm.MetaSave.swordGatePermanentlyUnlocked);
        if (emberSeedIcons != null)
        {
            for (int i = 0; i < emberSeedIcons.Length; i++)
            {
                if (emberSeedIcons[i] == null) continue;
                emberSeedIcons[i].gameObject.SetActive(showSeeds);
                bool lit = gm.MetaSave.swordGatePermanentlyUnlocked ||
                           (gm.RunSave.emberSeedsLit != null && i < gm.RunSave.emberSeedsLit.Length && gm.RunSave.emberSeedsLit[i]);
                emberSeedIcons[i].color = lit ? new Color(0.85f, 0.22f, 0.16f) : new Color(0.35f, 0.35f, 0.35f);
            }
        }

        int activeStep = gm.RunSave.currentStepIndex;
        for (int i = 0; i < 6; i++)
        {
            StageStepConfig cfg = stage != null ? stage.GetStep(i) : null;
            bool isCurrent = (i == activeStep);
            int stepCaptured = i;

            if (stepButtonsA != null && i < stepButtonsA.Length && stepButtonsA[i] != null)
            {
                stepButtonsA[i].gameObject.SetActive(cfg != null);
                stepButtonsA[i].interactable = isCurrent;
                stepButtonsA[i].onClick.RemoveAllListeners();
                if (isCurrent) stepButtonsA[i].onClick.AddListener(() => gm.RunFlow.EnterStepNode(stepCaptured, true));
            }
            if (stepLabelsA != null && i < stepLabelsA.Length && stepLabelsA[i] != null && cfg != null)
            {
                stepLabelsA[i].text = FormatNodeLabel(cfg.nodeTypeA, gm.RunSave.activeStageBossId, gm);
            }

            bool showB = cfg != null && cfg.isBranching;
            if (stepButtonsB != null && i < stepButtonsB.Length && stepButtonsB[i] != null)
            {
                stepButtonsB[i].gameObject.SetActive(showB);
                stepButtonsB[i].interactable = isCurrent && showB;
                stepButtonsB[i].onClick.RemoveAllListeners();
                if (isCurrent && showB) stepButtonsB[i].onClick.AddListener(() => gm.RunFlow.EnterStepNode(stepCaptured, false));
            }
            if (stepLabelsB != null && i < stepLabelsB.Length && stepLabelsB[i] != null && showB)
            {
                stepLabelsB[i].text = FormatNodeLabel(cfg.nodeTypeB, gm.RunSave.activeStageBossId, gm);
            }
        }
    }

    public void ShowSwordGateChoice(Action onEnterGate, Action onStopClear)
    {
        gameObject.SetActive(true);
        onEnterSwordGate = onEnterGate;
        onStopAndClear = onStopClear;

        if (swordGateChoicePanel != null) swordGateChoicePanel.SetActive(true);

        if (enterSwordGateBtn != null)
        {
            enterSwordGateBtn.onClick.RemoveAllListeners();
            enterSwordGateBtn.onClick.AddListener(() =>
            {
                if (swordGateChoicePanel != null) swordGateChoicePanel.SetActive(false);
                HideRoute();
                onEnterSwordGate?.Invoke();
            });
        }
        if (stopAndClearBtn != null)
        {
            stopAndClearBtn.onClick.RemoveAllListeners();
            stopAndClearBtn.onClick.AddListener(() =>
            {
                if (swordGateChoicePanel != null) swordGateChoicePanel.SetActive(false);
                HideRoute();
                onStopAndClear?.Invoke();
            });
        }
    }

    private string FormatNodeLabel(StageNodeType type, string bossId, GameManager gm)
    {
        switch (type)
        {
            case StageNodeType.NormalCombat: return "巡关小兵";
            case StageNodeType.EliteCombat: return "进阶恶战";
            case StageNodeType.BountyCombat: return "悬赏强敌";
            case StageNodeType.Event: return "废土奇遇";
            case StageNodeType.Merchant: return "断剑行商";
            case StageNodeType.Campfire: return "熄炉营地";
            case StageNodeType.BossCombat:
            case StageNodeType.FinalBossCombat:
                var role = gm.contentRegistry != null ? gm.contentRegistry.GetRole(bossId) : null;
                return role != null ? role.roleName : "关底诸侯";
            default: return "前路";
        }
    }
}
