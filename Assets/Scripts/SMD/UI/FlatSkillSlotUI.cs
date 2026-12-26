using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// B-UI-1 底部扁平招式单槽（对应 UI_Contract_M1 第 3.2 节）：
/// 短按直接出招，长按（>= 0.35s）浮出半透明详情贴士，零二级弹窗。
/// </summary>
public class FlatSkillSlotUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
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

    [Header("长按阈值 (秒)")]
    public float longPressThreshold = 0.35f;

    private SkillSlot boundSlot;
    private bool isUsable;
    private bool isPointerDown;
    private bool longPressTriggered;
    private float pointerDownTimer;

    private Action<SkillSlot> onTapCast;
    private Action<SkillSlot> onLongPressStart;
    private Action onLongPressEnd;

    private static readonly Color BasicFrameColor = new Color(0.45f, 0.43f, 0.41f);
    private static readonly Color InnerForceFrameColor = new Color(0.85f, 0.22f, 0.16f); // 暗红炭火
    private static readonly Color SteamFrameColor = new Color(0.92f, 0.90f, 0.86f);      // 惨白热汽
    private static readonly Color HybridFrameColor = new Color(0.95f, 0.76f, 0.31f);     // 熔铜黄

    public void Bind(SkillSlot slot, int actualStaminaCost, bool usable, bool isActiveStance,
                     Action<SkillSlot> tapCallback, Action<SkillSlot> holdStartCallback, Action holdEndCallback)
    {
        boundSlot = slot;
        isUsable = usable;
        onTapCast = tapCallback;
        onLongPressStart = holdStartCallback;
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
            onLongPressStart?.Invoke(boundSlot);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (boundSlot == null) return;
        isPointerDown = true;
        longPressTriggered = false;
        pointerDownTimer = 0f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isPointerDown) return;
        isPointerDown = false;
        if (longPressTriggered)
        {
            onLongPressEnd?.Invoke();
        }
        else if (isUsable)
        {
            onTapCast?.Invoke(boundSlot);
        }
        longPressTriggered = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (isPointerDown)
        {
            isPointerDown = false;
            if (longPressTriggered) onLongPressEnd?.Invoke();
            longPressTriggered = false;
        }
    }
}
