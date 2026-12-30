using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-B 全局 4 态高对比按钮视觉状态（对齐 SSOT §2.4）。
/// </summary>
public enum SMDButtonVisualState
{
    Available = 0,
    Primary = 1,
    Completed = 2,
    Unavailable = 3
}

/// <summary>
/// P2-B 全局 4 态高对比按钮样式静态辅助类（纯代码挂色，复用宿主 Image / Outline 与主 Text）。
/// 严禁改动子文本 Text 上的 Outline，亦不强制 AddComponent 污染节点。
/// </summary>
public static class SMDButtonVisualStyle
{
    public static readonly Color AvailableBg = new Color(0x18 / 255f, 0x14 / 255f, 0x1C / 255f, 0.95f);
    public static readonly Color AvailableBorder = new Color(0x8C / 255f, 0x6A / 255f, 0x4A / 255f, 1f);
    public static readonly Color AvailableText = new Color(0xEA / 255f, 0xE6 / 255f, 0xDC / 255f, 1f);

    public static readonly Color PrimaryBg = new Color(0x2E / 255f, 0x19 / 255f, 0x16 / 255f, 0.97f);
    public static readonly Color PrimaryBorder = new Color(0xF2 / 255f, 0xC1 / 255f, 0x4E / 255f, 1f);
    public static readonly Color PrimaryText = new Color(0xF2 / 255f, 0xC1 / 255f, 0x4E / 255f, 1f);

    public static readonly Color CompletedBg = new Color(0x14 / 255f, 0x12 / 255f, 0x16 / 255f, 0.80f);
    public static readonly Color CompletedBorder = new Color(0x3D / 255f, 0x39 / 255f, 0x40 / 255f, 1f);
    public static readonly Color CompletedText = new Color(0x7D / 255f, 0x77 / 255f, 0x72 / 255f, 1f);

    public static readonly Color UnavailableBg = new Color(0x10 / 255f, 0x0E / 255f, 0x12 / 255f, 0.72f);
    public static readonly Color UnavailableBorder = new Color(0x33 / 255f, 0x2F / 255f, 0x36 / 255f, 1f);
    public static readonly Color UnavailableText = new Color(0x6F / 255f, 0x6A / 255f, 0x66 / 255f, 1f);

    public static void Apply(Button btn, SMDButtonVisualState state, string labelOverride = null, bool keepRaycastForTooltip = false)
    {
        if (btn == null) return;

        Graphic bg = btn.targetGraphic != null ? btn.targetGraphic : btn.GetComponent<Image>();
        Outline border = btn.GetComponent<Outline>();
        Text label = btn.GetComponentInChildren<Text>(true);

        ApplyColorOnly(bg, border, label, state);

        if (label != null)
        {
            label.supportRichText = true;
            if (labelOverride != null) label.text = labelOverride;
        }

        if (state == SMDButtonVisualState.Available || state == SMDButtonVisualState.Primary)
        {
            btn.interactable = true;
        }
        else if (state == SMDButtonVisualState.Unavailable && keepRaycastForTooltip)
        {
            // 保留射线供 0.30s 长按详情浮窗响应；点击拦截由 InquiryDialogueUI 检查 runtimeForceNonInteractable
            btn.interactable = true;
        }
        else
        {
            btn.interactable = false;
        }
    }

    public static void ApplyColorOnly(Graphic bg, Outline border, Text label, SMDButtonVisualState state)
    {
        Color bgColor;
        Color borderColor;
        Color textColor;

        switch (state)
        {
            case SMDButtonVisualState.Primary:
                bgColor = PrimaryBg;
                borderColor = PrimaryBorder;
                textColor = PrimaryText;
                break;
            case SMDButtonVisualState.Completed:
                bgColor = CompletedBg;
                borderColor = CompletedBorder;
                textColor = CompletedText;
                break;
            case SMDButtonVisualState.Unavailable:
                bgColor = UnavailableBg;
                borderColor = UnavailableBorder;
                textColor = UnavailableText;
                break;
            default:
                bgColor = AvailableBg;
                borderColor = AvailableBorder;
                textColor = AvailableText;
                break;
        }

        if (bg != null) bg.color = bgColor;
        if (border != null)
        {
            border.enabled = true;
            border.effectColor = borderColor;
            border.effectDistance = new Vector2(2f, -2f);
        }
        if (label != null)
        {
            label.supportRichText = true;
            label.color = textColor;
        }
    }
}
