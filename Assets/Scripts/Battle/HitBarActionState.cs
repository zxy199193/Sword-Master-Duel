using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 玩家攻击状态：融合双道态势、剑心洞察 2.0 破绽显露与 5A 无常规超时配置，原地翻转呼出物理打击条。
/// </summary>
public class HitBarActionState : BattleState
{
    public HitBarActionState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        Debug.Log("<color=#F2C14E>[HitBarActionState] 玩家出招，原地翻转进入物理打击条判定！</color>");
        battleManager.isPlayerAttacking = true;

        SkillSlot attackSlot = battleManager.currentPlayerSkill;
        if (attackSlot == null || attackSlot.skillData == null)
        {
            battleManager.ChangeState(battleManager.useFusionModeV2
                ? (BattleState)new PlayerActionState(battleManager)
                : new DamageSettleState(battleManager));
            return;
        }

        SkillData attackSkill = attackSlot.skillData;
        int level = attackSlot.level;
        BattleEntity attacker = battleManager.playerEntity;
        BattleEntity defender = battleManager.enemyEntity;
        var cfg = CombatMath.ActiveConfig;

        float enemyModifier = defender != null ? defender.tempHitWidthModifier : 0f;
        float statusWidthModifier = attacker.GetHitBarWidthModifier();

        HitBarConfig leveledConfig = attackSkill.GetLeveledHitBarConfig(level);

        // 修复基线隐患：统一走 GetAllActiveEquips()，破损防具不再提供额外打击区间
        float primaryPeakAxis = FindPrimaryPeakAxis(leveledConfig.sections);
        List<HitSection> extraSections = new List<HitSection>();
        if (attackSkill.skillType == SkillType.Attack)
        {
            foreach (var extraHitEff in attacker.GetAllEquipEffects<GlobalBattleRules.ExtraHitSectionEquipEffect>())
            {
                extraSections.Add(new HitSection
                {
                    level = extraHitEff.sectionLevel,
                    axisPosition = extraHitEff.axisPosition,
                    width = extraHitEff.width
                });
            }

            // P1-Batch1：以血淬火额外追加 1 段 Lv4（锚定当前招式非 Level99 主峰）
            if (attacker.bloodTemperActiveThisTurn)
            {
                extraSections.Add(new HitSection
                {
                    level = attacker.bloodTemperSectionLevel,
                    axisPosition = primaryPeakAxis,
                    width = attacker.bloodTemperSectionWidth
                });
            }

            // 剑心洞察 2.0：若敌方处于架防或厚甲状态，额外显露 1 段高倍「破绽区间」（锚定当前招式非 Level99 主峰）
            bool enemyFortified = defender != null && (defender.currentExtraLife > 0 || defender.tempDamageReduction > 0f);
            if (attacker.isHyperSenseActiveThisTurn && enemyFortified)
            {
                extraSections.Add(new HitSection
                {
                    level = cfg.hyperSenseFlawSectionLevel,
                    axisPosition = primaryPeakAxis,
                    width = cfg.hyperSenseFlawSectionWidth
                });
            }
        }

        int baseLen = leveledConfig.sections != null ? leveledConfig.sections.Length : 0;
        HitBarConfig finalConfig = new HitBarConfig
        {
            // 5A 规则：V2 融合模式下常规进攻取消强制超时（actionTime = 0）；仅身中【急躁】时在 HitBarManager 内启用限时
            actionTime = battleManager.useFusionModeV2 ? 0f : leveledConfig.actionTime,
            sections = new HitSection[baseLen + extraSections.Count]
        };

        var widthModifiers = attacker.GetAllEquipEffects<GlobalBattleRules.ModifyHitSectionWidthEquipEffect>();
        bool isOnslaught = attacker.activeStatuses.ContainsKey(StatusType.Onslaught);
        bool isBlazing = attacker.isPlayer && attacker.IsHeartFireBlazing();
        bool isDrunk = attacker.activeStatuses.ContainsKey(StatusType.Drunk) && !attacker.isHyperSenseActiveThisTurn;

        for (int i = 0; i < baseLen; i++)
        {
            finalConfig.sections[i] = BuildAdjustedSection(
                leveledConfig.sections[i], enemyModifier, statusWidthModifier,
                widthModifiers, isOnslaught, isBlazing, isDrunk, cfg);
        }

        for (int i = 0; i < extraSections.Count; i++)
        {
            finalConfig.sections[baseLen + i] = BuildAdjustedSection(
                extraSections[i], enemyModifier, statusWidthModifier,
                widthModifiers, isOnslaught, isBlazing, isDrunk, cfg);
        }

        battleManager.hitBarManager.StartHitBar(finalConfig, attackSkill.hitTimes, OnHitComplete, attacker, attackSlot, isAI: false);
    }

    private static float FindPrimaryPeakAxis(HitSection[] sections)
    {
        if (sections == null || sections.Length == 0) return 50f;
        float bestAxis = 50f;
        int bestLevel = -1;
        for (int i = 0; i < sections.Length; i++)
        {
            if (sections[i].level == SectionLevel.Level99) continue;
            int lvl = (int)sections[i].level;
            if (lvl >= bestLevel)
            {
                bestLevel = lvl;
                bestAxis = sections[i].axisPosition;
            }
        }
        return bestAxis;
    }

    private HitSection BuildAdjustedSection(
        HitSection original, float enemyModifier, float statusWidthModifier,
        List<GlobalBattleRules.ModifyHitSectionWidthEquipEffect> widthModifiers,
        bool isOnslaught, bool isBlazing, bool isDrunk, CombatMathConfig cfg)
    {
        // P1-Batch1：保护招式内置 Level99 灰雾雷区，禁止任何正向加宽或醉酒偏移吞没高倍区
        if (original.level == SectionLevel.Level99)
        {
            return new HitSection
            {
                level = SectionLevel.Level99,
                axisPosition = original.axisPosition,
                width = Mathf.Max(2f, original.width)
            };
        }

        SectionLevel targetLvl = original.level;
        if (isOnslaught)
        {
            targetLvl = (SectionLevel)Mathf.Clamp((int)original.level + 1, 0, 6);
        }

        float equipWidthBonus = 0f;
        foreach (var mod in widthModifiers)
        {
            if (mod.targetLevel == targetLvl) equipWidthBonus += mod.extraWidth;
        }

        // 心火炽盛：Lv3+ 高倍区间额外加宽
        float heartFireBonus = (isBlazing && targetLvl >= SectionLevel.Level3 && targetLvl != SectionLevel.Level99)
            ? cfg.heartFireBlazingHighSecWidth
            : 0f;

        float axisPos = original.axisPosition;
        if (isDrunk)
        {
            axisPos = Mathf.Clamp(axisPos + UnityEngine.Random.Range(-50f, 50f), 0f, 100f);
        }

        return new HitSection
        {
            level = targetLvl,
            axisPosition = axisPos,
            width = Mathf.Max(2f, original.width + enemyModifier + statusWidthModifier + equipWidthBonus + heartFireBonus)
        };
    }

    private void OnHitComplete(List<HitSection?> results, bool isTimeout)
    {
        battleManager.currentHitResults = results;
        battleManager.currentAttackTimeout = isTimeout;
        battleManager.ChangeState(new DamageSettleState(battleManager));
    }
}
