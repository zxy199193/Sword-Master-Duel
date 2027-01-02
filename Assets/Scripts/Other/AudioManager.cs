using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    public const string PrefKeySfxVolume = "SMD_Audio_SfxVol";
    public const string PrefKeyBgmVolume = "SMD_Audio_BgmVol";
    public const string PrefKeyMuted = "SMD_Audio_Muted";
    public const string PrefKeyAudioSchemaVer = "SMD_Audio_SchemaVer";

    private const int CurrentAudioSchemaVer = 2;
    private const float DefaultSfxVolume = 0.85f;
    private const float DefaultBgmVolume = 0.50f;
    private const float BgmInternalHeadroom = 0.42f;
    private const int SfxPoolSize = 4;

    [Header("Audio Sources")]
    public AudioSource sfxSource;       // 用于播放单次音效（旧引用兼容，独立声道优先走 4 声道池）
    public AudioSource bgmSource;       // 用于播放背景音乐

    [Header("Volume Settings")]
    [Range(0f, 1f)] public float sfxVolume = DefaultSfxVolume;
    [Range(0f, 1f)] public float bgmVolume = DefaultBgmVolume;

    public bool IsMuted { get; private set; }
    public float EffectiveBgmVolume => IsMuted ? 0f : bgmVolume;
    public float EffectiveSfxVolume => IsMuted ? 0f : sfxVolume;
    private float EffectiveBgmOutputVolume => EffectiveBgmVolume * BgmInternalHeadroom * bgmContextDuckScale;

    public event Action OnAudioSettingsChanged;

    [Header("BGM")]
    public AudioClip bgmClip;           // 背景音乐

    [Header("BGM Clips")]
    public AudioClip defaultBgmClip;    // 默认背景音乐（关卡、角色、休息、菜单等）
    public AudioClip battleBgmClip;     // 默认战斗背景音乐
    public AudioClip bossBgmClip;       // BOSS战斗背景音乐

    [Header("Victory and Defeat Sounds")]
    public AudioClip victorySFXClip;    // 胜利音效
    public AudioClip defeatSFXClip;     // 失败音效

    public enum BgmType
    {
        None,
        Default,
        Battle,
        Boss
    }

    private BgmType currentTargetBgmType = BgmType.None;
    private Coroutine bgmTransitionCoroutine;
    private float bgmContextDuckScale = 1.0f;
    private Coroutine bgmDuckCoroutine;
    private AudioSource ambienceSource;
    private Coroutine ambienceFadeCoroutine;
    private float ambienceVolumeScale = 0.35f;
    private bool ambienceTargetPlaying;
    private AudioSource[] sfxPool;
    private int sfxPoolCursor;
    private int lastArmorBreakSoundFrame = -1;
    private int lastSteamVentSoundFrame = -1;
    private int lastButtonClickSoundFrame = -1;
    private Button pressedButton;
    private bool hasPressedButton;
    private bool pressedButtonHasLegacyFx;
    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();
    private PointerEventData cachedPointerEventData;

    [Header("UI Sounds")]
    public AudioClip buttonClickClip;   // 默认按钮点击音效
    public AudioClip restActionClip;    // 休息场景动作音效（显示描述文字时播放）
    public AudioClip levelUpClip;       // 玩家升级音效
    public AudioClip rewardPopupClip;   // 结算奖励弹窗音效

    [Header("Battle Sounds")]
    public AudioClip hitNormalClip;     // 正常命中
    public AudioClip hitDefendClip;     // 攻击被防御
    public AudioClip hitMissClip;       // 攻击被闪避(Miss)

    [Header("P2-C Semantic Audio Clips")]
    public AudioClip hitHeavyClip;          // 重击/暴击（回退 hitNormalClip）
    public AudioClip armorBreakClip;        // 破甲崩裂（回退 hitHeavyClip / hitNormalClip）
    public AudioClip perfectInterceptClip;  // 完美截招（回退 hitDefendClip）
    public AudioClip heartFireIgniteClip;   // 心火过旺 / 炽汽共鸣（无回退静音）
    public AudioClip steamVentClip;         // 高压排汽 / 过热（无回退静音）
    public AudioClip campfireIgniteClip;    // 营地点火烤炭（回退 restActionClip）
    public AudioClip waterDrinkClip;        // 饮用净水（回退 restActionClip）
    public AudioClip tooltipOpenClip;       // 长按详情浮窗开启（回退 buttonClickClip）
    public AudioClip tradeCoalClip;         // 黑炭强化/行商交易（回退 rewardPopupClip）
    public AudioClip hyperSenseClip;        // 剑心洞察（无回退静音，与 BattleManager.hyperSenseSfx 联动）

    [Header("P2-C-Polish Ambience & Distant Cues")]
    public AudioClip campfireLoopClip;          // 持续营地炉火底床（6~10s 无缝循环）
    public AudioClip distantSwordResonanceClip; // 远处 K1 镇岁剑低鸣

    [Header("P2-C-Polish Mix Scales")]
    [Range(0f, 1.5f)] public float uiClickVolumeScale = 0.72f;
    [Range(0f, 1.5f)] public float armorBreakVolumeScale = 1.05f;
    [Range(0f, 1.5f)] public float perfectInterceptVolumeScale = 1.15f;
    [Range(0f, 1.5f)] public float hyperSenseVolumeScale = 0.70f;
    [Range(0f, 1.5f)] public float dualPathCueVolumeScale = 0.65f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // 在主菜单和战斗间切换不销毁

            LoadAudioPrefs();
            BuildSfxPool();
            BuildAmbienceSource();
            ApplyVolumeState();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        HandleGlobalButtonClickAudio();
    }

    private void HandleGlobalButtonClickAudio()
    {
        if (Input.GetMouseButtonDown(0))
        {
            pressedButton = null;
            hasPressedButton = false;
            pressedButtonHasLegacyFx = false;

            if (RaycastTopInteractableButton(out Button downBtn, out bool downHasLegacyFx))
            {
                pressedButton = downBtn;
                hasPressedButton = true;
                pressedButtonHasLegacyFx = downHasLegacyFx;
            }
            return;
        }

        if (!Input.GetMouseButtonUp(0)) return;

        Button cachedBtn = pressedButton;
        bool cachedHadPressed = hasPressedButton;
        bool cachedHasLegacyFx = pressedButtonHasLegacyFx;
        pressedButton = null;
        hasPressedButton = false;
        pressedButtonHasLegacyFx = false;

        if (EventSystem.current == null) return;
        if (SMDLongPressTooltipTrigger.LastSuppressedClickFrame == Time.frameCount) return;
        if (lastButtonClickSoundFrame == Time.frameCount) return;

        // 情况 A：按下时命中的按钮已因自身 onClick 自关闭、失活或被销毁，立即补播点击音
        if (cachedHadPressed && !cachedHasLegacyFx &&
            (cachedBtn == null || !cachedBtn.gameObject.activeInHierarchy || !cachedBtn.interactable))
        {
            if (cachedBtn != null)
            {
                if (ShouldSuppressGlobalClickAudio(cachedBtn)) return;
                SMDLongPressTooltipTrigger cachedLp = cachedBtn.GetComponentInParent<SMDLongPressTooltipTrigger>();
                if (cachedLp != null && cachedLp.IsSuppressingClick) return;
            }
            PlayButtonClickSound();
            return;
        }

        bool hitUpButton = RaycastTopInteractableButton(out Button upBtn, out bool upHasLegacyFx);
        if (!hitUpButton || upBtn == null) return;

        // 情况 C：按下的按钮仍活跃可交互，但抬起时已拖离该按钮 → 不误响
        if (cachedHadPressed && upBtn != cachedBtn) return;

        SMDLongPressTooltipTrigger lp = upBtn.GetComponentInParent<SMDLongPressTooltipTrigger>();
        if (lp != null && lp.IsSuppressingClick) return;
        if (upHasLegacyFx) return;

        PlayButtonClickSound();
    }

    private static bool ShouldSuppressGlobalClickAudio(Button btn)
    {
        if (btn == null) return false;
        return btn.GetComponentInParent<HitBarManager>(true) != null ||
               btn.GetComponentInParent<FlatSkillSlotUI>(true) != null ||
               btn.GetComponentInParent<FlatActionBarUI>(true) != null;
    }

    private bool RaycastTopInteractableButton(out Button button, out bool hasLegacyFx)
    {
        button = null;
        hasLegacyFx = false;
        if (EventSystem.current == null) return false;

        if (cachedPointerEventData == null)
            cachedPointerEventData = new PointerEventData(EventSystem.current);
        else
            cachedPointerEventData.Reset();

        cachedPointerEventData.position = Input.mousePosition;
        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(cachedPointerEventData, uiRaycastResults);
        if (uiRaycastResults.Count == 0) return false;

        GameObject topGo = uiRaycastResults[0].gameObject;
        if (topGo == null) return false;

        Button btn = topGo.GetComponentInParent<Button>();
        if (btn == null || !btn.isActiveAndEnabled || !btn.interactable) return false;
        if (ShouldSuppressGlobalClickAudio(btn)) return false;

        UIButtonClickEffect legacyFx = btn.GetComponent<UIButtonClickEffect>() ?? topGo.GetComponentInParent<UIButtonClickEffect>();
        button = btn;
        hasLegacyFx = legacyFx != null && legacyFx.isActiveAndEnabled && legacyFx.enableSound;
        return true;
    }

    private void LoadAudioPrefs()
    {
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeySfxVolume, DefaultSfxVolume));
        int schemaVer = PlayerPrefs.GetInt(PrefKeyAudioSchemaVer, 0);
        if (schemaVer < CurrentAudioSchemaVer)
        {
            bgmVolume = DefaultBgmVolume;
            PlayerPrefs.SetFloat(PrefKeyBgmVolume, bgmVolume);
            PlayerPrefs.SetInt(PrefKeyAudioSchemaVer, CurrentAudioSchemaVer);
            PlayerPrefs.Save();
        }
        else
        {
            bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyBgmVolume, DefaultBgmVolume));
        }
        IsMuted = PlayerPrefs.GetInt(PrefKeyMuted, 0) != 0;
    }

    private void BuildSfxPool()
    {
        sfxPool = new AudioSource[SfxPoolSize];
        for (int i = 0; i < SfxPoolSize; i++)
        {
            string childName = $"SFX_Pool_{i}";
            Transform existing = transform.Find(childName);
            GameObject child = existing != null ? existing.gameObject : new GameObject(childName);
            if (existing == null)
            {
                child.transform.SetParent(transform, false);
            }
            AudioSource src = child.GetComponent<AudioSource>();
            if (src == null) src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            sfxPool[i] = src;
        }
    }

    private void BuildAmbienceSource()
    {
        const string childName = "Ambience_Loop_Source";
        Transform existing = transform.Find(childName);
        GameObject child = existing != null ? existing.gameObject : new GameObject(childName);
        if (existing == null)
        {
            child.transform.SetParent(transform, false);
        }
        ambienceSource = child.GetComponent<AudioSource>();
        if (ambienceSource == null) ambienceSource = child.AddComponent<AudioSource>();
        ambienceSource.playOnAwake = false;
        ambienceSource.loop = true;
        ambienceSource.spatialBlend = 0f;
        ambienceSource.volume = 0f;
    }

    private void ApplyVolumeState()
    {
        if (bgmSource != null) bgmSource.volume = EffectiveBgmOutputVolume;
        if (sfxSource != null) sfxSource.volume = EffectiveSfxVolume;
        if (sfxPool != null)
        {
            for (int i = 0; i < sfxPool.Length; i++)
            {
                if (sfxPool[i] != null) sfxPool[i].volume = EffectiveSfxVolume;
            }
        }
        if (ambienceSource != null && (IsMuted || ambienceFadeCoroutine == null))
        {
            ambienceSource.volume = ambienceTargetPlaying ? Mathf.Clamp01(EffectiveSfxVolume * ambienceVolumeScale) : 0f;
        }
    }

    private void Start()
    {
        if (defaultBgmClip == null) defaultBgmClip = bgmClip;
        if (bgmSource != null) bgmSource.Stop();
        currentTargetBgmType = BgmType.None;
        SwitchBGM(BgmType.None);
    }

    // ==========================================
    // BGM（修复过渡协程竞争）
    // ==========================================
    public void SwitchBGM(BgmType type)
    {
        AudioClip targetClip = null;
        switch (type)
        {
            case BgmType.None:
                targetClip = null;
                break;
            case BgmType.Default:
                targetClip = defaultBgmClip;
                break;
            case BgmType.Battle:
                targetClip = battleBgmClip;
                break;
            case BgmType.Boss:
                targetClip = bossBgmClip;
                break;
        }

        if (bgmSource == null) return;

        bool alreadySettledOnTarget =
            currentTargetBgmType == type &&
            bgmTransitionCoroutine == null &&
            (type == BgmType.None
                ? bgmSource.clip == null
                : (bgmSource.clip == targetClip && bgmSource.isPlaying));

        if (alreadySettledOnTarget)
        {
            bgmSource.volume = EffectiveBgmOutputVolume;
            return;
        }

        currentTargetBgmType = type;

        if (bgmTransitionCoroutine != null)
        {
            StopCoroutine(bgmTransitionCoroutine);
            bgmTransitionCoroutine = null;
        }

        bgmTransitionCoroutine = StartCoroutine(FadeTransition(targetClip));
    }

    public void SetBgmContextDucking(float targetScale, float fadeSeconds = 0.45f)
    {
        float clampedTarget = Mathf.Clamp(targetScale, 0f, 1.5f);
        if (bgmDuckCoroutine != null)
        {
            StopCoroutine(bgmDuckCoroutine);
            bgmDuckCoroutine = null;
        }

        if (fadeSeconds <= 0.01f || !isActiveAndEnabled)
        {
            bgmContextDuckScale = clampedTarget;
            if (bgmTransitionCoroutine == null && bgmSource != null)
            {
                bgmSource.volume = EffectiveBgmOutputVolume;
            }
            return;
        }

        bgmDuckCoroutine = StartCoroutine(FadeBgmDuckRoutine(clampedTarget, fadeSeconds));
    }

    private System.Collections.IEnumerator FadeBgmDuckRoutine(float targetScale, float fadeSeconds)
    {
        float startScale = bgmContextDuckScale;
        float elapsed = 0f;
        while (elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            bgmContextDuckScale = Mathf.Lerp(startScale, targetScale, Mathf.Clamp01(elapsed / fadeSeconds));
            if (bgmTransitionCoroutine == null && bgmSource != null && bgmSource.isPlaying)
            {
                bgmSource.volume = EffectiveBgmOutputVolume;
            }
            yield return null;
        }

        bgmContextDuckScale = targetScale;
        if (bgmTransitionCoroutine == null && bgmSource != null)
        {
            bgmSource.volume = EffectiveBgmOutputVolume;
        }
        bgmDuckCoroutine = null;
    }

    private System.Collections.IEnumerator FadeTransition(AudioClip newClip)
    {
        float fadeTime = 0.8f; // 淡出/淡入时间

        // 若当前已在播目标曲（例如淡出途中被同曲打断切回），直接平滑接续至目标音量，避免截断爆音
        if (newClip != null && bgmSource.clip == newClip && bgmSource.isPlaying)
        {
            float resumeStartVol = bgmSource.volume;
            float resumeElapsed = 0f;
            while (resumeElapsed < fadeTime)
            {
                resumeElapsed += Time.unscaledDeltaTime;
                bgmSource.volume = Mathf.Lerp(resumeStartVol, EffectiveBgmOutputVolume, resumeElapsed / fadeTime);
                yield return null;
            }
            bgmSource.volume = EffectiveBgmOutputVolume;
            bgmTransitionCoroutine = null;
            yield break;
        }

        // 1. 淡出
        if (bgmSource.isPlaying && bgmSource.volume > 0f)
        {
            float startVal = bgmSource.volume;
            float t = 0f;
            while (t < fadeTime)
            {
                t += Time.unscaledDeltaTime;
                bgmSource.volume = Mathf.Lerp(startVal, 0f, t / fadeTime);
                yield return null;
            }
            bgmSource.volume = 0f;
            bgmSource.Stop();
        }

        // 2. 更换 Clip 并播放
        if (newClip != null)
        {
            bgmSource.clip = newClip;
            bgmSource.loop = true;
            bgmSource.volume = 0f;
            bgmSource.Play();

            // 3. 淡入
            float elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.unscaledDeltaTime;
                bgmSource.volume = Mathf.Lerp(0f, EffectiveBgmOutputVolume, elapsed / fadeTime);
                yield return null;
            }
            bgmSource.volume = EffectiveBgmOutputVolume;
        }
        else
        {
            bgmSource.clip = null;
        }
        bgmTransitionCoroutine = null;
    }

    public void PlayBGM()
    {
        if (bgmSource != null && bgmClip != null)
        {
            if (bgmTransitionCoroutine != null)
            {
                StopCoroutine(bgmTransitionCoroutine);
                bgmTransitionCoroutine = null;
            }
            currentTargetBgmType = (bgmClip == battleBgmClip) ? BgmType.Battle : (bgmClip == bossBgmClip ? BgmType.Boss : BgmType.Default);
            bgmSource.clip = bgmClip;
            bgmSource.loop = true;
            bgmSource.volume = EffectiveBgmOutputVolume;
            if (!bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }
    }

    public void StopBGM()
    {
        if (bgmTransitionCoroutine != null)
        {
            StopCoroutine(bgmTransitionCoroutine);
            bgmTransitionCoroutine = null;
        }
        currentTargetBgmType = BgmType.None;
        if (bgmSource != null && bgmSource.isPlaying)
        {
            bgmSource.Stop();
        }
    }

    // ==========================================
    // 持续环境循环音（如熄炉营地炉火 Loop）
    // ==========================================
    public void PlayAmbienceLoop(AudioClip clip, float fadeSeconds = 0.6f, float volumeScale = 0.35f)
    {
        if (ambienceSource == null) BuildAmbienceSource();
        if (ambienceSource == null) return;

        if (clip == null)
        {
            StopAmbienceLoop(fadeSeconds);
            return;
        }

        ambienceVolumeScale = Mathf.Clamp(volumeScale, 0f, 1.5f);
        ambienceTargetPlaying = true;

        if (ambienceFadeCoroutine != null)
        {
            StopCoroutine(ambienceFadeCoroutine);
            ambienceFadeCoroutine = null;
        }

        ambienceFadeCoroutine = StartCoroutine(FadeAmbienceRoutine(clip, Mathf.Max(0.05f, fadeSeconds)));
    }

    public void StopAmbienceLoop(float fadeSeconds = 0.6f)
    {
        if (ambienceSource == null) return;
        ambienceTargetPlaying = false;

        if (ambienceFadeCoroutine != null)
        {
            StopCoroutine(ambienceFadeCoroutine);
            ambienceFadeCoroutine = null;
        }

        if (!ambienceSource.isPlaying)
        {
            ambienceSource.volume = 0f;
            ambienceSource.clip = null;
            return;
        }

        ambienceFadeCoroutine = StartCoroutine(FadeAmbienceRoutine(null, Mathf.Max(0.05f, fadeSeconds)));
    }

    private System.Collections.IEnumerator FadeAmbienceRoutine(AudioClip targetClip, float fadeSeconds)
    {
        if (targetClip != null)
        {
            if (ambienceSource.clip != targetClip || !ambienceSource.isPlaying)
            {
                if (ambienceSource.isPlaying && ambienceSource.volume > 0f)
                {
                    float outStart = ambienceSource.volume;
                    float outElapsed = 0f;
                    while (outElapsed < fadeSeconds)
                    {
                        outElapsed += Time.unscaledDeltaTime;
                        ambienceSource.volume = Mathf.Lerp(outStart, 0f, outElapsed / fadeSeconds);
                        yield return null;
                    }
                    ambienceSource.Stop();
                }

                ambienceSource.clip = targetClip;
                ambienceSource.loop = true;
                ambienceSource.volume = 0f;
                ambienceSource.Play();
            }

            float inStart = ambienceSource.volume;
            float inElapsed = 0f;
            while (inElapsed < fadeSeconds)
            {
                inElapsed += Time.unscaledDeltaTime;
                float targetVol = Mathf.Clamp01(EffectiveSfxVolume * ambienceVolumeScale);
                ambienceSource.volume = Mathf.Lerp(inStart, targetVol, inElapsed / fadeSeconds);
                yield return null;
            }
            ambienceSource.volume = Mathf.Clamp01(EffectiveSfxVolume * ambienceVolumeScale);
        }
        else
        {
            float outStart = ambienceSource.volume;
            float outElapsed = 0f;
            while (outElapsed < fadeSeconds)
            {
                outElapsed += Time.unscaledDeltaTime;
                ambienceSource.volume = Mathf.Lerp(outStart, 0f, outElapsed / fadeSeconds);
                yield return null;
            }
            ambienceSource.volume = 0f;
            ambienceSource.Stop();
            ambienceSource.clip = null;
        }

        ambienceFadeCoroutine = null;
    }

    // ==========================================
    // SFX（4 声道轮转池，支持独立随机音高）
    // ==========================================
    public void PlaySFX(AudioClip clip)
    {
        PlaySFX(clip, false, 1f, 0.06f);
    }

    public void PlaySFX(AudioClip clip, bool randomizePitch, float volumeScale = 1f)
    {
        PlaySFX(clip, randomizePitch, volumeScale, 0.06f);
    }

    public void PlaySFX(AudioClip clip, bool randomizePitch, float volumeScale, float pitchJitter)
    {
        if (clip == null || IsMuted || sfxVolume <= 0.001f) return;

        float finalVol = Mathf.Clamp(EffectiveSfxVolume * volumeScale, 0f, 1.5f);
        if (randomizePitch)
        {
            finalVol *= UnityEngine.Random.Range(0.95f, 1.0f);
        }

        float jitter = Mathf.Clamp(pitchJitter, 0f, 0.25f);
        if (sfxPool != null && sfxPool.Length > 0)
        {
            AudioSource channel = sfxPool[sfxPoolCursor % sfxPool.Length];
            sfxPoolCursor = (sfxPoolCursor + 1) % sfxPool.Length;
            if (channel != null)
            {
                channel.pitch = randomizePitch ? UnityEngine.Random.Range(1f - jitter, 1f + jitter) : 1f;
                channel.volume = 1f;
                channel.PlayOneShot(clip, finalVol);
                return;
            }
        }

        if (sfxSource != null)
        {
            sfxSource.pitch = randomizePitch ? UnityEngine.Random.Range(1f - jitter, 1f + jitter) : 1f;
            sfxSource.PlayOneShot(clip, finalVol);
        }
    }

    public void StopSFX()
    {
        if (sfxSource != null)
        {
            sfxSource.Stop();
        }
        if (sfxPool != null)
        {
            for (int i = 0; i < sfxPool.Length; i++)
            {
                if (sfxPool[i] != null) sfxPool[i].Stop();
            }
        }
    }

    public void SetSFXVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeySfxVolume, sfxVolume);
        PlayerPrefs.Save();
        ApplyVolumeState();
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetBGMVolume(float volume)
    {
        bgmVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeyBgmVolume, bgmVolume);
        PlayerPrefs.Save();
        ApplyVolumeState();
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetMuted(bool muted)
    {
        IsMuted = muted;
        PlayerPrefs.SetInt(PrefKeyMuted, muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyVolumeState();
        OnAudioSettingsChanged?.Invoke();
    }

    public void ToggleMute()
    {
        SetMuted(!IsMuted);
    }

    public void PlayButtonClickSound()
    {
        if (lastButtonClickSoundFrame == Time.frameCount) return;
        lastButtonClickSoundFrame = Time.frameCount;
        PlaySFX(buttonClickClip, true, uiClickVolumeScale, 0.05f);
    }

    /// <summary>
    /// 播放战斗打击音效
    /// </summary>
    /// <param name="hitType">0 = Miss, 1 = 正常命中, 2 = 被防御</param>
    public void PlayHitSound(int hitType)
    {
        if (hitType == 1 && lastArmorBreakSoundFrame == Time.frameCount) return;
        switch (hitType)
        {
            case 0: PlaySFX(hitMissClip, true, 1f, 0.06f); break;
            case 1: PlaySFX(hitNormalClip, true, 1f, 0.06f); break;
            case 2: PlaySFX(hitDefendClip, true, 1f, 0.06f); break;
        }
    }

    public void PlayHitHeavySound()
    {
        if (lastArmorBreakSoundFrame == Time.frameCount) return;
        PlaySFX(hitHeavyClip != null ? hitHeavyClip : hitNormalClip, true, 1f, 0.06f);
    }

    public void PlayArmorBreakSound()
    {
        lastArmorBreakSoundFrame = Time.frameCount;
        AudioClip clip = armorBreakClip != null ? armorBreakClip : (hitHeavyClip != null ? hitHeavyClip : hitNormalClip);
        PlaySFX(clip, false, armorBreakVolumeScale, 0f);
    }

    public void PlayPerfectInterceptSound()
    {
        PlaySFX(perfectInterceptClip != null ? perfectInterceptClip : hitDefendClip, true, perfectInterceptVolumeScale, 0.05f);
    }

    public void PlayHeartFireIgniteSound()
    {
        PlaySFX(heartFireIgniteClip, false, dualPathCueVolumeScale, 0f);
    }

    public void PlaySteamVentSound()
    {
        if (lastSteamVentSoundFrame == Time.frameCount) return;
        lastSteamVentSoundFrame = Time.frameCount;
        PlaySFX(steamVentClip, false, dualPathCueVolumeScale, 0f);
    }

    public void PlayCampfireIgniteSound()
    {
        PlaySFX(campfireIgniteClip != null ? campfireIgniteClip : restActionClip, false, 1f, 0f);
    }

    public void PlayDistantSwordResonanceSound()
    {
        PlaySFX(distantSwordResonanceClip, false, 0.90f, 0f);
    }

    public void PlayWaterDrinkSound()
    {
        PlaySFX(waterDrinkClip != null ? waterDrinkClip : restActionClip, false, 1f, 0f);
    }

    public void PlayTooltipOpenSound()
    {
        PlaySFX(tooltipOpenClip != null ? tooltipOpenClip : buttonClickClip, true, 0.55f, 0.05f);
    }

    public void PlayTradeCoalSound()
    {
        PlaySFX(tradeCoalClip != null ? tradeCoalClip : rewardPopupClip, false, 1f, 0f);
    }

    public void PlayHyperSenseSound()
    {
        PlaySFX(hyperSenseClip, false, hyperSenseVolumeScale, 0f);
    }

    public void PlayRestActionSound()
    {
        PlaySFX(restActionClip, false, 1f, 0f);
    }

    public void PlayLevelUpSound()
    {
        PlaySFX(levelUpClip, false, 1f, 0f);
    }

    public void PlayRewardPopupSound()
    {
        PlaySFX(rewardPopupClip, false, 1f, 0f);
    }

    public void PlayVictorySound()
    {
        PlaySFX(victorySFXClip, false, 1f, 0f);
    }

    public void PlayDefeatSound()
    {
        PlaySFX(defeatSFXClip, false, 1f, 0f);
    }
}