using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-B 全局获得物展示卡数据载荷（4A 拍板 · 复用 SMDTooltipFormatter，零重复文案）。
/// </summary>
public class LootRevealPayload
{
    public static readonly Color BorderCommon = new Color(0x7B / 255f, 0x75 / 255f, 0x6D / 255f, 1f);
    public static readonly Color BorderRare = new Color(0xE8 / 255f, 0x8B / 255f, 0x2E / 255f, 1f);
    public static readonly Color BorderEpic = new Color(0xF2 / 255f, 0xC1 / 255f, 0x4E / 255f, 1f);
    public static readonly Color BorderEvent = new Color(0xA8 / 255f, 0x8B / 255f, 0x64 / 255f, 1f);

    public string sourceBadge;
    public string title;
    public string destinationBadge;
    public string body;
    public string resultLine;
    public Color borderColor = SMDTooltipFormatter.ColorGold;
    public Color titleColor = SMDTooltipFormatter.ColorGold;

    public static LootRevealPayload FromEquipment(
        EquipmentData eq, PlayerProfile profile, string sourceBadge, string destBadge, StatusDatabase statusDb, string resultLine = null)
    {
        if (eq == null) return null;

        SMDTooltipPayload tip = SMDTooltipFormatter.BuildEquipmentPayload(eq, profile, includeLoadPreview: false, statusDb);
        var sb = new StringBuilder();
        if (tip != null)
        {
            if (!string.IsNullOrEmpty(tip.subtitle)) sb.AppendLine(tip.subtitle);
            if (!string.IsNullOrEmpty(tip.body)) sb.Append(tip.body);
            if (!string.IsNullOrEmpty(tip.statusHint))
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(tip.statusHint);
            }
        }

        Color borderCol = eq.quality switch
        {
            ItemQuality.Rare => BorderRare,
            ItemQuality.Epic => BorderEpic,
            ItemQuality.Legendary => BorderEpic,
            _ => BorderCommon
        };

        return new LootRevealPayload
        {
            sourceBadge = sourceBadge,
            title = $"《{eq.equipName}》",
            destinationBadge = destBadge,
            body = sb.ToString().Trim(),
            resultLine = resultLine,
            borderColor = borderCol,
            titleColor = SMDTooltipFormatter.GetQualityColor(eq.quality)
        };
    }

    public static LootRevealPayload FromSkill(
        SkillData sk, int level, string sourceBadge, string destBadge, StatusDatabase statusDb, string resultLine = null)
    {
        if (sk == null) return null;
        int clampedLv = Mathf.Clamp(level, 1, 3);
        SMDTooltipPayload tip = SMDTooltipFormatter.BuildSkillPayload(sk, clampedLv, sk.GetStaminaCost(clampedLv), statusDb);

        var sb = new StringBuilder();
        if (tip != null)
        {
            if (!string.IsNullOrEmpty(tip.subtitle)) sb.AppendLine(tip.subtitle);
            if (!string.IsNullOrEmpty(tip.body)) sb.Append(tip.body);
            if (!string.IsNullOrEmpty(tip.statusHint))
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(tip.statusHint);
            }
        }

        Color pathCol = SMDTooltipFormatter.GetSkillPathColor(sk.skillPath);
        return new LootRevealPayload
        {
            sourceBadge = sourceBadge,
            title = $"《{sk.skillName}》 Lv.{clampedLv}",
            destinationBadge = destBadge,
            body = sb.ToString().Trim(),
            resultLine = resultLine,
            borderColor = pathCol,
            titleColor = pathCol
        };
    }

    public static LootRevealPayload FromEventSummary(
        string title, string sourceBadge, string destBadge, string body, string resultLine)
    {
        return new LootRevealPayload
        {
            sourceBadge = sourceBadge,
            title = title,
            destinationBadge = destBadge,
            body = body ?? "",
            resultLine = resultLine,
            borderColor = BorderEvent,
            titleColor = SMDTooltipFormatter.ColorGold
        };
    }
}

/// <summary>
/// P2-B 全局获得物展示卡控制器（4A · #21）。
/// 渲染序高于 UI_InquiryDialogue_V2 / UI_Campfire_Xilu，低于 UI_DetailTooltipPanel。
/// </summary>
public class LootRevealCardUI : MonoBehaviour
{
    public static LootRevealCardUI Instance { get; private set; }

    [Header("卡片根与边框")]
    public GameObject panelRoot;
    public Image cardFrameImage;
    public Outline cardBorderOutline;

    [Header("内容文本")]
    public Text sourceBadgeText;
    public Text titleText;
    public Text destinationBadgeText;
    public Text bodyText;
    public GameObject resultLineDivider;
    public Text resultLineText;

    [Header("确认按钮")]
    public Button confirmBtn;
    public Text confirmBtnLabel;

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

    public static LootRevealCardUI EnsureOrGetInstance()
    {
        if (Instance != null) return Instance;
        Instance = FindObjectOfType<LootRevealCardUI>(true);
        return Instance;
    }

    public void Show(LootRevealPayload payload, Action onContinue)
    {
        if (payload == null)
        {
            onContinue?.Invoke();
            return;
        }

        isShowingNow = true;
        onContinueCallback = onContinue;

        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(true);

        transform.SetAsLastSibling();
        // 保持长按详情浮窗位于展示卡之上，不被遮挡
        if (SMDDetailTooltipPanel.Instance != null && SMDDetailTooltipPanel.Instance.transform.parent == transform.parent)
        {
            SMDDetailTooltipPanel.Instance.transform.SetAsLastSibling();
        }

        if (cardBorderOutline != null)
        {
            cardBorderOutline.enabled = true;
            cardBorderOutline.effectColor = payload.borderColor;
            cardBorderOutline.effectDistance = new Vector2(2f, -2f);
        }

        if (sourceBadgeText != null)
        {
            bool hasSrc = !string.IsNullOrEmpty(payload.sourceBadge);
            sourceBadgeText.gameObject.SetActive(hasSrc);
            if (hasSrc) sourceBadgeText.text = payload.sourceBadge;
        }

        if (titleText != null)
        {
            titleText.text = payload.title ?? "";
            titleText.color = payload.titleColor;
        }

        if (destinationBadgeText != null)
        {
            bool hasDest = !string.IsNullOrEmpty(payload.destinationBadge);
            destinationBadgeText.gameObject.SetActive(hasDest);
            if (hasDest) destinationBadgeText.text = payload.destinationBadge;
        }

        if (bodyText != null)
        {
            bool hasBody = !string.IsNullOrEmpty(payload.body);
            bodyText.gameObject.SetActive(hasBody);
            if (hasBody) bodyText.text = payload.body;
        }

        bool hasResult = !string.IsNullOrEmpty(payload.resultLine);
        if (resultLineDivider != null) resultLineDivider.SetActive(hasResult);
        if (resultLineText != null)
        {
            resultLineText.gameObject.SetActive(hasResult);
            if (hasResult) resultLineText.text = payload.resultLine;
        }

        if (confirmBtn != null)
        {
            SMDButtonVisualStyle.Apply(confirmBtn, SMDButtonVisualState.Primary, "收下 · 继续");
            if (confirmBtnLabel != null) confirmBtnLabel.text = "收下 · 继续";
            confirmBtn.onClick.RemoveAllListeners();
            confirmBtn.onClick.AddListener(OnConfirmClicked);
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

    private void OnConfirmClicked()
    {
        Action cb = onContinueCallback;
        onContinueCallback = null;
        Hide();
        cb?.Invoke();
    }
}
