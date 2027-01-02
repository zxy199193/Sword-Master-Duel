using UnityEngine;

/// <summary>
/// 轻量确定性像素帧播放器（P2-C #7-F3）。
/// 严守零 mixels：仅切换 Sprite 帧与颜色 Tint，绝不缩放 localScale。
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SMDSpriteSheetVfx : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 12f;
    public bool loop = false;
    public bool playOnEnable = true;
    public bool destroyOnComplete = false;
    public bool useUnscaledTime = false;
    public Color tint = Color.white;
    public int sortingOrderOverride = -1;

    private SpriteRenderer cachedRenderer;
    private int currentFrameIndex;
    private float frameTimer;
    private bool isPlaying;

    private SpriteRenderer Renderer
    {
        get
        {
            if (cachedRenderer == null) cachedRenderer = GetComponent<SpriteRenderer>();
            return cachedRenderer;
        }
    }

    private void Awake()
    {
        ApplyStaticSettings();
    }

    private void OnEnable()
    {
        ApplyStaticSettings();
        if (playOnEnable)
        {
            Play();
        }
    }

    private void Update()
    {
        if (!isPlaying || frames == null || frames.Length == 0) return;

        float safeFps = Mathf.Max(0.1f, fps);
        float frameDuration = 1f / safeFps;
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (dt <= 0f) return;
        frameTimer += dt;

        while (frameTimer >= frameDuration)
        {
            frameTimer -= frameDuration;
            currentFrameIndex++;

            if (currentFrameIndex >= frames.Length)
            {
                if (loop)
                {
                    currentFrameIndex = 0;
                }
                else
                {
                    isPlaying = false;
                    currentFrameIndex = frames.Length - 1;
                    if (destroyOnComplete)
                    {
                        Destroy(gameObject);
                    }
                    else if (Renderer != null)
                    {
                        Renderer.enabled = false;
                    }
                    return;
                }
            }

            ApplyCurrentFrame();
        }
    }

    public void Play()
    {
        ApplyStaticSettings();
        if (frames == null || frames.Length == 0)
        {
            isPlaying = false;
            if (destroyOnComplete) Destroy(gameObject);
            return;
        }

        currentFrameIndex = 0;
        frameTimer = 0f;
        isPlaying = true;
        if (Renderer != null) Renderer.enabled = true;
        ApplyCurrentFrame();
    }

    public void Stop()
    {
        isPlaying = false;
        frameTimer = 0f;
        currentFrameIndex = 0;
        if (Renderer != null && !loop)
        {
            Renderer.enabled = false;
        }
    }

    public void SetTint(Color color)
    {
        tint = color;
        if (Renderer != null)
        {
            Renderer.color = tint;
        }
    }

    public void Configure(Sprite[] newFrames, float newFps, bool shouldLoop, bool autoDestroy)
    {
        frames = newFrames;
        fps = Mathf.Max(0.1f, newFps);
        loop = shouldLoop;
        destroyOnComplete = autoDestroy;
        ApplyStaticSettings();
    }

    private void ApplyStaticSettings()
    {
        SpriteRenderer sr = Renderer;
        if (sr == null) return;
        sr.color = tint;
        if (sortingOrderOverride >= 0)
        {
            sr.sortingOrder = sortingOrderOverride;
        }
    }

    private void ApplyCurrentFrame()
    {
        SpriteRenderer sr = Renderer;
        if (sr == null || frames == null || currentFrameIndex < 0 || currentFrameIndex >= frames.Length) return;
        sr.sprite = frames[currentFrameIndex];
    }
}
