using System.Collections;
using UnityEngine;
using static GlobalBattleRules;

/// <summary>
/// 伤害结算状态（M1 升级版）：
/// 1) 仅订阅当前攻击者的 OnAnimHitPoint，杜绝非攻击方动画事件错乱触发；
/// 2) 接入 CombatMath 单乘区力量曲线 + 双道心火/炽汽倍率 + 秦老将「残年记忆」；
/// 3) 多段攻击中途目标阵亡自动短路，且无动画事件兜底保护；
/// 4) V2 融合模式下支持攻击结算后回到 PlayerActionState 继续出招或进入 EnemyActionState。
/// </summary>
public class DamageSettleState : BattleState
{
    private float stateTimer = 0f;
    private int currentHitIndex = 0;
    private float animEndTime = 2.6f;
    private bool isFinished = false;
    private BattleEntity subscribedAttacker;

    public DamageSettleState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        stateTimer = 0f;
        currentHitIndex = 0;
        isFinished = false;

        BattleEntity attacker = battleManager.isPlayerAttacking ? battleManager.playerEntity : battleManager.enemyEntity;
        SkillSlot attackSlot = battleManager.isPlayerAttacking ? battleManager.currentPlayerSkill : battleManager.currentEnemySkill;
        SkillData attackSkill = attackSlot != null ? attackSlot.skillData : null;

        subscribedAttacker = attacker;
        if (subscribedAttacker != null)
        {
            subscribedAttacker.OnAnimHitPoint += ExecuteDamage;
        }

        if (battleManager.currentHitResults.Count == 0 && battleManager.currentAttackTimeout)
        {
            Debug.Log("[DamageSettleState] 攻击超时，未输入有效指令。");
            ResetOrHalveConsecutiveBonus(attacker);
            battleManager.StartCoroutine(DelayFinish(0.6f));
        }
        else if (attacker != null && attackSkill != null)
        {
            // 若主角配了独立刀光 VFX，立即触发（按流派自动挑亮锋三色/双叠）
            if (attacker.isPlayer && battleManager.playerVisualController != null)
            {
                battleManager.playerVisualController.PlaySlashVfx(attackSkill.skillPath);
            }

            // P2-C-Polish2 (2A)：仅显式排汽/耗压/炽汽共鸣重招播长喷汽音；普通蒸汽挥刀不播
            if (attacker.isPlayer &&
                (attackSkill.isSteamVentSkill || attackSkill.consumesBlazeSteam || attackSkill.GetFurnacePressureDelta(attackSlot.level) < 0))
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySteamVentSound();
            }

            if (attacker.animator != null && attacker.animator.runtimeAnimatorController != null)
            {
                attacker.PlayAnim(string.IsNullOrEmpty(attackSkill.animationTriggerName) ? "Attack" : attackSkill.animationTriggerName);
            }
            else
            {
                // 占位静帧尚无 Animator Controller / AnimationEvent 时，触发像素急冲并按节奏逐段结算
                bool isHeavySwing = attackSkill.skillPath == SkillPath.Hybrid ||
                                    attackSkill.consumesBlazeSteam ||
                                    (attacker.roleData != null && attacker.roleData.IsAnyBoss) ||
                                    (battleManager.currentHitResults.Count > 0 &&
                                     battleManager.currentHitResults[0].HasValue &&
                                     (int)battleManager.currentHitResults[0].Value.level >= (int)SectionLevel.Level3);
                attacker.PlayAnim(isHeavySwing ? "HeavyAttack" : "Attack");
                battleManager.StartCoroutine(FallbackHitSequenceRoutine());
            }
        }
        else
        {
            battleManager.StartCoroutine(DelayFinish(0.2f));
        }
    }

    public override void Execute()
    {
        if (isFinished) return;
        stateTimer += Time.deltaTime;
        if (stateTimer >= animEndTime)
        {
            // 兜底：若动画缺少 HitPoint 帧事件导致尚未结算完，在超时前补完所有段数
            while (currentHitIndex < Mathf.Max(1, battleManager.currentHitResults.Count))
            {
                ExecuteDamage();
            }
            if (!isFinished)
            {
                isFinished = true;
                FinishStateAndTurn();
            }
        }
    }

    public override void Exit()
    {
        if (subscribedAttacker != null)
        {
            subscribedAttacker.OnAnimHitPoint -= ExecuteDamage;
            subscribedAttacker = null;
        }
    }

    private IEnumerator FallbackHitSequenceRoutine()
    {
        int total = Mathf.Max(1, battleManager.currentHitResults.Count);
        for (int i = 0; i < total; i++)
        {
            if (isFinished) yield break;
            yield return new WaitForSeconds(i == 0 ? 0.18f : 0.22f);
            if (!isFinished) ExecuteDamage();
        }
    }

    private void ExecuteDamage()
    {
        if (isFinished) return;

        var results = battleManager.currentHitResults;
        HitSection? currentHit = (currentHitIndex < results.Count) ? results[currentHitIndex] : null;

        ApplyDamageLogic(currentHit);
        currentHitIndex++;

        BattleEntity defender = battleManager.isPlayerAttacking ? battleManager.enemyEntity : battleManager.playerEntity;
        bool targetDead = defender != null && defender.currentBasicLife <= 0;

        if (targetDead || currentHitIndex >= Mathf.Max(1, results.Count))
        {
            battleManager.StartCoroutine(DelayFinish(0.45f));
        }
    }

    private void ApplyDamageLogic(HitSection? hit)
    {
        BattleEntity attacker = battleManager.isPlayerAttacking ? battleManager.playerEntity : battleManager.enemyEntity;
        BattleEntity defender = battleManager.isPlayerAttacking ? battleManager.enemyEntity : battleManager.playerEntity;

        SkillSlot attackSlot = battleManager.isPlayerAttacking ? battleManager.currentPlayerSkill : battleManager.currentEnemySkill;
        SkillData skill = attackSlot != null ? attackSlot.skillData : null;
        int level = attackSlot != null ? attackSlot.level : 1;

        if (attacker == null || defender == null || defender.currentBasicLife <= 0) return;

        bool isPlayerTakingDamage = !battleManager.isPlayerAttacking;

        bool isInsightDodged = defender.activeStatuses.ContainsKey(StatusType.Insight) &&
                               skill != null && skill == attacker.lastUsedAttackSkill;

        bool hasMissDamageEffect = attacker.HasEquipEffect<MissDamageEquipEffect>(out _);
        if (!hit.HasValue && hasMissDamageEffect && !isInsightDodged && skill != null)
        {
            hit = new HitSection { level = SectionLevel.Level0, width = 0, axisPosition = 0 };
        }

        if (hit.HasValue && skill != null && !isInsightDodged)
        {
            if (!attacker.isPlayer)
            {
                attacker.currentAiReactionTolerance = (attacker.roleData != null) ? attacker.roleData.aiReactionTolerance : 0.2f;
            }

            float multiplier = GlobalBattleRules.GetHitMultiplier(hit.Value.level);
            if (hit.Value.level == SectionLevel.Level0 && hasMissDamageEffect) multiplier = 0.5f;

            int finalStrength = attacker.GetFinalStrength();
            float weaponAtkFactor = attacker.GetEquippedWeapon() != null ? attacker.GetEquippedWeapon().atkFactor : 1.0f;
            if (attacker.activeStatuses.ContainsKey(StatusType.Sharpened)) weaponAtkFactor += 0.5f;

            if (skill.effects != null)
            {
                foreach (var effect in skill.effects)
                    effect?.OnPreDamageSettle(attacker, defender, battleManager, level, multiplier, weaponAtkFactor);
            }

            int equipDamageModifier = 0;
            equipDamageModifier += battleManager.TriggerEquipEffects(attacker, EquipTriggerTiming.OnAttackHit, hit.Value.level);
            equipDamageModifier += battleManager.TriggerEquipEffects(defender, EquipTriggerTiming.OnDefendHit, hit.Value.level);

            int skillEffectBaseDamageMod = 0;
            if (skill.effects != null)
            {
                foreach (var effect in skill.effects)
                    skillEffectBaseDamageMod += effect != null ? effect.GetBaseDamageModifier(attacker, defender, battleManager, level) : 0;
            }

            SkillSlot defendSlot = battleManager.isPlayerAttacking ? battleManager.currentEnemySkill : battleManager.currentPlayerSkill;
            SkillData defendSkill = defendSlot != null ? defendSlot.skillData : null;
            int defendLevel = defendSlot != null ? defendSlot.level : 1;

            int skillEffectDefenseMod = 0;
            if (defendSkill != null && defendSkill.effects != null)
            {
                foreach (var effect in defendSkill.effects)
                    skillEffectDefenseMod += effect != null ? effect.GetDefenseModifier(defender, attacker, battleManager, defendLevel, hit.Value.level) : 0;
            }

            int attackTypeBonus = battleManager.GetSkillTypeBonus(attacker, SkillType.Attack);
            int strengthFlatBonus = CombatMath.CalculateStrengthFlatBonus(finalStrength);
            int nextAttackBonus = skill.skillType == SkillType.Attack ? attacker.tempNextAttackBonusDamage : 0;
            float totalBaseDamage = skill.GetBasicDamage(level) + strengthFlatBonus + equipDamageModifier +
                                    skillEffectBaseDamageMod + attackTypeBonus + attacker.consecutiveHitDamageBonus + nextAttackBonus;

            if (defendSkill != null && defendSkill.skillType == SkillType.Defend &&
                attacker.HasEquipEffect<DoubleDamageOnDefendEquipEffect>(out _))
            {
                totalBaseDamage *= 2f;
            }

            if (attacker.HasEquipEffect<SubSkillDamageBoostEquipEffect>(out var subSkillBoostEff))
            {
                SkillSlot subSlot = battleManager.isPlayerAttacking ? battleManager.currentPlayerSubSkill : battleManager.currentEnemySubSkill;
                if (subSlot != null && subSlot.skillData != null && subSlot.skillData.skillType == SkillType.Special)
                    totalBaseDamage += subSkillBoostEff.damageBoost;
            }

            if (attacker.activeStatuses.ContainsKey(StatusType.Excited)) totalBaseDamage += 6f;
            if (attacker.activeStatuses.ContainsKey(StatusType.Enraged)) totalBaseDamage += 6f;
            if (attacker.activeStatuses.ContainsKey(StatusType.FireEnchant) && skill.skillType == SkillType.Attack) totalBaseDamage += 2f;
            if (attacker.activeStatuses.ContainsKey(StatusType.Drunk) && skill.skillType == SkillType.Attack) totalBaseDamage += 4f;

            int totalReduction = Mathf.RoundToInt(defender.tempDamageReduction) + skillEffectDefenseMod;
            float basePositiveDamage = Mathf.Max(0f, totalBaseDamage);

            // P0-3(a): 力量与双道乘区由连乘改为单一加法池，防止高力+双道叠爆
            float strengthMult = CombatMath.CalculateStrengthDamageMultiplier(finalStrength);
            float dualPathMult = CombatMath.CalculateDualPathDamageMultiplier(attacker);
            float powerPoolMult = 1f + (strengthMult - 1f) + (dualPathMult - 1f);

            // P1-Batch1：断甲死斗带（破甲态下内力/混修招式并入加法池增伤）
            if (attacker.isPlayer && attacker.currentExtraLife <= 0 &&
                (skill.skillPath == SkillPath.InnerForce || skill.skillPath == SkillPath.Hybrid))
            {
                var breakBoosts = attacker.GetAllEquipEffects<ArmorBreakPowerBoostEquipEffect>();
                for (int i = 0; i < breakBoosts.Count; i++)
                {
                    powerPoolMult += breakBoosts[i].damageBonusMultiplier;
                }
            }

            // P0-3(c): ExposedFlaw（破绽暴露）统一易伤倍率 = 1.25f（对齐 T1 84,000 场仿真模型）
            float flawVulnerability = defender.activeStatuses.ContainsKey(StatusType.ExposedFlaw)
                ? CombatMath.ExposedFlawVulnerabilityMultiplier
                : 1.0f;

            // BS-03A 秦老将「残年记忆」：连续重复使用同一攻击招式产生渐进减伤（问心成功后减半）
            float memoryResMult = 1.0f;
            if (!defender.isPlayer && defender.roleData != null && defender.roleData.GetStableId() == SMDL1Registry.BS_03A &&
                attacker.lastUsedAttackSkill == skill && attacker.lastUsedAttackSkillRepeatCount > 0)
            {
                float step = defender.isInquiryWeakened ? 0.08f : 0.15f;
                memoryResMult = Mathf.Max(0.45f, 1.0f - step * attacker.lastUsedAttackSkillRepeatCount);
                battleManager.SpawnGeneralPopup(false, "<color=#E88B2E>残年识招</color>");
            }

            float stageScaleMult = attacker.runtimeDamageScale > 0f ? attacker.runtimeDamageScale : 1f;
            float cloneMult = attacker.activeStatuses.ContainsKey(StatusType.Clone) ? 1.2f : 1.0f;

            // P0-3(b): 防具/架防固定减伤移至乘区之后，并保留 25% 伤害保底（仅命中态生效，Miss/免疫仍为 0）
            float rawAfterPower = weaponAtkFactor * multiplier * basePositiveDamage * powerPoolMult;
            int damageFloor = Mathf.Max(1, Mathf.FloorToInt(rawAfterPower * 0.25f));
            int rawPostMult = Mathf.RoundToInt(rawAfterPower * flawVulnerability * memoryResMult * stageScaleMult * cloneMult);
            int finalDamage = Mathf.Max(damageFloor, rawPostMult - totalReduction);

            Debug.Log(
                $"<color=#F2C14E>[伤害结算] {attacker.roleData?.roleName} -> {defender.roleData?.roleName}: " +
                $"基伤[{basePositiveDamage:F1}] × 武器[{weaponAtkFactor:F2}] × 打击条[{multiplier:F2}] × 加法池[{powerPoolMult:F2} (力{strengthMult:F2}/道{dualPathMult:F2})] " +
                $"× 破绽[{flawVulnerability:F2}] - 减伤[{totalReduction}] (保底{damageFloor}) = {finalDamage}</color>"
            );

            bool hitLanded;
            if (attacker.HasEquipEffect<DirectBasicLifeDamageEquipEffect>(out var directLifeEffect) &&
                hit.Value.level >= directLifeEffect.minLevel && hit.Value.level <= directLifeEffect.maxLevel)
            {
                hitLanded = defender.TakeDamage(finalDamage, ignoreShield: true);
                battleManager.SpawnGeneralPopup(defender.isPlayer, "<color=#D93829>贯穿!</color>");
            }
            else
            {
                hitLanded = defender.TakeDamage(finalDamage);
            }

            var consecEquips = attacker.GetAllEquipEffects<ConsecutiveHitDamageEquipEffect>();
            if (consecEquips.Count > 0)
            {
                int addTotal = 0;
                int maxCap = 0;
                bool hasUnlimited = false;
                foreach (var ce in consecEquips)
                {
                    addTotal += ce.bonusPerHit > 0 ? ce.bonusPerHit : 1;
                    if (ce.maxBonusCap <= 0) hasUnlimited = true;
                    else if (ce.maxBonusCap > maxCap) maxCap = ce.maxBonusCap;
                }
                attacker.consecutiveHitDamageBonus += addTotal;
                if (!hasUnlimited && maxCap > 0)
                    attacker.consecutiveHitDamageBonus = Mathf.Min(attacker.consecutiveHitDamageBonus, maxCap);
            }

            if (hitLanded)
            {
                if (attacker.isPlayer && finalDamage > 0 && GameManager.Instance != null && GameManager.Instance.RunSave != null)
                {
                    GameManager.Instance.RunSave.totalDamageDealtThisRun += finalDamage;
                }

                if (skill.skillType == SkillType.Attack)
                    battleManager.TriggerEquipEffects(defender, EquipTriggerTiming.OnTakeAttackSkillDamage, hit.Value.level);

                if (attacker.activeStatuses.ContainsKey(StatusType.FireEnchant))
                {
                    defender.AddStatus(StatusType.Burn, 1, attacker);
                    battleManager.SpawnGeneralPopup(defender.isPlayer, "[灼烧]");
                }

                if (attacker.activeStatuses.ContainsKey(StatusType.Bloodlust))
                {
                    int healAmount = Mathf.FloorToInt(finalDamage * 0.3f);
                    if (healAmount > 0)
                    {
                        attacker.currentBasicLife = Mathf.Min(attacker.GetFinalMaxLife(), attacker.currentBasicLife + healAmount);
                        attacker.OnHpChanged?.Invoke();
                        battleManager.SpawnGeneralPopup(attacker.isPlayer, $"<color=#F2C14E>血战 +{healAmount}</color>");
                    }
                }

                int hitSoundType = (defendSkill != null && defendSkill.skillType == SkillType.Defend) ? 2 : 1;
                bool isHeavyHit = (int)hit.Value.level >= (int)SectionLevel.Level3 ||
                                  (!attacker.isPlayer && attacker.roleData != null && attacker.roleData.IsAnyBoss);
                if (AudioManager.Instance != null)
                {
                    if (hitSoundType != 2 && isHeavyHit) AudioManager.Instance.PlayHitHeavySound();
                    else AudioManager.Instance.PlayHitSound(hitSoundType);
                }

                battleManager.SpawnHitEffect(defender.transform, hit.Value.level);
                battleManager.SpawnDamagePopup(isPlayerTakingDamage, finalDamage.ToString(), (int)hit.Value.level >= 3 ? 2 : 1);

                if (hitSoundType != 2)
                {
                    battleManager.TriggerHitStop(isHeavyHit ? BattleManager.HitStopHeavy : BattleManager.HitStopLight);
                    CameraShake.EnsureOnMainCamera()?.ShakePixels(
                        isHeavyHit ? 0.16f : 0.10f,
                        isHeavyHit ? 2f : 1f,
                        new Vector2(1f, 0.35f));
                }

                if (skill.effects != null)
                {
                    foreach (var effect in skill.effects)
                    {
                        if (effect == null) continue;
                        battleManager.currentExecutingSkill = attackSlot;
                        effect.Execute(attacker, defender, battleManager, level);
                        effect.OnAttackHit(attacker, defender, battleManager, level, hit.Value.level);
                        battleManager.currentExecutingSkill = null;
                    }
                }

                if (defendSkill != null && defendSkill.effects != null)
                {
                    foreach (var effect in defendSkill.effects)
                        effect?.OnBeingHit(defender, attacker, battleManager, defendLevel, hit.Value.level);
                }

                if (defender.currentBasicLife <= 0) defender.PlayDieAnim();
                else if (isHeavyHit && hitSoundType != 2) defender.PlayHeavyHitAnim();
                else defender.PlayHitAnim();
            }
            else
            {
                if (defender.currentBasicLife <= 0) defender.PlayDieAnim();
                else defender.PlayHitAnim();
            }
        }
        else
        {
            ResetOrHalveConsecutiveBonus(attacker);
            if (!attacker.isPlayer)
                attacker.currentAiReactionTolerance = Mathf.Max(0f, attacker.currentAiReactionTolerance - 0.05f);

            defender.PlayMissAnim();
            battleManager.SpawnGeneralPopup(isPlayerTakingDamage, "MISS");
            battleManager.TriggerEquipEffects(defender, EquipTriggerTiming.OnEvade, null);

            SkillSlot defendSlot = battleManager.isPlayerAttacking ? battleManager.currentEnemySkill : battleManager.currentPlayerSkill;
            SkillData defendSkill = defendSlot != null ? defendSlot.skillData : null;
            int defendLevel = defendSlot != null ? defendSlot.level : 1;
            if (defendSkill != null && defendSkill.effects != null)
            {
                foreach (var effect in defendSkill.effects)
                    effect?.OnEvadeSuccess(defender, attacker, battleManager, defendLevel);
            }
        }
    }

    private IEnumerator DelayFinish(float delayTime)
    {
        yield return new WaitForSeconds(delayTime);
        if (!isFinished)
        {
            isFinished = true;
            FinishStateAndTurn();
        }
    }

    private static void ResetOrHalveConsecutiveBonus(BattleEntity attacker)
    {
        if (attacker == null) return;
        bool halve = false;
        var consecEquips = attacker.GetAllEquipEffects<ConsecutiveHitDamageEquipEffect>();
        for (int i = 0; i < consecEquips.Count; i++)
        {
            if (consecEquips[i].halveOnMiss) { halve = true; break; }
        }
        attacker.consecutiveHitDamageBonus = halve
            ? Mathf.FloorToInt(attacker.consecutiveHitDamageBonus * 0.5f)
            : 0;
    }

    private void FinishStateAndTurn()
    {
        BattleEntity attacker = battleManager.isPlayerAttacking ? battleManager.playerEntity : battleManager.enemyEntity;
        SkillSlot attackSlot = battleManager.isPlayerAttacking ? battleManager.currentPlayerSkill : battleManager.currentEnemySkill;

        if (attacker != null && attackSlot != null && attackSlot.skillData != null && attackSlot.skillData.skillType == SkillType.Attack)
        {
            // P1-Batch1：消费完本次攻击招式后清零下刀增伤与过旺快照
            attacker.tempNextAttackBonusDamage = 0;
            attacker.wasHeartFireOverloadedAtCastStart = false;
            attacker.overloadVentHealedThisCast = false;

            if (attacker.lastUsedAttackSkill == attackSlot.skillData) attacker.lastUsedAttackSkillRepeatCount++;
            else attacker.lastUsedAttackSkillRepeatCount = 0;
            attacker.lastUsedAttackSkill = attackSlot.skillData;
        }

        if (battleManager.useFusionModeV2)
        {
            if (battleManager.playerEntity.currentBasicLife <= 0 || battleManager.enemyEntity.currentBasicLife <= 0)
            {
                battleManager.ChangeState(new BattleEndState(battleManager));
                return;
            }

            bool endsTurn = attackSlot != null && attackSlot.skillData != null && attackSlot.skillData.endsPlayerTurn;
            if (endsTurn)
                battleManager.ChangeState(new EnemyActionState(battleManager));
            else
                battleManager.ChangeState(new PlayerActionState(battleManager));
            return;
        }

        battleManager.ProceedNextAttack();
    }
}
