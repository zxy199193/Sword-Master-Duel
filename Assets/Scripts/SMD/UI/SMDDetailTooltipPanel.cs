using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-A 全局统一长按详情浮窗运行期载荷（纯数据，不污染 JSON 源表与 DTO）。
/// </summary>
public class SMDTooltipPayload
{
    public string title;
    public string subtitle;
    public string body;
    public string statusHint;
    public Color titleColor = Color.white;
}

/// <summary>
/// P2-A 全局统一长按详情浮窗控制器（3A 拍板 · 0.30s 长按触发，blocksRaycasts = false）。
/// 挂于顶层 Canvas，Show 时自动 SetAsLastSibling() 并执行四边安全边距钳位。
/// </summary>
public class SMDDetailTooltipPanel : MonoBehaviour
{
    public static SMDDetailTooltipPanel Instance { get; private set; }

    [Header("面板根与卡片")]
    public GameObject panelRoot;
    public RectTransform cardRect;
    public CanvasGroup canvasGroup;

    [Header("内容文本")]
    public Text titleText;
    public Text subtitleText;
    public Text bodyText;
    public GameObject statusHintDivider;
    public Text statusHintText;

    [Header("边缘防裁切参数")]
    public float edgePadding = 24f;
    public float anchorOffsetY = 20f;

    private bool isShowingNow;

    private void Awake()
    {
        Instance = this;
        EnsureNonBlocking();
        if (!isShowingNow) Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static SMDDetailTooltipPanel EnsureOrGetInstance()
    {
        if (Instance != null) return Instance;
        Instance = FindObjectOfType<SMDDetailTooltipPanel>(true);
        return Instance;
    }

    public static void HideActive()
    {
        if (Instance != null) Instance.Hide();
    }

    public void Show(SMDTooltipPayload payload, RectTransform anchorRect)
    {
        if (payload == null)
        {
            Hide();
            return;
        }

        isShowingNow = true;
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(true);
        transform.SetAsLastSibling();

        EnsureNonBlocking();
        if (canvasGroup != null) canvasGroup.alpha = 1f;

        if (titleText != null)
        {
            titleText.text = payload.title ?? "";
            titleText.color = payload.titleColor;
        }

        if (subtitleText != null)
        {
            bool hasSubtitle = !string.IsNullOrEmpty(payload.subtitle);
            subtitleText.gameObject.SetActive(hasSubtitle);
            if (hasSubtitle) subtitleText.text = payload.subtitle;
        }

        if (bodyText != null)
        {
            bool hasBody = !string.IsNullOrEmpty(payload.body);
            bodyText.gameObject.SetActive(hasBody);
            if (hasBody) bodyText.text = payload.body;
        }

        bool hasStatus = !string.IsNullOrEmpty(payload.statusHint);
        if (statusHintDivider != null) statusHintDivider.SetActive(hasStatus);
        if (statusHintText != null)
        {
            statusHintText.gameObject.SetActive(hasStatus);
            if (hasStatus) statusHintText.text = payload.statusHint;
        }

        if (cardRect != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
            PositionAndClamp(anchorRect);
        }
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

    private void EnsureNonBlocking()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    private void PositionAndClamp(RectTransform anchorRect)
    {
        RectTransform parentRt = cardRect.parent as RectTransform;
        if (parentRt == null) return;

        Canvas rootCanvas = GetComponentInParent<Canvas>();
        Camera canvasCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        Vector2 targetLocalPos = parentRt.rect.center;
        float cardH = cardRect.rect.height;
        float cardW = cardRect.rect.width;
        Vector2 pivot = cardRect.pivot;

        if (anchorRect != null)
        {
            Vector3[] corners = new Vector3[4];
            anchorRect.GetWorldCorners(corners);
            // corners: 0=BL, 1=TL, 2=TR, 3=BR
            Vector3 topCenterWorld = (corners[1] + corners[2]) * 0.5f;
            Vector3 bottomCenterWorld = (corners[0] + corners[3]) * 0.5f;

            Vector2 topScreen = RectTransformUtility.WorldToScreenPoint(canvasCam, topCenterWorld);
            Vector2 bottomScreen = RectTransformUtility.WorldToScreenPoint(canvasCam, bottomCenterWorld);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, topScreen, canvasCam, out Vector2 topLocal);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, bottomScreen, canvasCam, out Vector2 bottomLocal);

            float preferredY = topLocal.y + anchorOffsetY + cardH * pivot.y;
            float topEdgeIfAbove = preferredY + cardH * (1f - pivot.y);
            float maxTop = parentRt.rect.yMax - edgePadding;

            if (topEdgeIfAbove > maxTop)
            {
                // 顶部空间不足时翻折至锚点下方
                preferredY = bottomLocal.y - anchorOffsetY - cardH * (1f - pivot.y);
            }

            targetLocalPos = new Vector2(topLocal.x, preferredY);
        }

        float minX = parentRt.rect.xMin + edgePadding + cardW * pivot.x;
        float maxX = parentRt.rect.xMax - edgePadding - cardW * (1f - pivot.x);
        float minY = parentRt.rect.yMin + edgePadding + cardH * pivot.y;
        float maxY = parentRt.rect.yMax - edgePadding - cardH * (1f - pivot.y);

        float clampedX = minX <= maxX ? Mathf.Clamp(targetLocalPos.x, minX, maxX) : parentRt.rect.center.x;
        float clampedY = minY <= maxY ? Mathf.Clamp(targetLocalPos.y, minY, maxY) : parentRt.rect.center.y;

        cardRect.localPosition = new Vector3(clampedX, clampedY, 0f);
    }
}

/// <summary>
/// 统一浮窗文本格式化器：覆盖招式 / 装备(含实时负重档位预览) / 敌方意图 / 心火 / 炉压。
/// </summary>
public static class SMDTooltipFormatter
{
    public static readonly Color ColorBasic = new Color(0.918f, 0.902f, 0.863f, 1f);     // #EAE6DC 米白
    public static readonly Color ColorAmber = new Color(0.910f, 0.545f, 0.180f, 1f);     // #E88B2E 琥珀暖橘
    public static readonly Color ColorGold = new Color(0.949f, 0.757f, 0.306f, 1f);      // #F2C14E 熔铜黄
    public static readonly Color ColorRed = new Color(0.851f, 0.220f, 0.161f, 1f);       // #D93829 暗红炭火

    public static Color GetQualityColor(ItemQuality quality)
    {
        return quality switch
        {
            ItemQuality.Rare => ColorAmber,
            ItemQuality.Epic => ColorGold,
            ItemQuality.Legendary => ColorRed,
            _ => ColorBasic
        };
    }

    public static string FormatQualityLabel(ItemQuality quality)
    {
        return quality switch
        {
            ItemQuality.Rare => "精良",
            ItemQuality.Epic => "名锻",
            ItemQuality.Legendary => "镇世",
            _ => "凡品"
        };
    }

    public static string FormatSkillPathLabel(SkillPath path)
    {
        return path switch
        {
            SkillPath.InnerForce => "内力",
            SkillPath.Steam => "蒸汽",
            SkillPath.Hybrid => "混修",
            _ => "基础"
        };
    }

    public static Color GetSkillPathColor(SkillPath path)
    {
        return path switch
        {
            SkillPath.InnerForce => ColorRed,
            SkillPath.Hybrid => ColorGold,
            _ => ColorBasic
        };
    }

    public static string FormatSkillTypeLabel(SkillType type)
    {
        return type switch
        {
            SkillType.Attack => "进攻",
            SkillType.Defend => "架防",
            SkillType.Dodge => "闪步",
            SkillType.Item => "消耗品",
            _ => "辅技"
        };
    }

    public static string FormatEquipTypeLabel(EquipmentType type)
    {
        return type switch
        {
            EquipmentType.Weapon => "武器",
            EquipmentType.Armor => "护具",
            EquipmentType.Valve => "气阀",
            _ => "遗物"
        };
    }

    public static string FormatLoadTier(GlobalBattleRules.LoadWeightState state)
    {
        return state switch
        {
            GlobalBattleRules.LoadWeightState.Light => "轻载",
            GlobalBattleRules.LoadWeightState.Heavy => "重载",
            GlobalBattleRules.LoadWeightState.Extreme => "超载",
            _ => "中载"
        };
    }

    public static string FormatIntentTypeLabel(EnemyIntentType type)
    {
        return type switch
        {
            EnemyIntentType.Attack => "进攻",
            EnemyIntentType.HeavyAttack => "强攻",
            EnemyIntentType.BossUltimate => "蓄力必杀",
            EnemyIntentType.Defend => "架防",
            EnemyIntentType.Dodge => "闪避",
            EnemyIntentType.Buff => "强化",
            EnemyIntentType.Debuff => "减益",
            EnemyIntentType.Charge => "蓄势",
            EnemyIntentType.RepairArmor => "修甲",
            _ => "待机"
        };
    }

    public static SMDTooltipPayload BuildSkillPayload(
        SkillData skill, int level, int actualStaminaCost, StatusDatabase statusDb, string extraHeaderNote = null)
    {
        if (skill == null) return null;
        int clampedLv = Mathf.Clamp(level, 1, 3);

        var subParts = new List<string>
        {
            FormatSkillPathLabel(skill.skillPath),
            FormatSkillTypeLabel(skill.skillType),
            $"体耗 {actualStaminaCost}"
        };
        if (skill.coalBoostCost > 0) subParts.Add($"炭-{skill.coalBoostCost}");
        if (!string.IsNullOrEmpty(extraHeaderNote)) subParts.Add(extraHeaderNote);

        var bodySb = new StringBuilder();
        float dmg = skill.GetBasicDamage(clampedLv);
        float def = skill.GetBasicDefend(clampedLv);
        int hf = skill.GetHeartFireDelta(clampedLv);
        int fp = skill.GetFurnacePressureDelta(clampedLv);

        var statLine = new List<string>();
        if (skill.skillType == SkillType.Attack && dmg > 0f)
        {
            int hits = Mathf.Max(1, skill.hitTimes);
            statLine.Add(hits > 1 ? $"基伤 {dmg:0.#}×{hits}" : $"基伤 {dmg:0.#}");
        }
        if (def > 0f) statLine.Add($"架防 +{def:0.#}");
        if (hf != 0) statLine.Add($"心火 {(hf > 0 ? "+" : "")}{hf}");
        if (fp != 0) statLine.Add($"炉压 {(fp > 0 ? "+" : "")}{fp}");
        if (skill.isSteamVentSkill) statLine.Add("排汽平心");
        if (skill.consumesBlazeSteam) statLine.Add("炽汽共鸣");
        if (skill.triggersInterceptOnDefend) statLine.Add("触发截招");
        if (skill.isFreeUtility) statLine.Add("不占回合");

        if (statLine.Count > 0) bodySb.AppendLine(string.Join(" · ", statLine));

        if (skill.skillType == SkillType.Attack)
        {
            string geom = DescribeHitBarGeometry(skill.GetLeveledHitBarConfig(clampedLv));
            if (!string.IsNullOrEmpty(geom)) bodySb.AppendLine(geom);
        }

        if (!string.IsNullOrEmpty(skill.description))
        {
            bodySb.Append(skill.description.Trim());
        }

        string statusHint = BuildStatusHints(skill.GetRelatedStatuses(), statusDb);

        return new SMDTooltipPayload
        {
            title = $"{skill.skillName}  Lv.{clampedLv}",
            subtitle = string.Join(" · ", subParts),
            body = bodySb.ToString().Trim(),
            statusHint = statusHint,
            titleColor = GetSkillPathColor(skill.skillPath)
        };
    }

    public static SMDTooltipPayload BuildEquipmentPayload(
        EquipmentData eq, PlayerProfile profile, bool includeLoadPreview, StatusDatabase statusDb)
    {
        if (eq == null) return null;

        var subParts = new List<string>
        {
            FormatEquipTypeLabel(eq.equipType),
            FormatQualityLabel(eq.quality),
            $"负重 {eq.weight}"
        };
        if (eq.price > 0) subParts.Add($"{eq.price}炭");

        var bodySb = new StringBuilder();
        var statParts = new List<string>();

        if (eq.equipType == EquipmentType.Weapon)
            statParts.Add($"攻击倍率 ×{eq.atkFactor:F2}");
        if (eq.equipType == EquipmentType.Armor && eq.durability > 0)
            statParts.Add($"护甲耐久 {eq.durability}");
        if (eq.equipType == EquipmentType.Valve)
        {
            if (eq.maxFurnacePressureBonus != 0) statParts.Add($"炉压上限 +{eq.maxFurnacePressureBonus}");
            if (!Mathf.Approximately(eq.slowdownBonusMultiplier, 0f)) statParts.Add($"刹车稳度 +{eq.slowdownBonusMultiplier:P0}");
            if (eq.qiToFurnaceBonus != 0) statParts.Add($"引炉 +{eq.qiToFurnaceBonus}");
            statParts.Add("显形机械护臂");
        }

        if (eq.bonusLife != 0) statParts.Add($"生命 {(eq.bonusLife > 0 ? "+" : "")}{eq.bonusLife}");
        if (eq.bonusStamina != 0) statParts.Add($"体力 {(eq.bonusStamina > 0 ? "+" : "")}{eq.bonusStamina}");
        if (eq.bonusVitality != 0) statParts.Add($"体魄 {(eq.bonusVitality > 0 ? "+" : "")}{eq.bonusVitality}");
        if (eq.bonusEndurance != 0) statParts.Add($"耐力 {(eq.bonusEndurance > 0 ? "+" : "")}{eq.bonusEndurance}");
        if (eq.bonusStrength != 0) statParts.Add($"膂力 {(eq.bonusStrength > 0 ? "+" : "")}{eq.bonusStrength}");
        if (eq.bonusMentality != 0) statParts.Add($"心神 {(eq.bonusMentality > 0 ? "+" : "")}{eq.bonusMentality}");

        if (statParts.Count > 0) bodySb.AppendLine(string.Join(" · ", statParts));

        if (includeLoadPreview && profile != null)
        {
            string loadLine = BuildLoadPreviewLine(eq, profile);
            if (!string.IsNullOrEmpty(loadLine)) bodySb.AppendLine(loadLine);
        }

        if (!string.IsNullOrEmpty(eq.description))
        {
            bodySb.Append(eq.description.Trim());
        }

        return new SMDTooltipPayload
        {
            title = eq.equipName,
            subtitle = string.Join(" · ", subParts),
            body = bodySb.ToString().Trim(),
            statusHint = eq.TriggersSteamArmDiff() ? "【护臂差分】佩戴或携蒸汽/混修招式时显形主角机械护臂。" : "",
            titleColor = GetQualityColor(eq.quality)
        };
    }

    public static SMDTooltipPayload BuildEnemyIntentPayload(
        EnemyIntentData intent, BattleEntity enemy, StatusDatabase statusDb)
    {
        if (intent == null) return null;

        bool isUlt = intent.isBossUltimate;
        string title = isUlt ? $"【必杀】{intent.displayTitle}" : intent.displayTitle;
        string subtitle = FormatIntentTypeLabel(intent.intentType);
        if (enemy != null && enemy.roleData != null)
            subtitle = $"{enemy.roleData.roleName} · {subtitle}";

        var bodySb = new StringBuilder();
        if (intent.IsOffensive)
        {
            int hits = Mathf.Max(1, intent.hitTimes);
            bodySb.AppendLine(hits > 1
                ? $"预计伤害：{intent.estimatedDamagePerHit} × {hits} 段"
                : $"预计伤害：{intent.estimatedDamagePerHit}（单段）");
            if (isUlt || intent.forcesIntercept)
            {
                bodySb.AppendLine("警示：强制触发 2A 防守截招，务必抓准时机截招或架防！");
            }
        }
        else if (intent.intentType == EnemyIntentType.Defend || intent.intentType == EnemyIntentType.RepairArmor)
        {
            if (intent.estimatedDefendOrRepair > 0)
            {
                string label = intent.intentType == EnemyIntentType.RepairArmor ? "预计修甲" : "预计架防";
                bodySb.AppendLine($"{label}：+{intent.estimatedDefendOrRepair}");
            }
        }
        else if (intent.intentType == EnemyIntentType.Charge)
        {
            bodySb.AppendLine($"蓄势进度：{intent.bossChargeStage + 1}");
            if (enemy != null && enemy.roleData != null && enemy.roleData.bossShieldBreakInterruptsCharge)
            {
                bodySb.AppendLine("破盾可打断：击破敌方炭盾可直接打断蓄力并令其下回合露出破绽！");
            }
        }

        string statusHint = "";
        if (intent.mainSkill != null && intent.mainSkill.skillData != null)
        {
            var sk = intent.mainSkill.skillData;
            if (!string.IsNullOrEmpty(sk.description)) bodySb.Append(sk.description.Trim());
            statusHint = BuildStatusHints(sk.GetRelatedStatuses(), statusDb);
        }

        return new SMDTooltipPayload
        {
            title = title,
            subtitle = subtitle,
            body = bodySb.ToString().Trim(),
            statusHint = statusHint,
            titleColor = isUlt ? ColorRed : ColorAmber
        };
    }

    public static SMDTooltipPayload BuildHeartFirePayload(BattleEntity player)
    {
        var cfg = CombatMath.ActiveConfig;
        int cur = player != null ? player.heartFire : 0;
        int max = player != null ? player.GetMaxHeartFire() : cfg.heartFireMax;

        string tier = cur >= cfg.heartFireOverloadThreshold
            ? "心火过旺"
            : (cur >= cfg.heartFireBlazingThreshold ? "炽燃" : "平静");
        Color titleCol = cur >= cfg.heartFireOverloadThreshold
            ? ColorRed
            : (cur >= cfg.heartFireBlazingThreshold ? ColorAmber : ColorBasic);

        var sb = new StringBuilder();
        sb.AppendLine($"当前：{cur} / {max}（{tier}）");
        sb.AppendLine($"≥ {cfg.heartFireBlazingThreshold}【炽燃】：伤害 +{cfg.heartFireBlazingDmgPct:P0}，高倍区加宽 +{cfg.heartFireBlazingHighSecWidth:0.#}");
        sb.AppendLine($"≥ {cfg.heartFireOverloadThreshold}【过旺】：伤害 +{cfg.heartFireOverloadDmgPct:P0}，但滑块加速、受击 +{cfg.heartFireOverloadTakenDmgPct:P0}、回合末灼心 -{cfg.heartFireOverloadSelfHpDmg}");
        sb.Append($"共鸣：心火 ≥ {cfg.blazeSteamMinHeartFire} 且炉压 ≥ {cfg.blazeSteamMinPressure} 激活【炽汽共鸣】（+{cfg.blazeSteamDmgPct:P0} 伤害）");

        return new SMDTooltipPayload
        {
            title = $"内力 · 心火（{tier}）",
            subtitle = $"当前 {cur}/{max}",
            body = sb.ToString(),
            statusHint = "排汽技或饮用净水可平抑心火。",
            titleColor = titleCol
        };
    }

    public static SMDTooltipPayload BuildFurnacePressurePayload(BattleEntity player)
    {
        var cfg = CombatMath.ActiveConfig;
        int cur = player != null ? player.furnacePressure : 0;
        int max = player != null ? player.GetMaxFurnacePressure() : cfg.furnacePressureMax;
        bool locked = player != null && player.IsValveLocked;
        int lockTurns = player != null ? player.valveLockedTurns : 0;

        string tier = locked
            ? $"排汽锁闭（剩余 {lockTurns} 回合）"
            : (cur >= cfg.furnaceFullThreshold ? "满压" : "常压");
        Color titleCol = locked
            ? ColorBasic
            : (cur >= cfg.furnaceFullThreshold ? ColorGold : ColorBasic);

        var sb = new StringBuilder();
        sb.AppendLine($"当前：{cur} / {max}（{tier}）");
        sb.AppendLine($"≥ {cfg.furnaceFullThreshold}【满压】：刹车稳度 ×{cfg.furnaceFullSlowdownMult:F2}，碎甲 +{cfg.furnaceFullArmorBreakBonus}、修甲 +{cfg.furnaceFullArmorRepairBonus}");
        sb.Append($"触顶 {cfg.furnaceOverheatThreshold}【过热】：烫伤 -{cfg.furnaceOverheatScaldDmg}，回落至 {cfg.furnaceOverheatResetValue} 并锁闭 {cfg.furnaceOverheatLockTurns} 回合");

        return new SMDTooltipPayload
        {
            title = locked ? "蒸汽 · 炉压（锁闭）" : $"蒸汽 · 炉压（{tier}）",
            subtitle = $"当前 {cur}/{max}",
            body = sb.ToString(),
            statusHint = "饮用净水可立即降温并解除排汽锁闭。",
            titleColor = titleCol
        };
    }

    private static string BuildLoadPreviewLine(EquipmentData eq, PlayerProfile profile)
    {
        EquipmentData replaced = eq.equipType switch
        {
            EquipmentType.Weapon => profile.equippedWeapon,
            EquipmentType.Armor => profile.equippedArmor,
            EquipmentType.Valve => profile.equippedValve,
            _ => null
        };

        int curW = profile.GetCurrentLoadWeight();
        int curCap = profile.GetMaxLoad();
        var curTier = CombatMath.EvaluateLoadState(curW, curCap);

        if (eq.equipType == EquipmentType.Accessory)
        {
            int newW = Mathf.Max(0, curW + eq.weight);
            int newEnd = profile.GetFinalEndurance() + eq.bonusEndurance;
            int newCap = CombatMath.CalculateMaxLoad(newEnd);
            var newTier = CombatMath.EvaluateLoadState(newW, newCap);
            return $"负重预览：{curW}/{curCap}（{FormatLoadTier(curTier)}） → {newW}/{newCap}（{FormatLoadTier(newTier)}）";
        }

        int replacedW = replaced != null ? replaced.weight : 0;
        int replacedEnd = replaced != null ? replaced.bonusEndurance : 0;
        int targetW = Mathf.Max(0, curW - replacedW + eq.weight);
        int targetEnd = profile.GetFinalEndurance() - replacedEnd + eq.bonusEndurance;
        int targetCap = CombatMath.CalculateMaxLoad(targetEnd);
        var targetTier = CombatMath.EvaluateLoadState(targetW, targetCap);
        return $"负重预览：{curW}/{curCap}（{FormatLoadTier(curTier)}） → {targetW}/{targetCap}（{FormatLoadTier(targetTier)}）";
    }

    private static string DescribeHitBarGeometry(HitBarConfig config)
    {
        if (config.sections == null || config.sections.Length == 0) return "";

        bool hasHazard = false;
        float minHighAxis = 999f;
        float maxHighAxis = -1f;
        float sumHighAxis = 0f;
        int highCount = 0;

        for (int i = 0; i < config.sections.Length; i++)
        {
            var sec = config.sections[i];
            if (sec.level == SectionLevel.Level99)
            {
                hasHazard = true;
                continue;
            }
            if ((int)sec.level >= (int)SectionLevel.Level2)
            {
                if (sec.axisPosition < minHighAxis) minHighAxis = sec.axisPosition;
                if (sec.axisPosition > maxHighAxis) maxHighAxis = sec.axisPosition;
                sumHighAxis += sec.axisPosition;
                highCount++;
            }
        }

        if (hasHazard) return "打击条手感：含灰雾雷区（避开雷区）";
        if (highCount >= 2 && minHighAxis <= 35f && maxHighAxis >= 65f) return "打击条手感：左右双峰";
        if (highCount > 0)
        {
            float avgAxis = sumHighAxis / highCount;
            if (avgAxis < 40f) return "打击条手感：偏左快刀";
            if (avgAxis > 60f) return "打击条手感：偏右重斩";
        }
        return "打击条手感：居中稳斩";
    }

    private static string BuildStatusHints(List<StatusType> statuses, StatusDatabase statusDb)
    {
        if (statuses == null || statuses.Count == 0 || statusDb == null) return "";
        var sb = new StringBuilder();
        for (int i = 0; i < statuses.Count; i++)
        {
            var sd = statusDb.GetStatus(statuses[i]);
            if (sd == null || string.IsNullOrEmpty(sd.statusName)) continue;
            if (sb.Length > 0) sb.AppendLine();
            sb.Append($"【{sd.statusName}】{sd.description}");
        }
        return sb.ToString();
    }
}
