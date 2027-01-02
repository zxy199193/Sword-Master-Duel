using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static GlobalBattleRules;

public class BattleManager : MonoBehaviour
{
    [Header("M1 融合战斗模式开关")]
    [Tooltip("开启后运行方向 B+2A+5A（敌方明牌意图、B-UI-1 扁平底栏、无常规超时打击条、按需 1.5s 防守截招、双道联动）")]
    public bool useFusionModeV2 = true;

    [Header("Core Systems & Entities")]
    public HitBarManager hitBarManager;
    public BattleEntity playerEntity;
    public BattleEntity enemyEntity;
    public StatusDatabase statusDatabase;

    [Header("M1 竖屏战斗 UI & VFX 绑定 (详见 UI_Contract_M1.md)")]
    public BattleHUDV2 battleHUDV2;
    public EnemyIntentUI enemyIntentUI;
    public FlatActionBarUI flatActionBarUI;
    public ArmDiffVisualController playerVisualController;
    public BossVfxController bossVfxController;
    public BountyEliteVfxController bountyEliteVfxController;
    [Tooltip("M6-v1.19 关卡轻雾带图层（STG-01 开启 #CABAA8 暖灰轻雾；STG-02 背雾够亮关闭，仅留脚底接触影）")]
    public GameObject stageMistOverlayRoot;

    [Header("UI References (Legacy 兼容)")]
    public ActionPanelUI actionPanelUI;
    public RoleInfoUI playerInfoUI;
    public RoleInfoUI enemyInfoUI;

    [Header("Battle Tutorial Panel")]
    public GameObject battleTutorialPanel;
    public UnityEngine.UI.Button closeTutorialBtn;
    public UnityEngine.UI.Button openTutorialBtn;

    [Header("End Game Popups")]
    public GameObject gameVictoryPanel;
    public GameObject gameDefeatPanel;
    public UnityEngine.UI.Button victoryMainMenuBtn;
    public UnityEngine.UI.Button defeatMainMenuBtn;

    [Header("飘字挂点 (1) 通用 - Miss/Debuff等提示文字")]
    public Transform playerGeneralAnchor;
    public Transform enemyGeneralAnchor;
    [Header("飘字挂点 (2) 战斗伤害 - 随机偏移")]
    public Transform playerDamageAnchor;
    public Transform enemyDamageAnchor;
    [Header("飘字挂点 (3) 恢复信息（HP+体力合并，挂 VerticalLayoutGroup）")]
    public Transform playerRecoverAnchor;
    public Transform enemyRecoverAnchor;
    [Header("飘字挂点 (5) 行动信息")]
    public Transform playerActionInfoAnchor;
    public Transform enemyActionInfoAnchor;

    private readonly List<RectTransform> activePlayerPopups = new List<RectTransform>();
    private readonly List<RectTransform> activeEnemyPopups = new List<RectTransform>();
    private const float PopupMinVerticalSpacing = 48f;
    private const float PopupMaxCanvasY = 1520f;
    private const float PopupBaseHeadLiftY = 96f;
    private const float PopupBossExtraHeadLiftY = 200f;

    [Header("特效预制体 (Effect Prefabs)")]
    public GameObject hitEffectPrefab;
    [Tooltip("不同命中区间的特效，索引 0-6 对应 Level0-Level6。留空则使用默认特效")]
    public GameObject[] leveledHitEffectPrefabs;
    public float hitEffectLifeTime = 0.5f;

    [Header("Broadcast UI (广播系统)")]
    public GameObject broadcastUIRoot;
    public UnityEngine.UI.Text broadcastText;

    [Header("VFX & Prefabs")]
    public GameObject actionInfoPrefab;
    public GameObject normalDamagePrefab;
    public GameObject critDamagePrefab;
    public GameObject infoPopupPrefab;

    [Header("Hyper-Sense (剑心洞察 2.0 / 旧超感应兼容)")]
    public UnityEngine.UI.Button hyperSenseBtn;
    public UnityEngine.UI.Text hyperSenseCountText;
    public GameObject hyperSenseTipNode;
    public UnityEngine.UI.Text hyperSenseTipText;
    public GameObject hyperSenseVfxPrefab;
    public AudioClip hyperSenseSfx;

    [HideInInspector] public int currentHyperSenseCount = 0;

    // ==========================================
    // P2-C-Polish 真顿帧三档标准时长（轻击 0.055s / 重击与暴击 0.095s / 破甲·完美截招·Boss破盾 0.145s）
    public const float HitStopLight = 0.055f;
    public const float HitStopHeavy = 0.095f;
    public const float HitStopMajor = 0.145f;

    // 运行时状态 (Runtime State)
    // ==========================================
    private BattleState currentState;
    private Coroutine hitStopCoroutine;
    private float hitStopEndTimeUnscaled;

    [HideInInspector] public RoleData pendingPlayerRoleData;
    [HideInInspector] public RoleData pendingEnemyRoleData;
    [HideInInspector] public bool isPendingInquiryWeakened = false;
    [HideInInspector] public int pendingStageOrder = 1;
    [HideInInspector] public bool pendingEnableStageMist = true;
    [HideInInspector] public bool isPendingEliteCombat = false;

    [HideInInspector] public int currentTurnNumber = 0;
    [HideInInspector] public EnemyIntentData currentEnemyIntent;
    public event Action<EnemyIntentData> OnEnemyIntentUpdated;

    [HideInInspector] public List<HitSection?> currentHitResults = new List<HitSection?>();
    [HideInInspector] public bool currentAttackTimeout;
    [HideInInspector] public bool isPlayerAttacking;

    [HideInInspector] public SkillSlot currentPlayerSkill;
    [HideInInspector] public SkillSlot currentPlayerSubSkill;
    [HideInInspector] public SkillSlot currentEnemySkill;
    [HideInInspector] public SkillSlot currentEnemySubSkill;
    [HideInInspector] public SkillSlot currentExecutingSkill;

    [HideInInspector] public bool isPlayerAttackResolved;
    [HideInInspector] public bool isEnemyAttackResolved;

    private void Start()
    {
        if (victoryMainMenuBtn != null)
            victoryMainMenuBtn.onClick.AddListener(OnEndGameReturnToMainMenu);
        if (defeatMainMenuBtn != null)
            defeatMainMenuBtn.onClick.AddListener(OnEndGameReturnToMainMenu);

        if (closeTutorialBtn != null)
            closeTutorialBtn.onClick.AddListener(CloseTutorialPanel);
        if (openTutorialBtn != null)
            openTutorialBtn.onClick.AddListener(OpenTutorialPanel);

        FindHyperSenseUIElements();
    }

    private void OnDisable()
    {
        ResetHitStop();
    }

    private void OnDestroy()
    {
        ResetHitStop();
    }

    private void OnEndGameReturnToMainMenu()
    {
        ResetHitStop();
        GameManager.Instance?.ReturnToMainMenu();
    }

    private void Update()
    {
        currentState?.Execute();
    }

    public void ChangeState(BattleState newState)
    {
        if (newState is BattleEndState)
        {
            ResetHitStop();
        }
        if (currentState != null) currentState.Exit();
        currentState = newState;
        Debug.Log($"<color=#F2C14E>[BattleManager] 进入状态：{newState.GetType().Name}</color>");
        currentState.Enter();
    }

    public void TriggerHitStop(float seconds)
    {
        if (!isActiveAndEnabled) return;
        float safeSeconds = Mathf.Clamp(seconds, 0.01f, 0.25f);
        float targetEnd = Time.unscaledTime + safeSeconds;
        if (hitStopCoroutine != null && targetEnd <= hitStopEndTimeUnscaled)
        {
            return;
        }

        hitStopEndTimeUnscaled = targetEnd;
        Time.timeScale = 0f;
        if (hitStopCoroutine == null)
        {
            hitStopCoroutine = StartCoroutine(HitStopRoutine());
        }
    }

    public void ResetHitStop()
    {
        if (hitStopCoroutine != null)
        {
            StopCoroutine(hitStopCoroutine);
            hitStopCoroutine = null;
        }
        hitStopEndTimeUnscaled = 0f;
        if (Time.timeScale != 1f)
        {
            Time.timeScale = 1f;
        }
    }

    private IEnumerator HitStopRoutine()
    {
        while (Time.unscaledTime < hitStopEndTimeUnscaled)
        {
            yield return null;
        }
        hitStopEndTimeUnscaled = 0f;
        hitStopCoroutine = null;
        Time.timeScale = 1f;
    }

    public Vector3 GetCombatMidpointWorld()
    {
        Vector3 playerPos = playerEntity != null ? playerEntity.transform.position : transform.position;
        if (playerVisualController != null && playerVisualController.bodySpriteRenderer != null)
        {
            playerPos = playerVisualController.bodySpriteRenderer.bounds.center;
        }
        else if (playerEntity != null)
        {
            SpriteRenderer psr = playerEntity.GetComponentInChildren<SpriteRenderer>(false);
            if (psr != null) playerPos = psr.bounds.center;
        }

        Vector3 enemyPos = enemyEntity != null ? enemyEntity.transform.position : playerPos + Vector3.right * 4f;
        bool isBoss = enemyEntity != null && enemyEntity.roleData != null && enemyEntity.roleData.IsAnyBoss;
        if (isBoss && bossVfxController != null && bossVfxController.targetSpriteRenderer != null)
        {
            enemyPos = bossVfxController.targetSpriteRenderer.bounds.center;
        }
        else if (enemyEntity != null)
        {
            SpriteRenderer esr = enemyEntity.GetComponentInChildren<SpriteRenderer>(false);
            if (esr != null) enemyPos = esr.bounds.center;
        }

        return (playerPos + enemyPos) * 0.5f;
    }

    public bool IsCurrentBattleBoss()
    {
        RoleData enemyRole = enemyEntity != null && enemyEntity.roleData != null
            ? enemyEntity.roleData
            : pendingEnemyRoleData;
        return enemyRole != null && enemyRole.IsAnyBoss;
    }

    public StatusData GetStatusData(StatusType type)
    {
        if (statusDatabase != null) return statusDatabase.GetStatus(type);
        if (GameManager.Instance != null && GameManager.Instance.contentRegistry != null &&
            GameManager.Instance.contentRegistry.statusDatabase != null)
        {
            return GameManager.Instance.contentRegistry.statusDatabase.GetStatus(type);
        }
        return null;
    }

    private bool isCurrentTurnSkippedByChargeBreak = false;

    public void NotifyBossShieldBroken(bool isShieldBreak = true)
    {
        if (bossVfxController != null)
        {
            if (isShieldBreak) bossVfxController.PlayShieldBreak();
            bossVfxController.SetChargeStage(0, false);
        }

        bool cancelCurrentTurnAction = currentEnemySkill != null && currentEnemyIntent != null &&
            (currentEnemyIntent.isBossUltimate || currentEnemyIntent.intentType == EnemyIntentType.Charge) &&
            !(currentState is EnemyActionState) && !(currentState is TurnEndState);

        if (cancelCurrentTurnAction)
        {
            currentEnemySkill = null;
            currentEnemySubSkill = null;
            if (enemyEntity != null) enemyEntity.skipNextActionDueToChargeBreak = false;
            isCurrentTurnSkippedByChargeBreak = true;

            currentEnemyIntent.intentType = EnemyIntentType.None;
            currentEnemyIntent.isBossUltimate = false;
            currentEnemyIntent.forcesIntercept = false;
            currentEnemyIntent.displayTitle = "炉门震裂·破绽";
            currentEnemyIntent.subTagText = "本回跳过";
            NotifyEnemyIntentUpdated();
        }
    }

    public void ClearEnemyCombatVisualVfx()
    {
        BountyEliteVfxController eliteVfx = bountyEliteVfxController != null
            ? bountyEliteVfxController
            : (enemyEntity != null ? enemyEntity.GetComponentInChildren<BountyEliteVfxController>(true) : null);
        if (eliteVfx != null) eliteVfx.Clear();

        if (bossVfxController != null)
        {
            bossVfxController.ResetAll();
        }
    }

    // ==========================================
    // M1 方向 B + 2A 玩家单手直选执行入口
    // ==========================================

    public void ExecutePlayerSkillV2(SkillSlot slot, bool isAutoCast = false)
    {
        if (slot == null || slot.skillData == null || playerEntity == null || enemyEntity == null) return;
        if (!(currentState is PlayerActionState)) return;

        var skill = slot.skillData;
        int cost = isAutoCast ? 0 : GetActualSkillCost(playerEntity, slot);

        if (playerEntity.activeStatuses.ContainsKey(StatusType.Onslaught) && skill.skillType != SkillType.Attack)
        {
            SpawnGeneralPopup(true, "<color=#D93829>猛攻受限·仅可进攻</color>");
            return;
        }

        if (skill.skillType == SkillType.Item && slot.quantity <= 0)
        {
            SpawnGeneralPopup(true, "<color=#D93829>物品已耗尽</color>");
            return;
        }

        if (cost > playerEntity.currentStamina)
        {
            SpawnGeneralPopup(true, "<color=#D93829>体力不足</color>");
            return;
        }

        // 扣体力
        playerEntity.ConsumeStamina(cost);
        if (skill.skillType == SkillType.Attack) playerEntity.hasUsedAttackSkillInThisBattle = true;

        // 钉刺场地惩罚检测
        if (playerEntity.activeStatuses.ContainsKey(StatusType.Spikes) &&
            (skill.skillType == SkillType.Attack || skill.skillType == SkillType.Dodge))
        {
            if (playerEntity.TakeDamage(5))
                SpawnGeneralPopup(true, "<color=#D93829>扎伤 -5</color>");
            if (playerEntity.currentBasicLife <= 0)
            {
                ChangeState(new BattleEndState(this));
                return;
            }
        }

        // 双道资源变动与【以气引炉】【泄汽平心】混修联动（若爆炉铜胆轰死敌方则立即结算胜负）
        playerEntity.ProcessDualPathOnSkillCast(slot, this);
        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            ChangeState(new BattleEndState(this));
            return;
        }

        // 按招式类型分派
        if (skill.skillType == SkillType.Attack)
        {
            currentPlayerSkill = slot;
            // 处理 2 回合蓄力攻击（如炽汽贯甲）
            if (TryProcessChargeAttack(playerEntity, slot, false, out bool isChargingNow) && isChargingNow)
            {
                SpawnGeneralPopup(true, "<color=#E88B2E>蓄势待发...</color>");
                ChangeState(new EnemyActionState(this));
                return;
            }
            ChangeState(new HitBarActionState(this));
        }
        else if (skill.skillType == SkillType.Defend || skill.skillType == SkillType.Dodge)
        {
            currentPlayerSkill = slot;
            ApplyNonAttackSkills(playerEntity, slot);
            playerEntity.activeDefendInterceptSlot = slot;
            playerEntity.isStanceInterceptReady = skill.triggersInterceptOnDefend || skill.skillType == SkillType.Defend || skill.skillType == SkillType.Dodge;

            if (skill.skillType == SkillType.Defend) playerEntity.PlayDefendAnim();
            else playerEntity.PlayDodgeAnim();

            SpawnGeneralPopup(true, $"<color=#F2C14E>架势·{skill.skillName}</color>");
            if (battleHUDV2 != null) battleHUDV2.RefreshAll();

            // 架招/闪反默认结束玩家行动，直接迎击敌方进攻并弹出截招条
            ChangeState(new EnemyActionState(this));
        }
        else
        {
            // Special / Item 辅助招式
            currentPlayerSubSkill = slot;
            ExecuteSecondaryAction(playerEntity, enemyEntity, slot);
            if (battleHUDV2 != null) battleHUDV2.RefreshAll();

            if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
            {
                ChangeState(new BattleEndState(this));
                return;
            }

            RefreshCurrentEnemyIntentDisplay();
            if (skill.endsPlayerTurn) ChangeState(new EnemyActionState(this));
            else if (flatActionBarUI != null) flatActionBarUI.RefreshSlots();
        }
    }

    public void PlayerUseEmergencyWaterV2()
    {
        if (!(currentState is PlayerActionState) || playerEntity == null) return;
        if (playerEntity.UseEmergencyCleanWater(this))
        {
            if (battleHUDV2 != null) battleHUDV2.RefreshAll();
            if (flatActionBarUI != null) flatActionBarUI.RefreshSlots();
        }
        else
        {
            SpawnGeneralPopup(true, "<color=#D93829>净水不足</color>");
        }
    }

    public void PlayerEndTurnV2()
    {
        if (!(currentState is PlayerActionState)) return;
        ChangeState(new EnemyActionState(this));
    }

    // ==========================================
    // 2A 敌方 AI 决策 + 全明牌意图构建
    // ==========================================

    public void DecideEnemyActionAndBuildIntent()
    {
        currentEnemySkill = null;
        currentEnemySubSkill = null;
        isCurrentTurnSkippedByChargeBreak = false;

        // P1-Batch2：上回合破盾/眩晕打断蓄力后，本回合强制跳过并挂【炉门震裂·破绽】
        if (enemyEntity != null && enemyEntity.skipNextActionDueToChargeBreak)
        {
            enemyEntity.skipNextActionDueToChargeBreak = false;
            isCurrentTurnSkippedByChargeBreak = true;
            BuildCurrentEnemyIntentSnapshot();
            NotifyEnemyIntentUpdated();
            return;
        }

        // 优先处理 Boss 蓄满必杀释放回合
        if (enemyEntity != null && enemyEntity.isBossUltimateReady && enemyEntity.roleData != null)
        {
            SkillSlot ultSlot = FindEnemyUltimateSkillSlot();
            if (ultSlot != null)
            {
                currentEnemySkill = ultSlot;
                UpdateEnemyConsecutiveUses(currentEnemySkill);
                Debug.Log($"<color=#D93829>[Boss 必杀明牌] {enemyEntity.roleData.roleName} 本回合释放必杀：{ultSlot.skillData.skillName}！</color>");
            }
        }

        if (currentEnemySkill == null)
        {
            DecideEnemyAction();
        }

        // Boss 蓄力推进检测：若选到 Charge 类型或蓄力招式，同步独立 VFX
        BuildCurrentEnemyIntentSnapshot();
        NotifyEnemyIntentUpdated();
    }

    private SkillSlot FindEnemyUltimateSkillSlot()
    {
        if (enemyEntity == null || enemyEntity.runtimeSkills == null) return null;
        string targetUltId = enemyEntity.roleData != null ? enemyEntity.roleData.bossUltimateSkillId : "";

        foreach (var kvp in enemyEntity.runtimeNpcActionMap)
        {
            if (kvp.Value != null && kvp.Value.isBossUltimate) return kvp.Key;
        }
        if (!string.IsNullOrEmpty(targetUltId))
        {
            foreach (var slot in enemyEntity.runtimeSkills)
            {
                if (slot != null && slot.skillData != null && slot.skillData.GetStableId() == targetUltId)
                    return slot;
            }
        }
        return null;
    }

    private void BuildCurrentEnemyIntentSnapshot()
    {
        currentEnemyIntent = new EnemyIntentData
        {
            mainSkill = currentEnemySkill,
            subSkill = currentEnemySubSkill,
            bossChargeStage = enemyEntity != null ? enemyEntity.bossChargeProgress : 0
        };

        if (enemyEntity == null || currentEnemySkill == null || currentEnemySkill.skillData == null)
        {
            currentEnemyIntent.intentType = EnemyIntentType.None;
            if (isCurrentTurnSkippedByChargeBreak)
            {
                currentEnemyIntent.displayTitle = "炉门震裂·破绽";
                currentEnemyIntent.subTagText = "本回跳过";
            }
            else
            {
                currentEnemyIntent.displayTitle = "调息";
                currentEnemyIntent.subTagText = "";
            }
            return;
        }

        SkillData skill = currentEnemySkill.skillData;
        int lvl = currentEnemySkill.level;
        NPCActionConfig cfg = null;
        enemyEntity.runtimeNpcActionMap.TryGetValue(currentEnemySkill, out cfg);

        bool isUlt = enemyEntity.isBossUltimateReady || (cfg != null && cfg.isBossUltimate);
        EnemyIntentType resolvedType = cfg != null && cfg.intentType != EnemyIntentType.None
            ? cfg.intentType
            : InferIntentType(skill, isUlt);

        // 若敌方选到 ChargeAttackEffect 尚未蓄力，归类为 Charge
        if (skill.effects != null && skill.effects.Exists(e => e is ChargeAttackEffect) && !enemyEntity.activeStatuses.ContainsKey(StatusType.Charging))
        {
            resolvedType = EnemyIntentType.Charge;
            isUlt = false;
        }

        // M-01 兜底保护：凡 Attack 招式且基础伤害 > 0，除非处于蓄力/必杀分支，否则强制归为进攻意图（防止误标 Debuff 跳过伤害）
        if (!isUlt && skill.skillType == SkillType.Attack && skill.GetBasicDamage(lvl) > 0f &&
            resolvedType != EnemyIntentType.Charge &&
            resolvedType != EnemyIntentType.Attack &&
            resolvedType != EnemyIntentType.HeavyAttack &&
            resolvedType != EnemyIntentType.BossUltimate)
        {
            resolvedType = skill.GetBasicDamage(lvl) >= 12f ? EnemyIntentType.HeavyAttack : EnemyIntentType.Attack;
        }

        currentEnemyIntent.intentType = isUlt ? EnemyIntentType.BossUltimate : resolvedType;
        currentEnemyIntent.isBossUltimate = isUlt;
        currentEnemyIntent.forcesIntercept = isUlt;
        currentEnemyIntent.displayTitle = skill.skillName;
        currentEnemyIntent.hitTimes = Mathf.Max(1, skill.hitTimes);

        if (currentEnemyIntent.IsOffensive)
        {
            float baseDmg = skill.GetBasicDamage(lvl) + CombatMath.CalculateStrengthFlatBonus(enemyEntity.GetFinalStrength());
            float weaponFactor = enemyEntity.GetEquippedWeapon() != null ? enemyEntity.GetEquippedWeapon().atkFactor : 1f;
            float strMult = CombatMath.CalculateStrengthDamageMultiplier(enemyEntity.GetFinalStrength());
            float statusMult = CombatMath.CalculateEnemyStatusIntentDamageMultiplier(enemyEntity, statusDatabase);
            float stageScaleMult = enemyEntity.runtimeDamageScale > 0f ? enemyEntity.runtimeDamageScale : 1f;
            if (enemyEntity.activeStatuses.ContainsKey(StatusType.Excited)) baseDmg += 6f;
            if (enemyEntity.activeStatuses.ContainsKey(StatusType.Enraged)) baseDmg += 6f;

            currentEnemyIntent.estimatedDamagePerHit = Mathf.Max(1, Mathf.RoundToInt(baseDmg * weaponFactor * strMult * statusMult * stageScaleMult));
            currentEnemyIntent.subTagText = isUlt ? "必杀·截招!" : BuildOffensiveSubTag(skill);
        }
        else if (currentEnemyIntent.intentType == EnemyIntentType.Defend || currentEnemyIntent.intentType == EnemyIntentType.RepairArmor)
        {
            int endDiv = Mathf.Max(1, CombatMath.ActiveConfig.endurancePerDefendBonus);
            currentEnemyIntent.estimatedDefendOrRepair = Mathf.RoundToInt(skill.GetBasicDefend(lvl)) + enemyEntity.GetFinalEndurance() / endDiv;
            currentEnemyIntent.subTagText = currentEnemyIntent.intentType == EnemyIntentType.RepairArmor ? "修补护壳" : "架防";
        }
        else if (currentEnemyIntent.intentType == EnemyIntentType.Dodge)
        {
            currentEnemyIntent.displayTitle = "闪避";
            string effTag = BuildOffensiveSubTag(skill);
            currentEnemyIntent.subTagText = !string.IsNullOrEmpty(effTag) ? effTag : skill.skillName;
        }
        else if (currentEnemyIntent.intentType == EnemyIntentType.Charge)
        {
            currentEnemyIntent.subTagText = "蓄势预告";
            if (bossVfxController != null)
                bossVfxController.SetChargeStage(enemyEntity.bossChargeProgress + 1, enemyEntity.isBossUltimateReady);
        }
        else
        {
            currentEnemyIntent.subTagText = BuildOffensiveSubTag(skill);
        }
    }

    private EnemyIntentType InferIntentType(SkillData skill, bool isUlt)
    {
        if (isUlt) return EnemyIntentType.BossUltimate;
        switch (skill.skillType)
        {
            case SkillType.Attack:
                return skill.GetBasicDamage(1) >= 12f ? EnemyIntentType.HeavyAttack : EnemyIntentType.Attack;
            case SkillType.Defend:
                return EnemyIntentType.Defend;
            case SkillType.Dodge:
                return EnemyIntentType.Dodge;
            case SkillType.Special:
            case SkillType.Item:
                if (skill.effects != null && skill.effects.Exists(e => e is ArmorRepairEffect)) return EnemyIntentType.RepairArmor;
                return IsSelfTargetSkill(skill) ? EnemyIntentType.Buff : EnemyIntentType.Debuff;
            default:
                return EnemyIntentType.None;
        }
    }

    private string BuildOffensiveSubTag(SkillData skill)
    {
        if (skill == null || skill.effects == null) return "";
        foreach (var eff in skill.effects)
        {
            if (eff is ApplyStatusEffect ase && !ase.applyToSelf) return GetStatusDisplayName(ase.statusType);
            if (eff is ApplyStatusOnHitLevelEffect hse) return GetStatusDisplayName(hse.statusType);
            if (eff is AntiShieldDamageEffect) return "碎甲";
        }
        return "";
    }

    public void RefreshCurrentEnemyIntentDisplay()
    {
        if (!useFusionModeV2 || currentEnemyIntent == null) return;
        BuildCurrentEnemyIntentSnapshot();
        NotifyEnemyIntentUpdated();
    }

    public void NotifyEnemyIntentUpdated()
    {
        if (enemyIntentUI != null)
        {
            enemyIntentUI.BindEnemyVisual(enemyEntity);
            enemyIntentUI.RefreshIntent(currentEnemyIntent);
        }
        OnEnemyIntentUpdated?.Invoke(currentEnemyIntent);
    }

    /// <summary>
    /// M-02: 方向 B 回合初敌方预决策出 Defend / Dodge 明牌意图后，立即激活当回合 tempDamageReduction / tempHitWidthModifier，
    /// 确保玩家在 PlayerAction 阶段出刀时立即面对敌方真实架防减伤与闪避区间修正（而非等到 EnemyAction 写入后下回合初即清零）。
    /// </summary>
    public void ApplyEnemyTurnStartDefensiveIntent()
    {
        if (!useFusionModeV2 || enemyEntity == null || currentEnemyIntent == null) return;
        SkillSlot mainSlot = currentEnemyIntent.mainSkill;
        if (mainSlot == null || mainSlot.skillData == null) return;

        SkillData skill = mainSlot.skillData;
        int lvl = mainSlot.level;

        if (skill.skillType == SkillType.Defend)
        {
            int equipBonus = GetSkillTypeBonus(enemyEntity, SkillType.Defend);
            int endDiv = Mathf.Max(1, CombatMath.ActiveConfig.endurancePerDefendBonus);
            float defVal = skill.GetBasicDefend(lvl) + enemyEntity.GetFinalEndurance() / endDiv + equipBonus;
            enemyEntity.tempDamageReduction += defVal;
            enemyEntity.tempHitWidthModifier += skill.GetHitAmend(lvl);
            if (defVal > 0f)
                SpawnGeneralPopup(false, $"<color=#F2C14E>架防 +{Mathf.RoundToInt(defVal)}</color>");
        }
        else if (skill.skillType == SkillType.Dodge)
        {
            float agileBonus = enemyEntity.activeStatuses.ContainsKey(StatusType.Agile) ? 6f : 0f;
            float equipBonus = GetSkillTypeBonus(enemyEntity, SkillType.Dodge);
            float widthMod = skill.GetHitAmend(lvl) - Mathf.FloorToInt(enemyEntity.GetFinalMentality() / 4f) * 3f - agileBonus - equipBonus;
            enemyEntity.tempHitWidthModifier += widthMod;
            SpawnGeneralPopup(false, "<color=#EAE6DC>身法戒备</color>");
        }
    }

    // ==========================================
    // Legacy & Shared Methods
    // ==========================================

    public void OnPlayerSelectedAction() { }

    public void OnPlayerActionConfirmed(SkillSlot mainSkill, SkillSlot subSkill, bool isAutoCast = false)
    {
        if (useFusionModeV2 && currentState is PlayerActionState)
        {
            // 若旧 ActionPanelUI 回调到这里，自动桥接到 V2 执行流
            if (subSkill != null) ExecutePlayerSkillV2(subSkill, isAutoCast);
            if (mainSkill != null && currentState is PlayerActionState) ExecutePlayerSkillV2(mainSkill, isAutoCast);
            return;
        }

        playerEntity.ResetTurnData();
        enemyEntity.ResetTurnData();

        currentPlayerSkill = mainSkill;
        currentPlayerSubSkill = subSkill;

        if (hyperSenseTipNode != null) hyperSenseTipNode.SetActive(false);

        if (enemyEntity.runtimeSkills != null && enemyEntity.runtimeSkills.Count > 0)
        {
            foreach (var slot in enemyEntity.runtimeSkills)
            {
                if (slot != null && (slot == currentEnemySkill || slot == currentEnemySubSkill))
                {
                    if (enemyEntity.skillConsecutiveUses.ContainsKey(slot)) enemyEntity.skillConsecutiveUses[slot]++;
                    else enemyEntity.skillConsecutiveUses[slot] = 1;
                }
                else if (slot != null)
                {
                    enemyEntity.skillConsecutiveUses[slot] = 0;
                }
            }
        }

        bool isBothDefensive = false;
        if (currentPlayerSkill != null && currentEnemySkill != null)
        {
            var pType = currentPlayerSkill.skillData.skillType;
            var eType = currentEnemySkill.skillData.skillType;
            if ((pType == SkillType.Defend || pType == SkillType.Dodge) && (eType == SkillType.Defend || eType == SkillType.Dodge))
                isBothDefensive = true;
        }

        if (currentPlayerSkill != null)
        {
            int cost = isAutoCast ? 0 : (isBothDefensive ? 0 : GetActualSkillCost(playerEntity, currentPlayerSkill, currentPlayerSubSkill));
            playerEntity.ConsumeStamina(cost);
            if (currentPlayerSkill.skillData.skillType == SkillType.Attack) playerEntity.hasUsedAttackSkillInThisBattle = true;
        }
        if (currentPlayerSubSkill != null)
        {
            playerEntity.ConsumeStamina(GetActualSkillCost(playerEntity, currentPlayerSubSkill));
            if (currentPlayerSubSkill.skillData.skillType == SkillType.Attack) playerEntity.hasUsedAttackSkillInThisBattle = true;
        }
        if (currentEnemySkill != null)
        {
            int cost = isBothDefensive ? 0 : GetActualSkillCost(enemyEntity, currentEnemySkill, currentEnemySubSkill);
            enemyEntity.ConsumeStamina(cost);
            if (currentEnemySkill.skillData.skillType == SkillType.Attack) enemyEntity.hasUsedAttackSkillInThisBattle = true;
        }
        if (currentEnemySubSkill != null)
        {
            enemyEntity.ConsumeStamina(GetActualSkillCost(enemyEntity, currentEnemySubSkill));
            if (currentEnemySubSkill.skillData.skillType == SkillType.Attack) enemyEntity.hasUsedAttackSkillInThisBattle = true;
        }

        void ApplySpikesDamage(BattleEntity entity, SkillSlot skill)
        {
            if (skill != null && entity.activeStatuses.ContainsKey(StatusType.Spikes) &&
                (skill.skillData.skillType == SkillType.Attack || skill.skillData.skillType == SkillType.Dodge))
            {
                if (entity.TakeDamage(5)) SpawnGeneralPopup(entity.isPlayer, "<color=#D93829>扎伤 -5</color>");
            }
        }

        ApplySpikesDamage(playerEntity, currentPlayerSkill);
        ApplySpikesDamage(enemyEntity, currentEnemySkill);

        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            ChangeState(new BattleEndState(this));
            return;
        }

        ChangeState(new ActionBroadcastState(this));
    }

    public void ExecuteSecondaryActionPublic(BattleEntity user, BattleEntity target, SkillSlot slot)
    {
        ExecuteSecondaryAction(user, target, slot);
    }

    private void ApplyNonAttackSkills(BattleEntity entity, SkillSlot slot)
    {
        if (slot == null || slot.skillData == null) return;

        if (slot.skillData.skillType == SkillType.Defend)
        {
            if (slot.skillData.skillName == "力竭" || slot.skillData.skillName == "空过" || slot.skillData.skillName == "力竭/空过")
            {
                entity.tempDamageReduction = 0;
                entity.tempHitWidthModifier = slot.skillData.GetHitAmend(slot.level);
            }
            else
            {
                int equipBonus = GetSkillTypeBonus(entity, SkillType.Defend);
                int endDiv = Mathf.Max(1, CombatMath.ActiveConfig.endurancePerDefendBonus);
                entity.tempDamageReduction = slot.skillData.GetBasicDefend(slot.level) + entity.GetFinalEndurance() / endDiv + equipBonus;
                entity.tempHitWidthModifier = slot.skillData.GetHitAmend(slot.level);
            }
        }
        else if (slot.skillData.skillType == SkillType.Dodge)
        {
            float agileBonus = entity.activeStatuses.ContainsKey(StatusType.Agile) ? 6f : 0f;
            float equipBonus = GetSkillTypeBonus(entity, SkillType.Dodge);
            entity.tempHitWidthModifier = slot.skillData.GetHitAmend(slot.level) - Mathf.FloorToInt(entity.GetFinalMentality() / 4f) * 3f - agileBonus - equipBonus;
        }

        if (slot.skillData.effects != null && slot.skillData.effects.Count > 0)
        {
            BattleEntity target = (entity == playerEntity) ? enemyEntity : playerEntity;
            foreach (var effect in slot.skillData.effects)
            {
                if (effect != null)
                {
                    currentExecutingSkill = slot;
                    effect.Execute(entity, target, this, slot.level);
                    currentExecutingSkill = null;
                }
            }
        }
    }

    private void ExecuteSecondaryAction(BattleEntity user, BattleEntity target, SkillSlot slot)
    {
        if (slot == null || slot.skillData == null) return;

        if (slot.skillData.skillType == SkillType.Item)
        {
            if (slot.quantity <= 0) return;
            slot.quantity--;
            if (slot.sourceSlot != null)
            {
                slot.sourceSlot.quantity--;
                if (slot.sourceSlot.quantity <= 0 && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
                {
                    var profile = GameManager.Instance.playerProfile;
                    int idx = profile.equippedItems.IndexOf(slot.sourceSlot);
                    if (idx != -1) profile.equippedItems[idx] = null;
                }
            }
        }

        if (slot.skillData.castEffectPrefab != null)
        {
            Transform effectTarget = IsSelfTargetSkill(slot.skillData) ? user.transform : target.transform;
            SpawnCastEffect(effectTarget, slot.skillData.castEffectPrefab, slot.skillData.castSoundEffect);
        }

        if (slot.skillData.effects != null)
        {
            foreach (var effect in slot.skillData.effects)
            {
                if (effect == null) continue;
                if (effect.IsHarmfulToTarget() && target != null && target.isImmuneToSubSkills)
                {
                    SpawnGeneralPopup(target.isPlayer, "<color=#EAE6DC>化劲免疫!</color>");
                    continue;
                }
                currentExecutingSkill = slot;
                effect.Execute(user, target, this, slot.level);
                currentExecutingSkill = null;
            }
        }
    }

    public void SpawnDamagePopup(bool isPlayerTakingDamage, string textContent, int hitLevel)
    {
        GameObject prefabToSpawn = (hitLevel >= 2) ? critDamagePrefab : normalDamagePrefab;
        if (prefabToSpawn == null) return;
        if (prefabToSpawn.GetComponent<DamagePopup>() == null)
        {
            Debug.LogWarning($"[BattleManager] {prefabToSpawn.name} 缺少 DamagePopup 组件，已跳过生成以防占位气泡残留。");
            return;
        }

        Transform targetAnchor = isPlayerTakingDamage ? playerDamageAnchor : enemyDamageAnchor;
        if (targetAnchor == null) return;

        GameObject popupObj = Instantiate(prefabToSpawn, targetAnchor);
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();
        if (popup == null)
        {
            Destroy(popupObj);
            return;
        }
        float jitterX = UnityEngine.Random.Range(-36f, 36f);
        RegisterAndPositionPopup(isPlayerTakingDamage, targetAnchor, popup, jitterX);
        popup.Setup(textContent);
    }

    public void SpawnRecoverPopup(bool isPlayer, string textContent, bool isHp)
    {
        if (infoPopupPrefab == null) return;
        if (infoPopupPrefab.GetComponent<DamagePopup>() == null)
        {
            Debug.LogWarning($"[BattleManager] infoPopupPrefab ({infoPopupPrefab.name}) 缺少 DamagePopup 组件，已跳过生成以防占位气泡残留。");
            return;
        }
        Transform targetAnchor = isPlayer ? playerRecoverAnchor : enemyRecoverAnchor;
        if (targetAnchor == null) return;

        GameObject popupObj = Instantiate(infoPopupPrefab, targetAnchor);
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();
        if (popup == null)
        {
            Destroy(popupObj);
            return;
        }
        RegisterAndPositionPopup(isPlayer, targetAnchor, popup, 0f);
        popup.Setup(textContent);
    }

    public void SpawnGeneralPopup(bool isPlayer, string textContent)
    {
        if (infoPopupPrefab == null) return;
        if (infoPopupPrefab.GetComponent<DamagePopup>() == null)
        {
            Debug.LogWarning($"[BattleManager] infoPopupPrefab ({infoPopupPrefab.name}) 缺少 DamagePopup 组件，已跳过生成以防占位气泡残留。");
            return;
        }
        Transform targetAnchor = isPlayer ? playerGeneralAnchor : enemyGeneralAnchor;
        if (targetAnchor == null) return;

        GameObject popupObj = Instantiate(infoPopupPrefab, targetAnchor);
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();
        if (popup == null)
        {
            Destroy(popupObj);
            return;
        }
        RegisterAndPositionPopup(isPlayer, targetAnchor, popup, 0f);
        popup.Setup(textContent);
    }

    /// <summary>
    /// P2-A #9：将新飘字落位到角色头顶上方（Boss/高立绘动态额外抬高），并把同侧已有旧飘字链式瞬时上推 >= 48px，消除重叠。
    /// </summary>
    private void RegisterAndPositionPopup(bool isPlayerSide, Transform targetAnchor, DamagePopup popup, float horizontalJitter)
    {
        if (targetAnchor == null || popup == null) return;
        RectTransform rt = popup.transform as RectTransform;
        if (rt == null)
        {
            popup.transform.localPosition = new Vector3(horizontalJitter, 0f, 0f);
            return;
        }

        List<RectTransform> sideList = isPlayerSide ? activePlayerPopups : activeEnemyPopups;
        sideList.RemoveAll(item => item == null);

        bool anchorHasLayout = targetAnchor.GetComponent<UnityEngine.UI.LayoutGroup>() != null;
        if (!anchorHasLayout)
        {
            BattleEntity entity = isPlayerSide ? playerEntity : enemyEntity;
            float localSpawnY = ComputePopupHeadLiftLocalY(entity, targetAnchor, isPlayerSide);
            rt.localPosition = new Vector3(horizontalJitter, localSpawnY, 0f);

            RectTransform commonSpace = targetAnchor.parent as RectTransform;
            if (commonSpace != null)
            {
                float newSpaceY = commonSpace.InverseTransformPoint(rt.position).y;
                var existing = new List<KeyValuePair<RectTransform, float>>();
                for (int i = 0; i < sideList.Count; i++)
                {
                    RectTransform ex = sideList[i];
                    if (ex == null) continue;
                    if (ex.parent != null && ex.parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null) continue;
                    existing.Add(new KeyValuePair<RectTransform, float>(ex, commonSpace.InverseTransformPoint(ex.position).y));
                }

                existing.Sort((a, b) => a.Value.CompareTo(b.Value));

                float minRequiredY = newSpaceY + PopupMinVerticalSpacing;
                bool pushing = false;
                for (int i = 0; i < existing.Count; i++)
                {
                    RectTransform ex = existing[i].Key;
                    float exY = existing[i].Value;
                    if (!pushing && exY > newSpaceY - PopupMinVerticalSpacing)
                        pushing = true;

                    if (pushing)
                    {
                        if (exY < minRequiredY)
                        {
                            Vector3 spacePos = commonSpace.InverseTransformPoint(ex.position);
                            spacePos.y = minRequiredY;
                            ex.position = commonSpace.TransformPoint(spacePos);
                            exY = minRequiredY;
                        }
                        minRequiredY = exY + PopupMinVerticalSpacing;
                    }
                }
            }
        }

        sideList.Add(rt);
        popup.onDestroyed += (destroyedRt) => sideList.Remove(destroyedRt);
    }

    private float ComputePopupHeadLiftLocalY(BattleEntity entity, Transform targetAnchor, bool isPlayerSide)
    {
        bool isTallOrBoss = entity != null && entity.roleData != null &&
                            (entity.roleData.IsAnyBoss || (entity.roleData.roleModel != null && entity.roleData.roleModel.rect.height > 90f));
        float fallbackLift = isTallOrBoss ? PopupBossExtraHeadLiftY : PopupBaseHeadLiftY;

        Canvas rootCanvas = targetAnchor.GetComponentInParent<Canvas>();
        RectTransform canvasRt = rootCanvas != null ? rootCanvas.transform as RectTransform : targetAnchor.parent as RectTransform;
        Camera canvasCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        // P2-A-Polish：敌方飘字避让已抬升的 UI_EnemyIntent_V2 意图框，防止与庞三等头顶意图重叠
        float minIntentAvoidCanvasY = float.NegativeInfinity;
        if (!isPlayerSide && enemyIntentUI != null && enemyIntentUI.gameObject.activeInHierarchy &&
            (enemyIntentUI.intentRoot == null || enemyIntentUI.intentRoot.activeInHierarchy) &&
            canvasRt != null)
        {
            RectTransform intentRt = (enemyIntentUI.intentRoot != null &&
                                      enemyIntentUI.intentRoot.transform is RectTransform ir &&
                                      ir.rect.height > 1f)
                ? ir
                : (enemyIntentUI.transform as RectTransform);
            if (intentRt != null)
            {
                Vector3 topWorld = intentRt.TransformPoint(new Vector3(0f, intentRt.rect.yMax, 0f));
                float intentTopCanvasY = canvasRt.InverseTransformPoint(topWorld).y - canvasRt.rect.yMin;
                minIntentAvoidCanvasY = intentTopCanvasY + 36f;
            }
        }

        if (entity != null && Camera.main != null && canvasRt != null)
        {
            SpriteRenderer[] renderers = entity.GetComponentsInChildren<SpriteRenderer>(false);
            SpriteRenderer best = null;
            float bestHeight = 0f;
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (sr == null || !sr.enabled || sr.sprite == null) continue;
                string n = sr.gameObject.name;
                if (n.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("VFX", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                if (sr.bounds.size.y > bestHeight)
                {
                    bestHeight = sr.bounds.size.y;
                    best = sr;
                }
            }

            if (best != null)
            {
                Vector3 headWorld = new Vector3(best.bounds.center.x, best.bounds.max.y, best.bounds.center.z);
                Vector2 screenPos = Camera.main.WorldToScreenPoint(headWorld);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPos, canvasCam, out Vector2 canvasLocal))
                {
                    float headCanvasY = (canvasLocal.y - canvasRt.rect.yMin) + 48f;
                    if (!float.IsNegativeInfinity(minIntentAvoidCanvasY))
                        headCanvasY = Mathf.Max(headCanvasY, minIntentAvoidCanvasY);
                    headCanvasY = Mathf.Min(PopupMaxCanvasY, headCanvasY);
                    Vector3 clampedWorld = canvasRt.TransformPoint(new Vector3(canvasLocal.x, canvasRt.rect.yMin + headCanvasY, 0f));
                    return targetAnchor.InverseTransformPoint(clampedWorld).y;
                }
            }
        }

        if (canvasRt != null)
        {
            Vector3 candidateWorld = targetAnchor.TransformPoint(new Vector3(0f, fallbackLift, 0f));
            Vector3 candidateCanvasLocal = canvasRt.InverseTransformPoint(candidateWorld);
            float candidateCanvasY = candidateCanvasLocal.y - canvasRt.rect.yMin;
            float targetCanvasY = candidateCanvasY;
            if (!float.IsNegativeInfinity(minIntentAvoidCanvasY))
                targetCanvasY = Mathf.Max(targetCanvasY, minIntentAvoidCanvasY);
            targetCanvasY = Mathf.Min(PopupMaxCanvasY, targetCanvasY);
            if (!Mathf.Approximately(targetCanvasY, candidateCanvasY))
            {
                Vector3 clampedWorld = canvasRt.TransformPoint(new Vector3(candidateCanvasLocal.x, canvasRt.rect.yMin + targetCanvasY, 0f));
                return targetAnchor.InverseTransformPoint(clampedWorld).y;
            }
        }

        return fallbackLift;
    }

    private string GetSkillNameColored(SkillData skill)
    {
        if (skill == null) return "???";
        string colorHex = GetSkillColorHex(skill);
        return $"<color={colorHex}>《{skill.skillName}》</color>";
    }

    private void SpawnActionInfo(Transform anchor, string text)
    {
        if (actionInfoPrefab == null || anchor == null) return;
        if (actionInfoPrefab.GetComponent<ActionInfoPopup>() == null)
        {
            Debug.LogWarning($"[BattleManager] actionInfoPrefab ({actionInfoPrefab.name}) 缺少 ActionInfoPopup 组件，已跳过生成以防占位气泡残留。");
            return;
        }
        GameObject obj = Instantiate(actionInfoPrefab, anchor);
        obj.transform.localPosition = Vector3.zero;
        ActionInfoPopup popup = obj.GetComponent<ActionInfoPopup>();
        if (popup == null)
        {
            Destroy(obj);
            return;
        }
        popup.Setup(text);
    }

    public void ClearAllPopups()
    {
        ResetHitStop();
        activePlayerPopups.Clear();
        activeEnemyPopups.Clear();

        Transform[] allAnchors = new Transform[]
        {
            playerGeneralAnchor, enemyGeneralAnchor,
            playerDamageAnchor, enemyDamageAnchor,
            playerRecoverAnchor, enemyRecoverAnchor,
            playerActionInfoAnchor, enemyActionInfoAnchor
        };

        foreach (var anchor in allAnchors)
        {
            if (anchor == null) continue;
            foreach (Transform child in anchor) Destroy(child.gameObject);
        }
    }

    public void SpawnHitEffect(Transform characterRoot, SectionLevel? hitLevel = null)
    {
        GameObject effectPrefab = hitEffectPrefab;
        if (hitLevel.HasValue && leveledHitEffectPrefabs != null)
        {
            int levelInt = (int)hitLevel.Value;
            if (levelInt >= 0 && levelInt < leveledHitEffectPrefabs.Length && leveledHitEffectPrefabs[levelInt] != null)
                effectPrefab = leveledHitEffectPrefabs[levelInt];
        }

        if (effectPrefab == null || characterRoot == null) return;
        Transform spawnPoint = characterRoot.Find("Effect Point") ?? characterRoot;
        GameObject effect = Instantiate(effectPrefab, spawnPoint);
        effect.transform.localPosition = Vector3.zero;
        Destroy(effect, hitEffectLifeTime);
    }

    public void SpawnCastEffect(Transform characterRoot, GameObject effectPrefab, AudioClip soundEffect = null)
    {
        if (effectPrefab == null || characterRoot == null) return;
        Transform spawnPoint = characterRoot.Find("Effect Point") ?? characterRoot;
        GameObject effect = Instantiate(effectPrefab, spawnPoint);
        effect.transform.localPosition = Vector3.zero;

        if (soundEffect != null && AudioManager.Instance != null) AudioManager.Instance.PlaySFX(soundEffect);

        float destroyDelay = 2f;
        Animator anim = effect.GetComponentInChildren<Animator>();
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            AnimationClip[] clips = anim.runtimeAnimatorController.animationClips;
            if (clips != null && clips.Length > 0)
            {
                float maxLength = 0f;
                foreach (var clip in clips) if (clip.length > maxLength) maxLength = clip.length;
                destroyDelay = maxLength + 0.05f;
            }
        }
        Destroy(effect, destroyDelay);
    }

    public int GetActualSkillCost(BattleEntity entity, SkillSlot slot, SkillSlot pairedSubSkill = null)
    {
        if (entity == null || slot == null || slot.skillData == null) return 0;
        if (slot.skillData.skillName == "力竭" || slot.skillData.skillName == "空过" || slot.skillData.skillName == "力竭/空过")
            return 0;

        int cost = slot.skillData.GetStaminaCost(slot.level);

        bool hasAgile = entity.activeStatuses.ContainsKey(StatusType.Agile);
        bool hasExcited = entity.activeStatuses.ContainsKey(StatusType.Excited);
        bool hasOverdrawn = entity.activeStatuses.ContainsKey(StatusType.Overdrawn);
        bool hasUltInstinct = entity.activeStatuses.ContainsKey(StatusType.UltInstinct);

        if (pairedSubSkill != null && pairedSubSkill.skillData != null && pairedSubSkill.skillData.effects != null)
        {
            foreach (var effect in pairedSubSkill.skillData.effects)
            {
                if (effect is ApplyStatusEffect se && se.applyToSelf)
                {
                    if (se.statusType == StatusType.Agile) hasAgile = true;
                    if (se.statusType == StatusType.Excited) hasExcited = true;
                    if (se.statusType == StatusType.Overdrawn) hasOverdrawn = true;
                    if (se.statusType == StatusType.UltInstinct) hasUltInstinct = true;
                }
            }
        }

        if (hasOverdrawn) return 0;
        if (hasExcited) cost += 1;
        if (slot.skillData.skillType == SkillType.Dodge && hasAgile) cost = Mathf.Max(0, cost - 1);
        if (slot.skillData.skillType == SkillType.Attack && hasUltInstinct) cost = Mathf.Max(0, cost - 1);

        if (entity.activeStatuses.ContainsKey(StatusType.Paralyzed) &&
            (slot.skillData.skillType == SkillType.Attack || slot.skillData.skillType == SkillType.Dodge))
            cost += 4;

        if (slot.skillData.skillType == SkillType.Special &&
            entity.HasEquipEffect<ReduceSpecialSkillCostEquipEffect>(out var reduceCostEff))
            cost = Mathf.Max(0, cost - reduceCostEff.costReduction);

        if (slot.skillData.skillType == SkillType.Attack && !entity.hasUsedAttackSkillInThisBattle &&
            entity.HasEquipEffect<FirstAttackSkillCostReductionEquipEffect>(out var firstAttackEff))
            cost = Mathf.Max(0, cost - firstAttackEff.costReduction);

        var skillType = slot.skillData.skillType;
        if ((skillType == SkillType.Attack || skillType == SkillType.Dodge) && entity.isPlayer)
        {
            cost = Mathf.Max(0, cost + CombatMath.ActiveConfig.GetLoadStaminaCostMod(entity.GetEffectiveLoadState()));
        }

        BattleEntity opponent = (entity == playerEntity) ? enemyEntity : playerEntity;
        if (opponent != null && opponent.activeStatuses.ContainsKey(StatusType.Oppression))
            cost += 1;

        return Mathf.Max(0, cost);
    }

    private SkillSlot SelectSkillByWeight(List<KeyValuePair<SkillSlot, int>> weightedSkills)
    {
        if (weightedSkills == null || weightedSkills.Count == 0) return null;
        int totalWeight = 0;
        foreach (var kvp in weightedSkills) totalWeight += kvp.Value;
        if (totalWeight <= 0) return null;

        int randomPoint = UnityEngine.Random.Range(0, totalWeight);
        int currentSum = 0;
        foreach (var kvp in weightedSkills)
        {
            currentSum += kvp.Value;
            if (randomPoint < currentSum) return kvp.Key;
        }
        return weightedSkills[weightedSkills.Count - 1].Key;
    }

    public void ShowBroadcast(string msg)
    {
        if (broadcastUIRoot != null) broadcastUIRoot.SetActive(true);
        if (broadcastText != null) broadcastText.text = msg;
        Debug.Log($"<color=#F2C14E>[广播] {msg}</color>");
    }

    public void HideBroadcast()
    {
        if (broadcastUIRoot != null) broadcastUIRoot.SetActive(false);
    }

    private bool IsSelfTargetSkill(SkillData skill)
    {
        if (skill == null || skill.effects == null || skill.effects.Count == 0) return true;
        foreach (var effect in skill.effects)
            if (effect != null && effect.IsHarmfulToTarget()) return false;
        return true;
    }

    public IEnumerator RoutineActionBroadcast()
    {
        bool pSubIsSelf = currentPlayerSubSkill != null && IsSelfTargetSkill(currentPlayerSubSkill.skillData);
        bool eSubIsSelf = currentEnemySubSkill != null && IsSelfTargetSkill(currentEnemySubSkill.skillData);

        bool pHasSelfSub = currentPlayerSubSkill != null && pSubIsSelf;
        bool eHasSelfSub = currentEnemySubSkill != null && eSubIsSelf;
        if (pHasSelfSub || eHasSelfSub)
        {
            if (pHasSelfSub) SpawnActionInfo(playerActionInfoAnchor, $"使用{GetSkillNameColored(currentPlayerSubSkill.skillData)}");
            if (eHasSelfSub) SpawnActionInfo(enemyActionInfoAnchor, $"使用{GetSkillNameColored(currentEnemySubSkill.skillData)}");
            yield return new WaitForSeconds(0.8f);
            if (pHasSelfSub) ExecuteSecondaryAction(playerEntity, enemyEntity, currentPlayerSubSkill);
            if (eHasSelfSub) ExecuteSecondaryAction(enemyEntity, playerEntity, currentEnemySubSkill);
            yield return new WaitForSeconds(0.4f);
            if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0) { ChangeState(new BattleEndState(this)); yield break; }
        }

        bool pDefends = currentPlayerSkill != null && currentPlayerSkill.skillData != null &&
                        (currentPlayerSkill.skillData.skillType == SkillType.Defend || currentPlayerSkill.skillData.skillType == SkillType.Dodge);
        bool eDefends = currentEnemySkill != null && currentEnemySkill.skillData != null &&
                        (currentEnemySkill.skillData.skillType == SkillType.Defend || currentEnemySkill.skillData.skillType == SkillType.Dodge);
        if (pDefends || eDefends)
        {
            if (pDefends) SpawnActionInfo(playerActionInfoAnchor, $"使用{GetSkillNameColored(currentPlayerSkill.skillData)}");
            if (eDefends) SpawnActionInfo(enemyActionInfoAnchor, $"使用{GetSkillNameColored(currentEnemySkill.skillData)}");
            yield return new WaitForSeconds(0.8f);
            if (pDefends) ApplyNonAttackSkills(playerEntity, currentPlayerSkill);
            if (eDefends) ApplyNonAttackSkills(enemyEntity, currentEnemySkill);
            yield return new WaitForSeconds(0.4f);
            if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0) { ChangeState(new BattleEndState(this)); yield break; }
        }

        bool pHasHarmSub = currentPlayerSubSkill != null && !pSubIsSelf;
        bool eHasHarmSub = currentEnemySubSkill != null && !eSubIsSelf;
        if (pHasHarmSub || eHasHarmSub)
        {
            if (pHasHarmSub) SpawnActionInfo(playerActionInfoAnchor, $"使用{GetSkillNameColored(currentPlayerSubSkill.skillData)}");
            if (eHasHarmSub) SpawnActionInfo(enemyActionInfoAnchor, $"使用{GetSkillNameColored(currentEnemySubSkill.skillData)}");
            yield return new WaitForSeconds(0.8f);
            if (pHasHarmSub) ExecuteSecondaryAction(playerEntity, enemyEntity, currentPlayerSubSkill);
            if (eHasHarmSub) ExecuteSecondaryAction(enemyEntity, playerEntity, currentEnemySubSkill);
            yield return new WaitForSeconds(0.4f);
            if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0) { ChangeState(new BattleEndState(this)); yield break; }
        }

        isPlayerAttackResolved = false;
        isEnemyAttackResolved = false;

        bool pAttacks = currentPlayerSkill != null && currentPlayerSkill.skillData != null && currentPlayerSkill.skillData.skillType == SkillType.Attack;
        bool eAttacks = currentEnemySkill != null && currentEnemySkill.skillData != null && currentEnemySkill.skillData.skillType == SkillType.Attack;

        bool pIsChargingTurn1 = false;
        if (pAttacks) TryProcessChargeAttack(playerEntity, currentPlayerSkill, true, out pIsChargingTurn1);
        bool eIsChargingTurn1 = false;
        if (eAttacks) TryProcessChargeAttack(enemyEntity, currentEnemySkill, true, out eIsChargingTurn1);

        if (pAttacks || eAttacks)
        {
            if (pAttacks) SpawnActionInfo(playerActionInfoAnchor, pIsChargingTurn1 ? "<color=#E88B2E>正在蓄力...</color>" : $"发动{GetSkillNameColored(currentPlayerSkill.skillData)}");
            if (eAttacks) SpawnActionInfo(enemyActionInfoAnchor, eIsChargingTurn1 ? "<color=#E88B2E>正在蓄力...</color>" : $"发动{GetSkillNameColored(currentEnemySkill.skillData)}");
            yield return new WaitForSeconds(1.0f);
        }

        ProceedNextAttack();
    }

    public void ProceedNextAttack()
    {
        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            CheckBattleEndOrNextTurn();
            return;
        }

        if (!isPlayerAttackResolved && currentPlayerSkill != null && currentPlayerSkill.skillData != null && currentPlayerSkill.skillData.skillType == SkillType.Attack)
        {
            isPlayerAttackResolved = true;
            if (TryProcessChargeAttack(playerEntity, currentPlayerSkill, false, out bool isChargingNow) && isChargingNow)
            {
                ProceedNextAttack();
                return;
            }
            ChangeState(new HitBarActionState(this));
            return;
        }

        if (!isEnemyAttackResolved && currentEnemySkill != null && currentEnemySkill.skillData != null && currentEnemySkill.skillData.skillType == SkillType.Attack)
        {
            isEnemyAttackResolved = true;
            if (TryProcessChargeAttack(enemyEntity, currentEnemySkill, false, out bool isChargingNow) && isChargingNow)
            {
                ProceedNextAttack();
                return;
            }
            ChangeState(new EnemyActionState(this));
            return;
        }

        CheckBattleEndOrNextTurn();
    }

    private bool TryProcessChargeAttack(BattleEntity entity, SkillSlot skill, bool isCheckOnly, out bool isChargingNow)
    {
        isChargingNow = false;
        if (skill == null || skill.skillData == null || skill.skillData.effects == null) return false;

        ChargeAttackEffect chargeEffect = null;
        foreach (var effect in skill.skillData.effects)
        {
            if (effect is ChargeAttackEffect ce) { chargeEffect = ce; break; }
        }

        if (chargeEffect != null)
        {
            if (!entity.activeStatuses.ContainsKey(StatusType.Charging))
            {
                isChargingNow = true;
                if (!isCheckOnly)
                {
                    entity.AddStatus(StatusType.Charging, 2);
                    entity.lockedNextTurnSkill = skill;
                    int idx = Mathf.Clamp(skill.level - 1, 0, Mathf.Max(0, chargeEffect.defenseWidthModifiers.Length - 1));
                    float modifier = chargeEffect.defenseWidthModifiers.Length > 0 ? chargeEffect.defenseWidthModifiers[idx] : 0;
                    entity.tempHitWidthModifier += modifier;

                    // P1-Batch1：蓄力当回合赋予临时架防减伤（如 SK-STM-08 炽汽贯甲 +10/+12/+15）
                    int defBonus = chargeEffect.GetChargeDefendBonus(skill.level);
                    if (defBonus > 0)
                    {
                        entity.tempDamageReduction += defBonus;
                        SpawnGeneralPopup(entity.isPlayer, $"<color=#F2C14E>蓄势架防 +{defBonus}</color>");
                    }
                }
                return true;
            }
            else
            {
                if (!isCheckOnly) entity.RemoveStatus(StatusType.Charging, true);
                return true;
            }
        }
        return false;
    }

    public void CheckBattleEndOrNextTurn()
    {
        HideBroadcast();
        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            ChangeState(new BattleEndState(this));
            return;
        }
        playerEntity.RecoverStamina();
        enemyEntity.RecoverStamina();

        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            ChangeState(new BattleEndState(this));
            return;
        }
        ChangeState(new PreparationState(this));
    }

    /// <summary>
    /// 修复基线隐患 #1：此处只传递数据、问心标记、关序与雾带开关并切入 BattleInitState，
    /// 彻底杜绝与 BattleInitState.Enter() 双重 Initialize / BindEntity 的 Bug！
    /// </summary>
    public void SetupNewBattle(RoleData playerData, RoleData enemyData, bool inquiryWeakened = false, int stageOrder = 1, bool enableStageMist = true, bool isEliteCombat = false)
    {
        pendingPlayerRoleData = playerData;
        pendingEnemyRoleData = enemyData;
        isPendingInquiryWeakened = inquiryWeakened;
        pendingStageOrder = Mathf.Clamp(stageOrder, 1, 4);
        pendingEnableStageMist = enableStageMist;
        isPendingEliteCombat = isEliteCombat;

        CheckFirstTimeBattleTutorial();
        ChangeState(new BattleInitState(this));
    }

    public void ApplyStageMistVisibility(bool enableMist)
    {
        if (stageMistOverlayRoot != null)
        {
            stageMistOverlayRoot.SetActive(enableMist);
        }
    }

    public int TriggerEquipEffects(BattleEntity entity, EquipTriggerTiming timing, SectionLevel? hitLevel)
    {
        if (entity == null) return 0;
        int totalMod = 0;
        foreach (var eq in entity.GetAllActiveEquips())
            totalMod += RunEquipEffect(entity, eq, timing, hitLevel);
        return totalMod;
    }

    private int RunEquipEffect(BattleEntity wearer, EquipmentData equip, EquipTriggerTiming timing, SectionLevel? hitLevel)
    {
        if (equip == null || equip.equipEffects == null) return 0;
        int mod = 0;
        BattleEntity opponent = (wearer == playerEntity) ? enemyEntity : playerEntity;
        foreach (var effect in equip.equipEffects)
        {
            if (effect != null && effect.triggerTiming == timing)
                mod += effect.Execute(wearer, opponent, hitLevel, this);
        }
        return mod;
    }

    public int GetSkillTypeBonus(BattleEntity entity, SkillType type)
    {
        if (entity == null) return 0;
        int totalBonus = 0;
        foreach (var equip in entity.GetAllActiveEquips())
        {
            if (equip == null || equip.equipEffects == null) continue;
            foreach (var effect in equip.equipEffects)
            {
                if (effect is SkillTypeModifierEquipEffect mod && mod.targetSkillType == type)
                    totalBonus += mod.bonusValue;
            }
        }
        return totalBonus;
    }

    private void CloseTutorialPanel()
    {
        if (battleTutorialPanel != null) battleTutorialPanel.SetActive(false);
        PlayerPrefs.SetInt("FirstTimeBattleTutorialShown", 1);
        PlayerPrefs.Save();
    }

    private void OpenTutorialPanel()
    {
        if (battleTutorialPanel != null) battleTutorialPanel.SetActive(true);
    }

    private void CheckFirstTimeBattleTutorial()
    {
        if (PlayerPrefs.GetInt("FirstTimeBattleTutorialShown", 0) == 0) OpenTutorialPanel();
        else if (battleTutorialPanel != null) battleTutorialPanel.SetActive(false);
    }

    // ==========================================
    // 剑心洞察 (Hyper-Sense 2.0) + 旧 UI 兼容
    // ==========================================

    private void FindHyperSenseUIElements()
    {
        // m-03: V2 融合模式下由 FlatActionBarUI 唯一托管 HyperSenseBtn 监听，避免与本类互相 RemoveAllListeners 冲突
        if (useFusionModeV2 && flatActionBarUI != null) return;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas != null)
        {
            Transform[] allTransforms = canvas.GetComponentsInChildren<Transform>(true);
            foreach (var t in allTransforms)
            {
                if (hyperSenseBtn == null && t.name == "HyperSenseBtn") hyperSenseBtn = t.GetComponent<UnityEngine.UI.Button>();
                else if (hyperSenseCountText == null && t.name == "HyperSenseCountText") hyperSenseCountText = t.GetComponent<UnityEngine.UI.Text>();
                else if (hyperSenseTipNode == null && t.name == "HyperSenseTipNode") hyperSenseTipNode = t.gameObject;
                else if (hyperSenseTipText == null && t.name == "HyperSenseTipText") hyperSenseTipText = t.GetComponent<UnityEngine.UI.Text>();
            }
        }

        if (hyperSenseBtn != null)
        {
            hyperSenseBtn.onClick.RemoveAllListeners();
            hyperSenseBtn.onClick.AddListener(UseHyperSense);
        }
    }

    public void InitHyperSense()
    {
        int maxCount = playerEntity != null ? playerEntity.GetFinalHyperSenseLimit() : 2;
        currentHyperSenseCount = maxCount;
        if (hyperSenseTipNode != null) hyperSenseTipNode.SetActive(false);
        UpdateHyperSenseUI();
    }

    public void RestoreHyperSense(int amount)
    {
        int maxCount = playerEntity != null ? playerEntity.GetFinalHyperSenseLimit() : 2;
        currentHyperSenseCount = Mathf.Min(maxCount, currentHyperSenseCount + amount);
        UpdateHyperSenseUI();
    }

    public void UpdateHyperSenseUI()
    {
        int maxCount = playerEntity != null ? playerEntity.GetFinalHyperSenseLimit() : 2;
        if (hyperSenseCountText != null) hyperSenseCountText.text = $"{currentHyperSenseCount}/{maxCount}";
        if (hyperSenseBtn != null)
            hyperSenseBtn.interactable = currentHyperSenseCount > 0 && (playerEntity == null || !playerEntity.isHyperSenseActiveThisTurn);
        if (flatActionBarUI != null) flatActionBarUI.RefreshUtilityButtons();
    }

    public void DecideEnemyAction()
    {
        currentEnemySkill = null;
        currentEnemySubSkill = null;

        if (enemyEntity.lockedNextTurnSkill != null)
        {
            currentEnemySkill = enemyEntity.lockedNextTurnSkill;
            enemyEntity.lockedNextTurnSkill = null;
            UpdateEnemyConsecutiveUses(currentEnemySkill);
            return;
        }

        // P1-Batch2：Boss 3 回合固定脚本（不受体力扣除卡死，严格迁入黄金循环）
        if (useFusionModeV2 && enemyEntity.roleData != null && enemyEntity.roleData.useFixedBossPattern)
        {
            var rd = enemyEntity.roleData;
            int turnIdx = Mathf.Max(0, currentTurnNumber - 1);
            int mod = turnIdx % 3;

            if (enemyEntity.isBossUltimateReady)
            {
                currentEnemySkill = FindEnemyUltimateSkillSlot() ?? PickFixedBossAttackSlot(rd);
            }
            else if (mod == 1)
            {
                currentEnemySkill = FindEnemySkillSlotById(rd.bossChargeSkillId) ?? PickFixedBossAttackSlot(rd);
            }
            else if (mod == 0)
            {
                bool canRepair = turnIdx > 0 &&
                                 enemyEntity.currentExtraLife < rd.bossRepairArmorThreshold &&
                                 !(enemyEntity.isInquiryWeakened && rd.inquiryDisablesRepair);
                currentEnemySkill = canRepair
                    ? (FindEnemySkillSlotById(rd.bossRepairSkillId) ?? PickFixedBossAttackSlot(rd))
                    : PickFixedBossAttackSlot(rd);
            }
            else
            {
                currentEnemySkill = PickFixedBossAttackSlot(rd);
            }

            currentEnemySubSkill = null;
            UpdateEnemyConsecutiveUses(currentEnemySkill);
            return;
        }

        if (enemyEntity.runtimeSkills != null && enemyEntity.runtimeSkills.Count > 0)
        {
            float hpPercentage = (float)enemyEntity.currentBasicLife / Mathf.Max(1, enemyEntity.GetFinalMaxLife());
            int phaseIndex = hpPercentage <= 0.25f ? 3 : (hpPercentage <= 0.50f ? 2 : (hpPercentage <= 0.75f ? 1 : 0));

            int maxArmor = enemyEntity.GetArmorMaxDurability();
            bool highArmorBlockRepair = useFusionModeV2 && maxArmor > 0 &&
                                        enemyEntity.currentExtraLife >= Mathf.CeilToInt(maxArmor * 0.70f);

            var validMainSkills = new List<KeyValuePair<SkillSlot, int>>();
            var fallbackRepairMainSkills = new List<KeyValuePair<SkillSlot, int>>();
            var validSubSkills = new List<KeyValuePair<SkillSlot, int>>();

            foreach (var slot in enemyEntity.runtimeSkills)
            {
                if (slot == null || slot.skillData == null) continue;
                if (GetActualSkillCost(enemyEntity, slot) > enemyEntity.currentStamina) continue;

                // 问心禁修壳（如 BS-02A）
                bool hasRepairEffect = slot.skillData.effects != null && slot.skillData.effects.Exists(e => e is ArmorRepairEffect);
                if (enemyEntity.isInquiryWeakened && enemyEntity.roleData != null && enemyEntity.roleData.inquiryDisablesRepair && hasRepairEffect)
                    continue;

                if (enemyEntity.activeStatuses.ContainsKey(StatusType.Onslaught) && slot.skillData.skillType != SkillType.Attack)
                    continue;

                int weight = 0;
                if (enemyEntity.runtimeSkillWeights != null && enemyEntity.runtimeSkillWeights.TryGetValue(slot, out int[] weights) &&
                    weights != null && weights.Length > phaseIndex)
                {
                    weight = weights[phaseIndex];
                }

                int consecutiveUses = 0;
                if (enemyEntity.skillConsecutiveUses != null) enemyEntity.skillConsecutiveUses.TryGetValue(slot, out consecutiveUses);
                if (consecutiveUses > 0 && weight > 0)
                {
                    for (int u = 0; u < consecutiveUses; u++) weight /= 2;
                    if (weight < 1) weight = 1;
                }

                if (weight > 0)
                {
                    NPCActionConfig actionCfg = null;
                    if (enemyEntity.runtimeNpcActionMap != null)
                        enemyEntity.runtimeNpcActionMap.TryGetValue(slot, out actionCfg);

                    // B-03: V2 模式下，若 runtimeNpcActionMap 显式标注主意图为 Charge / RepairArmor / Buff / Debuff，允许 Special 招式进入 validMainSkills 参与主意图抽取
                    bool explicitV2MainIntent = useFusionModeV2 && actionCfg != null &&
                        (actionCfg.intentType == EnemyIntentType.Charge ||
                         actionCfg.intentType == EnemyIntentType.RepairArmor ||
                         actionCfg.intentType == EnemyIntentType.Buff ||
                         actionCfg.intentType == EnemyIntentType.Debuff);

                    if (slot.skillData.skillType == SkillType.Attack ||
                        slot.skillData.skillType == SkillType.Defend ||
                        slot.skillData.skillType == SkillType.Dodge ||
                        explicitV2MainIntent)
                    {
                        bool isPureBuff = (actionCfg != null && actionCfg.intentType == EnemyIntentType.Buff) ||
                                          (slot.skillData.skillType == SkillType.Special && IsSelfTargetSkill(slot.skillData));
                        bool skipDuplicatePureBuff = isPureBuff && IsSelfBuffAlreadyActiveOnEntity(enemyEntity, slot.skillData);
                        if (!skipDuplicatePureBuff)
                        {
                            bool isRepairSkill = hasRepairEffect || (actionCfg != null && actionCfg.intentType == EnemyIntentType.RepairArmor);
                            if (highArmorBlockRepair && isRepairSkill)
                                fallbackRepairMainSkills.Add(new KeyValuePair<SkillSlot, int>(slot, weight));
                            else
                                validMainSkills.Add(new KeyValuePair<SkillSlot, int>(slot, weight));
                        }
                    }
                    else if (!useFusionModeV2 &&
                             (slot.skillData.skillType == SkillType.Special || (slot.skillData.skillType == SkillType.Item && slot.quantity > 0)))
                    {
                        if (!IsSelfBuffAlreadyActiveOnEntity(enemyEntity, slot.skillData))
                            validSubSkills.Add(new KeyValuePair<SkillSlot, int>(slot, weight));
                    }
                }
            }

            if (validMainSkills.Count == 0 && fallbackRepairMainSkills.Count > 0)
            {
                validMainSkills = fallbackRepairMainSkills;
            }

            currentEnemySkill = SelectSkillByWeight(validMainSkills);
            UpdateEnemyConsecutiveUses(currentEnemySkill);

            // P1-Batch2：V2 融合模式正式下线僵尸副招，严格 1 回合 1 条明牌主意图
            if (useFusionModeV2)
            {
                currentEnemySubSkill = null;
                return;
            }

            int mainSkillCost = currentEnemySkill != null ? GetActualSkillCost(enemyEntity, currentEnemySkill) : 0;
            int remainingStamina = enemyEntity.currentStamina - mainSkillCost;

            float subProb = (enemyEntity.runtimeSubSkillProbabilities != null && enemyEntity.runtimeSubSkillProbabilities.Length > phaseIndex)
                ? enemyEntity.runtimeSubSkillProbabilities[phaseIndex]
                : 0f;

            if (UnityEngine.Random.value < subProb && remainingStamina > 0 && validSubSkills.Count > 0)
            {
                validSubSkills.RemoveAll(kvp => GetActualSkillCost(enemyEntity, kvp.Key) > remainingStamina);
                currentEnemySubSkill = SelectSkillByWeight(validSubSkills);
            }
        }
    }

    private SkillSlot FindEnemySkillSlotById(string skillId)
    {
        if (string.IsNullOrEmpty(skillId) || enemyEntity == null || enemyEntity.runtimeSkills == null) return null;
        for (int i = 0; i < enemyEntity.runtimeSkills.Count; i++)
        {
            var slot = enemyEntity.runtimeSkills[i];
            if (slot != null && slot.skillData != null && slot.skillData.GetStableId() == skillId)
                return slot;
        }
        return null;
    }

    private SkillSlot PickFixedBossAttackSlot(RoleData rd)
    {
        if (enemyEntity == null || rd == null) return null;
        bool isPhase2 = enemyEntity.currentBasicLife * 2 <= Mathf.Max(1, enemyEntity.GetFinalMaxLife());
        if (isPhase2 && !string.IsNullOrEmpty(rd.bossPhase2AttackSkillId) && UnityEngine.Random.value < 0.55f)
        {
            var p2 = FindEnemySkillSlotById(rd.bossPhase2AttackSkillId);
            if (p2 != null) return p2;
        }
        var primary = FindEnemySkillSlotById(rd.bossPrimaryAttackSkillId);
        if (primary != null) return primary;

        if (enemyEntity.runtimeSkills != null)
        {
            for (int i = 0; i < enemyEntity.runtimeSkills.Count; i++)
            {
                var slot = enemyEntity.runtimeSkills[i];
                if (slot != null && slot.skillData != null && slot.skillData.skillType == SkillType.Attack)
                    return slot;
            }
        }
        return null;
    }

    private void UpdateEnemyConsecutiveUses(SkillSlot chosen)
    {
        if (enemyEntity == null || enemyEntity.skillConsecutiveUses == null) return;
        var keys = new List<SkillSlot>(enemyEntity.skillConsecutiveUses.Keys);
        for (int i = 0; i < keys.Count; i++)
        {
            if (keys[i] != chosen) enemyEntity.skillConsecutiveUses[keys[i]] = 0;
        }
        if (chosen != null)
        {
            enemyEntity.skillConsecutiveUses.TryGetValue(chosen, out int count);
            enemyEntity.skillConsecutiveUses[chosen] = count + 1;
        }
    }

    private bool IsSelfBuffAlreadyActiveOnEntity(BattleEntity entity, SkillData skill)
    {
        if (entity == null || skill == null || skill.effects == null) return false;
        foreach (var effect in skill.effects)
        {
            if (effect is ApplyStatusEffect se && se.applyToSelf && entity.activeStatuses.ContainsKey(se.statusType))
            {
                return true;
            }
        }
        return false;
    }

    private string GetSkillColorHex(SkillData skill)
    {
        if (skill == null) return "#EAE6DC";
        return skill.skillType switch
        {
            SkillType.Attack => "#D93829",
            SkillType.Defend => "#E88B2E",
            SkillType.Dodge => "#F2C14E",
            SkillType.Special => "#EAE6DC",
            SkillType.Item => "#C9A26B",
            _ => "#EAE6DC"
        };
    }

    /// <summary>
    /// 剑心洞察（Hyper-Sense 2.0）：
    /// - V2 模式下：消耗 1 点（不耗体力），当回合所有打击条大幅降速、高倍/截招完美区加宽、
    ///   屏蔽眩晕/烟雾/急躁干扰，并对厚甲/架防敌人显露破绽区间；
    /// - Legacy 模式下：保持揭示敌方动作提示条。
    /// </summary>
    public void UseHyperSense()
    {
        if (currentHyperSenseCount <= 0 || playerEntity == null) return;
        if (useFusionModeV2 && playerEntity.isHyperSenseActiveThisTurn) return;

        currentHyperSenseCount--;
        if (useFusionModeV2)
        {
            playerEntity.isHyperSenseActiveThisTurn = true;
            SpawnGeneralPopup(true, "<color=#F2C14E>剑心洞察·慢放!</color>");
            TriggerEquipEffects(playerEntity, EquipTriggerTiming.OnHyperSense, null);
            if (flatActionBarUI != null) flatActionBarUI.RefreshSlots();
            if (battleHUDV2 != null) battleHUDV2.RefreshAll();
            Debug.Log("<color=#F2C14E>[剑心洞察 2.0] 本回合打击条降速、高倍/截招完美区加宽、屏蔽视觉与急躁干扰！</color>");
        }

        UpdateHyperSenseUI();

        if (hyperSenseVfxPrefab != null)
        {
            Transform spawnPoint = playerEntity.transform.Find("Effect Point") ?? playerEntity.transform;
            GameObject vfx = Instantiate(hyperSenseVfxPrefab, spawnPoint);
            vfx.transform.localPosition = Vector3.zero;
            Destroy(vfx, 2.0f);
        }

        if (AudioManager.Instance != null)
        {
            if (hyperSenseSfx != null)
                AudioManager.Instance.PlaySFX(hyperSenseSfx, false, AudioManager.Instance.hyperSenseVolumeScale, 0f);
            else
                AudioManager.Instance.PlayHyperSenseSound();
        }

        if (!useFusionModeV2 && hyperSenseTipNode != null && hyperSenseTipText != null)
        {
            hyperSenseTipNode.SetActive(true);
            string mainSkillName = currentEnemySkill != null && currentEnemySkill.skillData != null ? currentEnemySkill.skillData.skillName : "";
            string subSkillName = currentEnemySubSkill != null && currentEnemySubSkill.skillData != null ? currentEnemySubSkill.skillData.skillName : "";
            hyperSenseTipText.text = !string.IsNullOrEmpty(mainSkillName) ? $"【{mainSkillName}】" : (!string.IsNullOrEmpty(subSkillName) ? $"【{subSkillName}】" : "【力竭/空过】");
            RebuildHyperSenseTipLayout();
        }
    }

    private void RebuildHyperSenseTipLayout()
    {
        if (hyperSenseTipNode != null && gameObject.activeInHierarchy)
            StartCoroutine(RebuildHyperSenseTipLayoutRoutine());
    }

    private IEnumerator RebuildHyperSenseTipLayoutRoutine()
    {
        RebuildHyperSenseTipLayoutDirect();
        yield return null;
        RebuildHyperSenseTipLayoutDirect();
    }

    private void RebuildHyperSenseTipLayoutDirect()
    {
        if (hyperSenseTipNode == null) return;
        Canvas.ForceUpdateCanvases();
        UnityEngine.UI.LayoutGroup[] childLayouts = hyperSenseTipNode.GetComponentsInChildren<UnityEngine.UI.LayoutGroup>(true);
        for (int i = childLayouts.Length - 1; i >= 0; i--)
            if (childLayouts[i] != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(childLayouts[i].GetComponent<RectTransform>());
        RectTransform rect = hyperSenseTipNode.GetComponent<RectTransform>();
        if (rect != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
    }
}
