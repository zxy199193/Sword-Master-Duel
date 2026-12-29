using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 2A 敌方头顶明牌意图 UI 控制器（对应 UI_Contract_M1 第 2.1 节）。
/// </summary>
public class EnemyIntentUI : MonoBehaviour
{
    [Serializable]
    public struct IntentIconEntry
    {
        public EnemyIntentType intentType;
        public Sprite icon;
        public Color tintColor;
    }

    [Header("UI References")]
    public GameObject intentRoot;
    public Image intentIconImage;
    public Text intentValueText;
    public Text intentSubTagText;
    public GameObject bossUrgentFrame;

    [Header("意图图标映射")]
    public IntentIconEntry[] intentIcons;

    private bool typographyApplied = false;

    private void Awake()
    {
        ApplyTypographyPolish();
    }

    /// <summary>
    /// #1 微调意图主数值与副标签的纵向间距、字号与换行策略（严守 260×92 框内，绝不侵入中轴 x=452..628）。
    /// </summary>
    private void ApplyTypographyPolish()
    {
        if (typographyApplied) return;
        typographyApplied = true;

        if (intentValueText != null)
        {
            intentValueText.alignment = TextAnchor.MiddleLeft;
            intentValueText.horizontalOverflow = HorizontalWrapMode.Overflow;
            intentValueText.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform rt = intentValueText.rectTransform;
            if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 18f);
        }

        if (intentSubTagText != null)
        {
            intentSubTagText.fontSize = Mathf.Min(intentSubTagText.fontSize, 18);
            intentSubTagText.alignment = TextAnchor.MiddleLeft;
            intentSubTagText.lineSpacing = 0.95f;
            intentSubTagText.horizontalOverflow = HorizontalWrapMode.Overflow;
            intentSubTagText.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform rt = intentSubTagText.rectTransform;
            if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -24f);
        }
    }

    public void RefreshIntent(EnemyIntentData intent)
    {
        ApplyTypographyPolish();

        if (intent == null || (intent.intentType == EnemyIntentType.None && string.IsNullOrEmpty(intent.subTagText)))
        {
            Hide();
            return;
        }

        if (intentRoot != null) intentRoot.SetActive(true);
        if (intentValueText != null) intentValueText.text = intent.GetFormattedValueText();

        if (intentSubTagText != null)
        {
            bool hasTag = !string.IsNullOrEmpty(intent.subTagText);
            intentSubTagText.gameObject.SetActive(hasTag);
            if (hasTag) intentSubTagText.text = intent.subTagText;
        }

        if (bossUrgentFrame != null)
            bossUrgentFrame.SetActive(intent.isBossUltimate || intent.forcesIntercept);

        if (intentIconImage != null && intentIcons != null)
        {
            bool matchedIcon = false;
            Sprite defendFallbackSprite = null;
            for (int i = 0; i < intentIcons.Length; i++)
            {
                if (intentIcons[i].intentType == EnemyIntentType.Defend && intentIcons[i].icon != null)
                    defendFallbackSprite = intentIcons[i].icon;
                if (intentIcons[i].intentType == intent.intentType)
                {
                    if (intentIcons[i].icon != null) intentIconImage.sprite = intentIcons[i].icon;
                    if (intentIcons[i].tintColor.a > 0f) intentIconImage.color = intentIcons[i].tintColor;
                    matchedIcon = true;
                    break;
                }
            }
            if (!matchedIcon && intent.intentType == EnemyIntentType.Dodge)
            {
                if (defendFallbackSprite != null) intentIconImage.sprite = defendFallbackSprite;
                intentIconImage.color = new Color(0.85f, 0.62f, 0.25f, 1f);
            }
        }
    }

    public void Hide()
    {
        if (intentRoot != null) intentRoot.SetActive(false);
        if (bossUrgentFrame != null) bossUrgentFrame.SetActive(false);
    }
}
