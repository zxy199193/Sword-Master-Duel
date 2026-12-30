using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class DamagePopup : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private float moveSpeed = 75f;     // 向上飘的速度（UI像素/秒）
    [SerializeField] private float destroyTime = 1.15f; // 总存活时间（秒）
    [SerializeField] private float solidDuration = 0.70f; // 实显保持时间（秒），剩余时间线性淡出

    public System.Action<RectTransform> onDestroyed;

    private Text popupText;

    // ==========================================
    // Unity 生命周期
    // ==========================================
    private void Awake()
    {
        popupText = GetComponentInChildren<Text>();

        if (popupText == null)
        {
            Debug.LogWarning($"[DamagePopup] {gameObject.name} 及其子节点下未找到 Text 组件！");
        }
    }

    // ==========================================
    // 公共接口 (Public API)
    // ==========================================

    /// <summary>
    /// 初始化并启动飘字动画
    /// </summary>
    public void Setup(string textContent)
    {
        if (popupText != null)
        {
            popupText.text = textContent;
            StartCoroutine(AnimatePopup());
        }
    }

    // ==========================================
    // 内部协程动画逻辑
    // ==========================================
    private IEnumerator AnimatePopup()
    {
        float timer = 0f;
        Color startColor = popupText.color;
        float fadeSpan = Mathf.Max(0.05f, destroyTime - solidDuration);

        // P2-A-Polish：首帧先让出一帧，确保同帧连出多条飘字严格保持 48px 推挤间距
        yield return null;

        while (timer < destroyTime)
        {
            // 向上匀速移动
            transform.localPosition += Vector3.up * moveSpeed * Time.deltaTime;

            // 前 solidDuration 实显，剩余时段线性淡出
            float alpha = timer < solidDuration
                ? 1f
                : Mathf.Lerp(1f, 0f, (timer - solidDuration) / fadeSpan);
            popupText.color = new Color(startColor.r, startColor.g, startColor.b, alpha);

            timer += Time.deltaTime;
            yield return null;
        }

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        onDestroyed?.Invoke(transform as RectTransform);
    }
}