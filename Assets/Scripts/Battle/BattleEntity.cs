using UnityEngine;
using System;
using System.Collections.Generic;

public class BattleEntity : MonoBehaviour
{
    [Header("Core Data")]
    public RoleData roleData;
    public bool isPlayer;

    [Header("Runtime Stats (Read Only)")]
    public int currentBasicLife;
    public int currentExtraLife;
    public int currentStamina;
    public int staminaMaxPenalty = 0;

    [Header("M1 双道资源态势 (心火 0~100 / 炉压 0~Max)")]
    public int heartFire = 0;
    public int furnacePressure = 0;
    public int valveLockedTurns = 0;
    public bool isHyperSenseActiveThisTurn = false;

    [Header("M1 2A 架招/截招 & Boss 蓄力与问心")]
    [HideInInspector] public SkillSlot activeDefendInterceptSlot;
    [HideInInspector] public bool isStanceInterceptReady = false;
    [HideInInspector] public int bossChargeProgress = 0;
    [HideInInspector] public bool isBossUltimateReady = false;
    [HideInInspector] public bool skipNextActionDueToChargeBreak = false;
    [HideInInspector] public bool isInquiryWeakened = false;

    [Header("M6-v1.19 跨关乱入动态缩放状态")]
    [HideInInspector] public int activeStageOrder = 1;
    [HideInInspector] public int runtimeScaledMaxLifeOverride = 0;
    [HideInInspector] public float runtimeDamageScale = 1f;

    [HideInInspector] public List<SkillSlot> runtimeSkills = new List<SkillSlot>();
    [HideInInspector] public float[] runtimeSubSkillProbabilities = new float[4];
    [HideInInspector] public Dictionary<SkillSlot, int[]> runtimeSkillWeights = new Dictionary<SkillSlot, int[]>();
    [HideInInspector] public Dictionary<SkillSlot, int> skillConsecutiveUses = new Dictionary<SkillSlot, int>();
    [HideInInspector] public Dictionary<SkillSlot, NPCActionConfig> runtimeNpcActionMap = new Dictionary<SkillSlot, NPCActionConfig>();

    [HideInInspector] public SkillData lastUsedAttackSkill;
    [HideInInspector] public int lastUsedAttackSkillRepeatCount = 0; // BS-03A 秦老将「残年记忆」
    [HideInInspector] public SkillSlot lockedNextTurnSkill;
    [HideInInspector] public float currentAiReactionTolerance;
    [HideInInspector] public int consecutiveHitDamageBonus = 0;

    [Header("Turn Temporary Data")]
    public float tempDamageReduction = 0;
    public float tempHitWidthModifier = 0;
    public bool isImmuneToSubSkills = false;
    public bool hasTakenDamageThisBattle = false;
    public bool isDamageImmuneThisTurn = false;
    [HideInInspector] public bool hasUsedAttackSkillInThisBattle = false;
    [HideInInspector] public int battleArmorRepairedTotal = 0; // P0-3(d): 单场累计修甲量追踪（封顶 60% MaxArmor）

    [Header("P1-Batch1 体力方案 C 与新词条运行期状态")]
    [HideInInspector] public int pendingNextTurnBonusStamina = 0;
    [HideInInspector] public int tempNextAttackBonusDamage = 0;
    [HideInInspector] public bool wasHeartFireOverloadedAtCastStart = false;
    [HideInInspector] public bool overloadVentHealedThisCast = false;
    [HideInInspector] public bool bloodTemperActiveThisTurn = false;
    [HideInInspector] public SectionLevel bloodTemperSectionLevel = SectionLevel.Level4;
    [HideInInspector] public float bloodTemperSectionWidth = 6f;

    private readonly HashSet<GlobalBattleRules.ApplyStatusOnLowHealthEquipEffect> triggeredLowHealthEffects =
        new HashSet<GlobalBattleRules.ApplyStatusOnLowHealthEquipEffect>();
    private readonly HashSet<GlobalBattleRules.EmergencyHealAndCleanseEquipEffect> triggeredEmergencyHealEffects =
        new HashSet<GlobalBattleRules.EmergencyHealAndCleanseEquipEffect>();
    private readonly Dictionary<GlobalBattleRules.EquipEffect, int> equipEffectBattleUses =
        new Dictionary<GlobalBattleRules.EquipEffect, int>();
    private readonly List<SkillData> clonedRuntimeSkillAssets = new List<SkillData>();
    private readonly Dictionary<AttributeType, int> tempBattleAttributeMods = new Dictionary<AttributeType, int>();

    public bool TryConsumeEquipBattleUse(GlobalBattleRules.EquipEffect eff, int maxUsesPerBattle)
    {
        if (eff == null) return false;
        if (maxUsesPerBattle <= 0) return true;
        equipEffectBattleUses.TryGetValue(eff, out int used);
        if (used >= maxUsesPerBattle) return false;
        equipEffectBattleUses[eff] = used + 1;
        return true;
    }

    [Header("Status System")]
    public Dictionary<StatusType, int> activeStatuses = new Dictionary<StatusType, int>();

    [Header("Component References")]
    public Animator animator;

    private BattleManager cachedBattleManager;

    public Action OnAnimHitPoint;
    public Action OnHpChanged;
    public Action OnStaminaChanged;
    public Action OnStatusChanged;
    public Action OnDualPathChanged;
    public Action<bool> OnDualPathVisualChanged;
    public Action<int, bool> OnBossChargeChanged;
    public Action OnArmorBroken;
    public Action OnDeath;

    public bool IsValveLocked => valveLockedTurns > 0 || activeStatuses.ContainsKey(StatusType.ValveLocked);

    // ==========================================
    // Lifecycle & Context Injection
    // ==========================================

    public void SetBattleManager(BattleManager manager)
    {
        cachedBattleManager = manager;
    }

    private BattleManager GetBattleManager()
    {
        if (cachedBattleManager == null) cachedBattleManager = FindObjectOfType<BattleManager>();
        return cachedBattleManager;
    }

    private void OnDestroy()
    {
        CleanupClonedRuntimeSkills();
    }

    private void CleanupClonedRuntimeSkills()
    {
        for (int i = 0; i < clonedRuntimeSkillAssets.Count; i++)
        {
            if (clonedRuntimeSkillAssets[i] != null)
            {
                Destroy(clonedRuntimeSkillAssets[i]);
            }
        }
        clonedRuntimeSkillAssets.Clear();
    }

    // ==========================================
    // Initialization (单次干净初始化，解决重复 Init 与克隆泄漏)
    // ==========================================

    public void Initialize(RoleData data, bool playerFlag)
    {
        CleanupClonedRuntimeSkills();

        roleData = data;
        isPlayer = playerFlag;
        staminaMaxPenalty = 0;
        hasTakenDamageThisBattle = false;
        isDamageImmuneThisTurn = false;
        hasUsedAttackSkillInThisBattle = false;
        battleArmorRepairedTotal = 0;
        pendingNextTurnBonusStamina = 0;
        tempNextAttackBonusDamage = 0;
        wasHeartFireOverloadedAtCastStart = false;
        overloadVentHealedThisCast = false;
        bloodTemperActiveThisTurn = false;
        bloodTemperSectionLevel = SectionLevel.Level4;
        bloodTemperSectionWidth = 6f;
        triggeredLowHealthEffects.Clear();
        triggeredEmergencyHealEffects.Clear();
        equipEffectBattleUses.Clear();
        tempBattleAttributeMods.Clear();
        consecutiveHitDamageBonus = 0;

        // 重置 M1 双道与 2A 状态
        heartFire = 0;
        furnacePressure = 0;
        valveLockedTurns = 0;
        isHyperSenseActiveThisTurn = false;
        bloodTemperActiveThisTurn = false;
        activeDefendInterceptSlot = null;
        isStanceInterceptReady = false;
        bossChargeProgress = 0;
        isBossUltimateReady = false;
        skipNextActionDueToChargeBreak = false;
        isInquiryWeakened = false;
        activeStageOrder = 1;
        runtimeScaledMaxLifeOverride = 0;
        runtimeDamageScale = 1f;
        lastUsedAttackSkill = null;
        lastUsedAttackSkillRepeatCount = 0;

        if (animator != null && roleData != null && roleData.animatorController != null)
        {
            animator.runtimeAnimatorController = roleData.animatorController;
        }
        else if (roleData != null && roleData.roleModel != null)
        {
            // M-04: M1 静帧占位模式（无 AnimatorController）时自动将 roleData.roleModel 同步到 Role 节点 SpriteRenderer
            Transform roleVisual = transform.Find("Role");
            SpriteRenderer sr = roleVisual != null
                ? roleVisual.GetComponent<SpriteRenderer>()
                : GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null) sr.sprite = roleData.roleModel;
        }

        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            var profile = GameManager.Instance.playerProfile;
            currentBasicLife = Mathf.Clamp(profile.currentHp, 1, GetFinalMaxLife());
            var initCfg = CombatMath.ActiveConfig;
            if (initCfg != null && initCfg.useFixedTurnResetStamina)
            {
                currentStamina = Mathf.Clamp(initCfg.fixedTurnResetBaseStamina, 1, Mathf.Max(1, initCfg.fixedTurnResetMaxOverflowStamina));
            }
            else
            {
                currentStamina = Mathf.Clamp(profile.currentStamina, 0, GetFinalMaxStamina());
            }
            currentExtraLife = profile.currentExtraLife;

            int maxDurability = GetArmorMaxDurability();
            if (currentExtraLife > maxDurability) currentExtraLife = maxDurability;
        }
        else if (roleData != null)
        {
            currentBasicLife = GetFinalMaxLife();
            currentStamina = GetFinalMaxStamina();
            currentExtraLife = GetArmorMaxDurability();
        }

        currentAiReactionTolerance = (roleData != null) ? roleData.aiReactionTolerance : 0.2f;

        runtimeSkills.Clear();
        runtimeSkillWeights.Clear();
        skillConsecutiveUses.Clear();
        runtimeNpcActionMap.Clear();
        activeStatuses.Clear();
        lockedNextTurnSkill = null;
        ResetTurnData();

        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            PlayerProfile profile = GameManager.Instance.playerProfile;
            bool hasUpgrade = profile.HasSkillUpgradeEffect();

            Action<List<SkillSlot>> addSlotsToRuntime = (sourceList) =>
            {
                if (sourceList == null) return;
                foreach (var slot in sourceList)
                {
                    if (slot == null || slot.skillData == null) continue;
                    SkillData inst = Instantiate(slot.skillData);
                    clonedRuntimeSkillAssets.Add(inst);

                    SkillSlot runtimeSlot = new SkillSlot
                    {
                        skillData = inst,
                        level = slot.level,
                        quantity = slot.quantity,
                        sourceSlot = slot
                    };

                    if (hasUpgrade && inst.skillType != SkillType.Item)
                    {
                        runtimeSlot.level = Mathf.Min(runtimeSlot.level + 1, 3);
                        if (inst.staminaCosts != null)
                        {
                            for (int i = 0; i < inst.staminaCosts.Length; i++)
                                inst.staminaCosts[i] = Mathf.Max(0, inst.staminaCosts[i] - 1);
                        }
                    }

                    runtimeSkills.Add(runtimeSlot);
                }
            };

            // 优先支持 B-UI-1 扁平招式栏，同时兼容旧分类招式列表
            if (profile.flatDeckSkills != null && profile.flatDeckSkills.Count > 0)
            {
                addSlotsToRuntime(profile.flatDeckSkills);
                addSlotsToRuntime(profile.equippedItems);
            }
            else
            {
                addSlotsToRuntime(profile.equippedAttackSkills);
                addSlotsToRuntime(profile.equippedDefendSkills);
                addSlotsToRuntime(profile.equippedSpecialSkills);
                addSlotsToRuntime(profile.equippedItems);
            }
        }
        else if (roleData != null)
        {
            if (roleData.subSkillProbabilities != null && roleData.subSkillProbabilities.Length == 4)
            {
                float lastProb = 0f;
                for (int i = 0; i < 4; i++)
                {
                    if (roleData.subSkillProbabilities[i] != -1f) lastProb = roleData.subSkillProbabilities[i];
                    runtimeSubSkillProbabilities[i] = lastProb;
                }
            }

            if (roleData.npcSkills != null)
            {
                foreach (var config in roleData.npcSkills)
                {
                    if (config == null || config.skillSlot == null || config.skillSlot.skillData == null) continue;

                    SkillData inst = Instantiate(config.skillSlot.skillData);
                    clonedRuntimeSkillAssets.Add(inst);

                    SkillSlot runtimeSlot = new SkillSlot
                    {
                        skillData = inst,
                        level = config.skillSlot.level,
                        quantity = config.skillSlot.quantity
                    };
                    runtimeSkills.Add(runtimeSlot);
                    runtimeNpcActionMap[runtimeSlot] = config;

                    int[] parsedWeights = new int[4];
                    int lastWeight = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        int configWeight = (config.phaseWeights != null && config.phaseWeights.Length > i) ? config.phaseWeights[i] : -1;
                        if (configWeight != -1) lastWeight = configWeight;
                        parsedWeights[i] = lastWeight;
                    }
                    runtimeSkillWeights[runtimeSlot] = parsedWeights;
                }
            }
        }

        OnHpChanged?.Invoke();
        OnStaminaChanged?.Invoke();
        OnDualPathChanged?.Invoke();
        OnDualPathVisualChanged?.Invoke(ShouldDisplaySteamArmDiff());
        CheckLowHealthEquipEffects();
    }

    // ==========================================
    // M1 问心削弱与护臂差分判定
    // ==========================================

    public void ApplyInquiryWeakening()
    {
        if (isPlayer || roleData == null || !roleData.hasInquiry) return;
        isInquiryWeakened = true;

        if (roleData.inquiryWeakenedArmorPct > 0f && currentExtraLife > 0)
        {
            int reduce = Mathf.RoundToInt(currentExtraLife * roleData.inquiryWeakenedArmorPct);
            currentExtraLife = Mathf.Max(0, currentExtraLife - reduce);
            OnHpChanged?.Invoke();
        }

        AddStatus(StatusType.ExposedFlaw, 99, null, true);
        Debug.Log($"<color=#F2C14E>[问心削弱] {roleData.roleName} 执念动摇！护甲降至 {currentExtraLife}，截招破绽放宽 +{roleData.inquiryInterceptBonusWidth}</color>");
    }

    /// <summary>
    /// M6-v1.19 跨关乱入「哈得三友」按当前关序（1/2/3）动态缩放血量、护甲与输出倍率。
    /// </summary>
    public void ApplyStageOrderDynamicScaling(int stageOrder)
    {
        activeStageOrder = Mathf.Clamp(stageOrder, 1, 4);
        if (isPlayer || roleData == null || !roleData.isCrossStageGuestBoss)
        {
            runtimeScaledMaxLifeOverride = 0;
            runtimeDamageScale = 1f;
            return;
        }

        var cfg = CombatMath.ActiveConfig;
        float hpScale = cfg.GetGuestBossHpScale(activeStageOrder);
        float armorScale = cfg.GetGuestBossArmorScale(activeStageOrder);
        runtimeDamageScale = cfg.GetGuestBossDamageScale(activeStageOrder);

        int baseMaxHp = CombatMath.CalculateRoleMaxLife(roleData);
        runtimeScaledMaxLifeOverride = Mathf.Max(1, Mathf.RoundToInt(baseMaxHp * hpScale));
        currentBasicLife = runtimeScaledMaxLifeOverride;

        int baseArmor = GetArmorMaxDurability();
        currentExtraLife = Mathf.RoundToInt(baseArmor * armorScale);

        OnHpChanged?.Invoke();
        Debug.Log($"<color=#F2C14E>[哈得三友动态缩放] {roleData.roleName} 乱入第 {activeStageOrder} 关：HP={currentBasicLife} (×{hpScale:F2})，护甲={currentExtraLife} (×{armorScale:F2})，伤害倍率=×{runtimeDamageScale:F2}</color>");
    }

    /// <summary>
    /// P1-Batch3 #19：步 3 进阶恶战（EliteCombat）运行态缩放（必须在 ApplyStageOrderDynamicScaling 之后调用）。
    /// 仅对非玩家、非 Boss、非哈得三友生效。
    /// </summary>
    public void ApplyEliteCombatScaling()
    {
        if (isPlayer || roleData == null || roleData.IsAnyBoss || roleData.isCrossStageGuestBoss)
            return;

        var cfg = CombatMath.ActiveConfig;
        float hpScale = cfg.eliteCombatHpScale > 0f ? cfg.eliteCombatHpScale : 1f;
        float armorScale = cfg.eliteCombatArmorScale > 0f ? cfg.eliteCombatArmorScale : 1f;
        runtimeDamageScale = cfg.eliteCombatDamageScale > 0f ? cfg.eliteCombatDamageScale : 1f;

        int baseMaxHp = CombatMath.CalculateRoleMaxLife(roleData);
        runtimeScaledMaxLifeOverride = Mathf.Max(1, Mathf.RoundToInt(baseMaxHp * hpScale));
        currentBasicLife = runtimeScaledMaxLifeOverride;

        int baseArmor = GetArmorMaxDurability();
        currentExtraLife = Mathf.RoundToInt(baseArmor * armorScale);

        OnHpChanged?.Invoke();
        Debug.Log($"<color=#F2C14E>[进阶恶战缩放] {roleData.roleName} 步 3 强化：HP={currentBasicLife} (×{hpScale:F2})，护甲={currentExtraLife} (×{armorScale:F2})，伤害倍率=×{runtimeDamageScale:F2}</color>");
    }

    /// <summary>
    /// 方案 3A / L2-4：只要主角本局装配 >= 1 个蒸汽/混修招式或气阀组件，自动显形 MC-01_arm_diff 护臂。
    /// </summary>
    public bool ShouldDisplaySteamArmDiff()
    {
        if (!isPlayer) return false;

        if (GetEquippedValve() != null) return true;

        var staticEquips = GetAllStaticEquips();
        for (int i = 0; i < staticEquips.Count; i++)
        {
            if (staticEquips[i] != null && staticEquips[i].TriggersSteamArmDiff())
                return true;
        }

        for (int i = 0; i < runtimeSkills.Count; i++)
        {
            var slot = runtimeSkills[i];
            if (slot != null && slot.skillData != null && slot.skillData.TriggersSteamArmDiff())
                return true;
        }

        return false;
    }

    // ==========================================
    // M1 双道资源核心逻辑（心火 / 炉压 / 以气烧汽）
    // ==========================================

    public int GetMaxHeartFire() => CombatMath.ActiveConfig.heartFireMax;

    public int GetMaxFurnacePressure()
    {
        int maxP = CombatMath.ActiveConfig.furnacePressureMax;
        var valve = GetEquippedValve();
        if (valve != null) maxP += valve.maxFurnacePressureBonus;
        return Mathf.Max(50, maxP);
    }

    public bool IsHeartFireBlazing() => heartFire >= CombatMath.ActiveConfig.heartFireBlazingThreshold;
    public bool IsHeartFireOverloaded() => heartFire >= CombatMath.ActiveConfig.heartFireOverloadThreshold;
    public bool IsFurnaceFullPressure() => furnacePressure >= CombatMath.ActiveConfig.furnaceFullThreshold && !IsValveLocked;
    public bool IsBlazeSteamActive() =>
        isPlayer &&
        heartFire >= CombatMath.ActiveConfig.blazeSteamMinHeartFire &&
        furnacePressure >= CombatMath.ActiveConfig.blazeSteamMinPressure &&
        !IsValveLocked;

    public void ModifyHeartFire(int delta, BattleManager manager = null)
    {
        if (!isPlayer || delta == 0) return;
        bool wasBlazing = IsHeartFireBlazing();
        bool wasOverloaded = IsHeartFireOverloaded();
        bool wasBlazeSteam = IsBlazeSteamActive();

        heartFire = Mathf.Clamp(heartFire + delta, 0, GetMaxHeartFire());
        SyncDualPathStatuses(wasOverloaded, wasBlazeSteam, manager);

        if (!wasBlazing && IsHeartFireBlazing() && !IsHeartFireOverloaded())
        {
            manager?.battleHUDV2?.TriggerDualPathAlert(DualPathAlertKind.HeartFireBlazing);
        }

        OnDualPathChanged?.Invoke();
    }

    public void ModifyFurnacePressure(int delta, BattleManager manager = null)
    {
        if (!isPlayer || delta == 0) return;
        if (delta > 0 && IsValveLocked)
        {
            manager?.SpawnGeneralPopup(true, "<color=#EAE6DC>排汽锁闭·无法增压</color>");
            return;
        }

        var cfg = CombatMath.ActiveConfig;
        bool wasOverloaded = IsHeartFireOverloaded();
        bool wasBlazeSteam = IsBlazeSteamActive();
        int maxP = GetMaxFurnacePressure();

        furnacePressure = Mathf.Clamp(furnacePressure + delta, 0, maxP);

        // 过热触发判定（>= overheatThreshold 或触顶 maxP）
        if (furnacePressure >= cfg.furnaceOverheatThreshold && furnacePressure >= maxP)
        {
            TriggerFurnaceOverheat(manager);
        }

        SyncDualPathStatuses(wasOverloaded, wasBlazeSteam, manager);
        OnDualPathChanged?.Invoke();
    }

    private void TriggerFurnaceOverheat(BattleManager manager)
    {
        var cfg = CombatMath.ActiveConfig;
        bool hasBomb = HasEquipEffect<GlobalBattleRules.OverheatBombEnemyEquipEffect>(out _);

        if (hasBomb)
        {
            Debug.Log($"<color=#F2C14E>[爆炉铜胆·过热炸敌炉] 免疫自身烫伤，炉压回落至 {cfg.furnaceOverheatResetValue} 并轰爆敌方！</color>");
            manager?.SpawnGeneralPopup(true, "<color=#F2C14E>爆炉轰敌! 免疫烫伤</color>");
        }
        else
        {
            int scaldDmg = cfg.furnaceOverheatScaldDmg;
            Debug.Log($"<color=#D93829>[蒸汽过热] 炉压触顶！烫伤自身基础 HP -{scaldDmg}，气阀强制排汽锁闭 {cfg.furnaceOverheatLockTurns} 回合！</color>");
            TakeDamage(scaldDmg, ignoreShield: true, ignoreClone: true);
            manager?.SpawnGeneralPopup(true, $"<color=#D93829>炉压过热! 烫伤 -{scaldDmg}</color>");
        }

        furnacePressure = Mathf.Clamp(cfg.furnaceOverheatResetValue, 0, GetMaxFurnacePressure());
        valveLockedTurns = Mathf.Max(valveLockedTurns, cfg.furnaceOverheatLockTurns);
        AddStatus(StatusType.ValveLocked, cfg.furnaceOverheatLockTurns, this, true);
        AddStatus(StatusType.Overheated, cfg.furnaceOverheatLockTurns, this, true);

        manager?.TriggerEquipEffects(this, GlobalBattleRules.EquipTriggerTiming.OnOverheat, null);
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySteamVentSound();
        manager?.battleHUDV2?.TriggerDualPathAlert(DualPathAlertKind.FurnaceOverheat);
        if (manager != null && manager.playerVisualController != null)
            manager.playerVisualController.PlaySteamVentBurst();
    }

    /// <summary>
    /// 施放招式时执行双道资源变动与【以气引炉】【泄汽平心】【炽汽共鸣】混修联动。
    /// P0-3(e): 「以气引炉」被动转化炉压封顶在 min(GetMaxFurnacePressure() - 5, 95)，
    /// 不因被动转化误爆 100 过热锁闭，仅主动增压招式可触发过热。
    /// </summary>
    public void ProcessDualPathOnSkillCast(SkillSlot slot, BattleManager manager)
    {
        if (!isPlayer || slot == null || slot.skillData == null) return;
        var skill = slot.skillData;
        var cfg = CombatMath.ActiveConfig;

        // P1-Batch1：必须在扣减心火之前捕获施放瞬间是否处于【心火过旺】，供 OverloadVentBonusEffect 读取
        wasHeartFireOverloadedAtCastStart = IsHeartFireOverloaded();
        overloadVentHealedThisCast = false;

        int hfDelta = skill.GetHeartFireDelta(slot.level);
        int fpDelta = skill.GetFurnacePressureDelta(slot.level);

        // 1. 【以气引炉】：心火 >= 炽盛阈值时施放非排汽蒸汽招式，消耗心火免除黑炭消耗并准备被动转化炉压
        // M-03: 排汽技（isSteamVentSkill == true）严禁触发【以气引炉】，避免散热时反手倒扣心火并增压
        int passiveQiPressureGain = 0;
        if (skill.skillPath == SkillPath.Steam && !skill.isSteamVentSkill && heartFire >= cfg.qiToFurnaceMinHeartFire && !IsValveLocked)
        {
            passiveQiPressureGain = cfg.qiToFurnacePressureGain;
            var valve = GetEquippedValve();
            if (valve != null) passiveQiPressureGain += valve.qiToFurnaceBonus;

            ModifyHeartFire(-cfg.qiToFurnaceHeartFireCost, manager);
            manager?.SpawnGeneralPopup(true, $"<color=#F2C14E>以气引炉! 炉压+{passiveQiPressureGain}</color>");
            Debug.Log($"<color=#F2C14E>[混修联动·以气引炉] 消耗心火 {cfg.qiToFurnaceHeartFireCost}，被动转化炉压 +{passiveQiPressureGain}（封顶 min(maxP-5, 95)），免除黑炭消耗！</color>");
        }
        else if (skill.coalBoostCost > 0 && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            if (GameManager.Instance.playerProfile.ConsumeGold(skill.coalBoostCost))
            {
                manager?.SpawnGeneralPopup(true, $"<color=#E88B2E>加炭增压 -{skill.coalBoostCost}炭</color>");
            }
        }

        // 2. 常规招式心火与主动增压变化（仅主动增压可触顶 100 过热）
        if (hfDelta != 0) ModifyHeartFire(hfDelta, manager);
        if (fpDelta > 0) ModifyFurnacePressure(fpDelta, manager);

        // 3. 【以气引炉】被动转化炉压：封顶在 min(GetMaxFurnacePressure() - 5, 95)，绝不触发过热
        if (passiveQiPressureGain > 0 && !IsValveLocked)
        {
            ApplyPassiveFurnacePressureGain(passiveQiPressureGain, manager);
        }

        // 4. 排汽/耗压类招式（fpDelta < 0）与【泄汽平心】
        if (fpDelta < 0) ModifyFurnacePressure(fpDelta, manager);
        if (skill.isSteamVentSkill && heartFire > 0)
        {
            ModifyHeartFire(-cfg.ventSteamHeartFireReduce, manager);
            manager?.SpawnGeneralPopup(true, "<color=#EAE6DC>泄汽平心</color>");
        }

        // P2-C-Polish2 (2A)：非攻击类显式排汽/耗压重招直接在此播长喷汽音（攻击类在 DamageSettleState 挥刀处播放，同帧自动去重）
        if (skill.skillType != SkillType.Attack &&
            (skill.isSteamVentSkill || skill.consumesBlazeSteam || fpDelta < 0))
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySteamVentSound();
        }
    }

    private void ApplyPassiveFurnacePressureGain(int gain, BattleManager manager)
    {
        if (!isPlayer || gain <= 0 || IsValveLocked) return;

        bool wasOverloaded = IsHeartFireOverloaded();
        bool wasBlazeSteam = IsBlazeSteamActive();
        int passiveCap = Mathf.Min(GetMaxFurnacePressure() - 5, 95);

        if (furnacePressure < passiveCap)
        {
            furnacePressure = Mathf.Min(furnacePressure + gain, passiveCap);
        }

        SyncDualPathStatuses(wasOverloaded, wasBlazeSteam, manager);
        OnDualPathChanged?.Invoke();
    }

    /// <summary>
    /// 4A 战斗内应急饮用净水（不耗体力，不结束回合）：微回 HP + 压降心火 + 冷却炉压 + 解除过热锁闭。
    /// </summary>
    public bool UseEmergencyCleanWater(BattleManager manager)
    {
        if (!isPlayer || GameManager.Instance == null || GameManager.Instance.playerProfile == null) return false;
        var profile = GameManager.Instance.playerProfile;
        if (!profile.ConsumeCleanWater(1)) return false;

        var cfg = CombatMath.ActiveConfig;
        int extraHeal = GameManager.Instance.GetHubBonusWaterHeal();
        int healAmt = cfg.waterBattleHealHp + extraHeal;

        int oldHp = currentBasicLife;
        currentBasicLife = Mathf.Min(GetFinalMaxLife(), currentBasicLife + healAmt);
        int gained = currentBasicLife - oldHp;

        valveLockedTurns = 0;
        RemoveStatus(StatusType.Overheated, false);
        RemoveStatus(StatusType.ValveLocked, false);

        ModifyHeartFire(-cfg.waterBattleHeartFireReduce, manager);
        ModifyFurnacePressure(-cfg.waterBattlePressureReduce, manager);

        OnHpChanged?.Invoke();
        if (AudioManager.Instance != null) AudioManager.Instance.PlayWaterDrinkSound();
        manager?.SpawnRecoverPopup(true, $"<color=#EAE6DC>饮净水 +{gained}HP · 降火冷却</color>", true);
        manager?.TriggerEquipEffects(this, GlobalBattleRules.EquipTriggerTiming.OnWaterUsed, null);
        Debug.Log($"<color=#EAE6DC>[应急净水] 消耗 1 净水：HP +{gained}，心火 -{cfg.waterBattleHeartFireReduce}，炉压 -{cfg.waterBattlePressureReduce}</color>");
        return true;
    }

    private void SyncDualPathStatuses(bool wasOverloaded, bool wasBlazeSteam, BattleManager manager)
    {
        bool nowOverloaded = IsHeartFireOverloaded();
        bool nowBlazeSteam = IsBlazeSteamActive();

        if (nowOverloaded)
        {
            activeStatuses[StatusType.HeartFireOverload] = 99;
            if (!wasOverloaded)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayHeartFireIgniteSound();
                manager?.SpawnGeneralPopup(true, "<color=#D93829>[心火过旺]</color>");
                manager?.TriggerEquipEffects(this, GlobalBattleRules.EquipTriggerTiming.OnHeartFireOverload, null);
                manager?.battleHUDV2?.TriggerDualPathAlert(DualPathAlertKind.HeartFireOverload);
            }
        }
        else if (activeStatuses.ContainsKey(StatusType.HeartFireOverload))
        {
            activeStatuses.Remove(StatusType.HeartFireOverload);
        }

        if (nowBlazeSteam)
        {
            activeStatuses[StatusType.BlazeSteam] = 99;
            if (!wasBlazeSteam)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayHeartFireIgniteSound();
                manager?.SpawnGeneralPopup(true, "<color=#F2C14E>[炽汽共鸣!]</color>");
                manager?.TriggerEquipEffects(this, GlobalBattleRules.EquipTriggerTiming.OnBlazeSteam, null);
                manager?.battleHUDV2?.TriggerDualPathAlert(DualPathAlertKind.BlazeSteam);
            }
        }
        else if (activeStatuses.ContainsKey(StatusType.BlazeSteam))
        {
            activeStatuses.Remove(StatusType.BlazeSteam);
        }

        OnStatusChanged?.Invoke();
    }

    /// <summary>
    /// 回合末双道反噬结算（心火过旺灼心自伤、排汽锁闭递减）。
    /// </summary>
    public void EvaluateDualPathTurnEnd(BattleManager manager)
    {
        if (!isPlayer) return;
        var cfg = CombatMath.ActiveConfig;

        if (IsHeartFireOverloaded() && cfg.heartFireOverloadSelfHpDmg > 0)
        {
            TakeDamage(cfg.heartFireOverloadSelfHpDmg, ignoreShield: true, ignoreClone: true);
            manager?.SpawnGeneralPopup(true, $"<color=#D93829>心火反噬 -{cfg.heartFireOverloadSelfHpDmg}</color>");
        }

        if (valveLockedTurns > 0)
        {
            valveLockedTurns--;
            if (valveLockedTurns <= 0)
            {
                RemoveStatus(StatusType.ValveLocked, false);
                RemoveStatus(StatusType.Overheated, false);
            }
        }

        OnDualPathChanged?.Invoke();
    }

    // ==========================================
    // Public Data Getters (静态四维不因护甲破损突变，符合 GDD 3.5)
    // ==========================================

    public void AddTempAttributeBonus(AttributeType attr, int delta)
    {
        if (tempBattleAttributeMods.ContainsKey(attr)) tempBattleAttributeMods[attr] += delta;
        else tempBattleAttributeMods[attr] = delta;
    }

    private int GetTempAttributeBonus(AttributeType attr)
    {
        return tempBattleAttributeMods.TryGetValue(attr, out int val) ? val : 0;
    }

    public EquipmentData GetEquippedWeapon()
    {
        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
            return GameManager.Instance.playerProfile.equippedWeapon;
        return roleData != null ? roleData.equippedWeapon : null;
    }

    public EquipmentData GetEquippedArmor()
    {
        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
            return GameManager.Instance.playerProfile.equippedArmor;
        return roleData != null ? roleData.equippedArmor : null;
    }

    public EquipmentData GetEquippedValve()
    {
        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
            return GameManager.Instance.playerProfile.equippedValve;
        return roleData != null ? roleData.equippedValve : null;
    }

    public int GetArmorMaxDurability()
    {
        var armor = GetEquippedArmor();
        int dur = armor != null ? armor.durability : 0;
        if (isPlayer && GameManager.Instance != null && dur > 0)
        {
            dur += GameManager.Instance.GetHubBonusInitArmorDurability();
        }
        return dur;
    }

    public int GetFinalStrength()
    {
        int finalStr = isPlayer && GameManager.Instance != null
            ? GameManager.Instance.playerProfile.GetFinalStrength()
            : CombatMath.CalculateRoleFinalStrength(roleData);
        finalStr += GetTempAttributeBonus(AttributeType.Strength);
        if (activeStatuses.ContainsKey(StatusType.Overdrawn)) finalStr += 4;
        if (activeStatuses.ContainsKey(StatusType.Overclock)) finalStr = Mathf.FloorToInt(finalStr * 1.5f);
        return Mathf.Max(0, finalStr);
    }

    public int GetFinalVitality()
    {
        int finalVit = isPlayer && GameManager.Instance != null
            ? GameManager.Instance.playerProfile.GetFinalVitality()
            : CombatMath.CalculateRoleFinalVitality(roleData);
        finalVit += GetTempAttributeBonus(AttributeType.Vitality);
        if (activeStatuses.ContainsKey(StatusType.Overclock)) finalVit = Mathf.FloorToInt(finalVit * 1.5f);
        return Mathf.Max(0, finalVit);
    }

    public int GetFinalEndurance()
    {
        int finalEnd = isPlayer && GameManager.Instance != null
            ? GameManager.Instance.playerProfile.GetFinalEndurance()
            : CombatMath.CalculateRoleFinalEndurance(roleData);
        finalEnd += GetTempAttributeBonus(AttributeType.Endurance);
        if (activeStatuses.ContainsKey(StatusType.Overclock)) finalEnd = Mathf.FloorToInt(finalEnd * 1.5f);
        return Mathf.Max(0, finalEnd);
    }

    public int GetFinalMentality()
    {
        int finalMen = isPlayer && GameManager.Instance != null
            ? GameManager.Instance.playerProfile.GetFinalMentality()
            : CombatMath.CalculateRoleFinalMentality(roleData);
        finalMen += GetTempAttributeBonus(AttributeType.Mentality);
        if (activeStatuses.ContainsKey(StatusType.Overdrawn)) finalMen += 4;
        if (activeStatuses.ContainsKey(StatusType.Overclock)) finalMen = Mathf.FloorToInt(finalMen * 1.5f);
        return Mathf.Max(0, finalMen);
    }

    /// <summary>
    /// 全部穿戴装备（含破损护甲，仅用于静态属性与护臂判定）。
    /// </summary>
    public List<EquipmentData> GetAllStaticEquips()
    {
        var all = new List<EquipmentData>();
        if (GetEquippedWeapon() != null) all.Add(GetEquippedWeapon());
        if (GetEquippedArmor() != null) all.Add(GetEquippedArmor());
        if (GetEquippedValve() != null) all.Add(GetEquippedValve());

        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile?.equippedAccessories != null)
            all.AddRange(GameManager.Instance.playerProfile.equippedAccessories);
        else if (roleData != null && roleData.equippedAccessories != null)
            all.AddRange(roleData.equippedAccessories);

        return all;
    }

    /// <summary>
    /// 当前生效词条的装备列表（护甲归零破损后失去护甲专属动态词条，符合 GDD 3.5）。
    /// </summary>
    public List<EquipmentData> GetAllActiveEquips()
    {
        var allEquips = new List<EquipmentData>();
        if (GetEquippedWeapon() != null) allEquips.Add(GetEquippedWeapon());
        if (GetEquippedArmor() != null && currentExtraLife > 0) allEquips.Add(GetEquippedArmor());
        if (GetEquippedValve() != null) allEquips.Add(GetEquippedValve());

        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile?.equippedAccessories != null)
            allEquips.AddRange(GameManager.Instance.playerProfile.equippedAccessories);
        else if (roleData != null && roleData.equippedAccessories != null)
            allEquips.AddRange(roleData.equippedAccessories);

        return allEquips;
    }

    public bool HasEquipEffect<T>(out T foundEffect) where T : GlobalBattleRules.EquipEffect
    {
        foundEffect = null;
        var equips = GetAllActiveEquips();
        foreach (var eq in equips)
        {
            if (eq == null || eq.equipEffects == null) continue;
            foreach (var effect in eq.equipEffects)
            {
                if (effect is T typedEffect)
                {
                    foundEffect = typedEffect;
                    return true;
                }
            }
        }
        return false;
    }

    public List<T> GetAllEquipEffects<T>() where T : GlobalBattleRules.EquipEffect
    {
        List<T> list = new List<T>();
        var equips = GetAllActiveEquips();
        foreach (var eq in equips)
        {
            if (eq == null || eq.equipEffects == null) continue;
            foreach (var effect in eq.equipEffects)
            {
                if (effect is T typedEffect) list.Add(typedEffect);
            }
        }
        return list;
    }

    public int GetFinalHyperSenseLimit()
    {
        var cfg = CombatMath.ActiveConfig;
        int mental = GetFinalMentality();
        int div = Mathf.Max(1, cfg.hyperSenseMentalityDivisor);
        int baseLimit = cfg.hyperSenseBaseLimit + mental / div;
        int extra = 0;

        if (isPlayer && GameManager.Instance != null)
            extra += GameManager.Instance.GetHubBonusHyperSense();

        var list = GetAllEquipEffects<GlobalBattleRules.HyperSenseLimitEquipEffect>();
        foreach (var effect in list) extra += effect.extraLimit;

        return Mathf.Max(1, baseLimit + extra);
    }

    public BattleEntity GetOpponent()
    {
        BattleManager bm = GetBattleManager();
        if (bm == null) return null;
        return bm.playerEntity == this ? bm.enemyEntity : bm.playerEntity;
    }

    public int GetFinalMaxLife()
    {
        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
            return GameManager.Instance.playerProfile.GetFinalMaxLife();
        if (runtimeScaledMaxLifeOverride > 0)
            return runtimeScaledMaxLifeOverride;
        return CombatMath.CalculateRoleMaxLife(roleData);
    }

    public int GetFinalMaxStamina()
    {
        var cfg = CombatMath.ActiveConfig;
        int baseMax;
        if (isPlayer && cfg != null && cfg.useFixedTurnResetStamina)
        {
            baseMax = Mathf.Max(1, cfg.fixedTurnResetMaxOverflowStamina);
        }
        else
        {
            baseMax = isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null
                ? GameManager.Instance.playerProfile.GetFinalMaxStamina()
                : CombatMath.CalculateRoleMaxStamina(roleData);
        }

        if (activeStatuses.ContainsKey(StatusType.Exhausted)) return 1;
        return Mathf.Max(1, baseMax - staminaMaxPenalty);
    }

    public int GetHpRecoverPerTurn()
    {
        int div = Mathf.Max(1, CombatMath.ActiveConfig.vitalityPerHpRecover);
        return GetFinalVitality() / div;
    }

    public float GetFinalActionTime(float baseTime)
    {
        // 5A 规则：常规进攻无限时；仅身中【急躁】且未开启剑心洞察时启用急躁限时
        if (isHyperSenseActiveThisTurn) return 0f;
        if (activeStatuses.ContainsKey(StatusType.Impatient))
        {
            float impLimit = CombatMath.ActiveConfig.impatientAttackTimeLimit;
            return baseTime > 0f ? Mathf.Min(baseTime * 0.4f, impLimit) : impLimit;
        }
        return baseTime;
    }

    public float GetFinalHitBarSpeed(float globalBaseSpeed)
    {
        var cfg = CombatMath.ActiveConfig;
        int mentality = GetFinalMentality();
        float speedReduction = mentality * cfg.mentalitySpeedReductionPerPoint;
        float mentalMultiplier = Mathf.Max(cfg.minSpeedMultiplier, 1.0f - speedReduction);
        float speed = globalBaseSpeed * mentalMultiplier;

        // 剑心洞察 2.0：大幅降速并屏蔽紧张/眩晕干扰
        if (isHyperSenseActiveThisTurn)
        {
            speed *= cfg.hyperSenseSpeedMultiplier;
            if (activeStatuses.ContainsKey(StatusType.Focus)) speed -= 20f;
            return Mathf.Max(12f, speed);
        }

        if (activeStatuses.ContainsKey(StatusType.Tension)) speed += 20f;
        if (activeStatuses.ContainsKey(StatusType.Focus)) speed -= 20f;
        if (activeStatuses.ContainsKey(StatusType.Enraged)) speed += globalBaseSpeed * 0.5f;
        if (isPlayer && IsHeartFireOverloaded()) speed += cfg.heartFireOverloadSpeedPenalty;

        if (activeStatuses.ContainsKey(StatusType.Dizzy))
        {
            float dizzyFluctuation = (Mathf.PerlinNoise(Time.time * 12f, 0f) - 0.5f) * 2.0f;
            speed += dizzyFluctuation * 100f;
        }

        return Mathf.Max(12f, speed);
    }

    public GlobalBattleRules.LoadWeightState GetEffectiveLoadState()
    {
        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            int currentLoad = GameManager.Instance.playerProfile.GetCurrentLoadWeight();
            if (activeStatuses.ContainsKey(StatusType.Frozen)) currentLoad += 15;
            if (activeStatuses.ContainsKey(StatusType.Lightweight)) currentLoad -= 20;
            return CombatMath.EvaluateLoadState(currentLoad, GameManager.Instance.playerProfile.GetMaxLoad());
        }
        return GlobalBattleRules.LoadWeightState.Medium;
    }

    public float GetLoadRatio()
    {
        if (isPlayer && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            int currentLoad = GameManager.Instance.playerProfile.GetCurrentLoadWeight();
            if (activeStatuses.ContainsKey(StatusType.Frozen)) currentLoad += 15;
            if (activeStatuses.ContainsKey(StatusType.Lightweight)) currentLoad -= 20;
            int maxLoad = GameManager.Instance.playerProfile.GetMaxLoad();
            return maxLoad > 0 ? (float)currentLoad / maxLoad : 0f;
        }
        return 0.5f;
    }

    public float GetFinalHitBarSlowdown(float globalBaseSlowdown)
    {
        var cfg = CombatMath.ActiveConfig;
        float loadMultiplier = cfg.GetLoadSlowdownMultiplier(GetEffectiveLoadState());
        float baseSlow = globalBaseSlowdown * loadMultiplier;

        // 满压提升刹车稳度 + 气阀组件加成
        if (isPlayer && IsFurnaceFullPressure())
        {
            baseSlow *= cfg.furnaceFullSlowdownMult;
        }
        var valve = GetEquippedValve();
        if (valve != null && !Mathf.Approximately(valve.slowdownBonusMultiplier, 0f))
        {
            baseSlow *= (1f + valve.slowdownBonusMultiplier);
        }

        if (activeStatuses.ContainsKey(StatusType.UltInstinct))
        {
            baseSlow += 999f;
        }
        return Mathf.Max(10f, baseSlow);
    }

    // ==========================================
    // Combat & Status Logic
    // ==========================================

    public void ResetTurnData()
    {
        tempDamageReduction = 0;
        tempHitWidthModifier = 0;
        isImmuneToSubSkills = false;
        isHyperSenseActiveThisTurn = false;
        bloodTemperActiveThisTurn = false;
        activeDefendInterceptSlot = null;
        isStanceInterceptReady = false;
    }

    private bool HasFirstDamageImmunity()
    {
        var equips = GetAllActiveEquips();
        foreach (var eq in equips)
        {
            if (eq == null || eq.equipEffects == null) continue;
            foreach (var eff in eq.equipEffects)
            {
                if (eff is GlobalBattleRules.FirstDamageImmunityEquipEffect) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 专用护甲耐久扣减（碎甲/灼烧统一入口，触及归零时触发破甲事件与 Boss 蓄力打断）。
    /// </summary>
    public void DamageArmorOnly(int amount, BattleManager manager = null)
    {
        if (amount <= 0 || currentExtraLife <= 0) return;
        currentExtraLife = Mathf.Max(0, currentExtraLife - amount);
        if (currentExtraLife == 0)
        {
            HandleArmorBroken(manager ?? GetBattleManager());
        }
        OnHpChanged?.Invoke();
    }

    private void HandleArmorBroken(BattleManager bm)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayArmorBreakSound();
        bm?.TriggerHitStop(BattleManager.HitStopMajor);
        CameraShake.EnsureOnMainCamera()?.ShakePixels(0.18f, 3f, new Vector2(1f, 0.6f));
        bm?.SpawnGeneralPopup(isPlayer, "<color=#D93829>破甲!</color>");
        Debug.Log($"<color=#D93829>[{roleData?.roleName}] 护甲耐久归零（破甲）！</color>");

        // Boss 炭盾破除打断蓄力（GDD BS-01A 核心玩法）
        if (!isPlayer && roleData != null && roleData.bossShieldBreakInterruptsCharge &&
            (bossChargeProgress > 0 || isBossUltimateReady || activeStatuses.ContainsKey(StatusType.Charging)))
        {
            bossChargeProgress = 0;
            isBossUltimateReady = false;
            skipNextActionDueToChargeBreak = true;
            RemoveStatus(StatusType.Charging, false);
            AddStatus(StatusType.ExposedFlaw, 2, null, true);
            OnBossChargeChanged?.Invoke(0, false);
            bm?.NotifyBossShieldBroken();
            bm?.SpawnGeneralPopup(false, "<color=#F2C14E>破盾断蓄·破绽暴露!</color>");
            Debug.Log($"<color=#F2C14E>[Boss 破盾打断] {roleData.roleName} 蓄力被打断，进入 2 回合【破绽暴露】！</color>");
        }

        OnArmorBroken?.Invoke();
    }

    public bool TakeDamage(int rawDamage, bool ignoreShield = false, bool ignoreClone = false)
    {
        BattleManager bm = GetBattleManager();

        if (isDamageImmuneThisTurn)
        {
            bm?.SpawnGeneralPopup(isPlayer, "<color=#F2C14E>免疫伤害!</color>");
            return false;
        }

        if (rawDamage > 0 && !hasTakenDamageThisBattle)
        {
            if (HasFirstDamageImmunity())
            {
                hasTakenDamageThisBattle = true;
                bm?.SpawnGeneralPopup(isPlayer, "<color=#EAE6DC>首伤免疫!</color>");
                return false;
            }
            hasTakenDamageThisBattle = true;
        }

        if (!ignoreClone && activeStatuses.ContainsKey(StatusType.Clone))
        {
            RemoveStatus(StatusType.Clone, true);
            bm?.SpawnGeneralPopup(isPlayer, "<color=#EAE6DC>分身抵挡!</color>");
            return false;
        }

        // 心火过旺：自身受击额外承伤
        if (isPlayer && !ignoreShield && IsHeartFireOverloaded() && rawDamage > 0)
        {
            rawDamage = Mathf.RoundToInt(rawDamage * (1f + CombatMath.ActiveConfig.heartFireOverloadTakenDmgPct));
        }

        if (ignoreShield)
        {
            ApplyBasicLifeDamage(rawDamage);
            return true;
        }

        int remainingDamage = rawDamage;
        if (currentExtraLife > 0)
        {
            int actualDmg = Mathf.Min(remainingDamage, currentExtraLife);
            currentExtraLife -= actualDmg;
            remainingDamage -= actualDmg;

            // 蒸汽厚甲硬扛被动积压炉压
            if (isPlayer && actualDmg > 0 && ShouldDisplaySteamArmDiff() && !IsValveLocked)
            {
                ModifyFurnacePressure(CombatMath.ActiveConfig.furnaceTakeHitPassiveGain, bm);
            }

            if (currentExtraLife <= 0)
            {
                currentExtraLife = 0;
                HandleArmorBroken(bm);
            }
            OnHpChanged?.Invoke();
        }

        if (remainingDamage > 0)
        {
            ApplyBasicLifeDamage(remainingDamage);
        }
        else
        {
            OnHpChanged?.Invoke();
            CheckLowHealthEquipEffects();
        }
        return true;
    }

    private void ApplyBasicLifeDamage(int damage)
    {
        if (damage <= 0) return;

        if (activeStatuses.ContainsKey(StatusType.Tenacious) && currentBasicLife > 1 && damage >= currentBasicLife)
        {
            damage = currentBasicLife - 1;
            Debug.Log($"<color=#D93829>[{roleData?.roleName}] 触发【坚挺】，强行锁血 1 点！</color>");
        }

        currentBasicLife -= damage;
        if (currentBasicLife <= 0)
        {
            if (CheckRebirth())
            {
                CheckLowHealthEquipEffects();
                return;
            }
            currentBasicLife = 0;
            OnHpChanged?.Invoke();
            Die();
            PlayDieAnim();
            return;
        }

        OnHpChanged?.Invoke();
        CheckLowHealthEquipEffects();
    }

    public bool ConsumeStamina(int amount)
    {
        if (amount <= 0) return true;
        if (currentStamina >= amount)
        {
            currentStamina -= amount;
            OnStaminaChanged?.Invoke();
            return true;
        }
        return false;
    }

    /// <summary>
    /// 保留原方法签名以兼容旧状态机；默认结算回合回复并推进状态时长。
    /// </summary>
    public void RecoverStamina()
    {
        RecoverTurnStartResources(tickStatuses: true);
    }

    /// <summary>
    /// M1 拆分入口：开局初始化可传 tickStatuses=false，杜绝开局 Buff 提前掉 1 回合（修复隐患 #1）。
    /// </summary>
    public void RecoverTurnStartResources(bool tickStatuses, bool showPopups = true)
    {
        isDamageImmuneThisTurn = false;

        int oldStamina = currentStamina;
        int oldHp = currentBasicLife;

        var cfg = CombatMath.ActiveConfig;
        if (isPlayer && cfg != null && cfg.useFixedTurnResetStamina)
        {
            int target = cfg.fixedTurnResetBaseStamina + pendingNextTurnBonusStamina + (activeStatuses.ContainsKey(StatusType.Gathering) ? 1 : 0);
            int bonusFromCarry = pendingNextTurnBonusStamina;
            currentStamina = Mathf.Clamp(target, 1, GetFinalMaxStamina());
            pendingNextTurnBonusStamina = 0;

            int hpRecC = GetHpRecoverPerTurn();
            if (activeStatuses.ContainsKey(StatusType.Recover)) hpRecC += 3;
            if (hpRecC > 0)
            {
                currentBasicLife = Mathf.Min(currentBasicLife + hpRecC, GetFinalMaxLife());
                OnHpChanged?.Invoke();
            }

            BattleManager bmC = GetBattleManager();
            if (showPopups && bmC != null)
            {
                int hpGainedC = currentBasicLife - oldHp;
                if (hpGainedC > 0) bmC.SpawnRecoverPopup(isPlayer, $"<color=#F2C14E>生命 +{hpGainedC}</color>", true);
                if (bonusFromCarry > 0) bmC.SpawnRecoverPopup(isPlayer, $"<color=#F2C14E>体力 {currentStamina} (+{bonusFromCarry})</color>", false);
            }

            OnStaminaChanged?.Invoke();
            if (tickStatuses) TickStatuses();
            return;
        }

        int baseStamRec = roleData != null ? roleData.staminaRecoverPerTurn : 2;
        int endDiv = Mathf.Max(1, cfg.endurancePerStaminaRecover);
        int recoverAmount = baseStamRec + (GetFinalEndurance() / endDiv);
        if (activeStatuses.ContainsKey(StatusType.Gathering)) recoverAmount += 1;

        currentStamina = Mathf.Min(currentStamina + recoverAmount, GetFinalMaxStamina());

        int hpRecover = GetHpRecoverPerTurn();
        if (activeStatuses.ContainsKey(StatusType.Recover)) hpRecover += 3;
        if (hpRecover > 0)
        {
            currentBasicLife = Mathf.Min(currentBasicLife + hpRecover, GetFinalMaxLife());
            OnHpChanged?.Invoke();
        }

        BattleManager bm = GetBattleManager();
        if (showPopups && bm != null)
        {
            int staminaGained = currentStamina - oldStamina;
            int hpGained = currentBasicLife - oldHp;
            if (hpGained > 0) bm.SpawnRecoverPopup(isPlayer, $"<color=#F2C14E>生命 +{hpGained}</color>", true);
            if (staminaGained > 0) bm.SpawnRecoverPopup(isPlayer, $"<color=#E88B2E>体力 +{staminaGained}</color>", false);
        }

        OnStaminaChanged?.Invoke();
        if (tickStatuses) TickStatuses();
    }

    /// <summary>
    /// 2A 回合初仅结算回合初伤害类持续状态（赤锈侵蚀 / 中毒）。
    /// </summary>
    public void ProcessTurnStartDamageStatuses(BattleManager bm)
    {
        if (activeStatuses.ContainsKey(StatusType.RedRust))
        {
            int rustDmg = 4;
            StatusData sd = bm != null ? bm.GetStatusData(StatusType.RedRust) : null;
            if (sd != null && sd.turnStartHpDelta < 0) rustDmg = -sd.turnStartHpDelta;
            TakeDamage(rustDmg, ignoreShield: true, ignoreClone: true);
            bm?.SpawnGeneralPopup(isPlayer, $"<color=#D93829>赤锈侵蚀 -{rustDmg}</color>");
        }

        if (activeStatuses.ContainsKey(StatusType.Poisoned))
        {
            int poisonDamage = 5;
            BattleEntity opponent = GetOpponent();
            if (opponent != null && opponent.GetAllEquipEffects<GlobalBattleRules.PoisonEnhanceEquipEffect>().Count > 0)
            {
                poisonDamage += Mathf.RoundToInt(GetFinalMaxLife() * 0.1f);
            }
            TakeDamage(poisonDamage, ignoreShield: true, ignoreClone: true);
            bm?.SpawnGeneralPopup(isPlayer, $"<color=#D93829>中毒 -{poisonDamage}</color>");
        }
    }

    public void RemoveStatus(StatusType type, bool isNaturalOrPurge = true)
    {
        if (activeStatuses.ContainsKey(type))
        {
            activeStatuses.Remove(type);
            if (isNaturalOrPurge && type == StatusType.Cursed)
            {
                TakeDamage(999, ignoreShield: true, ignoreClone: true);
                GetBattleManager()?.SpawnGeneralPopup(isPlayer, "<color=#D93829>诅咒爆发!</color>");
            }
            OnStatusChanged?.Invoke();
        }
    }

    public void AddStatus(StatusType type, int duration, BattleEntity source = null, bool ignoreModifiers = false)
    {
        bool bypass = ignoreModifiers || type == StatusType.Exhausted || type == StatusType.HeartFireOverload || type == StatusType.BlazeSteam;
        BattleManager bm = GetBattleManager();

        if (!bypass && source != null && source != this && activeStatuses.ContainsKey(StatusType.Protection) && GlobalBattleRules.IsNegativeStatus(type))
        {
            bm?.SpawnGeneralPopup(isPlayer, "<color=#F2C14E>加护免疫</color>");
            return;
        }

        if (!bypass && IsImmuneTo(type)) return;

        int finalDuration = duration;
        if (!bypass && GlobalBattleRules.IsNegativeStatus(type) && source != null && source != this)
        {
            int reduceTurns = GetDebuffDurationReduction();
            finalDuration -= reduceTurns;
            if (finalDuration <= 0)
            {
                bm?.SpawnGeneralPopup(isPlayer, "<color=#EAE6DC>抵抗!</color>");
                return;
            }
        }

        if (activeStatuses.ContainsKey(type)) activeStatuses[type] = Mathf.Max(activeStatuses[type], finalDuration);
        else activeStatuses.Add(type, finalDuration);

        // 2A 敌方眩晕立即打断非霸体蓄力
        if (!isPlayer && type == StatusType.Dizzy && bossChargeProgress > 0 && !isBossUltimateReady)
        {
            bossChargeProgress = 0;
            skipNextActionDueToChargeBreak = true;
            RemoveStatus(StatusType.Charging, false);
            OnBossChargeChanged?.Invoke(0, false);
            bm?.NotifyBossShieldBroken(isShieldBreak: false);
            bm?.SpawnGeneralPopup(false, "<color=#F2C14E>眩晕断蓄!</color>");
        }

        OnStatusChanged?.Invoke();
    }

    private int GetDebuffDurationReduction()
    {
        int totalReduce = 0;
        foreach (var equip in GetAllActiveEquips())
        {
            if (equip == null || equip.equipEffects == null) continue;
            foreach (var effect in equip.equipEffects)
            {
                if (effect is GlobalBattleRules.ReduceDebuffDurationEquipEffect reduceEffect)
                    totalReduce += reduceEffect.reduceTurns;
            }
        }
        return totalReduce;
    }

    private void CheckLowHealthEquipEffects()
    {
        if (currentBasicLife <= 0) return;
        float hpPercent = (float)currentBasicLife / Mathf.Max(1, GetFinalMaxLife()) * 100f;
        BattleManager bm = GetBattleManager();

        foreach (var equip in GetAllActiveEquips())
        {
            if (equip == null || equip.equipEffects == null) continue;
            foreach (var effect in equip.equipEffects)
            {
                if (effect is GlobalBattleRules.ApplyStatusOnLowHealthEquipEffect lowHealthEffect)
                {
                    if (hpPercent <= lowHealthEffect.hpThresholdPercent)
                    {
                        if (!triggeredLowHealthEffects.Contains(lowHealthEffect))
                        {
                            triggeredLowHealthEffects.Add(lowHealthEffect);
                            AddStatus(lowHealthEffect.statusType, lowHealthEffect.duration, this, true);
                            bm?.SpawnGeneralPopup(isPlayer, $"[{GlobalBattleRules.GetStatusDisplayName(lowHealthEffect.statusType)}]");
                        }
                    }
                    else
                    {
                        triggeredLowHealthEffects.Remove(lowHealthEffect);
                    }
                }
                else if (effect is GlobalBattleRules.EmergencyHealAndCleanseEquipEffect emergencyEffect)
                {
                    if (hpPercent <= emergencyEffect.hpThresholdPercent && !triggeredEmergencyHealEffects.Contains(emergencyEffect))
                    {
                        triggeredEmergencyHealEffects.Add(emergencyEffect);
                        int oldHp = currentBasicLife;
                        currentBasicLife = Mathf.Min(GetFinalMaxLife(), currentBasicLife + Mathf.Max(0, emergencyEffect.healAmount));
                        int gained = currentBasicLife - oldHp;
                        RemoveStatus(StatusType.RedRust, false);
                        RemoveStatus(StatusType.Burn, false);
                        OnHpChanged?.Invoke();
                        bm?.SpawnRecoverPopup(isPlayer, $"<color=#F2C14E>回魂救急 +{gained}·净锈灼</color>", true);
                        Debug.Log($"<color=#F2C14E>[回魂姜囊] 首次HP≤{emergencyEffect.hpThresholdPercent}% 触发救急：回血+{gained}，清除赤锈/灼烧！</color>");
                    }
                }
            }
        }
    }

    private bool IsImmuneTo(StatusType type)
    {
        foreach (var equip in GetAllActiveEquips())
        {
            if (equip == null || equip.equipEffects == null) continue;
            foreach (var effect in equip.equipEffects)
            {
                if (effect is GlobalBattleRules.StatusImmunityEquipEffect immunityEffect && immunityEffect.immuneStatus == type)
                    return true;
            }
        }
        return false;
    }

    public void TickStatuses(bool skipTurnStartDots = false)
    {
        BattleManager bm = GetBattleManager();
        var toRemove = new List<StatusType>();
        var keys = new List<StatusType>(activeStatuses.Keys);

        foreach (var key in keys)
        {
            if (!activeStatuses.ContainsKey(key)) continue;

            // 永久阈值同步型状态不随回合递减
            if (key == StatusType.HeartFireOverload || key == StatusType.BlazeSteam)
                continue;

            if (!skipTurnStartDots && (key == StatusType.Poisoned || key == StatusType.RedRust))
            {
                int dmg = key == StatusType.RedRust ? 4 : 5;
                if (key == StatusType.Poisoned)
                {
                    BattleEntity opponent = GetOpponent();
                    if (opponent != null && opponent.GetAllEquipEffects<GlobalBattleRules.PoisonEnhanceEquipEffect>().Count > 0)
                        dmg += Mathf.RoundToInt(GetFinalMaxLife() * 0.1f);
                }
                TakeDamage(dmg, ignoreShield: true, ignoreClone: true);
                bm?.SpawnGeneralPopup(isPlayer, $"<color=#D93829>{GlobalBattleRules.GetStatusDisplayName(key)} -{dmg}</color>");
            }

            if (key == StatusType.Burn)
            {
                if (!isDamageImmuneThisTurn)
                {
                    if (activeStatuses.ContainsKey(StatusType.Clone))
                    {
                        RemoveStatus(StatusType.Clone, true);
                        bm?.SpawnGeneralPopup(isPlayer, "<color=#EAE6DC>分身抵挡!</color>");
                    }
                    else if (currentExtraLife > 0)
                    {
                        StatusData sd = bm != null ? bm.GetStatusData(StatusType.Burn) : null;
                        int burnDmg = (sd != null && sd.turnEndArmorDelta < 0) ? -sd.turnEndArmorDelta : 8;
                        int actualBurn = Mathf.Min(currentExtraLife, burnDmg);
                        DamageArmorOnly(actualBurn, bm);
                        bm?.SpawnGeneralPopup(isPlayer, $"<color=#D93829>灼烧 -{actualBurn}</color>");
                    }
                }

                if (currentExtraLife <= 0)
                {
                    if (!toRemove.Contains(key)) toRemove.Add(key);
                    continue;
                }
            }

            activeStatuses[key]--;
            if (activeStatuses[key] <= 0)
            {
                if (!toRemove.Contains(key)) toRemove.Add(key);

                if (key == StatusType.Overdrawn || key == StatusType.Overclock)
                {
                    AddStatus(StatusType.Exhausted, 2, null, true);
                    int newMax = GetFinalMaxStamina();
                    if (currentStamina > newMax) currentStamina = newMax;
                    OnStaminaChanged?.Invoke();
                    bm?.SpawnGeneralPopup(isPlayer, "<color=#E88B2E>虚脱!</color>");
                }
            }
        }

        foreach (var key in toRemove) RemoveStatus(key, true);
        OnStatusChanged?.Invoke();
    }

    public float GetHitBarWidthModifier()
    {
        float modifier = 0f;
        if (!isHyperSenseActiveThisTurn)
        {
            if (activeStatuses.ContainsKey(StatusType.Tension)) modifier -= 6f;
            if (activeStatuses.ContainsKey(StatusType.Smoked)) modifier -= 10f;
        }
        if (activeStatuses.ContainsKey(StatusType.Focus)) modifier += 6f;
        if (isHyperSenseActiveThisTurn) modifier += CombatMath.ActiveConfig.hyperSenseWidthBonus;
        return modifier;
    }

    public void TriggerHitPoint() => OnAnimHitPoint?.Invoke();
    public void PlayAnim(string animName)
    {
        if (animator != null && animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(animName))
        {
            animator.SetTrigger(animName);
            return;
        }

        SMDPixelJuiceController juice = ResolveActiveJuiceController();
        if (juice == null || string.IsNullOrEmpty(animName)) return;

        switch (animName)
        {
            case "Attack":
                juice.PlayAttackLunge(false);
                break;
            case "HeavyAttack":
                juice.PlayAttackLunge(true);
                break;
            case "Defend":
                juice.PlayDefendBrace();
                break;
            case "Dodge":
            case "Miss":
                juice.PlayDodgeStep();
                break;
            case "Hit":
                juice.PlayHitRecoil(false);
                break;
            case "HeavyHit":
                juice.PlayHitRecoil(true);
                break;
            case "Die":
                juice.PlayDeathCollapse();
                break;
            default:
                if (animName.IndexOf("Heavy", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    juice.PlayAttackLunge(true);
                else if (animName.IndexOf("Attack", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         animName.IndexOf("Slash", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    juice.PlayAttackLunge(false);
                break;
        }
    }
    public void PlayHitAnim() => PlayAnim("Hit");
    public void PlayHeavyHitAnim() => PlayAnim("HeavyHit");
    public void PlayMissAnim() => PlayAnim("Miss");
    public void PlayDefendAnim() => PlayAnim("Defend");
    public void PlayDodgeAnim() => PlayAnim("Dodge");
    public void PlayDieAnim() => PlayAnim("Die");

    public void ResetJuiceVisuals(bool refreshBase = false)
    {
        SMDPixelJuiceController[] all = GetComponentsInChildren<SMDPixelJuiceController>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            if (refreshBase) all[i].RefreshBasePosition();
            all[i].ResetVisualState();
        }

        SMDPixelJuiceController active = ResolveActiveJuiceController();
        if (active != null)
        {
            if (refreshBase) active.RefreshBasePosition();
            active.ResetVisualState();
        }
    }

    private SMDPixelJuiceController ResolveActiveJuiceController()
    {
        BattleManager bm = GetBattleManager();
        if (!isPlayer && bm != null && bm.bossVfxController != null && roleData != null && roleData.IsAnyBoss)
        {
            if (bm.bossVfxController.targetSpriteRenderer != null)
            {
                SMDPixelJuiceController srJuice = bm.bossVfxController.targetSpriteRenderer.GetComponent<SMDPixelJuiceController>();
                if (srJuice != null && srJuice.isActiveAndEnabled) return srJuice;
            }
            if (bm.bossVfxController.bossVisualRoot != null)
            {
                SMDPixelJuiceController rootJuice = bm.bossVfxController.bossVisualRoot.GetComponentInChildren<SMDPixelJuiceController>(false);
                if (rootJuice != null && rootJuice.isActiveAndEnabled) return rootJuice;
            }
            SMDPixelJuiceController bossJuice = bm.bossVfxController.GetComponentInChildren<SMDPixelJuiceController>(false);
            if (bossJuice != null && bossJuice.isActiveAndEnabled) return bossJuice;
        }

        SMDPixelJuiceController selfJuice = GetComponent<SMDPixelJuiceController>();
        if (selfJuice != null && selfJuice.isActiveAndEnabled) return selfJuice;

        SMDPixelJuiceController activeChild = GetComponentInChildren<SMDPixelJuiceController>(false);
        if (activeChild != null && activeChild.isActiveAndEnabled) return activeChild;

        if (isPlayer && bm != null && bm.playerVisualController != null && bm.playerVisualController.bodySpriteRenderer != null)
        {
            SMDPixelJuiceController bodyJuice = bm.playerVisualController.bodySpriteRenderer.GetComponent<SMDPixelJuiceController>();
            if (bodyJuice != null && bodyJuice.isActiveAndEnabled) return bodyJuice;
        }

        return null;
    }
    private void Die()
    {
        if (!isPlayer)
        {
            GetBattleManager()?.ClearEnemyCombatVisualVfx();
        }
        OnDeath?.Invoke();
    }

    private bool CheckRebirth()
    {
        if (activeStatuses.ContainsKey(StatusType.Rebirth))
        {
            RemoveStatus(StatusType.Rebirth, false);
            currentBasicLife = Mathf.Max(1, Mathf.FloorToInt(GetFinalMaxLife() * 0.25f));
            currentStamina = GetFinalMaxStamina();
            isDamageImmuneThisTurn = true;

            var toRemove = new List<StatusType>();
            foreach (var type in activeStatuses.Keys)
            {
                if (GlobalBattleRules.IsNegativeStatus(type)) toRemove.Add(type);
            }
            foreach (var type in toRemove) RemoveStatus(type, false);

            OnHpChanged?.Invoke();
            OnStaminaChanged?.Invoke();
            OnStatusChanged?.Invoke();
            GetBattleManager()?.SpawnGeneralPopup(isPlayer, "<color=#F2C14E>重生复活!</color>");
            return true;
        }
        return false;
    }
}
