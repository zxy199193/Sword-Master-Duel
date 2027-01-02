using System.Collections;
using UnityEngine;

/// <summary>
/// 像素对齐定向屏幕震动（P2-C）：
/// - 修复旧 defaultIntensity=5f 在 PPU=16 下等于 80px 飞屏的隐患；
/// - 使用 Time.unscaledDeltaTime 兼容顿帧，每帧位移严格吸附 pixelUnitSize (0.0625f) 整数像素步进。
/// </summary>
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance;

    private const float MaxAllowedPixelAmplitude = 4f;

    [Header("Pixel-Aligned Settings")]
    [Tooltip("世界单位 / 像素（PPU=16 时固定 0.0625f）")]
    public float pixelUnitSize = 0.0625f;
    public float defaultDuration = 0.14f;
    [Range(1f, 4f)]
    public float defaultPixelAmplitude = 2f;

    private Vector3 originalPosition;
    private Coroutine shakeCoroutine;
    private float activeAmplitude;
    private float activeEndTimeUnscaled;

    private void Awake()
    {
        Instance = this;
        originalPosition = transform.localPosition;
    }

    private void OnDisable()
    {
        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            shakeCoroutine = null;
        }
        activeAmplitude = 0f;
        activeEndTimeUnscaled = 0f;
        transform.localPosition = originalPosition;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static CameraShake EnsureOnMainCamera()
    {
        if (Instance != null) return Instance;
        Camera mainCam = Camera.main;
        if (mainCam == null) return null;
        CameraShake existing = mainCam.GetComponent<CameraShake>();
        if (existing == null)
        {
            existing = mainCam.gameObject.AddComponent<CameraShake>();
        }
        Instance = existing;
        return existing;
    }

    /// <summary>
    /// 兼容旧签名：内部转调 ShakePixels，并严格钳位至 <= 4px。
    /// </summary>
    public void Shake(float duration = -1f, float intensity = -1f)
    {
        float safeDuration = duration < 0f ? defaultDuration : duration;
        float safeAmp = intensity < 0f ? defaultPixelAmplitude : Mathf.Clamp(intensity, 1f, MaxAllowedPixelAmplitude);
        ShakePixels(safeDuration, safeAmp, Vector2.one);
    }

    /// <summary>
    /// 触发像素对齐定向震屏（如横斩 (1f, 0.35f)、重砸 (0.35f, 1f)）。
    /// </summary>
    public void ShakePixels(float duration, float pixelAmplitude, Vector2 directionalBias)
    {
        if (!isActiveAndEnabled) return;
        float safeDuration = Mathf.Max(0.02f, duration);
        float safeAmp = Mathf.Clamp(pixelAmplitude, 1f, MaxAllowedPixelAmplitude);
        Vector2 safeBias = new Vector2(
            Mathf.Clamp01(Mathf.Abs(directionalBias.x)),
            Mathf.Clamp01(Mathf.Abs(directionalBias.y)));
        if (safeBias.sqrMagnitude < 0.001f) safeBias = Vector2.one;

        // 避免同帧较弱的普通受击覆盖掉破甲/必杀等更强的震屏
        if (shakeCoroutine != null && Time.unscaledTime < activeEndTimeUnscaled && safeAmp < activeAmplitude)
        {
            return;
        }

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            transform.localPosition = originalPosition;
        }
        activeAmplitude = safeAmp;
        activeEndTimeUnscaled = Time.unscaledTime + safeDuration;
        shakeCoroutine = StartCoroutine(ShakePixelsRoutine(safeDuration, safeAmp, safeBias));
    }

    private IEnumerator ShakePixelsRoutine(float duration, float pixelAmplitude, Vector2 directionalBias)
    {
        // 若正处于顿帧冻结期，先等待顿帧结束再立即干脆震动
        while (Time.timeScale <= 0.01f)
        {
            yield return null;
        }

        activeEndTimeUnscaled = Time.unscaledTime + duration;
        float unit = Mathf.Max(0.0001f, pixelUnitSize);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float amp = pixelAmplitude * Mathf.Exp(-3.5f * t);
            float rawX = Random.Range(-amp, amp) * directionalBias.x;
            float rawY = Random.Range(-amp, amp) * directionalBias.y;

            float snappedX = Mathf.Round(rawX) * unit;
            float snappedY = Mathf.Round(rawY) * unit;
            transform.localPosition = originalPosition + new Vector3(snappedX, snappedY, 0f);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        transform.localPosition = originalPosition;
        activeAmplitude = 0f;
        activeEndTimeUnscaled = 0f;
        shakeCoroutine = null;
    }
}
