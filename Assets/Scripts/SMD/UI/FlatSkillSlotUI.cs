using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// B-UI-1 底部扁平招式单槽（对应 UI_Contract_M1 第 3.2 节）：
/// 短按直接出招，长按（>= 0.30s · 3A 统一）浮出全局详情贴士并拦截松手点击，零二级弹窗。
/// </summary>
public class FlatSkillSlotUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IDragHandler
{
    [Header("UI Elements")]
    public Button slotButton;
    public Image iconImage;
    public Text nameText;
    public Text staminaCostText;
    public Text resourceBadgeText;
    public Image pathFrameImage;
    public GameObject unavailableOverlay;
    public GameObject stanceActiveHighlight;

    [Header("长按阈值 (秒 · 3A 统一 0.30s)")]
    public float longPressThreshold = 0.30f;
    public float dragCancelDistance = 18f;

    private SkillSlot boundSlot;
    private bool isUsable;
    private bool isPointerDown;
    private bool longPressTriggered;
    private float pointerDownTimer;
    private Vector2 pressStartPos;
    private PointerEventData activePointerEvent;

    private Action<SkillSlot> onTapCast;
    private Action<SkillSlot> onLongPressStartLegacy;
    private Action<SkillSlot, RectTransform> onLongPressStartWithAnchor;
    private Action onLongPressEnd;

    private static readonly Color BasicFrameColor = new Color(0.45f, 0.43f, 0.41f);
    private static readonly Color InnerForceFrameColor = new Color(0.85f, 0.22f, 0.16f); // 暗红炭火
    private static readonly Color SteamFrameColor = new Color(0.92f, 0.90f, 0.86f);      // 惨白热汽
    private static readonly Color HybridFrameColor = new Color(0.95f, 0.76f, 0.31f);     // 熔铜黄

    public void Bind(SkillSlot slot, int actualStaminaCost, bool usable, bool isActiveStance,
                     Action<SkillSlot> tapCallback, Action<SkillSlot> holdStartCallback, Action holdEndCallback)
    {
        onLongPressStartLegacy = holdStartCallback;
        onLongPressStartWithAnchor = null;
        BindInternal(slot, actualStaminaCost, usable, isActiveStance, tapCallback, holdEndCallback);
    }

    public void Bind(SkillSlot slot, int actualStaminaCost, bool usable, bool isActiveStance,
                     Action<SkillSlot> tapCallback, Action<SkillSlot, RectTransform> holdStartCallback, Action holdEndCallback)
    {
        onLongPressStartLegacy = null;
        onLongPressStartWithAnchor = holdStartCallback;
        BindInternal(slot, actualStaminaCost, usable, isActiveStance, tapCallback, holdEndCallback);
    }

    private void BindInternal(SkillSlot slot, int actualStaminaCost, bool usable, bool isActiveStance,
                              Action<SkillSlot> tapCallback, Action holdEndCallback)
    {
        boundSlot = slot;
        isUsable = usable;
        onTapCast = tapCallback;
        onLongPressEnd = holdEndCallback;

        if (slot == null || slot.skillData == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);
        var sk = slot.skillData;

        if (iconImage != null && sk.skillIcon != null) iconImage.sprite = sk.skillIcon;
        if (nameText != null) nameText.text = sk.skillName;
        if (staminaCostText != null) staminaCostText.text = actualStaminaCost > 0 ? actualStaminaCost.ToString() : "0";

        if (resourceBadgeText != null)
        {
            int hf = sk.GetHeartFireDelta(slot.level);
            int fp = sk.GetFurnacePressureDelta(slot.level);
            string badge = "";
            if (hf != 0) badge += $"火{(hf > 0 ? "+" : "")}{hf} ";
            if (fp != 0) badge += $"压{(fp > 0 ? "+" : "")}{fp}";
            if (string.IsNullOrEmpty(badge) && sk.coalBoostCost > 0) badge = $"炭-{sk.coalBoostCost}";
            resourceBadgeText.text = badge.Trim();
            resourceBadgeText.gameObject.SetActive(!string.IsNullOrEmpty(badge));
        }

        if (pathFrameImage != null)
        {
            pathFrameImage.color = sk.skillPath switch
            {
                SkillPath.InnerForce => InnerForceFrameColor,
                SkillPath.Steam => SteamFrameColor,
                SkillPath.Hybrid => HybridFrameColor,
                _ => BasicFrameColor
            };
        }

        if (slotButton != null) slotButton.interactable = usable;
        if (unavailableOverlay != null) unavailableOverlay.SetActive(!usable);
        if (stanceActiveHighlight != null) stanceActiveHighlight.SetActive(isActiveStance);
    }

    private void Update()
    {
        if (!isPointerDown || longPressTriggered) return;
        pointerDownTimer += Time.unscaledDeltaTime;
        if (pointerDownTimer >= longPressThreshold)
        {
            longPressTriggered = true;
            if (activePointerEvent != null)
            {
                activePointerEvent.eligibleForClick = false;
                activePointerEvent.pointerPress = null;
            }
            if (onLongPressStartWithAnchor != null)
                onLongPressStartWithAnchor.Invoke(boundSlot, transform as RectTransform);
            else
                onLongPressStartLegacy?.Invoke(boundSlot);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (boundSlot == null) return;
        activePointerEvent = eventData;
        pressStartPos = eventData.position;
        isPointerDown = true;
        longPressTriggered = false;
        pointerDownTimer = 0f;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isPointerDown) return;
        if (Vector2.Distance(eventData.position, pressStartPos) > dragCancelDistance)
        {
            isPointerDown = false;
            if (longPressTriggered) onLongPressEnd?.Invoke();
            longPressTriggered = false;
            activePointerEvent = null;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isPointerDown) return;
        isPointerDown = false;
        if (longPressTriggered)
        {
            if (eventData != null)
            {
                eventData.eligibleForClick = false;
                eventData.pointerPress = null;
            }
            onLongPressEnd?.Invoke();
        }
        else if (isUsable)
        {
            onTapCast?.Invoke(boundSlot);
        }
        longPressTriggered = false;
        activePointerEvent = null;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (isPointerDown)
        {
            isPointerDown = false;
            if (longPressTriggered) onLongPressEnd?.Invoke();
            longPressTriggered = false;
            activePointerEvent = null;
        }
    }

    private void OnDisable()
    {
        if (longPressTriggered) onLongPressEnd?.Invoke();
        isPointerDown = false;
        longPressTriggered = false;
        activePointerEvent = null;
    }
}
