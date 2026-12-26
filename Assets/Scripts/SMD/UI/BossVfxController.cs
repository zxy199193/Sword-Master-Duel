using UnityEngine;

/// <summary>
/// 重要 Boss 独立 VFX、3 蓄力挂点槽、受击左移余量与问心「服气收手」表现控制器（对应 UI_Contract_M1 第 2.2 节 & M6-v1.19）。
/// 普通小兵不挂此组件（严守 L1 特效红线）。
/// </summary>
public class BossVfxController : MonoBehaviour
{
    [Header("蓄力预告循环层 (基础 2 档兼容)")]
    public GameObject chargeStage1VfxRoot;
    public GameObject chargeReadyUltimateVfxRoot;

    [Header("M6-v1.19 3 处独立蓄力 VFX 挂点槽 (如 BS-01A: mask_crack / chest_furnace / back_kiln)")]
    public Transform maskCrackVfxSlot;
    public Transform chestFurnaceVfxSlot;
    public Transform backKilnVfxSlot;
    [Tooltip("对应 3 处挂点上的独立循环 VFX 节点，随蓄力阶段逐槽点亮")]
    public GameObject[] chargeSlotVfxRoots = new GameObject[3];

    [Header("M6-v1.19 Boss 受击/站位余量偏移 (BS-01A 建议左移缓冲防出屏)")]
    [Tooltip("执行位移的目标节点（留空则作用于自身 transform）")]
    public Transform visualShiftRoot;
    [Tooltip("1x 像素换算到本地世界坐标的比例（统一 PPU=16 时为 1/16 = 0.0625）")]
    public float pixelToLocalUnitScale = 0.0625f;

    [Header("一次性战斗爆发特效")]
    public GameObject shieldBreakVfxPrefab;
    public GameObject ultimateReleaseVfxPrefab;
    public Transform vfxSpawnPoint;

    [Header("M-04 Boss 与常规敌人占位图层显隐切换")]
    [Tooltip("Boss 专属占位根节点（如 BS01A_Placeholder_Root；留空默认自身 gameObject）")]
    public GameObject bossVisualRoot;
    [Tooltip("普通敌人占位节点（如 Enemy HangPoint/Role，Boss 战自动隐藏）")]
    public GameObject standardEnemyVisualRoot;
    [Tooltip("Boss 脚底接触影（Readability_Layer/ContactShadow_Boss）")]
    public GameObject bossContactShadow;
    [Tooltip("普通敌人脚底接触影（Readability_Layer/ContactShadow_Enemy）")]
    public GameObject standardEnemyContactShadow;

    [Header("问心「服气收手」表现 (BS-02A / BS-03A)")]
    public Sprite surrenderSpriteOverride;
    public SpriteRenderer targetSpriteRenderer;
    public Animator targetAnimator;

    private Vector3 cachedBaseLocalPosition;
    private bool hasCachedBasePosition = false;
    private Vector2 configuredHitShiftPixels = Vector2.zero;

    public void ConfigureForRole(RoleData role)
    {
        bool isBoss = role != null && role.IsAnyBoss;

        // M-04: 按 role.IsAnyBoss 自动切换 Boss 占位根、普通敌 Role 及对应脚底接触影的显隐
        GameObject activeBossRoot = bossVisualRoot != null ? bossVisualRoot : gameObject;
        if (activeBossRoot != null) activeBossRoot.SetActive(isBoss);
        if (standardEnemyVisualRoot != null) standardEnemyVisualRoot.SetActive(!isBoss);
        if (bossContactShadow != null) bossContactShadow.SetActive(isBoss);
        if (standardEnemyContactShadow != null) standardEnemyContactShadow.SetActive(!isBoss);

        if (isBoss && targetSpriteRenderer != null && role.roleModel != null)
        {
            targetSpriteRenderer.sprite = role.roleModel;
        }

        Transform shiftTarget = visualShiftRoot != null ? visualShiftRoot : transform;
        if (!hasCachedBasePosition)
        {
            cachedBaseLocalPosition = shiftTarget.localPosition;
            hasCachedBasePosition = true;
        }

        configuredHitShiftPixels = isBoss ? role.hitShiftAllowance : Vector2.zero;
        ApplyStandPositionWithHitAllowance();
        ResetAll();
    }

    /// <summary>
    /// 按 RoleData.hitShiftAllowance 应用站位/受击左移余量（如 BS-01A 整体左移 6~8 px 防止受击右移出屏）。
    /// </summary>
    public void ApplyStandPositionWithHitAllowance()
    {
        Transform shiftTarget = visualShiftRoot != null ? visualShiftRoot : transform;
        if (!hasCachedBasePosition)
        {
            cachedBaseLocalPosition = shiftTarget.localPosition;
            hasCachedBasePosition = true;
        }
        shiftTarget.localPosition = cachedBaseLocalPosition + new Vector3(
            configuredHitShiftPixels.x * pixelToLocalUnitScale,
            configuredHitShiftPixels.y * pixelToLocalUnitScale,
            0f);
    }

    public void ResetHitShiftAllowance()
    {
        if (!hasCachedBasePosition) return;
        Transform shiftTarget = visualShiftRoot != null ? visualShiftRoot : transform;
        shiftTarget.localPosition = cachedBaseLocalPosition;
    }

    public Transform GetChargeSlotTransform(int index)
    {
        switch (index)
        {
            case 0: return maskCrackVfxSlot;
            case 1: return chestFurnaceVfxSlot;
            case 2: return backKilnVfxSlot;
            default: return vfxSpawnPoint != null ? vfxSpawnPoint : transform;
        }
    }

    public void SetChargeStage(int stage, bool isUltimateReady)
    {
        if (chargeStage1VfxRoot != null)
            chargeStage1VfxRoot.SetActive(stage > 0 && !isUltimateReady);

        if (chargeReadyUltimateVfxRoot != null)
            chargeReadyUltimateVfxRoot.SetActive(isUltimateReady);

        // 3 处独立蓄力 VFX 挂点槽联动点亮（蓄满时 3 槽全亮，蓄力期按阶数亮起）
        if (chargeSlotVfxRoots != null)
        {
            for (int i = 0; i < chargeSlotVfxRoots.Length; i++)
            {
                if (chargeSlotVfxRoots[i] == null) continue;
                bool active = isUltimateReady || (stage > i);
                chargeSlotVfxRoots[i].SetActive(active);
            }
        }
    }

    public void PlayShieldBreak()
    {
        SpawnOneShot(shieldBreakVfxPrefab, 1.2f);
        SetChargeStage(0, false);
    }

    public void PlayUltimateRelease()
    {
        SpawnOneShot(ultimateReleaseVfxPrefab, 1.5f);
    }

    public void PlaySurrenderPose()
    {
        SetChargeStage(0, false);
        if (surrenderSpriteOverride != null && targetSpriteRenderer != null)
        {
            targetSpriteRenderer.sprite = surrenderSpriteOverride;
        }
        else if (targetAnimator != null)
        {
            targetAnimator.SetTrigger("Surrender");
        }
    }

    public void ResetAll()
    {
        SetChargeStage(0, false);
    }

    private void SpawnOneShot(GameObject prefab, float lifeTime)
    {
        if (prefab == null) return;
        Transform parent = vfxSpawnPoint != null ? vfxSpawnPoint : transform;
        GameObject go = Instantiate(prefab, parent);
        go.transform.localPosition = Vector3.zero;
        Destroy(go, lifeTime);
    }
}
