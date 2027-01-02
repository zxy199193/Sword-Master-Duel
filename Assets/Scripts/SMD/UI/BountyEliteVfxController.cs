using System;
using UnityEngine;

/// <summary>
/// 4A 悬赏强敌黑红气场与暗红眼芒控制器（P2-C #19）。
/// 仅在非 Boss 且 RoleID 以 "-ELITE" 结尾时激活；严禁主角暗朱红与纯白。
/// </summary>
public class BountyEliteVfxController : MonoBehaviour
{
    [Serializable]
    public struct RoleEyeAnchorEntry
    {
        public string roleId;
        public Vector2 localOffsetPx;
    }

    [Header("悬赏特效挂载节点")]
    [Tooltip("黑红翻腾烟气层（排在敌方精灵后方）")]
    public GameObject bountyAuraRoot;
    [Tooltip("暗红余烬眼芒层（排在敌方精灵前方）")]
    public GameObject redEyeOverlayRoot;

    [Header("像素换算与四敌眼位偏移")]
    public float pixelUnit = 0.0625f;
    public RoleEyeAnchorEntry[] eyeAnchorEntries;

    public void ConfigureForRole(RoleData role)
    {
        string roleId = role != null ? role.GetStableId() : string.Empty;
        bool isBountyElite = role != null
            && !role.IsAnyBoss
            && !string.IsNullOrEmpty(roleId)
            && roleId.EndsWith("-ELITE", StringComparison.OrdinalIgnoreCase);

        if (bountyAuraRoot != null)
        {
            bountyAuraRoot.SetActive(isBountyElite);
        }

        if (redEyeOverlayRoot != null)
        {
            redEyeOverlayRoot.SetActive(isBountyElite);
            if (isBountyElite && TryGetEyeOffsetPx(roleId, out Vector2 offsetPx))
            {
                float unit = Mathf.Max(0.0001f, pixelUnit);
                Vector3 currentLocal = redEyeOverlayRoot.transform.localPosition;
                redEyeOverlayRoot.transform.localPosition = new Vector3(
                    offsetPx.x * unit,
                    offsetPx.y * unit,
                    currentLocal.z
                );
            }
        }
    }

    private bool TryGetEyeOffsetPx(string roleId, out Vector2 offsetPx)
    {
        if (eyeAnchorEntries != null)
        {
            for (int i = 0; i < eyeAnchorEntries.Length; i++)
            {
                if (string.Equals(eyeAnchorEntries[i].roleId, roleId, StringComparison.OrdinalIgnoreCase))
                {
                    offsetPx = eyeAnchorEntries[i].localOffsetPx;
                    return true;
                }
            }
        }

        offsetPx = Vector2.zero;
        return false;
    }

    public void Clear()
    {
        if (bountyAuraRoot != null) bountyAuraRoot.SetActive(false);
        if (redEyeOverlayRoot != null) redEyeOverlayRoot.SetActive(false);
    }
}
