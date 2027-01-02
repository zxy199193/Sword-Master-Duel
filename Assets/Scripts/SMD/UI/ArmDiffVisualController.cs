using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 主角 MC-01_arm_diff 护臂差分与双道独立 VFX 控制器（对应 UI_Contract_M1 第 4 节 & M6-v1.19）。
/// 方案 3A / L2-4 / v1.19 锁定红线：
/// - 全游主角**唯一**外观差分开关就是 MC-01_arm_diff 护臂（护具内衬绝不更换素体）；
/// - 只要主角装备 >= 1 个蒸汽/混修招式或气阀组件（EquipmentType.Valve），自动叠套护臂差分；
/// - 精确像素锚点参考：男主 8×7 偏移 [6,34] 排汽口 [7,35]；女主 6×7 偏移 [8,37] 排汽口 [9,38]。
/// </summary>
public class ArmDiffVisualController : MonoBehaviour
{
    /// <summary>设计契约声明：全游主角唯一外观差分开关即为 MC-01_arm_diff</summary>
    public bool IsArmDiffSoleVisualSwitch => true;

    [Header("主角本体与双性别静帧 (MC-01M_v2 / MC-01F_v2，护具内衬不换素体)")]
    public SpriteRenderer bodySpriteRenderer;
    public Sprite maleIdleSprite;
    public Sprite femaleIdleSprite;

    [Header("MC-01_arm_diff 护臂叠层渲染器 (唯一外观差分开关，支持男女独立像素锚点)")]
    [Tooltip("男主/默认护臂渲染器（ArmDiff_Mount_Male，8×7 偏移 [6,34]）")]
    public SpriteRenderer armDiffRenderer;
    [Tooltip("可选：女主独立护臂渲染器（ArmDiff_Mount_Female，6×7 偏移 [8,37]）")]
    public SpriteRenderer femaleArmDiffRenderer;
    public Image armDiffImage;
    [Tooltip("男主/默认护臂排汽口独立挂点（[7,35]）")]
    public Transform steamVentNozzleAnchor;
    [Tooltip("可选：女主护臂排汽口独立挂点（[9,38]）")]
    public Transform femaleSteamVentNozzleAnchor;

    [Header("双道独立 VFX 层 (严守 L1 四色系)")]
    public GameObject heartFireOverloadVfx;
    public GameObject steamOverheatVfx;
    public GameObject blazeSteamAuraVfx;

    [Header("一次性动作 VFX 预制体")]
    public Transform slashVfxAnchor;
    public GameObject basicSlashVfxPrefab;
    public GameObject innerFireSlashVfxPrefab;
    public GameObject steamSlashVfxPrefab;
    [Tooltip("P2-C 单母板灰度刀光预制体（按流派自动着色，混修双层叠播）")]
    public GameObject grayscaleSlashVfxPrefab;
    public Color neutralSlashTint = new Color(0xCF / 255f, 0xC8 / 255f, 0xBA / 255f, 1f);
    public Color innerForceSlashTint = new Color(0xE8 / 255f, 0x8B / 255f, 0x2E / 255f, 1f);
    public Color steamSlashTint = new Color(0xE1 / 255f, 0xD6 / 255f, 0xC4 / 255f, 1f);
    public GameObject steamVentBurstVfxPrefab;
    public GameObject perfectInterceptVfxPrefab;

    private BattleEntity boundEntity;
    private bool currentIsFemale = false;
    private bool currentArmDiffVisible = false;

    public void BindEntity(BattleEntity entity)
    {
        Unbind();
        boundEntity = entity;
        if (boundEntity != null)
        {
            boundEntity.OnDualPathVisualChanged += SetArmDiffVisible;
            boundEntity.OnDualPathChanged += RefreshDualPathVfx;
        }

        if (GameManager.Instance != null && GameManager.Instance.MetaSave != null)
        {
            SetGenderSprite(GameManager.Instance.MetaSave.selectedGenderFemale);
        }

        SetArmDiffVisible(boundEntity != null && boundEntity.ShouldDisplaySteamArmDiff());
        RefreshDualPathVfx();
    }

    public void SetGenderSprite(bool isFemale)
    {
        currentIsFemale = isFemale;
        if (bodySpriteRenderer != null)
        {
            Sprite target = isFemale ? femaleIdleSprite : maleIdleSprite;
            if (target != null) bodySpriteRenderer.sprite = target;
        }
        ApplyArmDiffRenderers();
    }

    public void SetArmDiffVisible(bool visible)
    {
        currentArmDiffVisible = visible;
        ApplyArmDiffRenderers();
    }

    private void ApplyArmDiffRenderers()
    {
        // M-04: 同步切换 GameObject 激活态与 Renderer.enabled，解决 ArmDiff_Mount_Female 初始 m_IsActive:0 导致女主护臂不可见的问题
        if (femaleArmDiffRenderer != null)
        {
            bool showMale = currentArmDiffVisible && !currentIsFemale;
            bool showFemale = currentArmDiffVisible && currentIsFemale;

            if (armDiffRenderer != null)
            {
                if (armDiffRenderer.gameObject != gameObject) armDiffRenderer.gameObject.SetActive(showMale);
                armDiffRenderer.enabled = showMale;
            }
            if (femaleArmDiffRenderer.gameObject != gameObject) femaleArmDiffRenderer.gameObject.SetActive(showFemale);
            femaleArmDiffRenderer.enabled = showFemale;
        }
        else if (armDiffRenderer != null)
        {
            if (armDiffRenderer.gameObject != gameObject) armDiffRenderer.gameObject.SetActive(currentArmDiffVisible);
            armDiffRenderer.enabled = currentArmDiffVisible;
        }

        if (armDiffImage != null)
        {
            if (armDiffImage.gameObject != gameObject) armDiffImage.gameObject.SetActive(currentArmDiffVisible);
            armDiffImage.enabled = currentArmDiffVisible;
        }

        // P2-C：切换性别时将手腕心火特效跟随当前男女活跃喷口锚点
        if (heartFireOverloadVfx != null)
        {
            Transform targetNozzle = GetActiveSteamVentNozzle();
            if (targetNozzle != null && heartFireOverloadVfx.transform.parent != targetNozzle && heartFireOverloadVfx.transform != targetNozzle)
            {
                heartFireOverloadVfx.transform.SetParent(targetNozzle, false);
                heartFireOverloadVfx.transform.localPosition = Vector3.zero;
            }
        }
    }

    public Transform GetActiveSteamVentNozzle()
    {
        if (currentIsFemale && femaleSteamVentNozzleAnchor != null) return femaleSteamVentNozzleAnchor;
        return steamVentNozzleAnchor != null ? steamVentNozzleAnchor : (slashVfxAnchor != null ? slashVfxAnchor : transform);
    }

    public void RefreshDualPathVfx()
    {
        if (boundEntity == null) return;
        if (heartFireOverloadVfx != null) heartFireOverloadVfx.SetActive(boundEntity.IsHeartFireOverloaded());
        if (steamOverheatVfx != null) steamOverheatVfx.SetActive(boundEntity.IsValveLocked);
        if (blazeSteamAuraVfx != null) blazeSteamAuraVfx.SetActive(boundEntity.IsBlazeSteamActive());
    }

    public void PlaySlashVfx(SkillPath path)
    {
        if (path == SkillPath.Hybrid)
        {
            SpawnSlashLayer(innerFireSlashVfxPrefab, innerForceSlashTint, 0, 0.7f);
            SpawnSlashLayer(steamSlashVfxPrefab, steamSlashTint, 1, 0.7f);
            PlaySteamVentBurst();
            return;
        }

        switch (path)
        {
            case SkillPath.InnerForce:
                SpawnSlashLayer(innerFireSlashVfxPrefab, innerForceSlashTint, 0, 0.7f);
                break;
            case SkillPath.Steam:
                SpawnSlashLayer(steamSlashVfxPrefab, steamSlashTint, 0, 0.7f);
                PlaySteamVentBurst();
                break;
            default:
                SpawnSlashLayer(basicSlashVfxPrefab, neutralSlashTint, 0, 0.7f);
                break;
        }
    }

    public void PlaySteamVentBurst()
    {
        SpawnVfxAt(steamVentBurstVfxPrefab, GetActiveSteamVentNozzle(), 0.9f);
    }

    public void PlayPerfectInterceptSparks(Vector3? worldMidpoint = null)
    {
        if (perfectInterceptVfxPrefab == null) return;
        if (worldMidpoint.HasValue)
        {
            GameObject go = Instantiate(perfectInterceptVfxPrefab, worldMidpoint.Value, Quaternion.identity);
            Destroy(go, 0.8f);
            return;
        }
        SpawnVfx(perfectInterceptVfxPrefab, 0.8f);
    }

    private void SpawnSlashLayer(GameObject dedicatedPrefab, Color tint, int orderOffset, float lifeTime)
    {
        Transform parent = slashVfxAnchor != null ? slashVfxAnchor : transform;
        GameObject prefabToUse = dedicatedPrefab != null ? dedicatedPrefab : grayscaleSlashVfxPrefab;
        if (prefabToUse == null) prefabToUse = basicSlashVfxPrefab;
        if (prefabToUse == null) return;

        GameObject go = Instantiate(prefabToUse, parent != null ? parent : transform);
        go.transform.localPosition = Vector3.zero;

        bool applyTint = dedicatedPrefab == null && grayscaleSlashVfxPrefab != null;
        SMDSpriteSheetVfx sheetVfx = go.GetComponent<SMDSpriteSheetVfx>();
        if (sheetVfx != null)
        {
            if (applyTint) sheetVfx.SetTint(tint);
            if (orderOffset != 0)
            {
                SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    int baseOrder = sheetVfx.sortingOrderOverride >= 0 ? sheetVfx.sortingOrderOverride : sr.sortingOrder;
                    sheetVfx.sortingOrderOverride = baseOrder + orderOffset;
                    sr.sortingOrder = baseOrder + orderOffset;
                }
            }
        }
        else if (applyTint || orderOffset != 0)
        {
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                if (applyTint) sr.color = tint;
                if (orderOffset != 0) sr.sortingOrder += orderOffset;
            }
        }

        Destroy(go, lifeTime);
    }

    private void SpawnVfx(GameObject prefab, float lifeTime)
    {
        Transform parent = slashVfxAnchor != null ? slashVfxAnchor : transform;
        SpawnVfxAt(prefab, parent, lifeTime);
    }

    private void SpawnVfxAt(GameObject prefab, Transform parent, float lifeTime)
    {
        if (prefab == null) return;
        GameObject go = Instantiate(prefab, parent != null ? parent : transform);
        go.transform.localPosition = Vector3.zero;
        Destroy(go, lifeTime);
    }

    private void Unbind()
    {
        if (boundEntity != null)
        {
            boundEntity.OnDualPathVisualChanged -= SetArmDiffVisible;
            boundEntity.OnDualPathChanged -= RefreshDualPathVfx;
            boundEntity = null;
        }
    }

    private void OnDestroy()
    {
        Unbind();
    }
}
