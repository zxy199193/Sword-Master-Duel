using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Audio Sources")]
    public AudioSource sfxSource;       // 用于播放单次音效
    public AudioSource bgmSource;       // 用于播放背景音乐

    [Header("Volume Settings")]
    [Range(0f, 1f)] public float sfxVolume = 1f;
    [Range(0f, 1f)] public float bgmVolume = 1f;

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

    private Coroutine bgmTransitionCoroutine;

    [Header("UI Sounds")]
    public AudioClip buttonClickClip;   // 默认按钮点击音效
    public AudioClip restActionClip;    // 休息场景动作音效（显示描述文字时播放）
    public AudioClip levelUpClip;       // 玩家升级音效
    public AudioClip rewardPopupClip;   // 结算奖励弹窗音效

    [Header("Battle Sounds")]
    public AudioClip hitNormalClip;     // 正常命中
    public AudioClip hitDefendClip;     // 攻击被防御
    public AudioClip hitMissClip;       // 攻击被闪避(Miss)

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // 在主菜单和战斗间切换不销毁

            // 从 AudioSource Inspector 上的初始音量读取，避免覆盖手动配置
            if (bgmSource != null) bgmVolume = bgmSource.volume;
            if (sfxSource != null) sfxVolume = sfxSource.volume;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (defaultBgmClip == null) defaultBgmClip = bgmClip;
        if (bgmSource != null) bgmSource.Stop();
        SwitchBGM(BgmType.None);
    }

    // ==========================================
    // BGM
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

        // 如果目标是 None 且当前已经没有播放 Clip，就不需要做任何事
        if (type == BgmType.None && bgmSource.clip == null) return;

        // 如果已经是当前播放的 Clip，且正在播放，就不需要重复切换了
        if (type != BgmType.None && bgmSource.clip == targetClip && bgmSource.isPlaying)
        {
            bgmSource.volume = bgmVolume;
            return;
        }

        if (bgmTransitionCoroutine != null)
        {
            StopCoroutine(bgmTransitionCoroutine);
        }

        bgmTransitionCoroutine = StartCoroutine(FadeTransition(targetClip));
    }

    private System.Collections.IEnumerator FadeTransition(AudioClip newClip)
    {
        float fadeTime = 0.8f; // 淡出/淡入时间

        // 1. 淡出
        if (bgmSource.isPlaying && bgmSource.volume > 0f)
        {
            float startVal = bgmSource.volume;
            float t = 0f;
            while (t < fadeTime)
            {
                t += Time.deltaTime;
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
                elapsed += Time.deltaTime;
                bgmSource.volume = Mathf.Lerp(0f, bgmVolume, elapsed / fadeTime);
                yield return null;
            }
            bgmSource.volume = bgmVolume;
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
            bgmSource.clip = bgmClip;
            bgmSource.loop = true;
            bgmSource.volume = bgmVolume;
            if (!bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }
    }

    public void StopBGM()
    {
        if (bgmSource != null && bgmSource.isPlaying)
        {
            bgmSource.Stop();
        }
    }

    // ==========================================
    // SFX
    // ==========================================
    public void PlaySFX(AudioClip clip)
    {
        if (clip != null && sfxSource != null)
        {
            sfxSource.PlayOneShot(clip, sfxVolume);
        }
    }

    public void StopSFX()
    {
        if (sfxSource != null)
        {
            sfxSource.Stop();
        }
    }

    public void SetSFXVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
    }

    public void SetBGMVolume(float volume)
    {
        bgmVolume = Mathf.Clamp01(volume);
        if (bgmSource != null) bgmSource.volume = bgmVolume;
    }

    public void PlayButtonClickSound()
    {
        PlaySFX(buttonClickClip);
    }

    /// <summary>
    /// 播放战斗打击音效
    /// </summary>
    /// <param name="hitType">0 = Miss, 1 = 正常命中, 2 = 被防御</param>
    public void PlayHitSound(int hitType)
    {
        switch (hitType)
        {
            case 0: PlaySFX(hitMissClip); break;
            case 1: PlaySFX(hitNormalClip); break;
            case 2: PlaySFX(hitDefendClip); break;
        }
    }

    public void PlayRestActionSound()
    {
        PlaySFX(restActionClip);
    }

    public void PlayLevelUpSound()
    {
        PlaySFX(levelUpClip);
    }

    public void PlayRewardPopupSound()
    {
        PlaySFX(rewardPopupClip);
    }

    public void PlayVictorySound()
    {
        PlaySFX(victorySFXClip);
    }

    public void PlayDefeatSound()
    {
        PlaySFX(defeatSFXClip);
    }
}