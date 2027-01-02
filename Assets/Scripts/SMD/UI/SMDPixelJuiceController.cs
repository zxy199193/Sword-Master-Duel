using System.Collections;
using UnityEngine;

/// <summary>
/// 零重绘 4 件套像素打击感与接触影地面解耦控制器（P2-C #6-F4 / #7-F1）。
/// - 全部位移严格吸附 pixelUnit (0.0625f = 1/16 PPU) 整数像素步进，严防亚像素模糊；
/// - groundShadow 仅随水平 X 轴偏移，垂直 Y 轴严格锁死于地面基址（离地时微降 Alpha）；
/// - 受击 60ms 瞬白闪通过 SMD/PixelHitFlash + MaterialPropertyBlock 驱动，绝不污染透明框或共享材质。
/// </summary>
public class SMDPixelJuiceController : MonoBehaviour
{
    private static readonly int FlashAmountPropId = Shader.PropertyToID("_FlashAmount");
    private static readonly int FlashColorPropId = Shader.PropertyToID("_FlashColor");
    private const string HitFlashShaderName = "SMD/PixelHitFlash";

    [Header("像素基准与目标节点")]
    [Tooltip("世界单位 / 像素（PPU=16 时固定 0.0625f）")]
    public float pixelUnit = 0.0625f;
    [Tooltip("待驱动的角色 Sprite 节点（留空取自身）")]
    public Transform visualTarget;
    [Tooltip("待闪白的角色 SpriteRenderer（留空自动在 visualTarget 下查找）")]
    public SpriteRenderer targetRenderer;

    [Header("地面接触影解耦（仅跟 X，严格锁死 Y）")]
    public Transform groundShadow;
    public SpriteRenderer groundShadowRenderer;

    [Header("阵营方向与待机律动")]
    [Tooltip("玩家侧为 true（向右急冲，向左受击）；敌方侧为 false")]
    public bool isPlayerSide = true;
    [Tooltip("是否启用 2.4s 周期 1px 整像素呼吸（P2-C-Polish 默认关闭，待 M4 逐帧胸肩呼吸）")]
    public bool enableIdleBreath = false;
    [Tooltip("浮空角色模式（供葭瑞使用：2.0s 周期 ±1px 缓浮，接触影不跟飞）")]
    public bool isFloatingActor = false;
    public float breathPeriod = 2.4f;
    public float floatPeriod = 2.0f;

    [Header("瞬白闪与材质")]
    [Tooltip("受击瞬白闪解冻后保持时长（秒），顿帧冻结期间全程保持白帧")]
    public float hitFlashDuration = 0.05f;
    public Material hitFlashMaterialTemplate;
    [Tooltip("大体型 Boss 开启后，配合 BossVfxController 站位修正刷新基准")]
    public bool syncBaseFromBossController = false;

    private Vector3 baseVisualLocalPos;
    private Vector3 baseShadowLocalPos;
    private Color baseTargetColor = Color.white;
    private float baseShadowAlpha = 1f;
    private bool baseCaptured;
    private bool shadowIsChildOfVisual;

    private int currentOffsetX;
    private int currentOffsetY;
    private int idleOffsetY;
    private bool isActionActive;
    private bool isCollapsed;
    private float fadeMultiplier = 1f;

    private Material runtimeFlashMaterial;
    private bool ownsRuntimeMaterial;
    private bool usesFlashShader;
    private MaterialPropertyBlock propBlock;
    private bool isFallbackFlashActive;

    private Coroutine actionCoroutine;
    private Coroutine flashCoroutine;

    private int ForwardDir => isPlayerSide ? 1 : -1;

    private void Awake()
    {
        ResolveTargets();
        CaptureBasePositions();
        SetupFlashMaterial();
    }

    private void OnEnable()
    {
        ResolveTargets();
        if (!baseCaptured) CaptureBasePositions();
        ApplyOffsetsAndAlpha();
    }

    private void Update()
    {
        if (isActionActive || isCollapsed) return;

        int nextIdleY = 0;
        if (isFloatingActor)
        {
            float period = Mathf.Max(0.2f, floatPeriod);
            float phase = (Time.unscaledTime / period) * Mathf.PI * 2f;
            nextIdleY = Mathf.RoundToInt(Mathf.Sin(phase));
        }
        else if (enableIdleBreath)
        {
            float period = Mathf.Max(0.2f, breathPeriod);
            float phase = (Time.unscaledTime / period) * Mathf.PI * 2f;
            nextIdleY = Mathf.Sin(phase) > 0f ? 1 : 0;
        }

        if (nextIdleY != idleOffsetY)
        {
            idleOffsetY = nextIdleY;
            ApplyOffsetsAndAlpha();
        }
    }

    private void OnDisable()
    {
        StopRunningCoroutines();
        if (baseCaptured && !isCollapsed)
        {
            currentOffsetX = 0;
            currentOffsetY = 0;
            idleOffsetY = 0;
            isActionActive = false;
            fadeMultiplier = 1f;
            SetFlashAmount(0f);
            ApplyOffsetsAndAlpha();
        }
    }

    private void OnDestroy()
    {
        if (ownsRuntimeMaterial && runtimeFlashMaterial != null)
        {
            Destroy(runtimeFlashMaterial);
            runtimeFlashMaterial = null;
        }
    }

    private void ResolveTargets()
    {
        if (visualTarget == null) visualTarget = transform;
        if (targetRenderer == null && visualTarget != null)
        {
            targetRenderer = visualTarget.GetComponent<SpriteRenderer>();
        }
        if (groundShadowRenderer == null && groundShadow != null)
        {
            groundShadowRenderer = groundShadow.GetComponent<SpriteRenderer>();
        }
        shadowIsChildOfVisual = groundShadow != null && visualTarget != null && groundShadow.IsChildOf(visualTarget);
    }

    private void SetupFlashMaterial()
    {
        propBlock ??= new MaterialPropertyBlock();

        if (targetRenderer == null) return;

        if (hitFlashMaterialTemplate != null)
        {
            runtimeFlashMaterial = hitFlashMaterialTemplate;
            ownsRuntimeMaterial = false;
            usesFlashShader = runtimeFlashMaterial.HasProperty(FlashAmountPropId);
        }
        else
        {
            Shader flashShader = Shader.Find(HitFlashShaderName);
            if (flashShader != null)
            {
                runtimeFlashMaterial = new Material(flashShader)
                {
                    name = "SMD_PixelHitFlash_Runtime"
                };
                ownsRuntimeMaterial = true;
                usesFlashShader = true;
            }
            else
            {
                usesFlashShader = false;
            }
        }

        if (usesFlashShader && runtimeFlashMaterial != null)
        {
            targetRenderer.sharedMaterial = runtimeFlashMaterial;
            SetFlashAmount(0f);
        }
    }

    public void CaptureBasePositions()
    {
        ResolveTargets();
        if (visualTarget != null) baseVisualLocalPos = visualTarget.localPosition;
        if (groundShadow != null) baseShadowLocalPos = groundShadow.localPosition;
        if (targetRenderer != null) baseTargetColor = targetRenderer.color;
        if (groundShadowRenderer != null) baseShadowAlpha = groundShadowRenderer.color.a;
        baseCaptured = true;
    }

    public void RefreshBasePosition()
    {
        ResolveTargets();
        // 先减去当前已知偏移再采样基准，防止叠加上一帧的位移或呼吸偏移
        float unit = Mathf.Max(0.0001f, pixelUnit);
        int appliedY = (isActionActive || isCollapsed) ? currentOffsetY : idleOffsetY;
        if (visualTarget != null)
        {
            baseVisualLocalPos = visualTarget.localPosition - new Vector3(currentOffsetX * unit, appliedY * unit, 0f);
        }
        if (groundShadow != null)
        {
            if (shadowIsChildOfVisual)
            {
                baseShadowLocalPos = groundShadow.localPosition - new Vector3(0f, -appliedY * unit, 0f);
            }
            else
            {
                baseShadowLocalPos = groundShadow.localPosition - new Vector3(currentOffsetX * unit, 0f, 0f);
            }
        }
        if (targetRenderer != null && !isFallbackFlashActive && !isCollapsed)
        {
            baseTargetColor = targetRenderer.color;
        }
        if (groundShadowRenderer != null && !isCollapsed)
        {
            float liftFactor = appliedY > 0 ? Mathf.Clamp01(1f - appliedY * 0.08f) : 1f;
            float restored = liftFactor > 0.001f ? Mathf.Clamp01(groundShadowRenderer.color.a / liftFactor) : baseShadowAlpha;
            baseShadowAlpha = restored;
        }
        baseCaptured = true;
    }

    public void PlayAttackLunge(bool isHeavy)
    {
        if (isCollapsed || !isActiveAndEnabled) return;
        StartAction(AttackLungeRoutine(isHeavy));
    }

    public void PlayDefendBrace()
    {
        if (isCollapsed || !isActiveAndEnabled) return;
        StartAction(DefendBraceRoutine());
    }

    public void PlayDodgeStep()
    {
        if (isCollapsed || !isActiveAndEnabled) return;
        StartAction(DodgeStepRoutine());
    }

    public void PlayHitRecoil(bool isHeavy)
    {
        if (isCollapsed || !isActiveAndEnabled) return;
        TriggerHitFlash();
        StartAction(HitRecoilRoutine(isHeavy));
    }

    public void PlayDeathCollapse()
    {
        if (!isActiveAndEnabled) return;
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        SetFlashAmount(0f);
        isCollapsed = true;
        StartAction(DeathCollapseRoutine());
    }

    public void ResetVisualState()
    {
        StopRunningCoroutines();
        ResolveTargets();
        if (!baseCaptured) CaptureBasePositions();

        isActionActive = false;
        isCollapsed = false;
        currentOffsetX = 0;
        currentOffsetY = 0;
        idleOffsetY = 0;
        fadeMultiplier = 1f;
        isFallbackFlashActive = false;

        SetFlashAmount(0f);
        ApplyOffsetsAndAlpha();
    }

    private void StartAction(IEnumerator routine)
    {
        if (actionCoroutine != null)
        {
            StopCoroutine(actionCoroutine);
            actionCoroutine = null;
        }
        isActionActive = true;
        idleOffsetY = 0;
        actionCoroutine = StartCoroutine(routine);
    }

    private void StopRunningCoroutines()
    {
        if (actionCoroutine != null)
        {
            StopCoroutine(actionCoroutine);
            actionCoroutine = null;
        }
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
    }

    private void TriggerHitFlash()
    {
        if (targetRenderer == null) return;
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        flashCoroutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        SetFlashAmount(1f);
        // P2-C-Polish 真顿帧：使用 WaitForSeconds 使其在 Time.timeScale==0f 期间全程定格纯白，解冻后再持续 hitFlashDuration 熄灭
        yield return new WaitForSeconds(Mathf.Max(0.01f, hitFlashDuration));
        SetFlashAmount(0f);
        flashCoroutine = null;
    }

    private void SetFlashAmount(float amount)
    {
        if (targetRenderer == null) return;
        float clamped = Mathf.Clamp01(amount);

        if (usesFlashShader && runtimeFlashMaterial != null)
        {
            propBlock ??= new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(FlashAmountPropId, clamped);
            propBlock.SetColor(FlashColorPropId, Color.white);
            targetRenderer.SetPropertyBlock(propBlock);
            isFallbackFlashActive = false;
        }
        else
        {
            isFallbackFlashActive = clamped > 0.01f;
            if (isFallbackFlashActive)
            {
                targetRenderer.color = new Color(1f, 0.92f, 0.72f, baseTargetColor.a * fadeMultiplier);
            }
            else
            {
                Color c = baseTargetColor;
                c.a = baseTargetColor.a * fadeMultiplier;
                targetRenderer.color = c;
            }
        }
    }

    private IEnumerator AttackLungeRoutine(bool isHeavy)
    {
        int dir = ForwardDir;
        int windupX = -2 * dir;
        int lungeX = (isHeavy ? 12 : 8) * dir;

        // 0.06s 前摇后缩
        yield return LerpOffsetRoutine(currentOffsetX, currentOffsetY, windupX, 0, 0.06f);
        // 0.07s 急冲
        yield return LerpOffsetRoutine(windupX, 0, lungeX, 0, 0.07f);
        // 0.14s 整像素回位
        yield return LerpOffsetRoutine(lungeX, 0, 0, 0, 0.14f);

        currentOffsetX = 0;
        currentOffsetY = 0;
        isActionActive = false;
        actionCoroutine = null;
        ApplyOffsetsAndAlpha();
    }

    private IEnumerator DefendBraceRoutine()
    {
        int braceX = -2 * ForwardDir;
        yield return LerpOffsetRoutine(currentOffsetX, currentOffsetY, braceX, 0, 0.06f);
        yield return new WaitForSeconds(0.04f);
        yield return LerpOffsetRoutine(braceX, 0, 0, 0, 0.06f);

        currentOffsetX = 0;
        currentOffsetY = 0;
        isActionActive = false;
        actionCoroutine = null;
        ApplyOffsetsAndAlpha();
    }

    private IEnumerator DodgeStepRoutine()
    {
        int dodgeX = -8 * ForwardDir;
        yield return LerpOffsetRoutine(currentOffsetX, currentOffsetY, dodgeX, 2, 0.09f);
        yield return new WaitForSeconds(0.04f);
        yield return LerpOffsetRoutine(dodgeX, 2, 0, 0, 0.09f);

        currentOffsetX = 0;
        currentOffsetY = 0;
        isActionActive = false;
        actionCoroutine = null;
        ApplyOffsetsAndAlpha();
    }

    private IEnumerator HitRecoilRoutine(bool isHeavy)
    {
        int recoilX = -(isHeavy ? 6 : 4) * ForwardDir;
        yield return LerpOffsetRoutine(currentOffsetX, currentOffsetY, recoilX, 0, 0.06f);
        yield return LerpOffsetRoutine(recoilX, 0, 0, 0, 0.14f);

        currentOffsetX = 0;
        currentOffsetY = 0;
        isActionActive = false;
        actionCoroutine = null;
        ApplyOffsetsAndAlpha();
    }

    private IEnumerator DeathCollapseRoutine()
    {
        const float duration = 0.28f;
        int startX = currentOffsetX;
        int startY = currentOffsetY;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            currentOffsetX = Mathf.RoundToInt(Mathf.Lerp(startX, 0f, t));
            currentOffsetY = Mathf.RoundToInt(Mathf.Lerp(startY, -3f, t));
            fadeMultiplier = 1f - t;
            ApplyOffsetsAndAlpha();
            yield return null;
        }

        currentOffsetX = 0;
        currentOffsetY = -3;
        fadeMultiplier = 0f;
        isActionActive = false;
        actionCoroutine = null;
        ApplyOffsetsAndAlpha();
    }

    private IEnumerator LerpOffsetRoutine(int fromX, int fromY, int toX, int toY, float duration)
    {
        if (duration <= 0.001f)
        {
            currentOffsetX = toX;
            currentOffsetY = toY;
            ApplyOffsetsAndAlpha();
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            currentOffsetX = Mathf.RoundToInt(Mathf.Lerp(fromX, toX, t));
            currentOffsetY = Mathf.RoundToInt(Mathf.Lerp(fromY, toY, t));
            ApplyOffsetsAndAlpha();
            yield return null;
        }

        currentOffsetX = toX;
        currentOffsetY = toY;
        ApplyOffsetsAndAlpha();
    }

    private void ApplyOffsetsAndAlpha()
    {
        if (!baseCaptured) return;

        float unit = Mathf.Max(0.0001f, pixelUnit);
        int dxPx = (isActionActive || isCollapsed) ? currentOffsetX : 0;
        int dyPx = (isActionActive || isCollapsed) ? currentOffsetY : idleOffsetY;

        if (visualTarget != null)
        {
            visualTarget.localPosition = baseVisualLocalPos + new Vector3(dxPx * unit, dyPx * unit, 0f);
        }

        if (groundShadow != null)
        {
            if (shadowIsChildOfVisual)
            {
                // 若影子为角色子节点：保留水平跟随，抵消角色垂直位移以锁死地面 Y
                groundShadow.localPosition = new Vector3(
                    baseShadowLocalPos.x,
                    baseShadowLocalPos.y - dyPx * unit,
                    baseShadowLocalPos.z
                );
            }
            else
            {
                // 若影子为同级/外部节点：仅跟随 X 轴位移，Y 轴严格锁定基址
                groundShadow.localPosition = new Vector3(
                    baseShadowLocalPos.x + dxPx * unit,
                    baseShadowLocalPos.y,
                    baseShadowLocalPos.z
                );
            }
        }

        if (targetRenderer != null && !isFallbackFlashActive)
        {
            Color c = baseTargetColor;
            c.a = baseTargetColor.a * fadeMultiplier;
            targetRenderer.color = c;
        }

        if (groundShadowRenderer != null)
        {
            float liftFactor = dyPx > 0 ? Mathf.Clamp01(1f - dyPx * 0.08f) : 1f;
            Color sc = groundShadowRenderer.color;
            sc.a = baseShadowAlpha * liftFactor * fadeMultiplier;
            groundShadowRenderer.color = sc;
        }
    }
}
