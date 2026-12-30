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

    [Header("P2-A Boss 动态抬高与长按浮窗 (#13 / #11)")]
    public float baseAnchoredY = 940f;
    public float bossFallbackLiftY = 220f;
    public float maxAnchoredY = 1540f;
    public float spriteHeadMarginY = 72f;
    public SMDLongPressTooltipTrigger tooltipTrigger;

    private BattleEntity boundEnemy;
    private EnemyIntentData currentIntent;
    private bool typographyApplied = false;

    private void Awake()
    {
        if (baseAnchoredY <= 0f && transform is RectTransform rt)
            baseAnchoredY = rt.anchoredPosition.y;
        ApplyTypographyPolish();
        EnsureTooltipTrigger();
    }

    public void BindEnemyVisual(BattleEntity enemy)
    {
        boundEnemy = enemy;
        UpdateVerticalPositionForEnemy();
    }

    private void EnsureTooltipTrigger()
    {
        GameObject host = intentRoot != null ? intentRoot : gameObject;
        if (tooltipTrigger == null && host != null)
            tooltipTrigger = host.GetComponent<SMDLongPressTooltipTrigger>() ?? host.AddComponent<SMDLongPressTooltipTrigger>();

        if (tooltipTrigger != null)
        {
            tooltipTrigger.SetPayloadProvider(() =>
            {
                StatusDatabase statusDb = GameManager.Instance != null && GameManager.Instance.battleManager != null
                    ? GameManager.Instance.battleManager.statusDatabase
                    : null;
                return SMDTooltipFormatter.BuildEnemyIntentPayload(currentIntent, boundEnemy, statusDb);
            });
        }
    }

    private void UpdateVerticalPositionForEnemy()
    {
        RectTransform rt = transform as RectTransform;
        if (rt == null) return;

        float targetY = baseAnchoredY;
        if (boundEnemy != null)
        {
            SpriteRenderer bestSr = FindActiveMainSpriteRenderer(boundEnemy);
            if (bestSr != null && Camera.main != null && rt.parent is RectTransform parentRt)
            {
                Canvas rootCanvas = GetComponentInParent<Canvas>();
                Camera canvasCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    ? rootCanvas.worldCamera
                    : null;

                Vector3 headWorld = new Vector3(bestSr.bounds.center.x, bestSr.bounds.max.y, bestSr.bounds.center.z);
                Vector2 screenPos = Camera.main.WorldToScreenPoint(headWorld);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, screenPos, canvasCam, out Vector2 localPt))
                {
                    float headAnchoredY = localPt.y - parentRt.rect.yMin + spriteHeadMarginY;
                    targetY = Mathf.Max(targetY, headAnchoredY);
                }
            }

            if (boundEnemy.roleData != null &&
                (boundEnemy.roleData.IsAnyBoss || (boundEnemy.roleData.roleModel != null && boundEnemy.roleData.roleModel.rect.height > 90f)))
            {
                targetY = Mathf.Max(targetY, baseAnchoredY + bossFallbackLiftY);
            }
        }

        targetY = Mathf.Clamp(targetY, baseAnchoredY, maxAnchoredY);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, targetY);
    }

    private static SpriteRenderer FindActiveMainSpriteRenderer(BattleEntity entity)
    {
        SpriteRenderer[] renderers = entity.GetComponentsInChildren<SpriteRenderer>(false);
        SpriteRenderer best = null;
        float bestHeight = 0f;
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer sr = renderers[i];
            if (sr == null || !sr.enabled || sr.sprite == null) continue;
            string n = sr.gameObject.name;
            if (n.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("VFX", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            float h = sr.bounds.size.y;
            if (h > bestHeight)
            {
                bestHeight = h;
                best = sr;
            }
        }
        return best;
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
            intentSubTagText.fontSize = Mathf.Min(intentSubTagText.fontSize, 20);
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
        EnsureTooltipTrigger();
        currentIntent = intent;

        if (intent == null || (intent.intentType == EnemyIntentType.None && string.IsNullOrEmpty(intent.subTagText)))
        {
            Hide();
            return;
        }

        if (boundEnemy != null) UpdateVerticalPositionForEnemy();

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
        currentIntent = null;
        SMDDetailTooltipPanel.HideActive();
        if (intentRoot != null) intentRoot.SetActive(false);
        if (bossUrgentFrame != null) bossUrgentFrame.SetActive(false);
    }
}
