using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-C-Polish 双道资源强视觉提示类型（零射线阻挡横幅 + 底条脉冲）。
/// </summary>
public enum DualPathAlertKind
{
    HeartFireBlazing,
    HeartFireOverload,
    FurnaceOverheat,
    BlazeSteam
}

/// <summary>
/// M1 顶部状态 HUD 控制器（对应 UI_Contract_M1 第 1 节）：
/// 严格左右分置（y=0..52 / 4x 0..208px），正中避让镇岁剑。
/// </summary>
public class BattleHUDV2 : MonoBehaviour
{
    [Header("左右角色信息（复用 RoleInfoUI）")]
    public RoleInfoUI playerInfoUI;
    public RoleInfoUI enemyInfoUI;

    [Header("我方双道资源窄条 (心火 / 炉压 / 炽汽共鸣)")]
    public Slider heartFireSlider;
    public Image heartFireFillImage;
    public Text heartFireText;

    public Slider furnacePressureSlider;
    public Image furnacePressureFillImage;
    public Text furnacePressureText;

    public GameObject blazeSteamBadge;

    [Header("顶角单局与双通货信息")]
    public Text stageStepText;
    public Text blackCoalText;
    public Text cleanWaterText;

    [Header("K1 余烬种指示槽 (首通后显现)")]
    public Image[] emberSeedSlots = new Image[3];
    public Sprite emberSeedLitSprite;
    public Sprite emberSeedEmptySprite;

    [Header("P2-A 行囊双入口与双道长按浮窗 (2A / 3A)")]
    public Button openLoadoutBtn;
    public Button openAudioSettingsBtn;
    public Button bottomRelicBagBtn;
    public Text bottomRelicCountText;
    public SMDLongPressTooltipTrigger heartFireTooltipTrigger;
    public SMDLongPressTooltipTrigger furnacePressureTooltipTrigger;

    [Header("P2-C-Polish 心火/炉压强视觉横幅与边缘晕光（可留空，运行期自动构建零阻挡层）")]
    public GameObject dualPathBannerRoot;
    public Text dualPathBannerText;
    public Outline dualPathBannerOutline;
    public Image screenEdgeTintOverlay;

    private BattleManager boundBattleManager;
    private BattleEntity boundPlayer;
    private bool p2aListenersBound;

    private CanvasGroup dualPathBannerCanvasGroup;
    private Outline heartFirePulseOutline;
    private Outline furnacePulseOutline;
    private Outline blazeBadgePulseOutline;
    private Vector3 heartFireBaseScale = Vector3.one;
    private Vector3 furnaceBaseScale = Vector3.one;
    private Vector3 blazeBadgeBaseScale = Vector3.one;
    private bool pulseTargetsCached;
    private bool heartFirePulseActive;
    private bool furnacePulseActive;
    private Coroutine heartFirePulseCo;
    private Coroutine furnacePulseCo;
    private Coroutine blazePulseCo;
    private Coroutine bannerCo;
    private Coroutine edgeTintCo;

    // L1 锁定四色系
    private static readonly Color ColorIdle = new Color(0.42f, 0.39f, 0.36f);
    private static readonly Color ColorAmber = new Color(0xE8 / 255f, 0x8B / 255f, 0x2E / 255f, 1f);      // #E88B2E 琥珀暖橘
    private static readonly Color ColorEmberRed = new Color(0xB5 / 255f, 0x3E / 255f, 0x24 / 255f, 1f);   // #B53E24 暗红炭火
    private static readonly Color ColorMoltenGold = new Color(0xF7 / 255f, 0xC6 / 255f, 0x5E / 255f, 1f); // #F7C65E 熔铜黄
    private static readonly Color ColorHotSteam = new Color(0xCF / 255f, 0xC8 / 255f, 0xBA / 255f, 1f);   // #CFC8BA 惨白热汽

    private void Update()
    {
        if (boundPlayer == null) return;
        CachePulseTargets();

        float breath = 0.35f + 0.50f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.8f));

        if (!heartFirePulseActive && heartFirePulseOutline != null)
        {
            if (boundPlayer.IsHeartFireOverloaded())
            {
                Color c = ColorEmberRed;
                c.a = breath;
                heartFirePulseOutline.enabled = true;
                heartFirePulseOutline.effectColor = c;
                heartFirePulseOutline.effectDistance = new Vector2(2f, -2f);
            }
            else if (heartFirePulseOutline.enabled)
            {
                heartFirePulseOutline.enabled = false;
            }
        }

        if (!furnacePulseActive && furnacePulseOutline != null)
        {
            if (boundPlayer.IsValveLocked)
            {
                Color c = ColorHotSteam;
                c.a = breath;
                furnacePulseOutline.enabled = true;
                furnacePulseOutline.effectColor = c;
                furnacePulseOutline.effectDistance = new Vector2(2f, -2f);
            }
            else if (furnacePulseOutline.enabled)
            {
                furnacePulseOutline.enabled = false;
            }
        }
    }

    private void OnDisable()
    {
        StopAlertVisuals();
    }

    public void BindBattle(BattleManager bm)
    {
        UnbindCurrent();
        StopAlertVisuals();
        EnsureP2AListeners();
        boundBattleManager = bm;
        if (bm == null) return;

        boundPlayer = bm.playerEntity;
        if (playerInfoUI != null && bm.playerEntity != null) playerInfoUI.BindEntity(bm.playerEntity);
        if (enemyInfoUI != null && bm.enemyEntity != null) enemyInfoUI.BindEntity(bm.enemyEntity);

        if (boundPlayer != null) boundPlayer.OnDualPathChanged += OnPlayerDualPathChanged;
        if (GameManager.Instance != null) GameManager.Instance.OnRunCurrencyOrProgressChanged += RefreshRunHeader;

        CachePulseTargets();
        EnsureDualPathTooltipTriggers();
        RefreshAll();
    }

    public void TriggerDualPathAlert(DualPathAlertKind kind)
    {
        if (!isActiveAndEnabled) return;
        CachePulseTargets();
        EnsureRuntimeAlertWidgets();

        Color accent;
        string bannerMessage;
        bool triggerEdgeFlash = true;

        switch (kind)
        {
            case DualPathAlertKind.HeartFireBlazing:
                accent = ColorAmber;
                bannerMessage = "心火炽盛 · 伤害↑ / 招式加宽";
                triggerEdgeFlash = false;
                StartBarPulse(ref heartFirePulseCo, heartFireSlider != null ? heartFireSlider.transform : null, heartFireBaseScale, heartFirePulseOutline, accent, 0);
                break;
            case DualPathAlertKind.HeartFireOverload:
                accent = ColorEmberRed;
                bannerMessage = "心火过旺 · 伤害↑ / 回合末灼伤";
                StartBarPulse(ref heartFirePulseCo, heartFireSlider != null ? heartFireSlider.transform : null, heartFireBaseScale, heartFirePulseOutline, accent, 0);
                break;
            case DualPathAlertKind.FurnaceOverheat:
                accent = ColorHotSteam;
                bannerMessage = "炉压过热 · 排汽锁闭 1 回合";
                StartBarPulse(ref furnacePulseCo, furnacePressureSlider != null ? furnacePressureSlider.transform : null, furnaceBaseScale, furnacePulseOutline, accent, 1);
                break;
            default:
                accent = ColorMoltenGold;
                bannerMessage = "炽汽共鸣 · 双道强化激活";
                StartBarPulse(ref blazePulseCo, blazeSteamBadge != null ? blazeSteamBadge.transform : null, blazeBadgeBaseScale, blazeBadgePulseOutline, accent, 2);
                break;
        }

        if (dualPathBannerRoot != null && dualPathBannerText != null)
        {
            if (bannerCo != null) StopCoroutine(bannerCo);
            bannerCo = StartCoroutine(ShowBannerRoutine(bannerMessage, accent));
        }

        if (triggerEdgeFlash && screenEdgeTintOverlay != null)
        {
            if (edgeTintCo != null) StopCoroutine(edgeTintCo);
            edgeTintCo = StartCoroutine(ScreenEdgeFlashRoutine(accent));
        }
    }

    private void CachePulseTargets()
    {
        if (pulseTargetsCached) return;
        pulseTargetsCached = true;

        if (heartFireSlider != null)
        {
            heartFireBaseScale = heartFireSlider.transform.localScale;
            heartFirePulseOutline = GetOrAddPulseOutline(heartFireSlider.gameObject);
        }
        if (furnacePressureSlider != null)
        {
            furnaceBaseScale = furnacePressureSlider.transform.localScale;
            furnacePulseOutline = GetOrAddPulseOutline(furnacePressureSlider.gameObject);
        }
        if (blazeSteamBadge != null)
        {
            blazeBadgeBaseScale = blazeSteamBadge.transform.localScale;
            blazeBadgePulseOutline = GetOrAddPulseOutline(blazeSteamBadge);
        }
    }

    private static Outline GetOrAddPulseOutline(GameObject go)
    {
        if (go == null) return null;
        if (go.GetComponent<Graphic>() == null)
        {
            Graphic childGraphic = go.GetComponentInChildren<Graphic>(true);
            if (childGraphic == null) return null;
            go = childGraphic.gameObject;
        }
        Outline ol = go.GetComponent<Outline>();
        if (ol == null)
        {
            ol = go.AddComponent<Outline>();
            ol.effectDistance = new Vector2(2f, -2f);
            ol.enabled = false;
        }
        return ol;
    }

    private void EnsureRuntimeAlertWidgets()
    {
        Canvas rootCanvas = GetComponentInParent<Canvas>();
        Transform host = rootCanvas != null ? rootCanvas.transform : transform;

        if (screenEdgeTintOverlay == null)
        {
            Transform existingEdge = host.Find("DualPathEdgeTint_Runtime");
            GameObject edgeGo = existingEdge != null ? existingEdge.gameObject : new GameObject("DualPathEdgeTint_Runtime");
            if (existingEdge == null)
            {
                edgeGo.transform.SetParent(host, false);
                RectTransform rt = edgeGo.AddComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            screenEdgeTintOverlay = edgeGo.GetComponent<Image>() ?? edgeGo.AddComponent<Image>();
            screenEdgeTintOverlay.raycastTarget = false;
            screenEdgeTintOverlay.color = new Color(0f, 0f, 0f, 0f);
            edgeGo.SetActive(false);
        }
        else
        {
            screenEdgeTintOverlay.raycastTarget = false;
        }

        if (dualPathBannerRoot == null)
        {
            Transform existingBanner = host.Find("DualPathAlertBanner_Runtime");
            GameObject bannerGo = existingBanner != null ? existingBanner.gameObject : new GameObject("DualPathAlertBanner_Runtime");
            if (existingBanner == null)
            {
                bannerGo.transform.SetParent(host, false);
                RectTransform rt = bannerGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.72f);
                rt.anchorMax = new Vector2(0.5f, 0.72f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(860f, 88f);
                rt.anchoredPosition = Vector2.zero;

                Image bg = bannerGo.AddComponent<Image>();
                bg.color = new Color(0.08f, 0.06f, 0.08f, 0.92f);
                bg.raycastTarget = false;

                dualPathBannerOutline = bannerGo.AddComponent<Outline>();
                dualPathBannerOutline.effectDistance = new Vector2(2f, -2f);
                dualPathBannerOutline.effectColor = ColorAmber;

                dualPathBannerCanvasGroup = bannerGo.AddComponent<CanvasGroup>();
                dualPathBannerCanvasGroup.blocksRaycasts = false;
                dualPathBannerCanvasGroup.interactable = false;

                GameObject textGo = new GameObject("BannerText");
                textGo.transform.SetParent(bannerGo.transform, false);
                RectTransform trt = textGo.AddComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(20f, 6f);
                trt.offsetMax = new Vector2(-20f, -6f);

                dualPathBannerText = textGo.AddComponent<Text>();
                dualPathBannerText.alignment = TextAnchor.MiddleCenter;
                dualPathBannerText.fontSize = 36;
                dualPathBannerText.fontStyle = FontStyle.Normal;
                dualPathBannerText.raycastTarget = false;
                dualPathBannerText.supportRichText = false;
                dualPathBannerText.horizontalOverflow = HorizontalWrapMode.Overflow;
                dualPathBannerText.verticalOverflow = VerticalWrapMode.Overflow;

                Font inheritedFont = (heartFireText != null ? heartFireText.font : null)
                                     ?? (furnacePressureText != null ? furnacePressureText.font : null)
                                     ?? (stageStepText != null ? stageStepText.font : null)
                                     ?? (blackCoalText != null ? blackCoalText.font : null);
                if (inheritedFont != null) dualPathBannerText.font = inheritedFont;
            }
            else
            {
                dualPathBannerOutline = bannerGo.GetComponent<Outline>();
                dualPathBannerCanvasGroup = bannerGo.GetComponent<CanvasGroup>();
                dualPathBannerText = bannerGo.GetComponentInChildren<Text>(true);
            }
            dualPathBannerRoot = bannerGo;
            dualPathBannerRoot.SetActive(false);
        }
        else
        {
            if (dualPathBannerOutline == null) dualPathBannerOutline = dualPathBannerRoot.GetComponent<Outline>();
            if (dualPathBannerCanvasGroup == null) dualPathBannerCanvasGroup = dualPathBannerRoot.GetComponent<CanvasGroup>();
            if (dualPathBannerCanvasGroup != null)
            {
                dualPathBannerCanvasGroup.blocksRaycasts = false;
                dualPathBannerCanvasGroup.interactable = false;
            }
            Image bg = dualPathBannerRoot.GetComponent<Image>();
            if (bg != null) bg.raycastTarget = false;
            if (dualPathBannerText != null) dualPathBannerText.raycastTarget = false;
        }
    }

    private void StartBarPulse(ref Coroutine slot, Transform target, Vector3 baseScale, Outline outline, Color accent, int channel)
    {
        if (target == null) return;
        if (slot != null) StopCoroutine(slot);
        slot = StartCoroutine(BarPulseRoutine(target, baseScale, outline, accent, channel));
    }

    private IEnumerator BarPulseRoutine(Transform target, Vector3 baseScale, Outline outline, Color accent, int channel)
    {
        SetPulseActiveFlag(channel, true);
        const float duration = 0.45f;
        float elapsed = 0f;

        if (outline != null)
        {
            outline.enabled = true;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scaleFactor = t < 0.35f
                ? Mathf.Lerp(1f, 1.08f, t / 0.35f)
                : Mathf.Lerp(1.08f, 1f, (t - 0.35f) / 0.65f);
            target.localScale = baseScale * scaleFactor;

            if (outline != null)
            {
                Color c = accent;
                c.a = Mathf.Lerp(1f, 0.25f, t);
                outline.effectColor = c;
            }
            yield return null;
        }

        target.localScale = baseScale;
        if (outline != null) outline.enabled = false;
        SetPulseActiveFlag(channel, false);
        ClearPulseCoroutineSlot(channel);
    }

    private void SetPulseActiveFlag(int channel, bool active)
    {
        if (channel == 0) heartFirePulseActive = active;
        else if (channel == 1) furnacePulseActive = active;
    }

    private void ClearPulseCoroutineSlot(int channel)
    {
        if (channel == 0) heartFirePulseCo = null;
        else if (channel == 1) furnacePulseCo = null;
        else blazePulseCo = null;
    }

    private IEnumerator ShowBannerRoutine(string message, Color accent)
    {
        const float totalDuration = 1.35f;
        const float fadeIn = 0.12f;
        const float fadeOut = 0.28f;

        dualPathBannerRoot.SetActive(true);
        dualPathBannerRoot.transform.SetAsLastSibling();
        if (SMDDetailTooltipPanel.Instance != null &&
            SMDDetailTooltipPanel.Instance.transform.parent == dualPathBannerRoot.transform.parent)
        {
            SMDDetailTooltipPanel.Instance.transform.SetAsLastSibling();
        }

        dualPathBannerText.text = message;
        dualPathBannerText.color = accent;
        if (dualPathBannerOutline != null)
        {
            dualPathBannerOutline.enabled = true;
            dualPathBannerOutline.effectColor = accent;
            dualPathBannerOutline.effectDistance = new Vector2(2f, -2f);
        }

        float elapsed = 0f;
        while (elapsed < totalDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = 1f;
            if (elapsed < fadeIn) alpha = elapsed / fadeIn;
            else if (elapsed > totalDuration - fadeOut) alpha = Mathf.Clamp01((totalDuration - elapsed) / fadeOut);

            if (dualPathBannerCanvasGroup != null) dualPathBannerCanvasGroup.alpha = alpha;
            yield return null;
        }

        if (dualPathBannerCanvasGroup != null) dualPathBannerCanvasGroup.alpha = 0f;
        dualPathBannerRoot.SetActive(false);
        bannerCo = null;
    }

    private IEnumerator ScreenEdgeFlashRoutine(Color accent)
    {
        const float duration = 0.28f;
        screenEdgeTintOverlay.gameObject.SetActive(true);
        screenEdgeTintOverlay.transform.SetAsLastSibling();
        if (dualPathBannerRoot != null &&
            dualPathBannerRoot.activeSelf &&
            dualPathBannerRoot.transform.parent == screenEdgeTintOverlay.transform.parent)
        {
            dualPathBannerRoot.transform.SetAsLastSibling();
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Color c = accent;
            c.a = Mathf.Lerp(0.18f, 0f, t);
            screenEdgeTintOverlay.color = c;
            yield return null;
        }

        screenEdgeTintOverlay.color = new Color(accent.r, accent.g, accent.b, 0f);
        screenEdgeTintOverlay.gameObject.SetActive(false);
        edgeTintCo = null;
    }

    private void StopAlertVisuals()
    {
        if (heartFirePulseCo != null) { StopCoroutine(heartFirePulseCo); heartFirePulseCo = null; }
        if (furnacePulseCo != null) { StopCoroutine(furnacePulseCo); furnacePulseCo = null; }
        if (blazePulseCo != null) { StopCoroutine(blazePulseCo); blazePulseCo = null; }
        if (bannerCo != null) { StopCoroutine(bannerCo); bannerCo = null; }
        if (edgeTintCo != null) { StopCoroutine(edgeTintCo); edgeTintCo = null; }

        heartFirePulseActive = false;
        furnacePulseActive = false;

        if (pulseTargetsCached)
        {
            if (heartFireSlider != null) heartFireSlider.transform.localScale = heartFireBaseScale;
            if (furnacePressureSlider != null) furnacePressureSlider.transform.localScale = furnaceBaseScale;
            if (blazeSteamBadge != null) blazeSteamBadge.transform.localScale = blazeBadgeBaseScale;
            if (heartFirePulseOutline != null) heartFirePulseOutline.enabled = false;
            if (furnacePulseOutline != null) furnacePulseOutline.enabled = false;
            if (blazeBadgePulseOutline != null) blazeBadgePulseOutline.enabled = false;
        }

        if (dualPathBannerRoot != null) dualPathBannerRoot.SetActive(false);
        if (screenEdgeTintOverlay != null)
        {
            screenEdgeTintOverlay.color = new Color(0f, 0f, 0f, 0f);
            screenEdgeTintOverlay.gameObject.SetActive(false);
        }
    }

    private void EnsureP2AListeners()
    {
        if (p2aListenersBound) return;
        p2aListenersBound = true;
        if (openLoadoutBtn != null) openLoadoutBtn.onClick.AddListener(CharacterLoadoutPanelUI.ToggleOrShow);
        if (openAudioSettingsBtn != null) openAudioSettingsBtn.onClick.AddListener(AudioSettingsModalUI.ToggleOrShow);
        if (bottomRelicBagBtn != null) bottomRelicBagBtn.onClick.AddListener(CharacterLoadoutPanelUI.ToggleOrShow);
    }

    private void EnsureDualPathTooltipTriggers()
    {
        if (heartFireTooltipTrigger == null && heartFireSlider != null)
            heartFireTooltipTrigger = heartFireSlider.GetComponent<SMDLongPressTooltipTrigger>()
                                      ?? heartFireSlider.gameObject.AddComponent<SMDLongPressTooltipTrigger>();
        if (heartFireTooltipTrigger != null)
            heartFireTooltipTrigger.SetPayloadProvider(() => SMDTooltipFormatter.BuildHeartFirePayload(boundPlayer));

        if (furnacePressureTooltipTrigger == null && furnacePressureSlider != null)
            furnacePressureTooltipTrigger = furnacePressureSlider.GetComponent<SMDLongPressTooltipTrigger>()
                                            ?? furnacePressureSlider.gameObject.AddComponent<SMDLongPressTooltipTrigger>();
        if (furnacePressureTooltipTrigger != null)
            furnacePressureTooltipTrigger.SetPayloadProvider(() => SMDTooltipFormatter.BuildFurnacePressurePayload(boundPlayer));
    }

    public void RefreshAll()
    {
        RefreshDualPath(boundPlayer);
        RefreshRunHeader();
    }

    private void OnPlayerDualPathChanged()
    {
        RefreshDualPath(boundPlayer);
    }

    public void RefreshDualPath(BattleEntity player)
    {
        if (player == null) return;

        int maxHf = player.GetMaxHeartFire();
        if (heartFireSlider != null)
        {
            heartFireSlider.maxValue = maxHf;
            heartFireSlider.value = player.heartFire;
        }
        if (heartFireFillImage != null)
        {
            heartFireFillImage.color = player.IsHeartFireOverloaded() ? ColorEmberRed :
                (player.IsHeartFireBlazing() ? ColorAmber : ColorIdle);
        }
        if (heartFireText != null)
        {
            heartFireText.text = player.IsHeartFireOverloaded()
                ? $"过旺 {player.heartFire}"
                : $"心火 {player.heartFire}";
        }

        int maxFp = player.GetMaxFurnacePressure();
        if (furnacePressureSlider != null)
        {
            furnacePressureSlider.maxValue = maxFp;
            furnacePressureSlider.value = player.furnacePressure;
        }
        if (furnacePressureFillImage != null)
        {
            furnacePressureFillImage.color = player.IsValveLocked ? ColorHotSteam :
                (player.IsFurnaceFullPressure() ? ColorMoltenGold : ColorIdle);
        }
        if (furnacePressureText != null)
        {
            furnacePressureText.text = player.IsValveLocked
                ? $"锁闭({player.valveLockedTurns})"
                : $"炉压 {player.furnacePressure}";
        }

        if (blazeSteamBadge != null)
            blazeSteamBadge.SetActive(player.IsBlazeSteamActive());
    }

    public void RefreshRunHeader()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        if (stageStepText != null)
            stageStepText.text = gm.GetCurrentStageStepDisplayText();

        if (blackCoalText != null && gm.playerProfile != null)
            blackCoalText.text = $"炭 {gm.playerProfile.totalGold}";

        if (cleanWaterText != null && gm.playerProfile != null)
            cleanWaterText.text = $"水 {gm.playerProfile.cleanWater}";

        if (bottomRelicCountText != null)
        {
            int relicCount = 0;
            var accs = gm.playerProfile != null ? gm.playerProfile.equippedAccessories : null;
            if (accs != null)
            {
                for (int i = 0; i < accs.Count; i++)
                    if (accs[i] != null) relicCount++;
            }
            bottomRelicCountText.text = $"器 {relicCount}";
        }

        bool showSeeds = gm.MetaSave != null && (gm.MetaSave.hasNormalCleared || gm.MetaSave.swordGatePermanentlyUnlocked);
        if (emberSeedSlots != null)
        {
            for (int i = 0; i < emberSeedSlots.Length; i++)
            {
                if (emberSeedSlots[i] == null) continue;
                emberSeedSlots[i].gameObject.SetActive(showSeeds);
                if (!showSeeds) continue;

                bool lit = gm.MetaSave.swordGatePermanentlyUnlocked ||
                           (gm.RunSave != null && gm.RunSave.emberSeedsLit != null && i < gm.RunSave.emberSeedsLit.Length && gm.RunSave.emberSeedsLit[i]);
                if (lit && emberSeedLitSprite != null) emberSeedSlots[i].sprite = emberSeedLitSprite;
                else if (!lit && emberSeedEmptySprite != null) emberSeedSlots[i].sprite = emberSeedEmptySprite;
                emberSeedSlots[i].color = lit ? ColorEmberRed : ColorIdle;
            }
        }
    }

    private void UnbindCurrent()
    {
        if (boundPlayer != null) boundPlayer.OnDualPathChanged -= OnPlayerDualPathChanged;
        if (GameManager.Instance != null) GameManager.Instance.OnRunCurrencyOrProgressChanged -= RefreshRunHeader;
        boundPlayer = null;
    }

    private void OnDestroy()
    {
        UnbindCurrent();
    }
}
