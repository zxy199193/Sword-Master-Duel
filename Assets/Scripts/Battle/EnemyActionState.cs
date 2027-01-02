using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static GlobalBattleRules;

/// <summary>
/// 敌方行动状态（M1 方向 B + 2A 彻底重塑）：
/// - V2 融合模式：彻底移除“干看 AI 自己跑打击条”的拖沓等待，分三路径执行：
///   路径 1（非攻：叠甲/蓄力/修壳/上状态）→ 快捷结算；
///   路径 2（普通攻击且玩家未开架招/闪反）→ 直接结算扣甲/扣血；
///   路径 3（★ 玩家已开架招/闪反 或 Boss 蓄力必杀）→ 弹出 1.5s~2.0s 防守截招打击条！
/// - Legacy 模式：保留兼容并补齐敌方状态宽度修正（修复基线隐患 #4）。
/// </summary>
public class EnemyActionState : BattleState
{
    public EnemyActionState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        Debug.Log("<color=#D93829>[EnemyActionState] 敌方行动阶段！</color>");
        battleManager.isPlayerAttacking = false;

        if (battleManager.useFusionModeV2)
        {
            battleManager.StartCoroutine(RoutineEnemyActionV2());
            return;
        }

        EnterLegacyAiHitBarMode();
    }

    // ==========================================
    // 2A 三路径敌方行动主流程
    // ==========================================

    private IEnumerator RoutineEnemyActionV2()
    {
        BattleEntity enemy = battleManager.enemyEntity;
        BattleEntity player = battleManager.playerEntity;
        EnemyIntentData intent = battleManager.currentEnemyIntent;

        // 0. 若有副招（非攻击增益/干扰/修壳），优先快捷结算
        if (intent != null && intent.subSkill != null && intent.subSkill.skillData != null)
        {
            battleManager.ExecuteSecondaryActionPublic(enemy, player, intent.subSkill);
            yield return new WaitForSeconds(0.35f);
            if (CheckEarlyBattleEnd()) yield break;
        }

        if (intent == null || intent.intentType == EnemyIntentType.None)
        {
            string skipMsg = (intent != null && !string.IsNullOrEmpty(intent.displayTitle)) ? intent.displayTitle : "气息未稳";
            battleManager.SpawnGeneralPopup(false, $"<color=#EAE6DC>{skipMsg}</color>");
            yield return new WaitForSeconds(0.4f);
            battleManager.ChangeState(new TurnEndState(battleManager));
            yield break;
        }

        // ── 路径 1：非攻击意图（叠甲 / 蓄力 / 上状态 / 修壳）──
        if (!intent.IsOffensive)
        {
            ExecuteNonOffensiveIntent(enemy, player, intent);
            yield return new WaitForSeconds(0.55f);
            if (CheckEarlyBattleEnd()) yield break;
            battleManager.ChangeState(new TurnEndState(battleManager));
            yield break;
        }

        // ── 路径 3：触发 2A 防守截招打击条（玩家主动架招/闪反 OR Boss 蓄力必杀）──
        bool shouldTriggerIntercept = player.isStanceInterceptReady || intent.forcesIntercept || intent.isBossUltimate;
        if (shouldTriggerIntercept && battleManager.hitBarManager != null)
        {
            InterceptBarConfig cfg = BuildInterceptConfig(player, enemy, intent);
            bool interceptDone = false;
            InterceptResult interceptResult = InterceptResult.MissOrTimeout;

            battleManager.hitBarManager.StartInterceptHitBar(cfg, player, (res) =>
            {
                interceptResult = res;
                interceptDone = true;
            });

            while (!interceptDone) yield return null;

            yield return battleManager.StartCoroutine(ResolveEnemyAttackV2(enemy, player, intent, interceptResult));
        }
        else
        {
            // ── 路径 2：常规普通攻击直结（零等待）──
            yield return battleManager.StartCoroutine(ResolveEnemyAttackV2(enemy, player, intent, InterceptResult.None));
        }

        // 若本次释放了 Boss 必杀，重置蓄力层与 VFX
        if (intent.isBossUltimate)
        {
            enemy.bossChargeProgress = 0;
            enemy.isBossUltimateReady = false;
            enemy.RemoveStatus(StatusType.Charging, false);
            enemy.OnBossChargeChanged?.Invoke(0, false);
            if (battleManager.bossVfxController != null)
            {
                battleManager.bossVfxController.PlayUltimateRelease();
                battleManager.bossVfxController.SetChargeStage(0, false);
            }
        }

        if (CheckEarlyBattleEnd()) yield break;
        battleManager.ChangeState(new TurnEndState(battleManager));
    }

    private void ExecuteNonOffensiveIntent(BattleEntity enemy, BattleEntity player, EnemyIntentData intent)
    {
        if (intent.intentType == EnemyIntentType.Charge)
        {
            enemy.bossChargeProgress++;
            int triggerCount = (enemy.roleData != null && enemy.roleData.bossChargeTriggersAfterCount > 0)
                ? enemy.roleData.bossChargeTriggersAfterCount
                : 1;
            enemy.isBossUltimateReady = enemy.bossChargeProgress >= Mathf.Max(1, triggerCount);
            enemy.AddStatus(StatusType.Charging, 2, enemy, true);
            enemy.OnBossChargeChanged?.Invoke(enemy.bossChargeProgress, enemy.isBossUltimateReady);
            if (battleManager.bossVfxController != null)
                battleManager.bossVfxController.SetChargeStage(enemy.bossChargeProgress, enemy.isBossUltimateReady);

            battleManager.SpawnGeneralPopup(false, enemy.isBossUltimateReady
                ? "<color=#D93829>蓄势已满 · 下回必杀!</color>"
                : "<color=#E88B2E>炉火蓄势...</color>");

            // B-03: 同步执行蓄力招式附带的其他效果（如 BS-01A 炉门炽蓄的 ArmorRepairEffect +22 炭盾），跳过重复叠 Charging
            if (intent.mainSkill != null && intent.mainSkill.skillData != null && intent.mainSkill.skillData.effects != null)
            {
                int lvl = intent.mainSkill.level;
                foreach (var eff in intent.mainSkill.skillData.effects)
                {
                    if (eff == null) continue;
                    if (eff is ChargeAttackEffect) continue;
                    if (eff is ApplyStatusEffect ase && ase.statusType == StatusType.Charging) continue;
                    battleManager.currentExecutingSkill = intent.mainSkill;
                    eff.Execute(enemy, player, battleManager, lvl);
                    battleManager.currentExecutingSkill = null;
                }
            }
        }
        else if (intent.mainSkill != null && intent.mainSkill.skillData != null)
        {
            var skill = intent.mainSkill.skillData;
            // M-02: Defend / Dodge 的本回合 tempDamageReduction / tempHitWidthModifier 已在 TurnStartState 提前激活，此处仅播动作与执行附带修甲/状态效果，避免重复累加
            if (skill.skillType == SkillType.Defend)
            {
                enemy.PlayDefendAnim();
            }
            else if (skill.skillType == SkillType.Dodge)
            {
                enemy.PlayDodgeAnim();
            }
            battleManager.ExecuteSecondaryActionPublic(enemy, player, intent.mainSkill);
        }
    }

    private InterceptBarConfig BuildInterceptConfig(BattleEntity player, BattleEntity enemy, EnemyIntentData intent)
    {
        var mathCfg = CombatMath.ActiveConfig;
        SkillSlot stanceSlot = player.activeDefendInterceptSlot;

        float steadyWidth = stanceSlot != null && stanceSlot.skillData != null
            ? stanceSlot.skillData.GetInterceptSteadyWidth(stanceSlot.level)
            : mathCfg.defaultInterceptSteadyWidth;
        float perfectWidth = stanceSlot != null && stanceSlot.skillData != null
            ? stanceSlot.skillData.GetInterceptPerfectWidth(stanceSlot.level)
            : mathCfg.defaultInterceptPerfectWidth;

        // 敌方异常状态对称收益（紧张/烟雾/滞重/破绽暴露 => 显著加宽我方截招完美区）
        float enemyDebuffBonus = CombatMath.CalculateEnemyStatusInterceptWidthBonus(enemy, battleManager.statusDatabase);
        // 问心削弱（如 BS-03A 秦老将放宽截招破绽窗）
        float inquiryBonus = (!enemy.isPlayer && enemy.isInquiryWeakened && enemy.roleData != null)
            ? enemy.roleData.inquiryInterceptBonusWidth
            : 0f;
        // 剑心洞察 2.0 加宽
        float hyperBonus = player.isHyperSenseActiveThisTurn ? mathCfg.hyperSenseWidthBonus : 0f;
        // 灵动状态额外加宽完美区
        float agileBonus = player.activeStatuses.ContainsKey(StatusType.Agile) ? 6f : 0f;

        perfectWidth = Mathf.Clamp(perfectWidth + enemyDebuffBonus + inquiryBonus + hyperBonus + agileBonus, 8f, 60f);
        steadyWidth = Mathf.Clamp(Mathf.Max(steadyWidth + hyperBonus * 0.5f, perfectWidth + 14f), 20f, 88f);

        return new InterceptBarConfig
        {
            windowDuration = CombatMath.CalculateInterceptWindowDuration(player, intent.isBossUltimate),
            centerAxis = 50f,
            steadyWidth = steadyWidth,
            perfectWidth = perfectWidth,
            isBossUltimate = intent.isBossUltimate,
            bannerLabel = intent.isBossUltimate ? "Boss 必杀 · 瞬时截招!" : "防守截招 · 看破时机!"
        };
    }

    private IEnumerator ResolveEnemyAttackV2(BattleEntity enemy, BattleEntity player, EnemyIntentData intent, InterceptResult interceptResult)
    {
        var mathCfg = CombatMath.ActiveConfig;
        SkillSlot attackSlot = intent.mainSkill;
        SkillData attackSkill = attackSlot != null ? attackSlot.skillData : null;
        int attackLevel = attackSlot != null ? attackSlot.level : 1;

        SkillSlot stanceSlot = player.activeDefendInterceptSlot;
        SkillData stanceSkill = stanceSlot != null ? stanceSlot.skillData : null;
        int stanceLevel = stanceSlot != null ? stanceSlot.level : 1;

        enemy.PlayAnim(attackSkill != null && !string.IsNullOrEmpty(attackSkill.animationTriggerName)
            ? attackSkill.animationTriggerName
            : (intent.isBossUltimate ? "HeavyAttack" : "Attack"));

        yield return new WaitForSeconds(0.25f);

        // ── 分支 A：完美截招！（无伤弹反/闪反 + 回体力 + 暴涨心火/炉压 + 反击钩子）──
        if (interceptResult == InterceptResult.PerfectIntercept)
        {
            player.PlayDodgeAnim();
            if (battleManager.playerVisualController != null)
                battleManager.playerVisualController.PlayPerfectInterceptSparks(battleManager.GetCombatMidpointWorld());
            battleManager.TriggerHitStop(BattleManager.HitStopMajor);
            CameraShake.EnsureOnMainCamera()?.ShakePixels(0.16f, 3f, new Vector2(1f, 0.5f));
            if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectInterceptSound();

            battleManager.SpawnGeneralPopup(true, "<color=#F2C14E>完美截招!</color>");

            // 回复体力与双道资源（方案 C 防覆盖：改为顺延至次轮开局，避免被重置吃掉）
            if (mathCfg.useFixedTurnResetStamina)
            {
                player.pendingNextTurnBonusStamina += mathCfg.perfectInterceptStaminaGain;
                battleManager.SpawnRecoverPopup(true, $"<color=#F2C14E>下回体力 +{mathCfg.perfectInterceptStaminaGain}</color>", false);
            }
            else
            {
                player.currentStamina = Mathf.Min(player.GetFinalMaxStamina(), player.currentStamina + mathCfg.perfectInterceptStaminaGain);
                player.OnStaminaChanged?.Invoke();
            }

            int interceptHfGain = mathCfg.perfectInterceptHeartFireGain;
            if (player.currentExtraLife <= 0)
            {
                var breakBoosts = player.GetAllEquipEffects<ArmorBreakPowerBoostEquipEffect>();
                for (int i = 0; i < breakBoosts.Count; i++)
                    interceptHfGain += breakBoosts[i].perfectInterceptHeartFireBonus;
            }
            player.ModifyHeartFire(interceptHfGain, battleManager);
            if (player.ShouldDisplaySteamArmDiff() && !player.IsValveLocked)
                player.ModifyFurnacePressure(mathCfg.perfectInterceptFurnaceGain, battleManager);

            // 触发闪避/完美截招技能钩子（燕返 / 无刀取）与装备钩子
            if (stanceSkill != null && stanceSkill.effects != null)
            {
                foreach (var eff in stanceSkill.effects)
                    eff?.OnEvadeSuccess(player, enemy, battleManager, stanceLevel);
            }
            battleManager.TriggerEquipEffects(player, EquipTriggerTiming.OnPerfectIntercept, SectionLevel.Level5);
            battleManager.TriggerEquipEffects(player, EquipTriggerTiming.OnEvade, null);

            yield return new WaitForSeconds(0.45f);
            yield break;
        }

        // ── 分支 B / C：稳挡区 或 直接命中/截招失手 ──
        int hits = Mathf.Max(1, intent.hitTimes);
        int perHitBase = Mathf.Max(1, intent.estimatedDamagePerHit);

        for (int h = 0; h < hits; h++)
        {
            if (player.currentBasicLife <= 0 || enemy.currentBasicLife <= 0) break;

            // 先触发敌方碎甲等前结算特效
            if (attackSkill != null && attackSkill.effects != null)
            {
                foreach (var eff in attackSkill.effects)
                    eff?.OnPreDamageSettle(enemy, player, battleManager, attackLevel, 1.0f, 1.0f);
            }

            float dmg = perHitBase;

            if (interceptResult == InterceptResult.SteadyGuard)
            {
                player.PlayDefendAnim();
                int extraDefMod = 0;
                if (stanceSkill != null && stanceSkill.effects != null)
                {
                    foreach (var eff in stanceSkill.effects)
                        extraDefMod += eff != null ? eff.GetDefenseModifier(player, enemy, battleManager, stanceLevel, SectionLevel.Level3) : 0;
                }
                int flatRed = Mathf.RoundToInt(player.tempDamageReduction) + extraDefMod;
                dmg = Mathf.Max(0f, dmg - flatRed) * (1f - mathCfg.steadyGuardExtraMitigationRatio);
            }
            else if (interceptResult == InterceptResult.MissOrTimeout)
            {
                // 截招失手/超时：Boss 必杀附带 +20% 破防惩戒
                if (intent.isBossUltimate) dmg *= 1.2f;
                battleManager.SpawnGeneralPopup(true, "<color=#D93829>截招失手!</color>");
            }
            else
            {
                // 未开架招的常规直伤（仍计入普通格挡常驻减伤）
                dmg = Mathf.Max(0f, dmg - player.tempDamageReduction);
            }

            // 装备防御区间减伤（如王者之铠 ConditionalDamageEquipEffect）
            SectionLevel simulatedEnemyHitLvl = intent.isBossUltimate ? SectionLevel.Level4 : SectionLevel.Level2;
            int equipDefMod = battleManager.TriggerEquipEffects(player, EquipTriggerTiming.OnDefendHit, simulatedEnemyHitLvl);
            int finalDmg = Mathf.Max(0, Mathf.RoundToInt(dmg + equipDefMod));

            bool hitLanded = player.TakeDamage(finalDmg);
            if (hitLanded)
            {
                bool isBossUlt = intent.isBossUltimate;
                bool isHeavyEnemyHit = isBossUlt ||
                                       intent.intentType == EnemyIntentType.HeavyAttack ||
                                       (!enemy.isPlayer && enemy.roleData != null && enemy.roleData.IsAnyBoss);

                if (interceptResult == InterceptResult.SteadyGuard)
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayHitSound(2);
                    battleManager.SpawnGeneralPopup(true, "<color=#E88B2E>稳挡!</color>");
                    battleManager.TriggerEquipEffects(player, EquipTriggerTiming.OnSteadyGuard, simulatedEnemyHitLvl);
                }
                else
                {
                    if (AudioManager.Instance != null)
                    {
                        if (isHeavyEnemyHit) AudioManager.Instance.PlayHitHeavySound();
                        else AudioManager.Instance.PlayHitSound(1);
                    }
                    battleManager.TriggerHitStop(isBossUlt ? BattleManager.HitStopMajor : (isHeavyEnemyHit ? BattleManager.HitStopHeavy : BattleManager.HitStopLight));
                    CameraShake.EnsureOnMainCamera()?.ShakePixels(
                        isBossUlt ? 0.22f : (isHeavyEnemyHit ? 0.16f : 0.10f),
                        isBossUlt ? 4f : (isHeavyEnemyHit ? 2f : 1f),
                        isHeavyEnemyHit ? new Vector2(0.35f, 1f) : new Vector2(1f, 0.35f));
                }

                battleManager.SpawnHitEffect(player.transform, simulatedEnemyHitLvl);
                battleManager.SpawnDamagePopup(true, finalDmg.ToString(), intent.isBossUltimate ? 2 : 1);
                battleManager.TriggerEquipEffects(player, EquipTriggerTiming.OnTakeAttackSkillDamage, simulatedEnemyHitLvl);

                // 触发敌招命中附带特效（如灼烧/赤锈/烟幕）
                if (attackSkill != null && attackSkill.effects != null)
                {
                    foreach (var eff in attackSkill.effects)
                    {
                        if (eff == null) continue;
                        battleManager.currentExecutingSkill = attackSlot;
                        eff.Execute(enemy, player, battleManager, attackLevel);
                        eff.OnAttackHit(enemy, player, battleManager, attackLevel, simulatedEnemyHitLvl);
                        battleManager.currentExecutingSkill = null;
                    }
                }

                // 稳挡或受击触发我方反制钩子（气阀反震 / 绞力锁兵）
                if (stanceSkill != null && stanceSkill.effects != null &&
                    (interceptResult == InterceptResult.SteadyGuard || interceptResult == InterceptResult.None))
                {
                    foreach (var eff in stanceSkill.effects)
                        eff?.OnBeingHit(player, enemy, battleManager, stanceLevel, simulatedEnemyHitLvl);
                }

                if (player.currentBasicLife <= 0) player.PlayDieAnim();
                else if (interceptResult != InterceptResult.SteadyGuard)
                {
                    if (isHeavyEnemyHit) player.PlayHeavyHitAnim();
                    else player.PlayHitAnim();
                }
            }

            if (hits > 1 && h < hits - 1) yield return new WaitForSeconds(0.28f);
        }

        yield return new WaitForSeconds(0.35f);
    }

    private bool CheckEarlyBattleEnd()
    {
        if (battleManager.playerEntity.currentBasicLife <= 0 || battleManager.enemyEntity.currentBasicLife <= 0)
        {
            battleManager.ChangeState(new BattleEndState(battleManager));
            return true;
        }
        return false;
    }

    // ==========================================
    // Legacy 兼容路径（同时修复基线隐患 #4：补齐敌方状态宽度与额外区间修正）
    // ==========================================

    private void EnterLegacyAiHitBarMode()
    {
        SkillSlot chosenSlot = battleManager.currentEnemySkill;
        if (chosenSlot == null || chosenSlot.skillData == null)
        {
            battleManager.ChangeState(new DamageSettleState(battleManager));
            return;
        }

        SkillData chosenSkill = chosenSlot.skillData;
        int level = chosenSlot.level;
        BattleEntity enemy = battleManager.enemyEntity;

        float playerDefWidthMod = battleManager.playerEntity.tempHitWidthModifier;
        // 修复基线隐患 #4：敌方同样吃自身状态（紧张/烟幕/集中）的宽度修正！
        float enemyStatusWidthMod = enemy.GetHitBarWidthModifier();
        HitBarConfig leveledConfig = chosenSkill.GetLeveledHitBarConfig(level);

        List<HitSection> extraSections = new List<HitSection>();
        foreach (var extraEff in enemy.GetAllEquipEffects<ExtraHitSectionEquipEffect>())
        {
            extraSections.Add(new HitSection
            {
                level = extraEff.sectionLevel,
                axisPosition = extraEff.axisPosition,
                width = extraEff.width
            });
        }

        int baseLen = leveledConfig.sections != null ? leveledConfig.sections.Length : 0;
        HitBarConfig finalConfig = new HitBarConfig
        {
            actionTime = leveledConfig.actionTime,
            sections = new HitSection[baseLen + extraSections.Count]
        };

        var widthModifiers = enemy.GetAllEquipEffects<ModifyHitSectionWidthEquipEffect>();
        bool isOnslaught = enemy.activeStatuses.ContainsKey(StatusType.Onslaught);
        bool isDrunk = enemy.activeStatuses.ContainsKey(StatusType.Drunk);

        for (int i = 0; i < baseLen; i++)
        {
            finalConfig.sections[i] = BuildLegacyEnemySection(
                leveledConfig.sections[i], playerDefWidthMod, enemyStatusWidthMod, widthModifiers, isOnslaught, isDrunk);
        }
        for (int i = 0; i < extraSections.Count; i++)
        {
            finalConfig.sections[baseLen + i] = BuildLegacyEnemySection(
                extraSections[i], playerDefWidthMod, enemyStatusWidthMod, widthModifiers, isOnslaught, isDrunk);
        }

        battleManager.hitBarManager.StartHitBar(finalConfig, chosenSkill.hitTimes, OnLegacyHitComplete, enemy, chosenSlot, true);
    }

    private HitSection BuildLegacyEnemySection(
        HitSection original, float playerDefWidthMod, float enemyStatusWidthMod,
        List<ModifyHitSectionWidthEquipEffect> widthModifiers, bool isOnslaught, bool isDrunk)
    {
        SectionLevel targetLvl = original.level;
        if (isOnslaught && original.level != SectionLevel.Level99)
            targetLvl = (SectionLevel)Mathf.Clamp((int)original.level + 1, 0, 6);

        float equipWidthBonus = 0f;
        foreach (var mod in widthModifiers)
        {
            if (mod.targetLevel == targetLvl) equipWidthBonus += mod.extraWidth;
        }

        float axisPos = isDrunk
            ? Mathf.Clamp(original.axisPosition + UnityEngine.Random.Range(-50f, 50f), 0f, 100f)
            : original.axisPosition;

        return new HitSection
        {
            level = targetLvl,
            axisPosition = axisPos,
            width = Mathf.Max(1f, original.width + playerDefWidthMod + enemyStatusWidthMod + equipWidthBonus)
        };
    }

    private void OnLegacyHitComplete(List<HitSection?> results, bool isTimeout)
    {
        battleManager.currentHitResults = results;
        battleManager.currentAttackTimeout = isTimeout;
        battleManager.ChangeState(new DamageSettleState(battleManager));
    }
}
