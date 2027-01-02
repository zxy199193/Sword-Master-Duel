using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// P2-A 全局统一 0.30s 长按详情浮窗触发器（3A 拍板）。
/// 按住满阈值弹出 SMDDetailTooltipPanel，并在松手时彻底拦截同节点/子节点 Button 的本次点击，杜绝误买误领误出招。
/// </summary>
public class SMDLongPressTooltipTrigger : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler, IDragHandler
{
    [Header("长按参数 (3A 全局统一 0.30s)")]
    public float longPressThreshold = 0.30f;
    public float dragCancelDistance = 18f;
    public RectTransform anchorOverride;

    private SMDTooltipPayload staticPayload;
    private Func<SMDTooltipPayload> payloadProvider;

    private bool isPointerDown;
    private bool longPressTriggered;
    private bool suppressNextClick;
    private int suppressedFrame = -1;
    private float pointerDownTimer;
    private Vector2 pressStartPos;
    private PointerEventData activePointerEvent;

    public static int LastSuppressedClickFrame { get; private set; } = -1;

    public bool IsSuppressingClick => suppressNextClick || suppressedFrame == Time.frameCount;

    public void SetPayload(SMDTooltipPayload payload)
    {
        staticPayload = payload;
        payloadProvider = null;
    }

    public void SetPayloadProvider(Func<SMDTooltipPayload> provider)
    {
        payloadProvider = provider;
        staticPayload = null;
    }

    public void ClearPayload()
    {
        staticPayload = null;
        payloadProvider = null;
        CancelHold(hideTooltip: true);
    }

    /// <summary>
    /// 供 Button.onClick 监听函数进行双保险拦截：若本次释放由长按结束，返回 true 并消耗标记。
    /// </summary>
    public bool ConsumeSuppressedClick()
    {
        if (suppressNextClick || suppressedFrame == Time.frameCount)
        {
            suppressNextClick = false;
            suppressedFrame = -1;
            LastSuppressedClickFrame = Time.frameCount;
            return true;
        }
        return false;
    }

    private void Update()
    {
        if (!isPointerDown || longPressTriggered) return;
        pointerDownTimer += Time.unscaledDeltaTime;
        if (pointerDownTimer >= longPressThreshold)
        {
            SMDTooltipPayload payload = payloadProvider != null ? payloadProvider() : staticPayload;
            if (payload == null)
            {
                isPointerDown = false;
                return;
            }

            longPressTriggered = true;
            suppressNextClick = true;
            suppressedFrame = Time.frameCount;
            LastSuppressedClickFrame = Time.frameCount;

            if (activePointerEvent != null)
            {
                activePointerEvent.eligibleForClick = false;
                activePointerEvent.pointerPress = null;
            }

            var panel = SMDDetailTooltipPanel.EnsureOrGetInstance();
            if (panel != null)
            {
                RectTransform anchor = anchorOverride != null ? anchorOverride : (transform as RectTransform);
                panel.Show(payload, anchor);
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (payloadProvider == null && staticPayload == null) return;
        activePointerEvent = eventData;
        pressStartPos = eventData.position;
        isPointerDown = true;
        longPressTriggered = false;
        suppressNextClick = false;
        pointerDownTimer = 0f;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isPointerDown) return;
        if (Vector2.Distance(eventData.position, pressStartPos) > dragCancelDistance)
        {
            CancelHold(hideTooltip: longPressTriggered);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (longPressTriggered)
        {
            if (eventData != null)
            {
                eventData.eligibleForClick = false;
                eventData.pointerPress = null;
            }
            suppressedFrame = Time.frameCount;
            LastSuppressedClickFrame = Time.frameCount;
            SMDDetailTooltipPanel.HideActive();
        }
        isPointerDown = false;
        longPressTriggered = false;
        activePointerEvent = null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (suppressNextClick || suppressedFrame == Time.frameCount)
        {
            LastSuppressedClickFrame = Time.frameCount;
            eventData?.Use();
            suppressNextClick = false;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (isPointerDown || longPressTriggered)
        {
            CancelHold(hideTooltip: longPressTriggered);
        }
    }

    private void OnDisable()
    {
        CancelHold(hideTooltip: longPressTriggered);
    }

    private void OnDestroy()
    {
        CancelHold(hideTooltip: longPressTriggered);
    }

    private void CancelHold(bool hideTooltip)
    {
        if (hideTooltip) SMDDetailTooltipPanel.HideActive();
        isPointerDown = false;
        longPressTriggered = false;
        activePointerEvent = null;
    }
}
