using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战前问心（BS-02A / BS-03A）、废土奇遇与 E2 终局抉择通用底部压暗对话层（对应 UI_Contract_M1 第 5.4 节）。
/// 覆盖底部 35%~50% 屏高，预留 1080×1920 高清半身/胸像立绘槽，结束即隐藏露出完整战场。
/// </summary>
public class InquiryDialogueUI : MonoBehaviour
{
    [Header("对话压暗层与立绘")]
    public GameObject dialoguePanelRoot;
    public Image portraitImage;
    public Text speakerNameText;
    public Text lineText;
    public Button nextLineBtn;

    [Header("问心 / 奇遇选项按钮")]
    public GameObject choiceContainer;
    public Button[] choiceButtons = new Button[3];
    public Text[] choiceLabels = new Text[3];

    [Header("P2-B 场景化顶栏与上半屏暗幕")]
    public InRunTopBarUI inRunTopBar;
    public GameObject upperSceneDimOverlay;

    private List<DialogueLineEntry> activeLines;
    private List<DialogueChoiceEntry> activeChoices;
    private MetaSaveData activeMeta;
    private int currentLineIndex = 0;
    private Action<DialogueChoiceEntry> onCompleteCallback;
    private readonly List<Button> runtimeExtraChoiceButtons = new List<Button>();

    public void ShowDialogue(DialogueSequenceData sequence, MetaSaveData meta, Action<DialogueChoiceEntry> onComplete)
    {
        ShowDialogue(sequence, meta, onComplete, transparentUpperScene: false);
    }

    public void ShowDialogue(DialogueSequenceData sequence, MetaSaveData meta, Action<DialogueChoiceEntry> onComplete, bool transparentUpperScene)
    {
        if (sequence == null)
        {
            onComplete?.Invoke(null);
            return;
        }

        activeLines = sequence.lines ?? new List<DialogueLineEntry>();
        activeChoices = sequence.choices ?? new List<DialogueChoiceEntry>();
        activeMeta = meta;
        currentLineIndex = 0;
        onCompleteCallback = onComplete;

        // #3 修复：打开弹窗时必须同时激活自身 GameObject 与 dialoguePanelRoot，并置顶避免被其他界面遮挡
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (dialoguePanelRoot != null && dialoguePanelRoot != gameObject) dialoguePanelRoot.SetActive(true);
        transform.SetAsLastSibling();

        if (upperSceneDimOverlay != null) upperSceneDimOverlay.SetActive(!transparentUpperScene);

        if (inRunTopBar != null)
        {
            bool inRun = GameManager.Instance != null && GameManager.Instance.RunSave != null && GameManager.Instance.RunSave.hasActiveRun;
            if (inRunTopBar.gameObject != gameObject) inRunTopBar.gameObject.SetActive(inRun);
            if (inRun) inRunTopBar.Refresh();
        }

        if (portraitImage != null)
        {
            portraitImage.sprite = sequence.defaultPortrait;
            portraitImage.gameObject.SetActive(sequence.defaultPortrait != null);
        }

        if (choiceContainer != null) choiceContainer.SetActive(false);

        if (nextLineBtn != null)
        {
            nextLineBtn.onClick.RemoveAllListeners();
            nextLineBtn.onClick.AddListener(AdvanceLine);
        }

        DisplayCurrentLine();
    }

    public void ShowEvent(EncounterEventData evt, MetaSaveData meta, Action<DialogueChoiceEntry> onComplete)
    {
        if (evt == null)
        {
            onComplete?.Invoke(null);
            return;
        }

        var tempSeq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        tempSeq.defaultPortrait = evt.eventPortrait;
        tempSeq.lines.Add(new DialogueLineEntry
        {
            speakerName = evt.eventTitle,
            text = evt.eventDescription
        });
        if (evt.choices != null) tempSeq.choices.AddRange(evt.choices);

        ShowDialogue(tempSeq, meta, (choice) =>
        {
            Destroy(tempSeq);
            onComplete?.Invoke(choice);
        });
    }

    private void DisplayCurrentLine()
    {
        if (activeLines == null || currentLineIndex >= activeLines.Count)
        {
            PresentChoicesOrFinish();
            return;
        }

        var entry = activeLines[currentLineIndex];
        if (speakerNameText != null) speakerNameText.text = entry.speakerName;
        if (lineText != null) lineText.text = entry.text;
        if (portraitImage != null && entry.portraitOverride != null)
        {
            portraitImage.sprite = entry.portraitOverride;
            portraitImage.gameObject.SetActive(true);
        }

        // 已至最后一句且存在选项时，直接同步展示选项按钮并隐藏“下一句”，省去无效二次点击
        bool isLastLine = currentLineIndex >= activeLines.Count - 1;
        if (isLastLine && activeChoices != null && activeChoices.Count > 0)
        {
            PresentChoicesOrFinish();
            return;
        }

        if (nextLineBtn != null) nextLineBtn.gameObject.SetActive(true);
        if (choiceContainer != null) choiceContainer.SetActive(false);
    }

    private void AdvanceLine()
    {
        currentLineIndex++;
        if (activeLines != null && currentLineIndex < activeLines.Count)
        {
            DisplayCurrentLine();
        }
        else
        {
            PresentChoicesOrFinish();
        }
    }

    private void PresentChoicesOrFinish()
    {
        if (activeChoices == null || activeChoices.Count == 0)
        {
            CloseAndInvoke(null);
            return;
        }

        CleanupExtraChoiceButtons();

        if (nextLineBtn != null) nextLineBtn.gameObject.SetActive(false);
        if (choiceContainer != null) choiceContainer.SetActive(true);

        int presetCount = choiceButtons != null ? choiceButtons.Length : 0;
        for (int i = 0; i < presetCount; i++)
        {
            if (choiceButtons[i] != null) choiceButtons[i].gameObject.SetActive(false);
        }

        for (int i = 0; i < activeChoices.Count; i++)
        {
            var choice = activeChoices[i];
            Button btn = null;
            Text lbl = null;

            if (i < presetCount && choiceButtons[i] != null)
            {
                btn = choiceButtons[i];
                lbl = (choiceLabels != null && i < choiceLabels.Length) ? choiceLabels[i] : btn.GetComponentInChildren<Text>(true);
            }
            else if (presetCount > 0 && choiceButtons[0] != null)
            {
                // M-06: 超过 3 个选项时（如 4B 笑语行商 3 货品 + 告别离去），动态克隆按钮并挂于同一 ChoiceContainer 布局下
                GameObject cloneGo = Instantiate(choiceButtons[0].gameObject, choiceButtons[0].transform.parent);
                cloneGo.name = $"ChoiceButton_Dynamic_{i}";
                btn = cloneGo.GetComponent<Button>();
                lbl = cloneGo.GetComponentInChildren<Text>(true);
                if (btn != null) runtimeExtraChoiceButtons.Add(btn);
            }

            if (btn == null) continue;

            bool unlocked = activeMeta == null || activeMeta.HasClue(choice.requiredClueId);
            bool blocked = !unlocked || choice.runtimeForceNonInteractable;
            SMDButtonVisualState visualState = !unlocked ? SMDButtonVisualState.Unavailable : choice.runtimeVisualState;
            string displayLabel = unlocked ? choice.choiceText : $"[线索未明] {choice.choiceText}";

            btn.gameObject.SetActive(true);

            // P1-Batch1 + P2-B-Fix：动态高度适配低位 DialoguePanelRoot(476px) / ChoiceContainer(334px)
            float targetBtnHeight = activeChoices.Count >= 6 ? 50f
                                  : activeChoices.Count >= 5 ? 54f
                                  : activeChoices.Count == 4 ? 68f
                                  : 76f;
            var btnRect = btn.GetComponent<RectTransform>();
            if (btnRect != null)
            {
                var sd = btnRect.sizeDelta;
                sd.y = targetBtnHeight;
                btnRect.sizeDelta = sd;
            }
            var layoutEl = btn.GetComponent<LayoutElement>();
            if (layoutEl != null) layoutEl.preferredHeight = targetBtnHeight;

            if (lbl != null)
            {
                lbl.supportRichText = true;
                lbl.text = displayLabel;
            }

            SMDButtonVisualStyle.Apply(btn, visualState, displayLabel, keepRaycastForTooltip: choice.runtimeTooltipPayload != null);

            SMDLongPressTooltipTrigger tooltipTrigger = btn.GetComponent<SMDLongPressTooltipTrigger>();
            if (choice.runtimeTooltipPayload != null)
            {
                if (tooltipTrigger == null) tooltipTrigger = btn.gameObject.AddComponent<SMDLongPressTooltipTrigger>();
                tooltipTrigger.enabled = true;
                tooltipTrigger.SetPayload(choice.runtimeTooltipPayload);
            }
            else if (tooltipTrigger != null)
            {
                tooltipTrigger.ClearPayload();
                tooltipTrigger.enabled = false;
            }

            btn.onClick.RemoveAllListeners();
            var captured = choice;
            var capturedTrigger = tooltipTrigger;
            bool capturedBlocked = blocked;
            btn.onClick.AddListener(() =>
            {
                if (capturedTrigger != null && capturedTrigger.ConsumeSuppressedClick()) return;
                if (capturedBlocked) return;
                CloseAndInvoke(captured);
            });
        }
    }

    private void CloseAndInvoke(DialogueChoiceEntry chosen)
    {
        SMDDetailTooltipPanel.HideActive();
        CleanupExtraChoiceButtons();

        if (inRunTopBar != null && inRunTopBar.gameObject != gameObject)
            inRunTopBar.gameObject.SetActive(false);

        // #3 安全隐藏：二者同节点或父子节点关系下均可彻底隐藏，且绝不误关挂有 Canvas/核心管理器的上级节点
        if (dialoguePanelRoot != null && dialoguePanelRoot != gameObject)
        {
            dialoguePanelRoot.SetActive(false);
        }

        bool isSharedHost = GetComponent<Canvas>() != null ||
                            GetComponent<GameManager>() != null ||
                            GetComponent<BattleManager>() != null;
        if (!isSharedHost && gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }

        var cb = onCompleteCallback;
        onCompleteCallback = null;
        cb?.Invoke(chosen);
    }

    private void CleanupExtraChoiceButtons()
    {
        for (int i = 0; i < runtimeExtraChoiceButtons.Count; i++)
        {
            if (runtimeExtraChoiceButtons[i] != null)
                Destroy(runtimeExtraChoiceButtons[i].gameObject);
        }
        runtimeExtraChoiceButtons.Clear();
    }

    private void OnDestroy()
    {
        CleanupExtraChoiceButtons();
    }
}
