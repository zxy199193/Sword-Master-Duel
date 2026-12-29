using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUB-01 歇炭栈界面控制器（对应 UI_Contract_M1 第 5.1 节）：
/// 管辖双性别切换、NPC-01 周铁头 / NPC-03 阿炭动态接班、NPC-02 姜婆与 K1 提示标、有限局外成长树与出发按钮。
/// </summary>
public class HubUIManager : MonoBehaviour
{
    [Header("局外双通货")]
    public Text blackCoalText;
    public Text cleanWaterText;

    [Header("双性别切换 (MC-01M_v2 / MC-01F_v2)")]
    public Button genderToggleBtn;
    public Text genderLabel;

    [Header("据点 NPC 动态显现 (周铁头 / 阿炭零穿帮切换)")]
    public GameObject blacksmithNpcRoot;
    public GameObject atanNpcRoot;
    public GameObject blacksmithNoteObject; // S1 永久离去后压在铁砧上的字条
    public GameObject jiangPoHintBadge;     // 首通后亮起 K1 提示

    [Header("交互入口")]
    public Button blacksmithBtn;
    public Button jiangPoBtn;
    public Button ledgerBtn;
    public Button departBtn;

    [Header("局外升级列表与短句栏")]
    public Transform upgradeListRoot;
    public GameObject upgradeItemPrefab;
    public Text npcLineText;

    private string activeNpcTab = SMDL1Registry.NPC_BLACKSMITH;
    private bool listenersBound = false;

    private void EnsureListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (genderToggleBtn != null) genderToggleBtn.onClick.AddListener(OnToggleGenderClicked);
        if (blacksmithBtn != null) blacksmithBtn.onClick.AddListener(() => OpenNpcUpgrades(SMDL1Registry.NPC_BLACKSMITH));
        if (jiangPoBtn != null) jiangPoBtn.onClick.AddListener(() => OpenNpcUpgrades(SMDL1Registry.NPC_JIANGPO));
        if (ledgerBtn != null) ledgerBtn.onClick.AddListener(OnOpenLedgerClicked);
        if (departBtn != null) departBtn.onClick.AddListener(OnDepartClicked);
    }

    public void ShowHub()
    {
        EnsureListeners();
        gameObject.SetActive(true);
        RefreshAll();
    }

    public void HideHub()
    {
        gameObject.SetActive(false);
    }

    public void RefreshAll()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.MetaSave == null || gm.RunFlow == null) return;

        var meta = gm.MetaSave;
        if (blackCoalText != null) blackCoalText.text = meta.metaBlackCoal.ToString();
        if (cleanWaterText != null) cleanWaterText.text = meta.metaCleanWater.ToString();
        if (genderLabel != null) genderLabel.text = meta.selectedGenderFemale ? "拾铁的（女）" : "拾铁的（男）";

        bool atanActive = gm.RunFlow.ActiveBlacksmithNpcId == SMDL1Registry.NPC_ATAN;
        if (blacksmithNpcRoot != null) blacksmithNpcRoot.SetActive(!atanActive);
        if (atanNpcRoot != null) atanNpcRoot.SetActive(atanActive);
        if (blacksmithNoteObject != null) blacksmithNoteObject.SetActive(meta.blacksmithPermanentDeparted);

        bool showJiangPoHint = meta.hasNormalCleared && !meta.swordGatePermanentlyUnlocked;
        if (jiangPoHintBadge != null) jiangPoHintBadge.SetActive(showJiangPoHint);

        if (npcLineText != null)
        {
            // P1-Batch3 #5-F6：接入 DLG-HUB-DEPARTED / DLG-HUB-NORMAL-CLEAR / DLG-HUB-AWAY（保留原句兜底）
            if (meta.blacksmithPermanentDeparted)
                npcLineText.text = gm.RunFlow.GetFormattedDialogueLines("DLG-HUB-DEPARTED", 2, "阿炭：「汤别喝凉的。师父留了字条。」");
            else if (showJiangPoHint)
                npcLineText.text = gm.RunFlow.GetFormattedDialogueLines("DLG-HUB-NORMAL-CLEAR", 2, "姜婆：「剑门认三点余火，舍得丢才开。」");
            else if (atanActive)
                npcLineText.text = gm.RunFlow.GetFormattedDialogueLines("DLG-HUB-AWAY", 2, "阿炭：「师父又上山找铁了，我先替着。」");
            else
                npcLineText.text = "周铁头：「刀钝了就丢炉边，别硬撑。」";
        }

        OpenNpcUpgrades(activeNpcTab);
    }

    private void OnToggleGenderClicked()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.MetaSave == null) return;
        gm.MetaSave.selectedGenderFemale = !gm.MetaSave.selectedGenderFemale;
        SaveSystem.SaveMeta(gm.MetaSave);
        RefreshAll();
    }

    private void OpenNpcUpgrades(string npcId)
    {
        activeNpcTab = npcId;
        if (upgradeListRoot == null || upgradeItemPrefab == null) return;
        foreach (Transform child in upgradeListRoot) Destroy(child.gameObject);

        var gm = GameManager.Instance;
        var tree = gm != null && gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        if (tree == null || tree.upgrades == null) return;

        foreach (var node in tree.upgrades)
        {
            if (node == null || node.npcId != npcId) continue;
            GameObject go = Instantiate(upgradeItemPrefab, upgradeListRoot);
            int curLvl = gm.MetaSave.GetUpgradeLevel(node.id);
            bool isMax = curLvl >= node.maxLevel;
            int cost = node.GetCostForNextLevel(curLvl);

            Text txt = go.GetComponentInChildren<Text>();
            if (txt != null)
            {
                string curName = node.currencyType == HubCurrencyType.BlackCoal ? "黑炭" : "净水";
                txt.text = isMax
                    ? $"{node.upgradeName} [已满 Lv.{curLvl}]"
                    : $"{node.upgradeName} Lv.{curLvl}/{node.maxLevel} ({cost}{curName})";
            }

            Button btn = go.GetComponent<Button>() ?? go.GetComponentInChildren<Button>();
            if (btn != null)
            {
                btn.interactable = !isMax;
                string capturedId = node.id;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() =>
                {
                    if (gm.RunFlow.TryPurchaseHubUpgrade(capturedId)) RefreshAll();
                });
            }
        }
    }

    private void OnOpenLedgerClicked()
    {
        var meta = GameManager.Instance?.MetaSave;
        if (meta == null || npcLineText == null) return;
        npcLineText.text = $"旧账板：启程 {meta.totalRunsStarted} 次 · 止步/通关 {meta.totalRunsCleared} 次 · 见闻 {meta.encounteredEnemyIds.Count} 敌";
    }

    private void OnDepartClicked()
    {
        HideHub();
        GameManager.Instance?.RunFlow?.StartNewRunFromHub();
    }
}
