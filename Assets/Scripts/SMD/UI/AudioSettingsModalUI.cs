using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-C 极简音量设置悬浮弹窗控制器（3A 拍板 · UI_AudioSettingsModal）。
/// 沿用 isShowingNow 防 Awake() 自隐保护与 EnsureOrGetInstance() 静态入口。
/// </summary>
public class AudioSettingsModalUI : MonoBehaviour
{
    public static AudioSettingsModalUI Instance { get; private set; }

    [Header("面板根与标题")]
    public GameObject panelRoot;
    public Text titleText;

    [Header("配乐 / 音效滑块与百分比")]
    public Slider bgmSlider;
    public Text bgmPercentText;
    public Slider sfxSlider;
    public Text sfxPercentText;

    [Header("静音与关闭按钮")]
    public Button muteToggleBtn;
    public Text muteToggleLabel;
    public Button closeBtn;
    public Button backdropCloseBtn;

    private bool isShowingNow;
    private bool isSyncingUi;
    private bool listenersBound;
    private float lastSfxPreviewTime = -10f;
    private AudioManager subscribedAudio;

    private const float SfxPreviewThrottleSeconds = 0.12f;

    private void Awake()
    {
        Instance = this;
        BindUiListeners();
        if (!isShowingNow) Hide();
    }

    private void OnEnable()
    {
        BindAudioSubscription();
        SyncFromAudioManager();
    }

    private void OnDisable()
    {
        UnbindAudioSubscription();
    }

    private void OnDestroy()
    {
        UnbindAudioSubscription();
        if (Instance == this) Instance = null;
    }

    public static AudioSettingsModalUI EnsureOrGetInstance()
    {
        if (Instance != null) return Instance;

        if (GameManager.Instance != null && GameManager.Instance.audioSettingsModalUI != null)
        {
            Instance = GameManager.Instance.audioSettingsModalUI;
            return Instance;
        }

        Instance = FindObjectOfType<AudioSettingsModalUI>(true);
        return Instance;
    }

    public static void ToggleOrShow()
    {
        AudioSettingsModalUI modal = EnsureOrGetInstance();
        if (modal == null)
        {
            Debug.LogWarning("[AudioSettingsModalUI] 未找到 UI_AudioSettingsModal 实例，请由 T3 完成场景装配。");
            return;
        }
        modal.Toggle();
    }

    public void Toggle()
    {
        if (isShowingNow && IsRootVisible())
            Hide();
        else
            Show();
    }

    public void Show()
    {
        isShowingNow = true;
        BindUiListeners();

        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(true);

        transform.SetAsLastSibling();
        if (SMDDetailTooltipPanel.Instance != null && SMDDetailTooltipPanel.Instance.transform.parent == transform.parent)
        {
            SMDDetailTooltipPanel.Instance.transform.SetAsLastSibling();
        }

        if (titleText != null) titleText.text = "音量设置";

        BindAudioSubscription();
        SyncFromAudioManager();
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

    private bool IsRootVisible()
    {
        if (!gameObject.activeInHierarchy) return false;
        if (panelRoot != null && panelRoot != gameObject) return panelRoot.activeSelf;
        return true;
    }

    private void BindUiListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (bgmSlider != null)
        {
            bgmSlider.minValue = 0f;
            bgmSlider.maxValue = 1f;
            bgmSlider.onValueChanged.AddListener(OnBgmSliderChanged);
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
        }

        if (muteToggleBtn != null)
        {
            muteToggleBtn.onClick.AddListener(OnMuteToggleClicked);
        }

        if (closeBtn != null)
        {
            closeBtn.onClick.AddListener(OnCloseClicked);
        }

        if (backdropCloseBtn != null)
        {
            backdropCloseBtn.onClick.AddListener(OnCloseClicked);
        }
    }

    private void BindAudioSubscription()
    {
        AudioManager am = AudioManager.Instance;
        if (subscribedAudio == am) return;
        UnbindAudioSubscription();
        if (am != null)
        {
            am.OnAudioSettingsChanged += SyncFromAudioManager;
            subscribedAudio = am;
        }
    }

    private void UnbindAudioSubscription()
    {
        if (subscribedAudio != null)
        {
            subscribedAudio.OnAudioSettingsChanged -= SyncFromAudioManager;
            subscribedAudio = null;
        }
    }

    private void SyncFromAudioManager()
    {
        AudioManager am = AudioManager.Instance;
        float bgm = am != null ? am.bgmVolume : PlayerPrefs.GetFloat(AudioManager.PrefKeyBgmVolume, 0.60f);
        float sfx = am != null ? am.sfxVolume : PlayerPrefs.GetFloat(AudioManager.PrefKeySfxVolume, 0.85f);
        bool muted = am != null ? am.IsMuted : (PlayerPrefs.GetInt(AudioManager.PrefKeyMuted, 0) != 0);

        isSyncingUi = true;
        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(Mathf.Clamp01(bgm));
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(Mathf.Clamp01(sfx));
        if (bgmPercentText != null) bgmPercentText.text = $"{Mathf.RoundToInt(Mathf.Clamp01(bgm) * 100f)}%";
        if (sfxPercentText != null) sfxPercentText.text = $"{Mathf.RoundToInt(Mathf.Clamp01(sfx) * 100f)}%";
        isSyncingUi = false;

        string muteText = muted ? "静音：开" : "静音：关";
        if (muteToggleBtn != null)
        {
            SMDButtonVisualStyle.Apply(
                muteToggleBtn,
                muted ? SMDButtonVisualState.Primary : SMDButtonVisualState.Available,
                muteText);
        }
        if (muteToggleLabel != null) muteToggleLabel.text = muteText;

        if (closeBtn != null)
        {
            SMDButtonVisualStyle.Apply(closeBtn, SMDButtonVisualState.Available, "关闭");
        }
    }

    private void OnBgmSliderChanged(float value)
    {
        if (isSyncingUi) return;
        float clamped = Mathf.Clamp01(value);
        if (bgmPercentText != null) bgmPercentText.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetBGMVolume(clamped);
        }
        else
        {
            PlayerPrefs.SetFloat(AudioManager.PrefKeyBgmVolume, clamped);
            PlayerPrefs.Save();
        }
    }

    private void OnSfxSliderChanged(float value)
    {
        if (isSyncingUi) return;
        float clamped = Mathf.Clamp01(value);
        if (sfxPercentText != null) sfxPercentText.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetSFXVolume(clamped);
            if (!AudioManager.Instance.IsMuted && Time.unscaledTime - lastSfxPreviewTime >= SfxPreviewThrottleSeconds)
            {
                lastSfxPreviewTime = Time.unscaledTime;
                AudioManager.Instance.PlayButtonClickSound();
            }
        }
        else
        {
            PlayerPrefs.SetFloat(AudioManager.PrefKeySfxVolume, clamped);
            PlayerPrefs.Save();
        }
    }

    private void OnMuteToggleClicked()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.ToggleMute();
            if (!AudioManager.Instance.IsMuted)
                AudioManager.Instance.PlayButtonClickSound();
        }
        else
        {
            int next = PlayerPrefs.GetInt(AudioManager.PrefKeyMuted, 0) == 0 ? 1 : 0;
            PlayerPrefs.SetInt(AudioManager.PrefKeyMuted, next);
            PlayerPrefs.Save();
            SyncFromAudioManager();
        }
    }

    private void OnCloseClicked()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClickSound();
        Hide();
    }
}
