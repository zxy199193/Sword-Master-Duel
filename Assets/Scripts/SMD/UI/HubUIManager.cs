using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUB-01 歇炭栈界面控制器（P2-B · 2A 拍板）：
/// 管辖全屏 3 NPC 实景双态显隐（周铁头 / 阿炭接班 / 姜婆清晰 ! 气泡）、双性别切换、
/// 以及点击场景 NPC 弹出的 -/+ 预选确认升级弹窗（兼容既有旧列表与快捷按钮）。
/// </summary>
public class HubUIManager : MonoBehaviour
{
    [Header("局外双通货")]
    public Text blackCoalText;
    public Text cleanWaterText;

    [Header("双性别切换")]
    public Button genderToggleBtn;
    public Text genderLabel;

    [Header("据点 NPC 动态显现 (周铁头 / 阿炭零穿帮切换)")]
    public GameObject blacksmithNpcRoot;
    public GameObject atanNpcRoot;
    public GameObject blacksmithNoteObject; // 永久离去后压在铁砧上的字条
    public GameObject jiangPoHintBadge;     // 旧兼容指示标

    [Header("P2-B 实景双态层 (M6-sync11 精确坐标)")]
    public GameObject hubAnvilCornerFg;
    public GameObject hubAnvilRelicDiff;
    public GameObject atanNpcBackRoot;
    public GameObject atanNpcFrontRoot;
    public GameObject jiangPoNpcRoot;
    public GameObject jiangPoHintBubble;

    [Header("P2-B 场景 NPC 点击热区")]
    public Button blacksmithHotspotBtn;
    public Button atanHotspotBtn;
    public Button jiangPoHotspotBtn;

    [Header("交互入口")]
    public Button blacksmithBtn;
    public Button jiangPoBtn;
    public Button ledgerBtn;
    public Button departBtn;

    [Header("P2-A 行囊入口")]
    public Button openLoadoutBtn;
    public Button openAudioSettingsBtn;

    [Header("局外升级列表与短句栏 (旧版兼容)")]
    public Transform upgradeListRoot;
    public GameObject upgradeItemPrefab;
    public Text npcLineText;

    [Header("P2-B 模块化 -/+ 预选确认升级弹窗")]
    public GameObject upgradeModalRoot;
    public Text modalNpcNameText;
    public Text modalNpcLineText;
    public Text modalCurrencyText;
    public Text modalPreviewCostText;
    public Button modalConfirmBtn;
    public Button modalResetBtn;
    public Button modalCloseBtn;

    private string activeNpcTab = SMDL1Registry.NPC_BLACKSMITH;
    private bool listenersBound = false;
    private bool jiangPoHintAckThisVisit = false;
    private readonly Dictionary<string, int> pendingLevels = new Dictionary<string, int>(StringComparer.Ordinal);

    private void EnsureListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (genderToggleBtn != null) genderToggleBtn.onClick.AddListener(OnToggleGenderClicked);
        if (blacksmithBtn != null) blacksmithBtn.onClick.AddListener(OnOpenBlacksmithClicked);
        if (jiangPoBtn != null) jiangPoBtn.onClick.AddListener(OnOpenJiangPoClicked);
        if (blacksmithHotspotBtn != null) blacksmithHotspotBtn.onClick.AddListener(OnOpenBlacksmithClicked);
        if (atanHotspotBtn != null) atanHotspotBtn.onClick.AddListener(OnOpenBlacksmithClicked);
        if (jiangPoHotspotBtn != null) jiangPoHotspotBtn.onClick.AddListener(OnOpenJiangPoClicked);

        if (ledgerBtn != null) ledgerBtn.onClick.AddListener(OnOpenLedgerClicked);
        if (departBtn != null) departBtn.onClick.AddListener(OnDepartClicked);
        if (openLoadoutBtn != null) openLoadoutBtn.onClick.AddListener(CharacterLoadoutPanelUI.ToggleOrShow);
        if (openAudioSettingsBtn != null) openAudioSettingsBtn.onClick.AddListener(AudioSettingsModalUI.ToggleOrShow);

        if (modalConfirmBtn != null) modalConfirmBtn.onClick.AddListener(OnModalConfirmClicked);
        if (modalResetBtn != null) modalResetBtn.onClick.AddListener(OnModalResetClicked);
        if (modalCloseBtn != null) modalCloseBtn.onClick.AddListener(OnModalCloseClicked);
    }

    public void ShowHub()
    {
        EnsureListeners();
        jiangPoHintAckThisVisit = false;
        pendingLevels.Clear();
        if (upgradeModalRoot != null) upgradeModalRoot.SetActive(false);
        gameObject.SetActive(true);
        RefreshAll();
    }

    public void HideHub()
    {
        pendingLevels.Clear();
        if (upgradeModalRoot != null) upgradeModalRoot.SetActive(false);
        gameObject.SetActive(false);
    }

    public void RefreshAll()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.MetaSave == null || gm.RunFlow == null) return;

        var meta = gm.MetaSave;
        if (blackCoalText != null) blackCoalText.text = $"炭 {meta.metaBlackCoal}";
        if (cleanWaterText != null) cleanWaterText.text = $"水 {meta.metaCleanWater}";
        if (genderLabel != null) genderLabel.text = meta.selectedGenderFemale ? "拾铁的（女）" : "拾铁的（男）";

        bool atanActive = gm.RunFlow.ActiveBlacksmithNpcId == SMDL1Registry.NPC_ATAN;

        // 旧引用兼容
        if (blacksmithNpcRoot != null) blacksmithNpcRoot.SetActive(!atanActive);
        if (atanNpcRoot != null) atanNpcRoot.SetActive(atanActive);
        if (blacksmithNoteObject != null) blacksmithNoteObject.SetActive(meta.blacksmithPermanentDeparted);

        // P2-B 双态实景严格显隐
        if (atanNpcBackRoot != null) atanNpcBackRoot.SetActive(!atanActive);
        if (hubAnvilCornerFg != null) hubAnvilCornerFg.SetActive(!atanActive);
        if (atanNpcFrontRoot != null) atanNpcFrontRoot.SetActive(atanActive);
        if (hubAnvilRelicDiff != null) hubAnvilRelicDiff.SetActive(meta.blacksmithPermanentDeparted);
        if (jiangPoNpcRoot != null) jiangPoNpcRoot.SetActive(true);

        if (blacksmithHotspotBtn != null) blacksmithHotspotBtn.gameObject.SetActive(!atanActive);
        if (atanHotspotBtn != null) atanHotspotBtn.gameObject.SetActive(atanActive);
        if (jiangPoHotspotBtn != null) jiangPoHotspotBtn.gameObject.SetActive(true);

        bool showJiangPoHint = meta.hasNormalCleared && !meta.swordGatePermanentlyUnlocked && !jiangPoHintAckThisVisit;
        if (jiangPoHintBubble != null) jiangPoHintBubble.SetActive(showJiangPoHint);
        if (jiangPoHintBadge != null) jiangPoHintBadge.SetActive(showJiangPoHint);

        if (npcLineText != null)
        {
            npcLineText.text = ResolveHubDialogueLine(gm, activeNpcTab, showJiangPoHint);
        }

        if (upgradeModalRoot != null && upgradeModalRoot.activeSelf)
        {
            RefreshUpgradeModal();
        }
        else if (upgradeModalRoot == null)
        {
            // 未装配弹窗时回退旧版内嵌列表，保证向后兼容
            RenderUpgradeItems(activeNpcTab, usePendingTransaction: false);
        }
    }

    private void OnOpenBlacksmithClicked()
    {
        if (upgradeModalRoot != null) OpenUpgradeModal(SMDL1Registry.NPC_BLACKSMITH);
        else RenderUpgradeItems(SMDL1Registry.NPC_BLACKSMITH, usePendingTransaction: false);
    }

    private void OnOpenJiangPoClicked()
    {
        jiangPoHintAckThisVisit = true;
        if (jiangPoHintBubble != null) jiangPoHintBubble.SetActive(false);
        if (jiangPoHintBadge != null) jiangPoHintBadge.SetActive(false);

        if (upgradeModalRoot != null) OpenUpgradeModal(SMDL1Registry.NPC_JIANGPO);
        else RenderUpgradeItems(SMDL1Registry.NPC_JIANGPO, usePendingTransaction: false);
    }

    public void OpenUpgradeModal(string npcId)
    {
        EnsureListeners();
        activeNpcTab = npcId;
        pendingLevels.Clear();
        if (upgradeModalRoot != null)
        {
            upgradeModalRoot.SetActive(true);
            upgradeModalRoot.transform.SetAsLastSibling();
        }
        RefreshUpgradeModal();
    }

    private void RefreshUpgradeModal()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.MetaSave == null || gm.RunFlow == null) return;

        var meta = gm.MetaSave;
        bool atanActive = gm.RunFlow.ActiveBlacksmithNpcId == SMDL1Registry.NPC_ATAN;
        bool isJiangPo = activeNpcTab == SMDL1Registry.NPC_JIANGPO;

        if (modalNpcNameText != null)
        {
            modalNpcNameText.text = isJiangPo ? "姜婆 · 热汤体魄" : (atanActive ? "阿炭 · 铁砧代班" : "周铁头 · 锻铁蓝图");
        }

        string line = ResolveNpcSpecificLine(gm, isJiangPo, atanActive);
        if (modalNpcLineText != null) modalNpcLineText.text = line;
        if (npcLineText != null) npcLineText.text = line;

        if (modalCurrencyText != null)
            modalCurrencyText.text = $"炭 {meta.metaBlackCoal}  ｜  水 {meta.metaCleanWater}";

        RenderUpgradeItems(activeNpcTab, usePendingTransaction: true);
        UpdateModalPendingSummary(gm);
    }

    private void RenderUpgradeItems(string npcId, bool usePendingTransaction)
    {
        activeNpcTab = npcId;
        if (upgradeListRoot == null || upgradeItemPrefab == null) return;
        foreach (Transform child in upgradeListRoot) Destroy(child.gameObject);

        var gm = GameManager.Instance;
        var tree = gm != null && gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        if (tree == null || tree.upgrades == null || gm.MetaSave == null) return;

        ComputePendingCosts(tree, out int pendingCoal, out int pendingWater, out _);

        foreach (var node in tree.upgrades)
        {
            if (node == null || node.npcId != npcId) continue;

            GameObject go = Instantiate(upgradeItemPrefab, upgradeListRoot);
            int curLvl = gm.MetaSave.GetUpgradeLevel(node.id);
            pendingLevels.TryGetValue(node.id, out int pendingAdd);
            int previewLvl = curLvl + (usePendingTransaction ? pendingAdd : 0);
            bool isMax = curLvl >= node.maxLevel;
            bool previewMax = previewLvl >= node.maxLevel;
            int nextCost = previewMax ? 0 : node.GetCostForNextLevel(previewLvl);
            string curName = node.currencyType == HubCurrencyType.BlackCoal ? "黑炭" : "净水";

            bool prereqMet = IsPrerequisiteMetWithPending(gm.MetaSave, node.prerequisiteUpgradeId);
            int remainingBalance = node.currencyType == HubCurrencyType.BlackCoal
                ? gm.MetaSave.metaBlackCoal - pendingCoal
                : gm.MetaSave.metaCleanWater - pendingWater;

            Text nameText = FindChildText(go.transform, "NameText");
            Text levelText = FindChildText(go.transform, "LevelText");
            Text descText = FindChildText(go.transform, "DescText");
            Text costText = FindChildText(go.transform, "CostText");
            Text pendingText = FindChildText(go.transform, "PendingText");
            Button minusBtn = FindChildButton(go.transform, "MinusBtn");
            Button plusBtn = FindChildButton(go.transform, "PlusBtn");

            bool hasStructuredLayout = nameText != null || minusBtn != null || plusBtn != null;
            if (hasStructuredLayout)
            {
                if (nameText != null) nameText.text = node.upgradeName;
                if (levelText != null)
                {
                    levelText.text = isMax
                        ? $"✓ 已满 Lv.{curLvl}"
                        : (pendingAdd > 0 ? $"Lv.{curLvl}→{previewLvl}/{node.maxLevel}" : $"Lv.{curLvl}/{node.maxLevel}");
                }
                if (descText != null)
                {
                    descText.text = !string.IsNullOrEmpty(node.description) ? node.description : "";
                }
                if (costText != null)
                {
                    costText.supportRichText = true;
                    if (isMax)
                        costText.text = "已满阶";
                    else if (!prereqMet)
                        costText.text = "<color=#D93829>前置未解锁</color>";
                    else if (previewMax)
                        costText.text = "已预选至满";
                    else
                        costText.text = $"{nextCost}{curName}";
                }
                if (pendingText != null) pendingText.text = pendingAdd > 0 ? $"+{pendingAdd}" : "0";

                string capturedId = node.id;
                if (minusBtn != null)
                {
                    SMDButtonVisualStyle.Apply(
                        minusBtn,
                        pendingAdd > 0 ? SMDButtonVisualState.Available : SMDButtonVisualState.Unavailable,
                        "-");
                    minusBtn.onClick.RemoveAllListeners();
                    minusBtn.onClick.AddListener(() => AdjustPending(capturedId, -1));
                }
                if (plusBtn != null)
                {
                    bool canAdd = !previewMax && prereqMet && remainingBalance >= nextCost;
                    SMDButtonVisualStyle.Apply(
                        plusBtn,
                        canAdd ? SMDButtonVisualState.Primary : SMDButtonVisualState.Unavailable,
                        "+");
                    plusBtn.onClick.RemoveAllListeners();
                    plusBtn.onClick.AddListener(() => AdjustPending(capturedId, 1));
                }
            }
            else
            {
                // 旧版单 Label 预制体兼容兜底
                Text txt = go.GetComponentInChildren<Text>(true);
                if (txt != null)
                {
                    txt.text = isMax
                        ? $"✓ {node.upgradeName} [已满 Lv.{curLvl}]"
                        : $"{node.upgradeName} Lv.{curLvl}/{node.maxLevel} ({nextCost}{curName})";
                }
                Button btn = go.GetComponent<Button>() ?? go.GetComponentInChildren<Button>(true);
                if (btn != null)
                {
                    SMDButtonVisualStyle.Apply(btn, isMax ? SMDButtonVisualState.Completed : SMDButtonVisualState.Available);
                    string capturedId = node.id;
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        if (gm.RunFlow.TryPurchaseHubUpgrade(capturedId)) RefreshAll();
                    });
                }
            }
        }
    }

    private void AdjustPending(string nodeId, int delta)
    {
        var gm = GameManager.Instance;
        var tree = gm != null && gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        if (tree == null || gm.MetaSave == null) return;

        var node = tree.GetById(nodeId);
        if (node == null) return;

        pendingLevels.TryGetValue(nodeId, out int curPending);
        int curLvl = gm.MetaSave.GetUpgradeLevel(nodeId);

        if (delta > 0)
        {
            if (curLvl + curPending >= node.maxLevel) return;
            if (!IsPrerequisiteMetWithPending(gm.MetaSave, node.prerequisiteUpgradeId)) return;
            ComputePendingCosts(tree, out int pendingCoal, out int pendingWater, out _);
            int nextCost = node.GetCostForNextLevel(curLvl + curPending);
            int rem = node.currencyType == HubCurrencyType.BlackCoal
                ? gm.MetaSave.metaBlackCoal - pendingCoal
                : gm.MetaSave.metaCleanWater - pendingWater;
            if (rem < nextCost) return;
            pendingLevels[nodeId] = curPending + 1;
        }
        else if (delta < 0 && curPending > 0)
        {
            int nextPending = curPending - 1;
            if (nextPending <= 0) pendingLevels.Remove(nodeId);
            else pendingLevels[nodeId] = nextPending;

            // 若前置被减回 0 级，级联撤销依赖它的预选项
            if (curLvl + nextPending <= 0 && tree.upgrades != null)
            {
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    foreach (var other in tree.upgrades)
                    {
                        if (other == null || string.IsNullOrEmpty(other.prerequisiteUpgradeId)) continue;
                        if (pendingLevels.ContainsKey(other.id) &&
                            !IsPrerequisiteMetWithPending(gm.MetaSave, other.prerequisiteUpgradeId))
                        {
                            pendingLevels.Remove(other.id);
                            changed = true;
                        }
                    }
                }
            }
        }

        RefreshUpgradeModal();
    }

    private void UpdateModalPendingSummary(GameManager gm)
    {
        var tree = gm != null && gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        ComputePendingCosts(tree, out int pendingCoal, out int pendingWater, out int totalCount);

        if (modalPreviewCostText != null)
        {
            if (totalCount == 0)
            {
                modalPreviewCostText.text = "点击 + 预选强化项目";
            }
            else
            {
                var parts = new List<string>();
                if (pendingCoal > 0)
                    parts.Add($"{pendingCoal} 黑炭（余 {gm.MetaSave.metaBlackCoal - pendingCoal}）");
                if (pendingWater > 0)
                    parts.Add($"{pendingWater} 净水（余 {gm.MetaSave.metaCleanWater - pendingWater}）");
                modalPreviewCostText.text = "预选消耗：" + string.Join("，", parts);
            }
        }

        if (modalConfirmBtn != null)
        {
            SMDButtonVisualStyle.Apply(
                modalConfirmBtn,
                totalCount > 0 ? SMDButtonVisualState.Primary : SMDButtonVisualState.Unavailable,
                totalCount > 0 ? $"确认强化（{totalCount}）" : "确认强化");
        }

        if (modalResetBtn != null)
        {
            SMDButtonVisualStyle.Apply(
                modalResetBtn,
                totalCount > 0 ? SMDButtonVisualState.Available : SMDButtonVisualState.Unavailable,
                "重置");
        }
    }

    private void OnModalConfirmClicked()
    {
        var gm = GameManager.Instance;
        var tree = gm != null && gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        if (gm == null || gm.RunFlow == null || tree == null || tree.upgrades == null || pendingLevels.Count == 0)
            return;

        // 按前置依赖顺序分多轮安全提交（每级均经 TryPurchaseHubUpgrade 校验并落盘）
        var remaining = new Dictionary<string, int>(pendingLevels, StringComparer.Ordinal);
        bool madeProgress = true;
        while (madeProgress && remaining.Count > 0)
        {
            madeProgress = false;
            foreach (var node in tree.upgrades)
            {
                if (node == null || !remaining.TryGetValue(node.id, out int count) || count <= 0) continue;
                while (count > 0)
                {
                    if (gm.RunFlow.TryPurchaseHubUpgrade(node.id))
                    {
                        count--;
                        madeProgress = true;
                    }
                    else
                    {
                        break;
                    }
                }
                if (count <= 0) remaining.Remove(node.id);
                else remaining[node.id] = count;
            }
        }

        pendingLevels.Clear();
        RefreshAll();
    }

    private void OnModalResetClicked()
    {
        pendingLevels.Clear();
        RefreshUpgradeModal();
    }

    private void OnModalCloseClicked()
    {
        pendingLevels.Clear();
        if (upgradeModalRoot != null) upgradeModalRoot.SetActive(false);
        RefreshAll();
    }

    private void ComputePendingCosts(HubUpgradeTreeData tree, out int coal, out int water, out int totalLevels)
    {
        coal = 0;
        water = 0;
        totalLevels = 0;
        var meta = GameManager.Instance?.MetaSave;
        if (tree == null || tree.upgrades == null || meta == null) return;

        foreach (var kvp in pendingLevels)
        {
            var node = tree.GetById(kvp.Key);
            if (node == null || kvp.Value <= 0) continue;
            int baseLvl = meta.GetUpgradeLevel(node.id);
            for (int step = 0; step < kvp.Value; step++)
            {
                int cost = node.GetCostForNextLevel(baseLvl + step);
                if (node.currencyType == HubCurrencyType.BlackCoal) coal += cost;
                else water += cost;
                totalLevels++;
            }
        }
    }

    private bool IsPrerequisiteMetWithPending(MetaSaveData meta, string prereqId)
    {
        if (string.IsNullOrEmpty(prereqId)) return true;
        if (meta != null && meta.GetUpgradeLevel(prereqId) > 0) return true;
        return pendingLevels.TryGetValue(prereqId, out int p) && p > 0;
    }

    private string ResolveHubDialogueLine(GameManager gm, string npcId, bool showJiangPoHint)
    {
        bool atanActive = gm.RunFlow.ActiveBlacksmithNpcId == SMDL1Registry.NPC_ATAN;
        if (npcId == SMDL1Registry.NPC_JIANGPO || showJiangPoHint)
            return ResolveNpcSpecificLine(gm, isJiangPo: true, atanActive);
        return ResolveNpcSpecificLine(gm, isJiangPo: false, atanActive);
    }

    private static string ResolveNpcSpecificLine(GameManager gm, bool isJiangPo, bool atanActive)
    {
        var meta = gm.MetaSave;
        if (isJiangPo)
        {
            if (meta.hasNormalCleared && !meta.swordGatePermanentlyUnlocked)
                return gm.RunFlow.GetFormattedDialogueLines("DLG-HUB-NORMAL-CLEAR", 2, "姜婆：「剑门认三点余火，舍得丢才开。」");
            return "姜婆：「炉灰冷得快，先喝口热汤再上路。」";
        }
        if (meta.blacksmithPermanentDeparted)
            return gm.RunFlow.GetFormattedDialogueLines("DLG-HUB-DEPARTED", 2, "阿炭：「汤别喝凉的。师父留了字条。」");
        if (atanActive)
            return gm.RunFlow.GetFormattedDialogueLines("DLG-HUB-AWAY", 2, "阿炭：「师父又上山找铁了，我先替着。」");
        return "周铁头：「刀钝了就丢炉边，别硬撑。」";
    }

    private static Text FindChildText(Transform root, string childName)
    {
        Transform t = root != null ? root.Find(childName) : null;
        return t != null ? t.GetComponent<Text>() : null;
    }

    private static Button FindChildButton(Transform root, string childName)
    {
        Transform t = root != null ? root.Find(childName) : null;
        return t != null ? t.GetComponent<Button>() : null;
    }

    private void OnToggleGenderClicked()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.MetaSave == null) return;
        gm.MetaSave.selectedGenderFemale = !gm.MetaSave.selectedGenderFemale;
        SaveSystem.SaveMeta(gm.MetaSave);
        RefreshAll();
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
