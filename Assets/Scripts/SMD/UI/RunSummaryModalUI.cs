using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-C-Polish2 通用本局结算卡载荷（3A · 战败 / M1 切片凯旋复用）。
/// </summary>
public class RunSummaryPayload
{
    public bool isVictory;
    public string headerTitle;
    public string stageStepLine;
    public string opponentLine;
    public int enemiesDefeated;
    public int totalTurns;
    public int totalDamageDealt;
    public int coalCarriedBeforeSettle;
    public float coalRetainRate;
    public int coalRetained;
    public int metaCoalAfter;
    public int waterNetDelta;
    public int metaWaterAfter;
    public string buildSummaryText;
    public string primaryButtonLabel;
}

/// <summary>
/// P2-C-Polish2 通用本局结算弹窗控制器（3A 拍板 · 战败沉红 / 凯旋熔铜）。
/// 若场景未预置 Prefab，EnsureOrGetInstance() 会在主 Canvas 下运行期自动构建锐利暗底锻铁边框结算卡。
/// 层级置顶但始终保持在 SMDDetailTooltipPanel 之下。
/// </summary>
public class RunSummaryModalUI : MonoBehaviour
{
    public static RunSummaryModalUI Instance { get; private set; }

    private static readonly Color ColorDefeatRed = new Color(0xD9 / 255f, 0x38 / 255f, 0x29 / 255f, 1f);  // #D93829
    private static readonly Color ColorVictoryGold = new Color(0xF2 / 255f, 0xC1 / 255f, 0x4E / 255f, 1f); // #F2C14E
    private static readonly Color ColorBodyCream = new Color(0xEA / 255f, 0xE6 / 255f, 0xDC / 255f, 1f);  // #EAE6DC
    private static readonly Color ColorMutedAsh = new Color(0xA9 / 255f, 0xA4 / 255f, 0x9A / 255f, 1f);   // #A9A49A
    private static readonly Color ColorBackdrop = new Color(0.05f, 0.04f, 0.06f, 0.84f);
    private static readonly Color ColorCardBg = new Color(0x14 / 255f, 0x11 / 255f, 0x15 / 255f, 1f);
    private static readonly Color ColorDivider = new Color(0x4A / 255f, 0x3C / 255f, 0x32 / 255f, 0.9f);

    [Header("面板根与边框（可留空，运行期自动构建）")]
    public GameObject panelRoot;
    public Outline cardBorderOutline;

    [Header("文本槽位")]
    public Text headerTitleText;
    public Text stageStepText;
    public Text opponentText;
    public Text statsText;
    public Text currencyBillText;
    public Text buildSummaryText;

    [Header("主操作按钮")]
    public Button primaryActionBtn;
    public Text primaryActionBtnLabel;

    private bool isShowingNow;
    private Action onContinueCallback;

    private void Awake()
    {
        Instance = this;
        if (!isShowingNow) Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static RunSummaryModalUI EnsureOrGetInstance()
    {
        if (Instance != null) return Instance;
        Instance = FindObjectOfType<RunSummaryModalUI>(true);
        if (Instance != null) return Instance;

        Canvas hostCanvas = FindMainUiCanvas();
        if (hostCanvas == null) return null;

        GameObject root = new GameObject("UI_RunSummaryModal_Runtime", typeof(RectTransform));
        root.transform.SetParent(hostCanvas.transform, false);
        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        Image backdrop = root.AddComponent<Image>();
        backdrop.color = ColorBackdrop;
        backdrop.raycastTarget = true;

        RunSummaryModalUI modal = root.AddComponent<RunSummaryModalUI>();
        modal.BuildRuntimeLayout(root);
        Instance = modal;
        return modal;
    }

    public void Show(RunSummaryPayload payload, Action onContinue)
    {
        if (payload == null)
        {
            onContinue?.Invoke();
            return;
        }

        if (panelRoot == null) BuildRuntimeLayout(gameObject);

        isShowingNow = true;
        onContinueCallback = onContinue;

        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(true);

        transform.SetAsLastSibling();
        if (SMDDetailTooltipPanel.Instance != null && SMDDetailTooltipPanel.Instance.transform.parent == transform.parent)
        {
            SMDDetailTooltipPanel.Instance.transform.SetAsLastSibling();
        }

        Color themeColor = payload.isVictory ? ColorVictoryGold : ColorDefeatRed;
        if (cardBorderOutline != null)
        {
            cardBorderOutline.enabled = true;
            cardBorderOutline.effectColor = themeColor;
            cardBorderOutline.effectDistance = new Vector2(2f, -2f);
        }

        if (headerTitleText != null)
        {
            headerTitleText.text = !string.IsNullOrEmpty(payload.headerTitle)
                ? payload.headerTitle
                : (payload.isVictory ? "焦煤关破 · 凯旋结算" : "断剑沉炉 · 战败结算");
            headerTitleText.color = themeColor;
            headerTitleText.fontStyle = FontStyle.Normal;
        }

        if (stageStepText != null)
        {
            stageStepText.text = payload.stageStepLine ?? "";
            stageStepText.fontStyle = FontStyle.Normal;
        }

        if (opponentText != null)
        {
            opponentText.text = payload.opponentLine ?? "";
            opponentText.fontStyle = FontStyle.Normal;
        }

        if (statsText != null)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"击倒敌人数：{payload.enemiesDefeated}");
            sb.AppendLine($"历经回合数：{payload.totalTurns}");
            sb.Append($"累计造成伤害：{payload.totalDamageDealt}");
            statsText.text = sb.ToString();
            statsText.fontStyle = FontStyle.Normal;
        }

        if (currencyBillText != null)
        {
            int retainPct = Mathf.RoundToInt(Mathf.Clamp01(payload.coalRetainRate) * 100f);
            string waterDeltaStr = payload.waterNetDelta >= 0
                ? $"+{payload.waterNetDelta}"
                : payload.waterNetDelta.ToString();

            var billSb = new StringBuilder();
            billSb.AppendLine($"黑炭结算：本局 {payload.coalCarriedBeforeSettle} × {retainPct}% = +{payload.coalRetained}（局外余 {payload.metaCoalAfter}）");
            billSb.Append($"净水结算：净变化 {waterDeltaStr}（局外余 {payload.metaWaterAfter}）");
            currencyBillText.text = billSb.ToString();
            currencyBillText.fontStyle = FontStyle.Normal;
        }

        if (buildSummaryText != null)
        {
            buildSummaryText.text = string.IsNullOrEmpty(payload.buildSummaryText)
                ? "构筑摘要：暂无记录"
                : payload.buildSummaryText;
            buildSummaryText.fontStyle = FontStyle.Normal;
        }

        string btnLabel = !string.IsNullOrEmpty(payload.primaryButtonLabel)
            ? payload.primaryButtonLabel
            : (payload.isVictory ? "携收获返回歇炭栈" : "携余炭返回歇炭栈");

        if (primaryActionBtn != null)
        {
            SMDButtonVisualStyle.Apply(primaryActionBtn, SMDButtonVisualState.Primary, btnLabel);
            if (primaryActionBtnLabel != null)
            {
                primaryActionBtnLabel.text = btnLabel;
                primaryActionBtnLabel.fontStyle = FontStyle.Normal;
                primaryActionBtnLabel.fontSize = 36;
            }
            primaryActionBtn.onClick.RemoveAllListeners();
            primaryActionBtn.onClick.AddListener(OnPrimaryActionClicked);
        }
    }

    public void Hide()
    {
        isShowingNow = false;
        if (panelRoot != null && panelRoot != gameObject)
            panelRoot.SetActive(false);

        bool isSharedHost = GetComponent<Canvas>() != null ||
                            GetComponent<GameManager>() != null ||
                            GetComponent<BattleManager>() != null;
        if (!isSharedHost && gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    private void OnPrimaryActionClicked()
    {
        Action cb = onContinueCallback;
        onContinueCallback = null;
        Hide();
        cb?.Invoke();
    }

    private void BuildRuntimeLayout(GameObject host)
    {
        Font pixelFont = FindPreferredPixelFont();

        GameObject card = new GameObject("SummaryCard", typeof(RectTransform));
        card.transform.SetParent(host.transform, false);
        RectTransform cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(920f, 1180f);
        cardRt.anchoredPosition = Vector2.zero;

        Image cardBg = card.AddComponent<Image>();
        cardBg.color = ColorCardBg;
        cardBg.raycastTarget = true;

        cardBorderOutline = card.AddComponent<Outline>();
        cardBorderOutline.effectDistance = new Vector2(2f, -2f);
        cardBorderOutline.effectColor = ColorDefeatRed;

        VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(48, 48, 48, 48);
        layout.spacing = 16;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        panelRoot = card;

        headerTitleText = CreateTextRow(card.transform, "HeaderTitle", pixelFont, 48, ColorDefeatRed, TextAnchor.MiddleCenter, 84f);
        stageStepText = CreateTextRow(card.transform, "StageStepLine", pixelFont, 24, ColorBodyCream, TextAnchor.MiddleCenter, 36f);
        opponentText = CreateTextRow(card.transform, "OpponentLine", pixelFont, 24, ColorMutedAsh, TextAnchor.MiddleCenter, 36f);
        CreateDivider(card.transform, "Divider_Top");

        CreateTextRow(card.transform, "StatsHeader", pixelFont, 24, ColorVictoryGold, TextAnchor.MiddleLeft, 34f, "【本局战绩】");
        statsText = CreateTextRow(card.transform, "StatsBody", pixelFont, 24, ColorBodyCream, TextAnchor.UpperLeft, 116f);
        CreateDivider(card.transform, "Divider_Mid");

        CreateTextRow(card.transform, "BillHeader", pixelFont, 24, ColorVictoryGold, TextAnchor.MiddleLeft, 34f, "【带回账单】");
        currencyBillText = CreateTextRow(card.transform, "CurrencyBillBody", pixelFont, 24, ColorBodyCream, TextAnchor.UpperLeft, 96f);
        CreateDivider(card.transform, "Divider_Build");

        CreateTextRow(card.transform, "BuildHeader", pixelFont, 24, ColorVictoryGold, TextAnchor.MiddleLeft, 34f, "【本局构筑】");
        buildSummaryText = CreateTextRow(card.transform, "BuildSummaryBody", pixelFont, 24, ColorBodyCream, TextAnchor.UpperLeft, 240f);

        GameObject btnSpacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
        btnSpacer.transform.SetParent(card.transform, false);
        LayoutElement spacerLe = btnSpacer.GetComponent<LayoutElement>();
        spacerLe.flexibleHeight = 1f;
        spacerLe.minHeight = 12f;

        GameObject btnGo = new GameObject("PrimaryActionBtn", typeof(RectTransform));
        btnGo.transform.SetParent(card.transform, false);
        LayoutElement btnLe = btnGo.AddComponent<LayoutElement>();
        btnLe.preferredHeight = 96f;
        btnLe.minHeight = 96f;

        Image btnBg = btnGo.AddComponent<Image>();
        btnBg.color = SMDButtonVisualStyle.PrimaryBg;

        Outline btnOutline = btnGo.AddComponent<Outline>();
        btnOutline.effectDistance = new Vector2(2f, -2f);
        btnOutline.effectColor = SMDButtonVisualStyle.PrimaryBorder;

        primaryActionBtn = btnGo.AddComponent<Button>();
        primaryActionBtn.targetGraphic = btnBg;

        GameObject labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(btnGo.transform, false);
        RectTransform lrt = labelGo.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(16f, 6f);
        lrt.offsetMax = new Vector2(-16f, -6f);

        primaryActionBtnLabel = labelGo.AddComponent<Text>();
        if (pixelFont != null) primaryActionBtnLabel.font = pixelFont;
        primaryActionBtnLabel.fontSize = 36;
        primaryActionBtnLabel.fontStyle = FontStyle.Normal;
        primaryActionBtnLabel.alignment = TextAnchor.MiddleCenter;
        primaryActionBtnLabel.color = SMDButtonVisualStyle.PrimaryText;
        primaryActionBtnLabel.raycastTarget = false;
        primaryActionBtnLabel.text = "携余炭返回歇炭栈";
    }

    private static Text CreateTextRow(
        Transform parent, string name, Font font, int fontSize, Color color,
        TextAnchor alignment, float height, string initialText = "")
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;

        Text txt = go.AddComponent<Text>();
        if (font != null) txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Normal;
        txt.alignment = alignment;
        txt.color = color;
        txt.lineSpacing = 1.25f;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        txt.supportRichText = false;
        txt.text = initialText;
        return txt;
    }

    private static void CreateDivider(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.preferredHeight = 2f;
        le.minHeight = 2f;

        Image img = go.AddComponent<Image>();
        img.color = ColorDivider;
        img.raycastTarget = false;
    }

    private static Canvas FindMainUiCanvas()
    {
        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        Canvas fallback = null;
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas c = canvases[i];
            if (c == null || !c.isRootCanvas) continue;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            if (fallback == null) fallback = c;
        }
        return fallback ?? (canvases.Length > 0 ? canvases[0] : null);
    }

    private static Font FindPreferredPixelFont()
    {
        Text[] texts = FindObjectsOfType<Text>(true);
        Font fallbackOfl = null;
        for (int i = 0; i < texts.Length; i++)
        {
            Font f = texts[i] != null ? texts[i].font : null;
            if (f == null) continue;
            string fn = f.name ?? "";
            if (fn.IndexOf("msyh", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (fn.IndexOf("fusion-pixel-12px", StringComparison.OrdinalIgnoreCase) >= 0) return f;
            if (fallbackOfl == null && fn.IndexOf("SourceHanSerif", StringComparison.OrdinalIgnoreCase) < 0)
            {
                fallbackOfl = f;
            }
        }
        return fallbackOfl;
    }
}
