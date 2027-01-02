using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 1A 单局 3+1 关 6 步节点推进、歇炭栈（HUB-01）双 NPC 局外成长与 K1+S1 / E2 核心业务服务。
/// 由 GameManager 持有并驱动，彻底解耦旧版 8 轮锦标赛强耦合代码。
/// </summary>
public class RunFlowManager
{
    private readonly GameManager gm;

    /// <summary>本次回到歇炭栈时，当前负责锻造的 NPC ID（NPC-01 周铁头 或 NPC-03 阿炭）</summary>
    public string ActiveBlacksmithNpcId { get; private set; } = SMDL1Registry.NPC_BLACKSMITH;

    /// <summary>当前进入战斗的节点步序配置（供战后发奖用）</summary>
    public StageStepConfig ActiveCombatStep { get; private set; }
    public StageNodeType ActiveCombatNodeType { get; private set; }
    public bool ActiveCombatIsBoss { get; private set; }
    public bool ActiveCombatIsFinalBoss { get; private set; }
    public bool ActiveCombatIsGuestBoss { get; private set; }
    private int lastBattleCoalGain = 0;
    private int lastBattleWaterGain = 0;

    public RunFlowManager(GameManager gameManager)
    {
        gm = gameManager;
    }

    private StatusDatabase GetStatusDatabase()
    {
        return gm != null && gm.battleManager != null ? gm.battleManager.statusDatabase : null;
    }

    public StatusDatabase GetStatusDatabasePublic() => GetStatusDatabase();

    public void ShowLootReveal(LootRevealPayload payload, Action onContinue)
    {
        LootRevealCardUI card = gm != null && gm.lootRevealCardUI != null
            ? gm.lootRevealCardUI
            : LootRevealCardUI.EnsureOrGetInstance();
        if (card == null || payload == null)
        {
            onContinue?.Invoke();
            return;
        }
        card.Show(payload, onContinue);
    }

    // ==========================================
    // HUB-01 歇炭栈：周铁头 / 阿炭 零穿帮状态机 & 有限成长树
    // ==========================================

    public void RefreshBlacksmithPresenceForHub()
    {
        if (gm.MetaSave == null) return;

        // S1 铁律：一旦首次开启剑门，周铁头永久离去，阿炭永久接班（零穿帮）
        if (gm.MetaSave.blacksmithPermanentDeparted || gm.MetaSave.swordGatePermanentlyUnlocked)
        {
            gm.MetaSave.blacksmithPermanentDeparted = true;
            ActiveBlacksmithNpcId = SMDL1Registry.NPC_ATAN;
            Debug.Log("<color=#F2C14E>[HUB-01] S1 已生效：周铁头已留字条离去，由 NPC-03 阿炭永久接班。</color>");
            return;
        }

        // P1-Batch3 #20：前 N 次回栈强制周铁头在栈 + 禁连抽 2 次外出 + 降频至 16% + 落盘
        var cfg = CombatMath.ActiveConfig;
        gm.MetaSave.totalHubVisits++;
        bool guaranteedPresent = gm.MetaSave.totalHubVisits <= cfg.blacksmithGuaranteedPresentVisits;
        bool preventStreak = cfg.blacksmithPreventConsecutiveAway && gm.MetaSave.lastHubBlacksmithWasAway;
        bool isAway = !guaranteedPresent && !preventStreak && UnityEngine.Random.value < cfg.blacksmithDailyAwayChance;
        gm.MetaSave.lastHubBlacksmithWasAway = isAway;
        ActiveBlacksmithNpcId = isAway ? SMDL1Registry.NPC_ATAN : SMDL1Registry.NPC_BLACKSMITH;
        SaveSystem.SaveMeta(gm.MetaSave);
        Debug.Log($"[HUB-01] 第 {gm.MetaSave.totalHubVisits} 次回栈，当班 NPC：{ActiveBlacksmithNpcId}（{(isAway ? "周铁头外出·阿炭代班" : "周铁头在栈")}）");
    }

    // ==========================================
    // P1-Batch3 #5-F6：统一读取 7 组 DLG-* 对白资产（含安全兜底）
    // ==========================================

    public string GetDialogueLineOrFallback(string dialogueId, int lineIndex, string fallback)
    {
        var seq = gm != null && gm.contentRegistry != null ? gm.contentRegistry.GetDialogue(dialogueId) : null;
        if (seq == null || seq.lines == null || lineIndex < 0 || lineIndex >= seq.lines.Count) return fallback;
        var line = seq.lines[lineIndex];
        return (line != null && !string.IsNullOrEmpty(line.text)) ? line.text : fallback;
    }

    public string GetFormattedDialogueLine(string dialogueId, int lineIndex, string fallback)
    {
        var seq = gm != null && gm.contentRegistry != null ? gm.contentRegistry.GetDialogue(dialogueId) : null;
        if (seq == null || seq.lines == null || lineIndex < 0 || lineIndex >= seq.lines.Count) return fallback;
        var line = seq.lines[lineIndex];
        if (line == null || string.IsNullOrEmpty(line.text)) return fallback;
        return string.IsNullOrEmpty(line.speakerName) ? line.text : $"{line.speakerName}：「{line.text}」";
    }

    public string GetFormattedDialogueLines(string dialogueId, int maxLines, string fallback)
    {
        var seq = gm != null && gm.contentRegistry != null ? gm.contentRegistry.GetDialogue(dialogueId) : null;
        if (seq == null || seq.lines == null || seq.lines.Count == 0) return fallback;
        int take = Mathf.Min(Mathf.Max(1, maxLines), seq.lines.Count);
        string speaker = "";
        var parts = new List<string>(take);
        for (int i = 0; i < take; i++)
        {
            var line = seq.lines[i];
            if (line == null || string.IsNullOrEmpty(line.text)) continue;
            if (string.IsNullOrEmpty(speaker)) speaker = line.speakerName;
            parts.Add(line.text);
        }
        if (parts.Count == 0) return fallback;
        string merged = string.Join(" ", parts);
        return string.IsNullOrEmpty(speaker) ? merged : $"{speaker}：「{merged}」";
    }

    public void ResetLockedStepState()
    {
        if (gm == null || gm.RunSave == null) return;
        gm.RunSave.lockedStepIndex = -1;
        gm.RunSave.lockedEventId = "";
        gm.RunSave.lockedMerchantSeed = 0;
    }

    public bool TryPurchaseHubUpgrade(string upgradeId)
    {
        var tree = gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        if (tree == null || gm.MetaSave == null) return false;

        var node = tree.GetById(upgradeId);
        if (node == null) return false;

        int curLvl = gm.MetaSave.GetUpgradeLevel(upgradeId);
        if (curLvl >= node.maxLevel) return false;

        if (!string.IsNullOrEmpty(node.prerequisiteUpgradeId) && gm.MetaSave.GetUpgradeLevel(node.prerequisiteUpgradeId) <= 0)
            return false;

        int cost = node.GetCostForNextLevel(curLvl);
        if (node.currencyType == HubCurrencyType.BlackCoal)
        {
            if (gm.MetaSave.metaBlackCoal < cost) return false;
            gm.MetaSave.metaBlackCoal -= cost;
        }
        else
        {
            if (gm.MetaSave.metaCleanWater < cost) return false;
            gm.MetaSave.metaCleanWater -= cost;
        }

        gm.MetaSave.SetUpgradeLevel(upgradeId, curLvl + 1);
        if ((node.effectType == HubUpgradeEffectType.UnlockPoolSkill || node.effectType == HubUpgradeEffectType.UnlockPoolEquip)
            && !string.IsNullOrEmpty(node.unlockAssetId)
            && !gm.MetaSave.unlockedBlueprintIds.Contains(node.unlockAssetId))
        {
            gm.MetaSave.unlockedBlueprintIds.Add(node.unlockAssetId);
        }

        SaveSystem.SaveMeta(gm.MetaSave);
        gm.NotifyRunCurrencyOrProgressChanged();
        Debug.Log($"<color=#F2C14E>[HUB-01 成长] 升级《{node.upgradeName}》至 Lv.{curLvl + 1}/{node.maxLevel}（消耗 {cost} {node.currencyType}）</color>");
        return true;
    }

    public float SumHubUpgradeEffect(HubUpgradeEffectType type)
    {
        var tree = gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        if (tree == null || tree.upgrades == null || gm.MetaSave == null) return 0f;

        float total = 0f;
        foreach (var node in tree.upgrades)
        {
            if (node == null || node.effectType != type) continue;
            int lvl = gm.MetaSave.GetUpgradeLevel(node.id);
            if (lvl > 0) total += node.GetTotalValueAtLevel(lvl);
        }
        return total;
    }

    private static readonly string[] DefaultStarterSkillIds = new string[]
    {
        "SK-BAS-01", "SK-BAS-02", "SK-BAS-03", "SK-BAS-04"
    };
    private const string DefaultStarterWeaponId = "EQ-WPN-01";
    private const string DefaultStarterArmorId  = "EQ-ARM-01";
    private const int MerchantArmorRepairCost   = 15;
    private const int MerchantSkillUpgradeCost  = 35;

    private sealed class MerchantShelfOffer
    {
        public SkillData skill;
        public EquipmentData equip;
        public SkillData consumableItem;
        public bool isArmorRepair;
        public bool isSkillUpgrade;
        public int price;
        public bool sold;
    }

    // ==========================================
    // 1A 单局启动与续档
    // ==========================================

    public void StartNewRunFromHub()
    {
        gm.MetaSave.totalRunsStarted++;
        SaveSystem.SaveMeta(gm.MetaSave);

        if (gm.playerProfile == null) gm.playerProfile = new PlayerProfile();
        if (gm.contentRegistry != null) gm.contentRegistry.RebuildLookup();

        // B-01: 先解析并绑定 chosenRole（MC-01M_v2 / MC-01F_v2），再重置四维，杜绝先落空为 2/2/2/2
        string playerRoleId = gm.MetaSave.selectedGenderFemale ? SMDL1Registry.MC_FEMALE : SMDL1Registry.MC_MALE;
        RoleData chosenRole = gm.contentRegistry != null ? gm.contentRegistry.GetRole(playerRoleId) : null;
        if (chosenRole != null) gm.playerProfile.playerRoleAsset = chosenRole;

        gm.ResetProfileToDefaultsForNewRun();
        var profile = gm.playerProfile;
        if (chosenRole != null) profile.playerRoleAsset = chosenRole;

        // B-01: 注入初始武器（EQ-WPN-01）与初始护甲（EQ-ARM-01），防止首战无武器/0护甲
        if (profile.equippedWeapon == null)
        {
            profile.equippedWeapon = (chosenRole != null && chosenRole.equippedWeapon != null)
                ? chosenRole.equippedWeapon
                : gm.contentRegistry?.GetEquipment(DefaultStarterWeaponId);
        }
        if (profile.equippedArmor == null)
        {
            profile.equippedArmor = (chosenRole != null && chosenRole.equippedArmor != null)
                ? chosenRole.equippedArmor
                : gm.contentRegistry?.GetEquipment(DefaultStarterArmorId);
        }
        if (profile.equippedValve == null && chosenRole != null && chosenRole.equippedValve != null)
        {
            profile.equippedValve = chosenRole.equippedValve;
        }

        // B-01: 若扁平招式栏为空，自动从 contentRegistry 注入 M1 初始 4 招 SK-BAS-01..04，彻底根治开局 0 招式软锁
        if (profile.flatDeckSkills == null) profile.flatDeckSkills = new List<SkillSlot>();
        profile.flatDeckSkills.RemoveAll(s => s == null || s.skillData == null);
        if (profile.flatDeckSkills.Count == 0 && gm.contentRegistry != null)
        {
            for (int i = 0; i < DefaultStarterSkillIds.Length; i++)
            {
                SkillData starterSk = gm.contentRegistry.GetSkill(DefaultStarterSkillIds[i]);
                if (starterSk != null)
                {
                    profile.flatDeckSkills.Add(new SkillSlot
                    {
                        skillData = starterSk,
                        level = 1,
                        quantity = 1
                    });
                }
            }
        }

        // 注入歇炭栈局外底蕴加成
        profile.baseMaxLife += Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusMaxHp));
        profile.vitality += Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusVitality));
        profile.endurance += Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusEndurance));
        profile.baseStrength += Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusStrength));
        profile.baseMentality += Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusMentality));

        profile.maxHpSacrificePenalty = 0;
        profile.hasCampfireFocusBuff = false;
        profile.currentHp = profile.GetFinalMaxLife();
        var runMathCfg = CombatMath.ActiveConfig;
        profile.currentStamina = (runMathCfg != null && runMathCfg.useFixedTurnResetStamina)
            ? Mathf.Clamp(runMathCfg.fixedTurnResetBaseStamina, 1, Mathf.Max(1, runMathCfg.fixedTurnResetMaxOverflowStamina))
            : profile.GetFinalMaxStamina();
        profile.currentExtraLife = profile.GetArmorExtraLife() + Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));
        profile.totalGold = gm.initialGold;

        // M-06: 净水携带基数与单局新赚净水拆账，防止结算时 Mathf.Max 吞掉新赚收益
        int carryCap = 1 + Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusWaterCapacity));
        int startWater = Mathf.Max(1, Mathf.Min(gm.MetaSave.metaCleanWater, carryCap));
        profile.cleanWater = startWater;

        gm.RunSave = new RunSaveData
        {
            hasActiveRun = true,
            currentStageIndex = 0,
            currentStepIndex = 0,
            emberSeedsLit = new bool[3] { false, false, false },
            playerRoleId = playerRoleId,
            runInitialWaterCarried = startWater,
            runCleanWaterEarned = 0,
            lockedStepIndex = -1,
            lockedEventId = "",
            lockedMerchantSeed = 0,
            enemiesDefeatedThisRun = 0,
            totalTurnsThisRun = 0,
            totalDamageDealtThisRun = 0,
            lastOpponentName = ""
        };

        RollBossForCurrentStage();
        gm.SyncProfileIntoRunSaveAndPersist();
        gm.ShowStageRouteUI();
    }

    public StageNodeMapData GetCurrentStageMap()
    {
        if (gm.contentRegistry == null || gm.RunSave == null) return null;
        string stageId = GetStageIdByIndex(gm.RunSave.currentStageIndex);
        return gm.contentRegistry.GetStage(stageId);
    }

    public static string GetStageIdByIndex(int index)
    {
        switch (index)
        {
            case 0: return SMDL1Registry.STG_01;
            case 1: return SMDL1Registry.STG_02;
            case 2: return SMDL1Registry.STG_03;
            case 3: return SMDL1Registry.STG_04;
            default: return SMDL1Registry.STG_01;
        }
    }

    private void RollBossForCurrentStage()
    {
        var stage = GetCurrentStageMap();
        if (stage == null)
        {
            gm.RunSave.activeStageBossId = gm.RunSave.currentStageIndex == 3 ? SMDL1Registry.BS_FINAL : SMDL1Registry.BS_01A;
            return;
        }

        if (stage.isFinalStage)
        {
            gm.RunSave.activeStageBossId = SMDL1Registry.BS_FINAL;
            return;
        }

        // 首达或尚未见过保底核心诸侯时保底抽取，否则从 Boss 池随机抽 1 名（BS-FINAL 永不入池）
        bool hasMetGuaranteed = !string.IsNullOrEmpty(stage.guaranteedFirstBossId) &&
                                gm.MetaSave.encounteredEnemyIds.Contains(stage.guaranteedFirstBossId);
        if (!hasMetGuaranteed && !string.IsNullOrEmpty(stage.guaranteedFirstBossId))
        {
            gm.RunSave.activeStageBossId = stage.guaranteedFirstBossId;
        }
        else if (stage.bossPoolIds != null && stage.bossPoolIds.Count > 0)
        {
            var pool = stage.bossPoolIds.FindAll(id => id != SMDL1Registry.BS_FINAL);
            gm.RunSave.activeStageBossId = pool.Count > 0
                ? pool[UnityEngine.Random.Range(0, pool.Count)]
                : stage.guaranteedFirstBossId;
        }
        else
        {
            gm.RunSave.activeStageBossId = stage.guaranteedFirstBossId;
        }
    }

    // ==========================================
    // 执行当前步序节点（6 步路线分派）
    // ==========================================

    public void EnterStepNode(int stepIndex, bool chooseBranchA)
    {
        if (gm.RunSave == null || stepIndex != gm.RunSave.currentStepIndex) return;
        StageNodeMapData stage = GetCurrentStageMap();
        if (stage == null)
        {
            Debug.LogError("[RunFlowManager] 当前关卡 StageNodeMapData 未配置！");
            return;
        }

        StageStepConfig step = stage.GetStep(stepIndex);
        if (step == null)
        {
            Debug.LogError($"[RunFlowManager] 关卡 {stage.stageId} 缺少步序 {stepIndex + 1}！");
            return;
        }

        StageNodeType nodeType = (!step.isBranching || chooseBranchA) ? step.nodeTypeA : step.nodeTypeB;
        ActiveCombatStep = step;
        ActiveCombatNodeType = nodeType;
        ActiveCombatIsBoss = (nodeType == StageNodeType.BossCombat || nodeType == StageNodeType.FinalBossCombat);
        ActiveCombatIsFinalBoss = (nodeType == StageNodeType.FinalBossCombat || stage.isFinalStage);
        ActiveCombatIsGuestBoss = false;

        gm.HideAllRunOverlays();

        switch (nodeType)
        {
            case StageNodeType.NormalCombat:
            case StageNodeType.EliteCombat:
                StartEnemyPoolCombat(chooseBranchA ? step.enemyPoolIdsA : step.enemyPoolIdsB, stage);
                break;

            case StageNodeType.BountyCombat:
                // M6-v1.19：第 4A 步悬赏节点预留「哈得三友」跨关随机乱入
                if (TryRollGuestBossIntrusion(stage, step, isBountyNode: true, out RoleData bountyGuest))
                {
                    StartGuestBossCombat(bountyGuest, stage);
                }
                else
                {
                    StartEnemyPoolCombat(chooseBranchA ? step.enemyPoolIdsA : step.enemyPoolIdsB, stage);
                }
                break;

            case StageNodeType.Event:
                // P1-Batch3 #5-F5：移除 2B 奇遇乱入，哈得三友仅限 4A 悬赏节点触发
                StartEncounterEvent(step.eventPoolIdsB);
                break;

            case StageNodeType.Merchant:
                OpenStageMerchant(stage);
                break;

            case StageNodeType.Campfire:
                OpenCampfire(stage);
                break;

            case StageNodeType.BossCombat:
            case StageNodeType.FinalBossCombat:
                StartBossWithOptionalInquiry();
                break;
        }
    }

    /// <summary>
    /// M6-v1.19「哈得三友」(BS-EX01 伟肚 / BS-EX02 盈杯 / BS-EX03 铁载) 跨关随机乱入判定。
    /// 与主线解耦、无问心，可在第 1/2/3 关的 4A 悬赏或 2B 奇遇节点触发并按关序动态缩放。
    /// </summary>
    public bool TryRollGuestBossIntrusion(StageNodeMapData stage, StageStepConfig step, bool isBountyNode, out RoleData guestBoss)
    {
        guestBoss = null;
        // P1-Batch3 #5-F5：哈得三友仅限 4A 悬赏节点触发，且单局限遇 1 次
        if (!isBountyNode) return false;
        if (gm.RunSave != null && gm.RunSave.encounteredGuestBossIdsThisRun != null &&
            gm.RunSave.encounteredGuestBossIdsThisRun.Count >= 1)
            return false;
        if (stage == null || stage.isFinalStage || gm.contentRegistry == null) return false;

        float chance = (step != null && step.guestIntrusionChanceOverride >= 0f)
            ? step.guestIntrusionChanceOverride
            : (isBountyNode
                ? CombatMath.ActiveConfig.defaultBountyGuestIntrusionChance
                : CombatMath.ActiveConfig.defaultEventGuestIntrusionChance);

        if (chance <= 0f || UnityEngine.Random.value >= chance) return false;

        List<string> candidateIds = (stage.guestBossPoolIds != null && stage.guestBossPoolIds.Count > 0)
            ? new List<string>(stage.guestBossPoolIds)
            : new List<string>(SMDL1Registry.CrossStageGuestBossIds);

        // 严格过滤：仅保留有效存在且非 BS-FINAL 的跨关乱入池成员，优先抽本局未遇过的酒客
        var validCandidates = new List<RoleData>();
        var unencountered = new List<RoleData>();

        foreach (var id in candidateIds)
        {
            if (id == SMDL1Registry.BS_FINAL) continue;
            var role = gm.contentRegistry.GetRole(id);
            if (role == null) continue;
            validCandidates.Add(role);
            if (gm.RunSave == null || gm.RunSave.encounteredGuestBossIdsThisRun == null || !gm.RunSave.encounteredGuestBossIdsThisRun.Contains(role.GetStableId()))
                unencountered.Add(role);
        }

        var pool = unencountered.Count > 0 ? unencountered : validCandidates;
        if (pool.Count == 0) return false;

        guestBoss = pool[UnityEngine.Random.Range(0, pool.Count)];
        return guestBoss != null;
    }

    private void StartGuestBossCombat(RoleData guestBoss, StageNodeMapData stage)
    {
        ActiveCombatIsGuestBoss = true;
        ActiveCombatIsBoss = false; // 乱入为悬赏/奇遇节点战，胜后正常推进本关下一步，不跳关底 Boss
        ActiveCombatIsFinalBoss = false;

        string guestId = guestBoss.GetStableId();
        gm.MetaSave.RecordEnemyEncounter(guestId);
        if (gm.RunSave != null)
        {
            if (gm.RunSave.encounteredGuestBossIdsThisRun == null) gm.RunSave.encounteredGuestBossIdsThisRun = new List<string>();
            if (!gm.RunSave.encounteredGuestBossIdsThisRun.Contains(guestId)) gm.RunSave.encounteredGuestBossIdsThisRun.Add(guestId);
        }

        RecordLastOpponentName(guestBoss, isEliteOrBounty: true);
        Debug.Log($"<color=#F2C14E>[哈得三友跨关乱入] 第 {stage.stageOrder} 关遭遇 {guestBoss.roleName} ({guestId})！</color>");
        gm.LaunchSingleBattleV2(guestBoss, inquiryWeakened: false, stageOrder: stage.stageOrder, enableStageMist: stage.enableStageMist);
    }

    private void RecordLastOpponentName(RoleData enemy, bool isEliteOrBounty)
    {
        if (gm == null || gm.RunSave == null || enemy == null) return;
        string name = !string.IsNullOrEmpty(enemy.roleName) ? enemy.roleName : "无名之敌";
        if (isEliteOrBounty && name.IndexOf("精英", StringComparison.Ordinal) < 0)
        {
            name += "（精英）";
        }
        gm.RunSave.lastOpponentName = name;
    }

    private void StartEnemyPoolCombat(List<string> enemyPoolIds, StageNodeMapData stage)
    {
        RoleData enemy = null;
        if (enemyPoolIds != null && enemyPoolIds.Count > 0 && gm.contentRegistry != null)
        {
            string pickedId = enemyPoolIds[UnityEngine.Random.Range(0, enemyPoolIds.Count)];
            enemy = gm.contentRegistry.GetRole(pickedId);
        }

        if (enemy == null)
        {
            Debug.LogError("[RunFlowManager] 敌人池为空或未找到对应 RoleData！");
            AdvanceStepAfterNonCombatNode();
            return;
        }

        gm.MetaSave.RecordEnemyEncounter(enemy.GetStableId());
        bool isEliteCombat = (ActiveCombatNodeType == StageNodeType.EliteCombat);
        bool isEliteOrBounty = isEliteCombat || ActiveCombatNodeType == StageNodeType.BountyCombat;
        RecordLastOpponentName(enemy, isEliteOrBounty);
        gm.LaunchSingleBattleV2(enemy, inquiryWeakened: false,
            stageOrder: stage != null ? stage.stageOrder : 1,
            enableStageMist: stage == null || stage.enableStageMist,
            isEliteCombat: isEliteCombat);
    }

    private void StartBossWithOptionalInquiry()
    {
        string bossId = gm.RunSave.activeStageBossId;
        RoleData boss = gm.contentRegistry != null ? gm.contentRegistry.GetRole(bossId) : null;
        if (boss == null)
        {
            Debug.LogError($"[RunFlowManager] 未找到 Boss RoleData: {bossId}");
            OnStageBossVictory(false);
            return;
        }

        // M-05: 据实置位 Boss / FinalBoss 标记，确保 EnterFinalStageSTG04 或读档直入 STG-04 胜后能进入 E2 终局抉择
        ActiveCombatIsBoss = true;
        ActiveCombatIsFinalBoss = boss.isFinalBoss || boss.GetStableId() == SMDL1Registry.BS_FINAL;
        ActiveCombatIsGuestBoss = false;

        gm.MetaSave.RecordEnemyEncounter(boss.GetStableId());
        RecordLastOpponentName(boss, isEliteOrBounty: false);
        gm.RunSave.currentBossInquirySucceeded = false;

        StageNodeMapData stage = GetCurrentStageMap();
        int stageOrder = stage != null ? stage.stageOrder : (gm.RunSave.currentStageIndex + 1);
        bool enableMist = stage == null || stage.enableStageMist;

        // 战前极简问心（仅限 BS-02A / BS-03A）
        if (boss.hasInquiry && gm.inquiryDialogueUI != null && gm.contentRegistry != null)
        {
            var inquirySeq = gm.contentRegistry.FindPreBossInquiryDialogue(boss.GetStableId());
            if (inquirySeq != null)
            {
                gm.SetStageVisualMode(GameManager.StageVisualMode.PreBossDialogue, preBossRole: boss);
                gm.inquiryDialogueUI.ShowDialogue(inquirySeq, gm.MetaSave, (choice) =>
                {
                    bool success = choice != null && choice.isInquirySuccess;
                    gm.RunSave.currentBossInquirySucceeded = success;
                    if (choice != null && !string.IsNullOrEmpty(choice.grantClueId))
                        gm.MetaSave.UnlockClue(choice.grantClueId);
                    SaveSystem.SaveMeta(gm.MetaSave);
                    gm.LaunchSingleBattleV2(boss, inquiryWeakened: success, stageOrder: stageOrder, enableStageMist: enableMist);
                }, transparentUpperScene: true);
                return;
            }
        }

        // P1-Batch3 #5-F6：仅对 !boss.hasInquiry 的 BS-01A 播放 DLG-BS01A-INTRO 战前开场对白（运行期拷贝加「拔刀迎战」）
        if (!boss.hasInquiry && boss.GetStableId() == SMDL1Registry.BS_01A && gm.inquiryDialogueUI != null && gm.contentRegistry != null)
        {
            var introSeq = gm.contentRegistry.GetDialogue("DLG-BS01A-INTRO");
            if (introSeq != null && introSeq.lines != null && introSeq.lines.Count > 0)
            {
                gm.SetStageVisualMode(GameManager.StageVisualMode.PreBossDialogue, preBossRole: boss);
                var runtimeIntro = ScriptableObject.CreateInstance<DialogueSequenceData>();
                runtimeIntro.id = introSeq.id;
                runtimeIntro.speakerNpcOrRoleId = introSeq.speakerNpcOrRoleId;
                runtimeIntro.triggerContext = DialogueTriggerContext.EventEncounter;
                runtimeIntro.defaultPortrait = introSeq.defaultPortrait;
                runtimeIntro.lines.AddRange(introSeq.lines);
                runtimeIntro.choices.Add(new DialogueChoiceEntry
                {
                    choiceText = "拔刀迎战",
                    runtimeVisualState = SMDButtonVisualState.Primary
                });
                gm.inquiryDialogueUI.ShowDialogue(runtimeIntro, gm.MetaSave, (_) =>
                {
                    UnityEngine.Object.Destroy(runtimeIntro);
                    gm.LaunchSingleBattleV2(boss, inquiryWeakened: false, stageOrder: stageOrder, enableStageMist: enableMist);
                }, transparentUpperScene: true);
                return;
            }
        }

        gm.LaunchSingleBattleV2(boss, inquiryWeakened: false, stageOrder: stageOrder, enableStageMist: enableMist);
    }

    private void StartEncounterEvent(List<string> eventPoolIds)
    {
        var candidates = new List<EncounterEventData>();
        if (eventPoolIds != null && eventPoolIds.Count > 0 && gm.contentRegistry != null)
        {
            for (int i = 0; i < eventPoolIds.Count; i++)
            {
                var found = gm.contentRegistry.GetEvent(eventPoolIds[i]);
                if (found != null) candidates.Add(found);
            }
        }

        if (candidates.Count > 0 && gm.inquiryDialogueUI != null)
        {
            // P1-Batch3 #5-F9：2B 事件锁步落盘，防强退 SL 重随
            EncounterEventData picked = null;
            if (gm.RunSave != null && gm.RunSave.lockedStepIndex == gm.RunSave.currentStepIndex &&
                !string.IsNullOrEmpty(gm.RunSave.lockedEventId))
            {
                picked = candidates.Find(e => e != null && e.id == gm.RunSave.lockedEventId);
            }

            if (picked == null)
            {
                picked = PickWeightedEncounterEvent(candidates);
                if (gm.RunSave != null && picked != null)
                {
                    gm.RunSave.lockedStepIndex = gm.RunSave.currentStepIndex;
                    gm.RunSave.lockedEventId = picked.id;
                    gm.SyncProfileIntoRunSaveAndPersist();
                }
            }

            PresentEncounterEvent(picked, overrideDesc: null);
            return;
        }

        // 无事件配置时直接发少量黑炭并推进
        gm.playerProfile.totalGold += 15;
        AdvanceStepAfterNonCombatNode();
    }

    private static EncounterEventData PickWeightedEncounterEvent(List<EncounterEventData> candidates)
    {
        int totalWeight = 0;
        for (int i = 0; i < candidates.Count; i++)
            totalWeight += Mathf.Max(0, candidates[i].eventWeight);

        if (totalWeight <= 0)
            return candidates[UnityEngine.Random.Range(0, candidates.Count)];

        int roll = UnityEngine.Random.Range(0, totalWeight);
        int sum = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            sum += Mathf.Max(0, candidates[i].eventWeight);
            if (roll < sum) return candidates[i];
        }
        return candidates[candidates.Count - 1];
    }

    private void PresentEncounterEvent(EncounterEventData evt, string overrideDesc)
    {
        if (evt == null || gm.inquiryDialogueUI == null)
        {
            AdvanceStepAfterNonCombatNode();
            return;
        }

        var seq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        seq.id = $"DLG-EVT-{evt.id}";
        seq.defaultPortrait = evt.eventPortrait;
        seq.triggerContext = DialogueTriggerContext.EventEncounter;

        // P1-Batch3 #5-F6：葭瑞奇遇前置接入 DLG-NPC06-JIARUI 问候对白
        if (evt.id == "EVT-STG01-JIARUI" && string.IsNullOrEmpty(overrideDesc) && gm.contentRegistry != null)
        {
            var jiaruiSeq = gm.contentRegistry.GetDialogue("DLG-NPC06-JIARUI");
            if (jiaruiSeq != null && jiaruiSeq.lines != null)
            {
                for (int i = 0; i < jiaruiSeq.lines.Count; i++)
                {
                    if (jiaruiSeq.lines[i] != null) seq.lines.Add(jiaruiSeq.lines[i]);
                }
            }
        }

        seq.lines.Add(new DialogueLineEntry
        {
            speakerName = evt.eventTitle,
            text = string.IsNullOrEmpty(overrideDesc) ? evt.eventDescription : overrideDesc
        });
        if (evt.choices != null) seq.choices.AddRange(evt.choices);

        if (evt.id == "EVT-STG01-JIARUI")
            gm.SetStageVisualMode(GameManager.StageVisualMode.EventJiarui);
        else
            gm.SetStageVisualMode(GameManager.StageVisualMode.EventProp, eventId: evt.id);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.Default);
            AudioManager.Instance.SetBgmContextDucking(0.60f, 0.5f);
        }

        gm.inquiryDialogueUI.ShowDialogue(seq, gm.MetaSave, (choice) =>
        {
            UnityEngine.Object.Destroy(seq);
            HandleEncounterChoice(evt, choice);
        }, transparentUpperScene: true);
    }

    private void HandleEncounterChoice(EncounterEventData evt, DialogueChoiceEntry choice)
    {
        if (choice == null)
        {
            AdvanceStepAfterNonCombatNode();
            return;
        }

        var profile = gm.playerProfile;
        bool useFallbackWater = false;

        // P1-Batch2：黑炭不足时允许改扣 fallbackWaterCost 份净水；炭水均不足时拒绝兑换并停留在当前事件重选
        if (choice.coalDelta < 0)
        {
            int coalCost = -choice.coalDelta;
            if (profile.totalGold >= coalCost)
            {
                useFallbackWater = false;
            }
            else if (choice.fallbackWaterCost > 0 && profile.cleanWater >= choice.fallbackWaterCost)
            {
                useFallbackWater = true;
            }
            else
            {
                string tip = choice.fallbackWaterCost > 0
                    ? $"黑炭与净水均不足（需 {coalCost} 炭或 {choice.fallbackWaterCost} 净水），请重选。"
                    : $"黑炭不足（需 {coalCost} 炭），请重选。";
                PresentEncounterEvent(evt, tip);
                return;
            }
        }

        var deltaParts = new List<string>();
        if (useFallbackWater)
        {
            profile.ConsumeCleanWater(choice.fallbackWaterCost);
            deltaParts.Add($"净水 -{choice.fallbackWaterCost}");
        }
        else if (choice.coalDelta != 0)
        {
            profile.totalGold = Mathf.Max(0, profile.totalGold + choice.coalDelta);
            deltaParts.Add($"黑炭 {(choice.coalDelta > 0 ? "+" : "")}{choice.coalDelta}");
        }

        if (choice.waterDelta != 0)
        {
            profile.cleanWater = Mathf.Max(0, profile.cleanWater + choice.waterDelta);
            if (choice.waterDelta > 0 && gm.RunSave != null) gm.RunSave.runCleanWaterEarned += choice.waterDelta;
            deltaParts.Add($"净水 {(choice.waterDelta > 0 ? "+" : "")}{choice.waterDelta}");
        }
        if (choice.hpDelta != 0)
        {
            profile.currentHp = Mathf.Clamp(profile.currentHp + choice.hpDelta, 1, profile.GetFinalMaxLife());
            deltaParts.Add($"生命 {(choice.hpDelta > 0 ? "+" : "")}{choice.hpDelta}");
        }
        if (choice.mentalityDelta != 0)
        {
            profile.runBonusMentality += choice.mentalityDelta;
            deltaParts.Add($"心神 {(choice.mentalityDelta > 0 ? "+" : "")}{choice.mentalityDelta}");
        }
        if (choice.grantNextBattleFocus)
        {
            profile.hasCampfireFocusBuff = true;
            deltaParts.Add("下战获得【集中】");
        }
        if (!string.IsNullOrEmpty(choice.grantClueId))
            gm.MetaSave.UnlockClue(choice.grantClueId);

        LootRevealPayload revealPayload = null;
        string deltaSummary = deltaParts.Count > 0 ? string.Join(" · ", deltaParts) : "未发生物资折损，稳妥前行。";

        // P1-Batch2 + P2-B 4A：奇遇奖励全部接入获得物展示卡，完整传递 choice.resultLine
        if (choice.fallbackRareRelicIfValveEquipped && profile.equippedValve != null)
        {
            EquipmentData rareRelic = PickUnownedRareRelicFromCurrentStage(profile);
            if (rareRelic != null)
            {
                string eqMsg = AcquireAndAutoEquipEquipment(profile, rareRelic, allowReplaceOccupied: false);
                Debug.Log($"<color=#F2C14E>[2B 奇遇·改奖精良遗物] {eqMsg}</color>");
                revealPayload = LootRevealPayload.FromEquipment(rareRelic, profile, "废土奇遇", eqMsg, GetStatusDatabase(), choice.resultLine);
            }
            else
            {
                profile.totalGold += 35;
                deltaParts.Add("黑炭 +35");
                deltaSummary = string.Join(" · ", deltaParts);
                Debug.Log("<color=#F2C14E>[2B 奇遇·改奖黑炭] 无未拥有精良遗物可用，改奖黑炭 +35。</color>");
                revealPayload = LootRevealPayload.FromEventSummary(
                    evt != null ? evt.eventTitle : "废土奇遇", "废土奇遇", "物资变动", deltaSummary, choice.resultLine);
            }
        }
        else if (!string.IsNullOrEmpty(choice.rewardAssetId) && gm.contentRegistry != null)
        {
            var eq = gm.contentRegistry.GetEquipment(choice.rewardAssetId);
            if (eq != null)
            {
                string eqMsg = AcquireAndAutoEquipEquipment(profile, eq, allowReplaceOccupied: false);
                Debug.Log($"<color=#F2C14E>[2B 奇遇奖励] {eqMsg}</color>");
                revealPayload = LootRevealPayload.FromEquipment(eq, profile, "废土奇遇", eqMsg, GetStatusDatabase(), choice.resultLine);
            }
            else
            {
                var sk = gm.contentRegistry.GetSkill(choice.rewardAssetId);
                if (sk != null)
                {
                    AcquireSkillInteractive(profile, sk, (skMsg) =>
                    {
                        Debug.Log($"<color=#F2C14E>[2B 奇遇奖励] {skMsg}</color>");
                        SaveSystem.SaveMeta(gm.MetaSave);
                        gm.NotifyRunCurrencyOrProgressChanged();
                        var owned = profile.flatDeckSkills != null ? profile.flatDeckSkills.Find(s => s != null && s.skillData == sk) : null;
                        int skLv = owned != null ? owned.level : 1;
                        var skPayload = LootRevealPayload.FromSkill(sk, skLv, "废土奇遇", skMsg, GetStatusDatabase(), choice.resultLine);
                        ShowLootReveal(skPayload, AdvanceStepAfterNonCombatNode);
                    });
                    return;
                }
            }
        }

        if (revealPayload == null)
        {
            string destBadge = choice.grantNextBattleFocus || choice.mentalityDelta != 0 ? "状态 / 属性提升" : "奇遇结算";
            revealPayload = LootRevealPayload.FromEventSummary(
                evt != null ? evt.eventTitle : "废土奇遇", "废土奇遇", destBadge, deltaSummary, choice.resultLine);
        }

        SaveSystem.SaveMeta(gm.MetaSave);
        gm.NotifyRunCurrencyOrProgressChanged();
        ShowLootReveal(revealPayload, AdvanceStepAfterNonCombatNode);
    }

    private EquipmentData PickUnownedRareRelicFromCurrentStage(PlayerProfile profile)
    {
        var stage = GetCurrentStageMap();
        if (stage == null || stage.shopEquipPoolIds == null || gm.contentRegistry == null || profile == null)
            return null;

        var candidates = new List<EquipmentData>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < stage.shopEquipPoolIds.Count; i++)
        {
            string id = stage.shopEquipPoolIds[i];
            if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
            if (!IsAssetUnlockedByBlueprints(id)) continue;

            var eq = gm.contentRegistry.GetEquipment(id);
            if (eq == null || eq.equipType != EquipmentType.Accessory || eq.quality != ItemQuality.Rare) continue;
            if (profile.equippedAccessories != null && profile.equippedAccessories.Contains(eq)) continue;
            if (profile.storageEquipments != null && profile.storageEquipments.Contains(eq)) continue;
            candidates.Add(eq);
        }

        return candidates.Count > 0 ? candidates[UnityEngine.Random.Range(0, candidates.Count)] : null;
    }

    public bool HasUpgradeableDeckSkill(PlayerProfile profile)
    {
        if (profile == null || profile.flatDeckSkills == null) return false;
        for (int i = 0; i < profile.flatDeckSkills.Count; i++)
        {
            var slot = profile.flatDeckSkills[i];
            if (slot != null && slot.skillData != null && slot.skillData.skillType != SkillType.Item && slot.level < 3)
                return true;
        }
        return false;
    }

    /// <summary>
    /// P1-Batch2：熄炉营地与 4B 笑语行商共用的自选淬招弹窗（取消不扣炭、不耗行动权）。
    /// </summary>
    public void PresentSkillUpgradePicker(int coalCost, Action<bool, string> onComplete)
    {
        PresentSkillUpgradePicker(coalCost, (ok, msg, _) => onComplete?.Invoke(ok, msg));
    }

    public void PresentSkillUpgradePicker(int coalCost, Action<bool, string, SkillSlot> onComplete)
    {
        var profile = gm.playerProfile;
        if (profile == null || gm.inquiryDialogueUI == null)
        {
            onComplete?.Invoke(false, "当前无法进行淬招。", null);
            return;
        }

        if (profile.totalGold < coalCost)
        {
            onComplete?.Invoke(false, $"黑炭不够，还差 {coalCost - profile.totalGold}。", null);
            return;
        }

        if (profile.flatDeckSkills == null) profile.flatDeckSkills = new List<SkillSlot>();
        var upgradeableIndices = new List<int>();
        for (int i = 0; i < profile.flatDeckSkills.Count; i++)
        {
            var s = profile.flatDeckSkills[i];
            if (s != null && s.skillData != null && s.skillData.skillType != SkillType.Item && s.level < 3)
                upgradeableIndices.Add(i);
        }

        if (upgradeableIndices.Count == 0)
        {
            onComplete?.Invoke(false, "当前没有可升阶的招式。", null);
            return;
        }

        var seq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        seq.id = "DLG-SKILL-UPGRADE-PICKER";
        seq.triggerContext = DialogueTriggerContext.EventEncounter;
        seq.lines.Add(new DialogueLineEntry
        {
            speakerName = "黑炭淬招",
            text = $"消耗 {coalCost} 黑炭，择一招升阶："
        });

        for (int k = 0; k < upgradeableIndices.Count; k++)
        {
            int idx = upgradeableIndices[k];
            var slot = profile.flatDeckSkills[idx];
            int nextLv = Mathf.Min(3, slot.level + 1);
            int nextCost = slot.skillData.GetStaminaCost(nextLv);
            seq.choices.Add(new DialogueChoiceEntry
            {
                choiceText = $"槽{idx + 1}：{slot.skillData.skillName}（Lv.{slot.level} → Lv.{nextLv}）",
                rewardAssetId = $"UPGRADE_SLOT:{idx}",
                runtimeTooltipPayload = SMDTooltipFormatter.BuildSkillPayload(
                    slot.skillData, nextLv, nextCost, GetStatusDatabase(),
                    $"升阶预览 Lv.{slot.level} → Lv.{nextLv}")
            });
        }

        seq.choices.Add(new DialogueChoiceEntry
        {
            choiceText = "暂不升级（返回）",
            rewardAssetId = "UPGRADE_CANCEL",
            runtimeVisualState = SMDButtonVisualState.Available
        });

        gm.inquiryDialogueUI.ShowDialogue(seq, gm.MetaSave, (chosen) =>
        {
            UnityEngine.Object.Destroy(seq);
            if (chosen != null && chosen.rewardAssetId != null &&
                chosen.rewardAssetId.StartsWith("UPGRADE_SLOT:", StringComparison.Ordinal) &&
                int.TryParse(chosen.rewardAssetId.Substring("UPGRADE_SLOT:".Length), out int slotIdx) &&
                slotIdx >= 0 && slotIdx < profile.flatDeckSkills.Count)
            {
                var target = profile.flatDeckSkills[slotIdx];
                if (target != null && target.skillData != null && target.skillData.skillType != SkillType.Item && target.level < 3)
                {
                    if (!profile.ConsumeGold(coalCost))
                    {
                        onComplete?.Invoke(false, $"黑炭不够，还差 {coalCost - profile.totalGold}。", null);
                        return;
                    }
                    target.level = Mathf.Min(3, target.level + 1);
                    gm.NotifyRunCurrencyOrProgressChanged();
                    Debug.Log($"<color=#F2C14E>[黑炭淬招] 《{target.skillData.skillName}》升至 Lv.{target.level}（消耗 {coalCost} 黑炭）。</color>");
                    onComplete?.Invoke(true, $"《{target.skillData.skillName}》已升至 Lv.{target.level}！", target);
                    return;
                }
            }

            onComplete?.Invoke(false, "未进行淬招。", null);
        }, transparentUpperScene: true);
    }

    private void OpenStageMerchant(StageNodeMapData stage)
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.Default);
            AudioManager.Instance.SetBgmContextDucking(0.60f, 0.5f);
        }

        // 优先使用完整版 TravelMerchantUI；若为 M1 切片场景（无 RestUIManager），则复用 InquiryDialogueUI 接通 NPC-04 笑语轻量货架
        if (gm.restUIManager != null && gm.restUIManager.travelMerchantUI != null)
        {
            gm.RefreshMerchantFromStagePool(stage);
            gm.restUIManager.travelMerchantUI.OpenMerchant();
            return;
        }

        if (gm.inquiryDialogueUI != null && stage != null)
        {
            // P1-Batch3 #5-F9：4B 行商锁步随机种子落盘，确定性抽取货架，防强退 SL
            int seed = 0;
            if (gm.RunSave != null)
            {
                if (gm.RunSave.lockedStepIndex != gm.RunSave.currentStepIndex || gm.RunSave.lockedMerchantSeed == 0)
                {
                    gm.RunSave.lockedStepIndex = gm.RunSave.currentStepIndex;
                    gm.RunSave.lockedMerchantSeed = UnityEngine.Random.Range(1, int.MaxValue);
                    gm.SyncProfileIntoRunSaveAndPersist();
                }
                seed = gm.RunSave.lockedMerchantSeed;
            }

            List<MerchantShelfOffer> offers = BuildSliceMerchantOffers(stage, seed);
            // P1-Batch3 #5-F6：接入 DLG-NPC04-SHOP 初始问候句
            string fallbackShopLine = GetDialogueLineOrFallback("DLG-NPC04-SHOP", 0, "刀钝了买点货，别空手见庞三。");
            string greeting = GetDialogueLineOrFallback("DLG-NPC04-SHOP", 1, fallbackShopLine);
            PresentSliceMerchantShelf(stage, offers, greeting);
            return;
        }

        AdvanceStepAfterNonCombatNode();
    }

    /// <summary>
    /// P1-Batch1 蓝图门控：校验 hub_upgrades 解锁型资产（如 SK-STM-08 / UPG-ZHOU-01、EQ-VLV-03 / UPG-ZHOU-05）是否已解锁，防止未解锁先入池穿帮。
    /// </summary>
    private bool IsAssetUnlockedByBlueprints(string assetId)
    {
        if (string.IsNullOrEmpty(assetId)) return true;

        var tree = gm.contentRegistry != null ? gm.contentRegistry.hubUpgradeTree : null;
        bool gatedByTree = false;
        if (tree != null && tree.upgrades != null)
        {
            foreach (var node in tree.upgrades)
            {
                if (node == null) continue;
                if ((node.effectType == HubUpgradeEffectType.UnlockPoolSkill ||
                     node.effectType == HubUpgradeEffectType.UnlockPoolEquip) &&
                    node.unlockAssetId == assetId)
                {
                    gatedByTree = true;
                    if (gm.MetaSave != null &&
                        (gm.MetaSave.GetUpgradeLevel(node.id) > 0 ||
                         (gm.MetaSave.unlockedBlueprintIds != null && gm.MetaSave.unlockedBlueprintIds.Contains(assetId))))
                    {
                        return true;
                    }
                }
            }
        }
        if (gatedByTree) return false;

        // 兜底硬门控（防止 hubUpgradeTree 尚未装配时漏拦）
        if (assetId == "SK-STM-08")
        {
            return gm.MetaSave != null &&
                   (gm.MetaSave.GetUpgradeLevel("UPG-ZHOU-01") > 0 ||
                    (gm.MetaSave.unlockedBlueprintIds != null && gm.MetaSave.unlockedBlueprintIds.Contains("SK-STM-08")));
        }
        if (assetId == "EQ-VLV-03")
        {
            return gm.MetaSave != null &&
                   (gm.MetaSave.GetUpgradeLevel("UPG-ZHOU-05") > 0 ||
                    (gm.MetaSave.unlockedBlueprintIds != null && gm.MetaSave.unlockedBlueprintIds.Contains("EQ-VLV-03")));
        }

        return true;
    }

    private List<EquipmentData> GetPlayerActiveEquipsForMeta(PlayerProfile profile)
    {
        var list = new List<EquipmentData>();
        if (profile == null) return list;
        if (profile.equippedWeapon != null) list.Add(profile.equippedWeapon);
        if (profile.equippedArmor != null && profile.currentExtraLife > 0) list.Add(profile.equippedArmor);
        if (profile.equippedValve != null) list.Add(profile.equippedValve);
        if (profile.equippedAccessories != null)
        {
            for (int i = 0; i < profile.equippedAccessories.Count; i++)
            {
                if (profile.equippedAccessories[i] != null) list.Add(profile.equippedAccessories[i]);
            }
        }
        return list;
    }

    private int GetExtraLootDraftCount(PlayerProfile profile)
    {
        int total = 0;
        var equips = GetPlayerActiveEquipsForMeta(profile);
        for (int i = 0; i < equips.Count; i++)
        {
            var eq = equips[i];
            if (eq == null || eq.equipEffects == null) continue;
            for (int j = 0; j < eq.equipEffects.Count; j++)
            {
                if (eq.equipEffects[j] is GlobalBattleRules.ExtraLootDraftEquipEffect extraEff)
                    total += Mathf.Max(0, extraEff.extraDraftCount);
            }
        }
        return total;
    }

    /// <summary>
    /// M-06 + P1-Batch1/3: 从 stage.shopSkillPoolIds / shopEquipPoolIds / shopItemPoolIds 按锁步种子确定性抽取货架（含蓝图门控与已佩戴遗物过滤）。
    /// </summary>
    private List<MerchantShelfOffer> BuildSliceMerchantOffers(StageNodeMapData stage, int seed = 0)
    {
        var offers = new List<MerchantShelfOffer>();
        var profile = gm.playerProfile;

        bool useSeed = seed != 0;
        UnityEngine.Random.State savedState = default;
        if (useSeed)
        {
            savedState = UnityEngine.Random.state;
            UnityEngine.Random.InitState(seed);
        }

        try
        {
            if (gm.contentRegistry != null && stage.shopSkillPoolIds != null && stage.shopSkillPoolIds.Count > 0)
            {
                var skillCandidates = new List<SkillData>();
                foreach (string id in stage.shopSkillPoolIds)
                {
                    if (!IsAssetUnlockedByBlueprints(id)) continue;
                    var sk = gm.contentRegistry.GetSkill(id);
                    if (sk == null) continue;
                    var owned = profile.flatDeckSkills != null ? profile.flatDeckSkills.Find(s => s != null && s.skillData == sk) : null;
                    if (owned != null && owned.level >= 3) continue;
                    skillCandidates.Add(sk);
                }
                if (skillCandidates.Count > 0)
                {
                    var pickedSk = skillCandidates[UnityEngine.Random.Range(0, skillCandidates.Count)];
                    offers.Add(new MerchantShelfOffer
                    {
                        skill = pickedSk,
                        price = pickedSk.price > 0 ? pickedSk.price : 30
                    });
                }
            }

            if (gm.contentRegistry != null && stage.shopEquipPoolIds != null && stage.shopEquipPoolIds.Count > 0)
            {
                var equipCandidates = new List<EquipmentData>();
                foreach (string id in stage.shopEquipPoolIds)
                {
                    if (!IsAssetUnlockedByBlueprints(id)) continue;
                    var eq = gm.contentRegistry.GetEquipment(id);
                    if (eq == null) continue;
                    if (eq == profile.equippedWeapon || eq == profile.equippedArmor || eq == profile.equippedValve) continue;
                    // P1-Batch3 #5-F2：过滤已佩戴遗物防重复刷出
                    if (profile.equippedAccessories != null && profile.equippedAccessories.Contains(eq)) continue;
                    equipCandidates.Add(eq);
                }
                if (equipCandidates.Count > 0)
                {
                    var pickedEq = equipCandidates[UnityEngine.Random.Range(0, equipCandidates.Count)];
                    offers.Add(new MerchantShelfOffer
                    {
                        equip = pickedEq,
                        price = pickedEq.price > 0 ? pickedEq.price : 35
                    });
                }
            }

            // P1-Batch1：4B 笑语行商补 1 格消耗品位
            if (gm.contentRegistry != null && stage.shopItemPoolIds != null && stage.shopItemPoolIds.Count > 0)
            {
                var itemCandidates = new List<SkillData>();
                foreach (string id in stage.shopItemPoolIds)
                {
                    if (!IsAssetUnlockedByBlueprints(id)) continue;
                    var item = gm.contentRegistry.GetSkill(id);
                    if (item != null) itemCandidates.Add(item);
                }
                if (itemCandidates.Count > 0)
                {
                    var pickedItem = itemCandidates[UnityEngine.Random.Range(0, itemCandidates.Count)];
                    offers.Add(new MerchantShelfOffer
                    {
                        consumableItem = pickedItem,
                        price = pickedItem.price > 0 ? pickedItem.price : 20
                    });
                }
            }
        }
        finally
        {
            if (useSeed) UnityEngine.Random.state = savedState;
        }

        if (HasUpgradeableDeckSkill(profile))
        {
            offers.Add(new MerchantShelfOffer
            {
                isSkillUpgrade = true,
                price = MerchantSkillUpgradeCost
            });
        }

        offers.Add(new MerchantShelfOffer
        {
            isArmorRepair = true,
            price = MerchantArmorRepairCost
        });

        return offers;
    }

    private void PresentSliceMerchantShelf(StageNodeMapData stage, List<MerchantShelfOffer> offers, string npcLine)
    {
        gm.SetStageVisualMode(GameManager.StageVisualMode.MerchantXiaoyu);

        var profile = gm.playerProfile;
        var seq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        seq.id = "DLG-MERCHANT-XIAOYU-SLICE";
        seq.speakerNpcOrRoleId = SMDL1Registry.NPC_XIAOYU;
        seq.triggerContext = DialogueTriggerContext.EventEncounter;
        seq.lines.Add(new DialogueLineEntry
        {
            speakerId = SMDL1Registry.NPC_XIAOYU,
            speakerName = "笑语",
            text = npcLine
        });

        int maxArmor = profile.GetArmorExtraLife() + Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));

        for (int i = 0; i < offers.Count; i++)
        {
            var offer = offers[i];
            string baseLabel;
            SMDTooltipPayload tooltipPayload = null;
            StatusDatabase statusDb = GetStatusDatabase();

            if (offer.isSkillUpgrade)
            {
                baseLabel = $"黑炭淬招：自选1招升阶（{offer.price}炭）";
                tooltipPayload = new SMDTooltipPayload
                {
                    title = "黑炭淬招",
                    subtitle = $"服务 · {offer.price}炭",
                    body = "消耗 35 黑炭，从出战招式中任选 1 招升阶（取消不扣炭）。",
                    titleColor = SMDTooltipFormatter.ColorGold
                };
            }
            else if (offer.isArmorRepair)
            {
                baseLabel = $"炭炉修甲：护甲回满（{offer.price}炭 | 现{profile.currentExtraLife}/{maxArmor}）";
                tooltipPayload = new SMDTooltipPayload
                {
                    title = "炭炉修甲",
                    subtitle = $"服务 · {offer.price}炭",
                    body = $"消耗 {offer.price} 黑炭，将当前护甲耐久修补至上限（{profile.currentExtraLife} → {maxArmor}）。",
                    titleColor = SMDTooltipFormatter.ColorAmber
                };
            }
            else if (offer.skill != null)
            {
                baseLabel = $"买招：{offer.skill.skillName}（{offer.price}炭）";
                var owned = profile.flatDeckSkills != null ? profile.flatDeckSkills.Find(s => s != null && s.skillData == offer.skill) : null;
                int previewLv = owned != null ? Mathf.Min(3, owned.level + 1) : 1;
                string note = owned != null ? $"已持有·购后升Lv.{previewLv} · {offer.price}炭" : $"售价 {offer.price}炭";
                tooltipPayload = SMDTooltipFormatter.BuildSkillPayload(
                    offer.skill, previewLv, offer.skill.GetStaminaCost(previewLv), statusDb, note);
            }
            else if (offer.consumableItem != null)
            {
                baseLabel = $"买物：{offer.consumableItem.skillName}（{offer.price}炭）";
                tooltipPayload = SMDTooltipFormatter.BuildSkillPayload(
                    offer.consumableItem, 1, offer.consumableItem.GetStaminaCost(1), statusDb, $"消耗品 · 售价 {offer.price}炭");
            }
            else
            {
                baseLabel = $"买器：{offer.equip.equipName}（{offer.price}炭）";
                tooltipPayload = SMDTooltipFormatter.BuildEquipmentPayload(
                    offer.equip, profile, includeLoadPreview: true, statusDb);
            }

            // P2-B 3同意：已售罄留位标 Completed，缺额/满甲/满阶标 Unavailable + 红字，全程保留长按浮窗
            SMDButtonVisualState visualState = SMDButtonVisualState.Available;
            bool forceDisabled = false;
            string label = baseLabel;

            if (offer.sold)
            {
                visualState = SMDButtonVisualState.Completed;
                forceDisabled = true;
                label = $"✓ 已售罄 · {baseLabel}";
            }
            else if (offer.isSkillUpgrade && !HasUpgradeableDeckSkill(profile))
            {
                visualState = SMDButtonVisualState.Unavailable;
                forceDisabled = true;
                label = $"{baseLabel} <color=#D93829>招式已满阶</color>";
            }
            else if (offer.isArmorRepair && (maxArmor <= 0 || profile.currentExtraLife >= maxArmor))
            {
                visualState = SMDButtonVisualState.Unavailable;
                forceDisabled = true;
                label = $"{baseLabel} <color=#D93829>甲已满</color>";
            }
            else if (profile.totalGold < offer.price)
            {
                visualState = SMDButtonVisualState.Unavailable;
                forceDisabled = true;
                label = $"{baseLabel} <color=#D93829>差 {offer.price - profile.totalGold} 炭</color>";
            }

            seq.choices.Add(new DialogueChoiceEntry
            {
                choiceText = label,
                rewardAssetId = $"MERCHANT_OFFER:{i}",
                runtimeTooltipPayload = tooltipPayload,
                runtimeVisualState = visualState,
                runtimeForceNonInteractable = forceDisabled
            });
        }

        seq.choices.Add(new DialogueChoiceEntry
        {
            choiceText = $"告别离去（持有 {profile.totalGold} 黑炭）",
            rewardAssetId = "MERCHANT_LEAVE",
            runtimeVisualState = SMDButtonVisualState.Primary
        });

        gm.inquiryDialogueUI.ShowDialogue(seq, gm.MetaSave, (chosen) =>
        {
            UnityEngine.Object.Destroy(seq);
            if (chosen == null || chosen.rewardAssetId == "MERCHANT_LEAVE")
            {
                AdvanceStepAfterNonCombatNode();
                return;
            }

            if (chosen.rewardAssetId != null && chosen.rewardAssetId.StartsWith("MERCHANT_OFFER:", StringComparison.Ordinal))
            {
                if (int.TryParse(chosen.rewardAssetId.Substring("MERCHANT_OFFER:".Length), out int idx) &&
                    idx >= 0 && idx < offers.Count)
                {
                    TryPurchaseSliceMerchantOfferInteractive(offers[idx], maxArmor, (feedback) =>
                    {
                        PresentSliceMerchantShelf(stage, offers, feedback);
                    });
                    return;
                }
            }

            AdvanceStepAfterNonCombatNode();
        }, transparentUpperScene: true);
    }

    private void TryPurchaseSliceMerchantOfferInteractive(MerchantShelfOffer offer, int maxArmor, Action<string> onComplete)
    {
        var profile = gm.playerProfile;
        if (offer == null || offer.sold) { onComplete?.Invoke("这件已经卖出去了。"); return; }

        if (offer.isSkillUpgrade)
        {
            if (!HasUpgradeableDeckSkill(profile)) { onComplete?.Invoke("招式都到顶啦。"); return; }
            if (profile.totalGold < offer.price) { onComplete?.Invoke($"黑炭不够，还差 {offer.price - profile.totalGold}。"); return; }
            PresentSkillUpgradePicker(offer.price, (upgraded, msg, upgradedSlot) =>
            {
                if (upgraded)
                {
                    offer.sold = true;
                    if (upgradedSlot != null && upgradedSlot.skillData != null)
                    {
                        var payload = LootRevealPayload.FromSkill(
                            upgradedSlot.skillData, upgradedSlot.level, "黑炭淬招",
                            $"已升至 Lv.{upgradedSlot.level}", GetStatusDatabase());
                        ShowLootReveal(payload, () => onComplete?.Invoke($"{msg}余 {profile.totalGold} 黑炭。"));
                        return;
                    }
                }
                onComplete?.Invoke($"{msg}余 {profile.totalGold} 黑炭。");
            });
            return;
        }

        if (offer.isArmorRepair)
        {
            if (maxArmor <= 0 || profile.currentExtraLife >= maxArmor) { onComplete?.Invoke("甲还完好，省着炭吧。"); return; }
            if (!profile.ConsumeGold(offer.price)) { onComplete?.Invoke($"黑炭不够，还差 {offer.price - profile.totalGold}。"); return; }
            profile.currentExtraLife = maxArmor;
            offer.sold = true;
            gm.NotifyRunCurrencyOrProgressChanged();
            Debug.Log($"<color=#F2C14E>[4B 笑语行商] 炭炉修甲完成，护甲回满至 {maxArmor}（剩余黑炭 {profile.totalGold}）。</color>");
            onComplete?.Invoke($"甲补好了，余 {profile.totalGold} 黑炭。");
            return;
        }

        if (!profile.ConsumeGold(offer.price))
        {
            onComplete?.Invoke($"黑炭不够，还差 {offer.price - profile.totalGold}。");
            return;
        }

        if (offer.skill != null)
        {
            offer.sold = true;
            AcquireSkillInteractive(profile, offer.skill, (equipMsg) =>
            {
                gm.NotifyRunCurrencyOrProgressChanged();
                Debug.Log($"<color=#F2C14E>[4B 笑语行商] 购入招式《{offer.skill.skillName}》→ {equipMsg}（剩余黑炭 {profile.totalGold}）。</color>");
                var owned = profile.flatDeckSkills != null ? profile.flatDeckSkills.Find(s => s != null && s.skillData == offer.skill) : null;
                int skLv = owned != null ? owned.level : 1;
                var payload = LootRevealPayload.FromSkill(offer.skill, skLv, "行商购入", equipMsg, GetStatusDatabase());
                ShowLootReveal(payload, () => onComplete?.Invoke($"{equipMsg}，余 {profile.totalGold} 黑炭。"));
            });
            return;
        }

        if (offer.consumableItem != null)
        {
            if (profile.equippedItems == null) profile.equippedItems = new List<SkillSlot>();
            var existingItem = profile.equippedItems.Find(s => s != null && s.skillData == offer.consumableItem);
            int newQty = 1;
            if (existingItem != null)
            {
                existingItem.quantity += 1;
                newQty = existingItem.quantity;
            }
            else
            {
                profile.equippedItems.Add(new SkillSlot { skillData = offer.consumableItem, level = 1, quantity = 1 });
            }
            offer.sold = true;
            gm.NotifyRunCurrencyOrProgressChanged();
            Debug.Log($"<color=#F2C14E>[4B 笑语行商] 购入消耗品《{offer.consumableItem.skillName}》+1（剩余黑炭 {profile.totalGold}）。</color>");
            var payload = LootRevealPayload.FromSkill(offer.consumableItem, 1, "行商购入", $"已入行囊（×{newQty}）", GetStatusDatabase());
            ShowLootReveal(payload, () => onComplete?.Invoke($"收下《{offer.consumableItem.skillName}》+1，余 {profile.totalGold} 黑炭。"));
            return;
        }

        if (offer.equip != null)
        {
            string equipMsg = AcquireAndAutoEquipEquipment(profile, offer.equip, allowReplaceOccupied: true);
            offer.sold = true;
            gm.NotifyRunCurrencyOrProgressChanged();
            Debug.Log($"<color=#F2C14E>[4B 笑语行商] 购入《{offer.equip.equipName}》→ {equipMsg}（剩余黑炭 {profile.totalGold}）。</color>");
            var payload = LootRevealPayload.FromEquipment(offer.equip, profile, "行商购入", equipMsg, GetStatusDatabase());
            ShowLootReveal(payload, () => onComplete?.Invoke($"{equipMsg}，余 {profile.totalGold} 黑炭。"));
            return;
        }

        onComplete?.Invoke("挑好了就早些上路。");
    }

    // ==========================================
    // #5-A 统一构筑自动装配服务（战后三选一 & 4B 行商复用）
    // ==========================================

    private sealed class PostBattleRewardOption
    {
        public SkillData skill;
        public EquipmentData equip;
    }

    public string AcquireAndAutoEquipSkill(PlayerProfile profile, SkillData skill)
    {
        if (profile == null || skill == null) return "未获得招式";
        if (profile.flatDeckSkills == null) profile.flatDeckSkills = new List<SkillSlot>();
        if (profile.storageSkillsAndItems == null) profile.storageSkillsAndItems = new List<SkillSlot>();
        profile.flatDeckSkills.RemoveAll(s => s == null || s.skillData == null);

        var existing = profile.flatDeckSkills.Find(s => s.skillData == skill);
        if (existing != null && existing.level < 3)
        {
            existing.level++;
            return $"《{skill.skillName}》升至 Lv.{existing.level}";
        }
        if (profile.flatDeckSkills.Count < 5)
        {
            profile.flatDeckSkills.Add(new SkillSlot { skillData = skill, level = 1, quantity = 1 });
            return $"已装入《{skill.skillName}》";
        }

        profile.storageSkillsAndItems.Add(new SkillSlot { skillData = skill, level = 1, quantity = 1 });
        return $"槽满，《{skill.skillName}》已入行囊";
    }

    /// <summary>
    /// P1-Batch1：满 5 招且非同名升级时弹出 InquiryDialogueUI 让玩家自选替换槽 1~5 或收入行囊。
    /// </summary>
    private void AcquireSkillInteractive(PlayerProfile profile, SkillData skill, Action<string> onComplete)
    {
        if (profile == null || skill == null)
        {
            onComplete?.Invoke("未获得招式");
            return;
        }
        if (profile.flatDeckSkills == null) profile.flatDeckSkills = new List<SkillSlot>();
        if (profile.storageSkillsAndItems == null) profile.storageSkillsAndItems = new List<SkillSlot>();
        profile.flatDeckSkills.RemoveAll(s => s == null || s.skillData == null);

        var existing = profile.flatDeckSkills.Find(s => s.skillData == skill);
        if ((existing != null && existing.level < 3) || profile.flatDeckSkills.Count < 5 || gm.inquiryDialogueUI == null)
        {
            onComplete?.Invoke(AcquireAndAutoEquipSkill(profile, skill));
            return;
        }

        var seq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        seq.id = "DLG-SKILL-SWAP-5SLOT";
        seq.triggerContext = DialogueTriggerContext.EventEncounter;
        seq.lines.Add(new DialogueLineEntry
        {
            speakerName = "招式更替",
            text = $"招槽已满，择槽换入《{skill.skillName}》："
        });

        int slotCount = Mathf.Min(5, profile.flatDeckSkills.Count);
        StatusDatabase swapStatusDb = GetStatusDatabase();
        for (int i = 0; i < slotCount; i++)
        {
            var oldSlot = profile.flatDeckSkills[i];
            string oldName = oldSlot != null && oldSlot.skillData != null ? oldSlot.skillData.skillName : "空槽";
            int oldLvl = oldSlot != null ? oldSlot.level : 1;
            SMDTooltipPayload swapTip = (oldSlot != null && oldSlot.skillData != null)
                ? SMDTooltipFormatter.BuildSkillPayload(
                    oldSlot.skillData, oldLvl, oldSlot.skillData.GetStaminaCost(oldLvl), swapStatusDb,
                    $"将被替换为《{skill.skillName}》")
                : null;
            seq.choices.Add(new DialogueChoiceEntry
            {
                choiceText = $"替换槽{i + 1}：{oldName} Lv.{oldLvl}",
                rewardAssetId = $"SWAP_SLOT:{i}",
                runtimeTooltipPayload = swapTip
            });
        }

        seq.choices.Add(new DialogueChoiceEntry
        {
            choiceText = "收入行囊（保留原 5 招）",
            rewardAssetId = "SWAP_KEEP"
        });

        gm.inquiryDialogueUI.ShowDialogue(seq, gm.MetaSave, (chosen) =>
        {
            UnityEngine.Object.Destroy(seq);
            if (chosen != null && chosen.rewardAssetId != null &&
                chosen.rewardAssetId.StartsWith("SWAP_SLOT:", StringComparison.Ordinal) &&
                int.TryParse(chosen.rewardAssetId.Substring("SWAP_SLOT:".Length), out int slotIdx) &&
                slotIdx >= 0 && slotIdx < profile.flatDeckSkills.Count)
            {
                var replaced = profile.flatDeckSkills[slotIdx];
                if (replaced != null && replaced.skillData != null)
                    profile.storageSkillsAndItems.Add(replaced);
                profile.flatDeckSkills[slotIdx] = new SkillSlot { skillData = skill, level = 1, quantity = 1 };
                onComplete?.Invoke($"已替换槽{slotIdx + 1}为《{skill.skillName}》");
                return;
            }

            profile.storageSkillsAndItems.Add(new SkillSlot { skillData = skill, level = 1, quantity = 1 });
            onComplete?.Invoke($"已将《{skill.skillName}》收入行囊");
        }, transparentUpperScene: true);
    }

    public string AcquireAndAutoEquipEquipment(PlayerProfile profile, EquipmentData eq, bool allowReplaceOccupied)
    {
        if (profile == null || eq == null) return "未获得装备";
        if (profile.storageEquipments == null) profile.storageEquipments = new List<EquipmentData>();

        switch (eq.equipType)
        {
            case EquipmentType.Valve:
                if (profile.equippedValve == null || allowReplaceOccupied)
                {
                    if (profile.equippedValve != null) profile.storageEquipments.Add(profile.equippedValve);
                    profile.equippedValve = eq;
                    return $"已装气阀《{eq.equipName}》（护臂显形）";
                }
                profile.storageEquipments.Add(eq);
                return $"《{eq.equipName}》已入行囊";

            case EquipmentType.Weapon:
                bool shouldEquipWeapon = profile.equippedWeapon == null ||
                                         profile.equippedWeapon.GetStableId() == DefaultStarterWeaponId ||
                                         allowReplaceOccupied ||
                                         eq.price > profile.equippedWeapon.price;
                if (shouldEquipWeapon)
                {
                    if (profile.equippedWeapon != null) profile.storageEquipments.Add(profile.equippedWeapon);
                    profile.equippedWeapon = eq;
                    return $"已装武器《{eq.equipName}》";
                }
                profile.storageEquipments.Add(eq);
                return $"《{eq.equipName}》已入行囊";

            case EquipmentType.Armor:
                bool shouldEquipArmor = profile.equippedArmor == null ||
                                        profile.equippedArmor.GetStableId() == DefaultStarterArmorId ||
                                        allowReplaceOccupied ||
                                        eq.durability > profile.equippedArmor.durability;
                if (shouldEquipArmor)
                {
                    int oldMax = profile.GetArmorExtraLife() + Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));
                    if (profile.equippedArmor != null) profile.storageEquipments.Add(profile.equippedArmor);
                    profile.equippedArmor = eq;
                    int newMax = profile.GetArmorExtraLife() + Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));
                    if (allowReplaceOccupied)
                    {
                        profile.currentExtraLife = newMax;
                    }
                    else
                    {
                        int delta = Mathf.Max(0, newMax - oldMax);
                        profile.currentExtraLife = Mathf.Clamp(profile.currentExtraLife + delta, 0, newMax);
                    }
                    return $"已装护甲《{eq.equipName}》";
                }
                profile.storageEquipments.Add(eq);
                return $"《{eq.equipName}》已入行囊";

            default:
                if (profile.equippedAccessories == null) profile.equippedAccessories = new List<EquipmentData>();
                int nullIdx = profile.equippedAccessories.FindIndex(a => a == null);
                if (nullIdx >= 0)
                {
                    profile.equippedAccessories[nullIdx] = eq;
                    return $"已佩戴《{eq.equipName}》";
                }
                if (profile.equippedAccessories.Count < 3)
                {
                    profile.equippedAccessories.Add(eq);
                    return $"已佩戴《{eq.equipName}》";
                }
                profile.storageEquipments.Add(eq);
                return $"遗物槽满，《{eq.equipName}》已入行囊";
        }
    }

    private List<PostBattleRewardOption> BuildPostBattleRewardOptions(
        StageNodeMapData stage, HashSet<string> excludedOfferedIds = null, HashSet<string> excludedPickedIds = null)
    {
        var results = new List<PostBattleRewardOption>();
        var profile = gm.playerProfile;
        if (stage == null || gm.contentRegistry == null || profile == null) return results;

        List<SkillData> CollectSkills(HashSet<string> excludeIds)
        {
            var list = new List<SkillData>();
            if (stage.shopSkillPoolIds == null) return list;
            var seenSkillIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in stage.shopSkillPoolIds)
            {
                if (string.IsNullOrEmpty(id) || !seenSkillIds.Add(id)) continue;
                if (!IsAssetUnlockedByBlueprints(id)) continue;
                if (excludeIds != null && excludeIds.Contains(id)) continue;
                var sk = gm.contentRegistry.GetSkill(id);
                if (sk == null) continue;
                var owned = profile.flatDeckSkills != null ? profile.flatDeckSkills.Find(s => s != null && s.skillData == sk) : null;
                if (owned != null && owned.level >= 3) continue;
                list.Add(sk);
            }
            return list;
        }

        List<EquipmentData> CollectEquips(HashSet<string> excludeIds)
        {
            var list = new List<EquipmentData>();
            if (stage.shopEquipPoolIds == null) return list;
            var seenEquipIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in stage.shopEquipPoolIds)
            {
                if (string.IsNullOrEmpty(id) || !seenEquipIds.Add(id)) continue;
                if (!IsAssetUnlockedByBlueprints(id)) continue;
                if (excludeIds != null && excludeIds.Contains(id)) continue;
                var eq = gm.contentRegistry.GetEquipment(id);
                if (eq == null) continue;
                if (eq == profile.equippedWeapon || eq == profile.equippedArmor || eq == profile.equippedValve) continue;
                if (profile.equippedAccessories != null && profile.equippedAccessories.Contains(eq)) continue;
                list.Add(eq);
            }
            return list;
        }

        var candidateSkills = CollectSkills(excludedOfferedIds);
        var candidateEquips = CollectEquips(excludedOfferedIds);
        // 若多轮剔除已展示项后候选池不足 3 件，退回仅剔除已选过项以保证能出满三选一
        if (candidateSkills.Count + candidateEquips.Count < 3 && excludedOfferedIds != null && excludedOfferedIds.Count > 0)
        {
            candidateSkills = CollectSkills(excludedPickedIds);
            candidateEquips = CollectEquips(excludedPickedIds);
        }

        // 候选 1：优先抽 1 个招式
        if (candidateSkills.Count > 0)
        {
            int idx = UnityEngine.Random.Range(0, candidateSkills.Count);
            results.Add(new PostBattleRewardOption { skill = candidateSkills[idx] });
            candidateSkills.RemoveAt(idx);
        }

        // 候选 2：优先抽 1 个装备（未装备气阀且池中有气阀时优先出气阀，便于首局体验 MC-01_arm_diff 与双道构筑）
        if (candidateEquips.Count > 0)
        {
            EquipmentData pickedEq = null;
            if (profile.equippedValve == null)
            {
                var valves = candidateEquips.FindAll(e => e.equipType == EquipmentType.Valve);
                if (valves.Count > 0)
                    pickedEq = valves[UnityEngine.Random.Range(0, valves.Count)];
            }
            if (pickedEq == null)
                pickedEq = candidateEquips[UnityEngine.Random.Range(0, candidateEquips.Count)];

            results.Add(new PostBattleRewardOption { equip = pickedEq });
            candidateEquips.Remove(pickedEq);
        }

        // 候选 3：从剩余合并池补抽至 3 项不重复奖励
        var remaining = new List<PostBattleRewardOption>();
        foreach (var sk in candidateSkills) remaining.Add(new PostBattleRewardOption { skill = sk });
        foreach (var eq in candidateEquips) remaining.Add(new PostBattleRewardOption { equip = eq });

        while (results.Count < 3 && remaining.Count > 0)
        {
            int idx = UnityEngine.Random.Range(0, remaining.Count);
            results.Add(remaining[idx]);
            remaining.RemoveAt(idx);
        }

        return results;
    }

    private static string FormatRewardOptionLabel(PostBattleRewardOption opt)
    {
        if (opt == null) return "战利品";
        if (opt.skill != null)
        {
            string pathLabel = opt.skill.skillPath switch
            {
                SkillPath.InnerForce => "内力",
                SkillPath.Steam => "蒸汽",
                SkillPath.Hybrid => "混修",
                _ => "基础"
            };
            return $"【招式·{pathLabel}】{opt.skill.skillName}";
        }
        if (opt.equip != null)
        {
            string typeLabel = opt.equip.equipType switch
            {
                EquipmentType.Valve => "气阀·显护臂",
                EquipmentType.Weapon => "武器",
                EquipmentType.Armor => "护甲",
                _ => "遗物"
            };
            return $"【{typeLabel}】{opt.equip.equipName}";
        }
        return "战利品";
    }

    private static string GetRewardOptionAssetId(PostBattleRewardOption opt)
    {
        if (opt == null) return "";
        if (opt.skill != null) return opt.skill.GetStableId();
        if (opt.equip != null) return opt.equip.GetStableId();
        return "";
    }

    private void PresentPostBattleRewardDraftSequence(
        StageNodeMapData stage, int totalRounds, int currentRound, int coalGain, int waterGain,
        HashSet<string> excludedOfferedIds, HashSet<string> excludedPickedIds, Action onDone)
    {
        if (currentRound > totalRounds)
        {
            onDone?.Invoke();
            return;
        }

        List<PostBattleRewardOption> options = BuildPostBattleRewardOptions(stage, excludedOfferedIds, excludedPickedIds);
        if (options.Count == 0 || gm.inquiryDialogueUI == null)
        {
            onDone?.Invoke();
            return;
        }

        if (excludedOfferedIds != null)
        {
            for (int i = 0; i < options.Count; i++)
            {
                string optId = GetRewardOptionAssetId(options[i]);
                if (!string.IsNullOrEmpty(optId)) excludedOfferedIds.Add(optId);
            }
        }

        gm.battleManager?.HideBroadcast();
        gm.SetBattleCanvasUiActive(false);

        var seq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        seq.id = $"DLG-POST-BATTLE-REWARD-DRAFT-{currentRound}";
        seq.triggerContext = DialogueTriggerContext.EventEncounter;

        string waterNote = waterGain > 0 ? $"，净水+{waterGain}" : "";
        string roundTag = totalRounds > 1 ? $"（残炉回响 {currentRound}/{totalRounds}）" : "";
        string lineText = currentRound == 1
            ? $"胜出！黑炭+{coalGain}{waterNote}{roundTag}，择一构筑："
            : $"残炉回响{roundTag}，再择一构筑：";
        seq.lines.Add(new DialogueLineEntry
        {
            speakerName = "战利整备",
            text = lineText
        });

        StatusDatabase draftStatusDb = GetStatusDatabase();
        for (int i = 0; i < options.Count; i++)
        {
            var opt = options[i];
            SMDTooltipPayload optTooltip = null;
            if (opt.skill != null)
            {
                var owned = gm.playerProfile != null && gm.playerProfile.flatDeckSkills != null
                    ? gm.playerProfile.flatDeckSkills.Find(s => s != null && s.skillData == opt.skill)
                    : null;
                int previewLv = owned != null ? Mathf.Min(3, owned.level + 1) : 1;
                string note = owned != null ? $"已持有·选后升Lv.{previewLv}" : null;
                optTooltip = SMDTooltipFormatter.BuildSkillPayload(
                    opt.skill, previewLv, opt.skill.GetStaminaCost(previewLv), draftStatusDb, note);
            }
            else if (opt.equip != null)
            {
                optTooltip = SMDTooltipFormatter.BuildEquipmentPayload(
                    opt.equip, gm.playerProfile, includeLoadPreview: true, draftStatusDb);
            }

            seq.choices.Add(new DialogueChoiceEntry
            {
                choiceText = FormatRewardOptionLabel(opt),
                rewardAssetId = $"BATTLE_REWARD:{i}",
                runtimeTooltipPayload = optTooltip
            });
        }

        seq.choices.Add(new DialogueChoiceEntry
        {
            choiceText = currentRound < totalRounds ? "跳过本轮（进入下一选）" : "跳过保留（继续前路）",
            rewardAssetId = "BATTLE_REWARD_SKIP"
        });

        Action advanceNext = () =>
        {
            PresentPostBattleRewardDraftSequence(stage, totalRounds, currentRound + 1, coalGain, waterGain,
                excludedOfferedIds, excludedPickedIds, onDone);
        };

        gm.inquiryDialogueUI.ShowDialogue(seq, gm.MetaSave, (chosen) =>
        {
            UnityEngine.Object.Destroy(seq);
            if (chosen != null && chosen.rewardAssetId != null &&
                chosen.rewardAssetId.StartsWith("BATTLE_REWARD:", StringComparison.Ordinal))
            {
                if (int.TryParse(chosen.rewardAssetId.Substring("BATTLE_REWARD:".Length), out int idx) &&
                    idx >= 0 && idx < options.Count)
                {
                    var picked = options[idx];
                    string pickedId = GetRewardOptionAssetId(picked);
                    if (excludedPickedIds != null && !string.IsNullOrEmpty(pickedId)) excludedPickedIds.Add(pickedId);

                    if (picked.skill != null)
                    {
                        AcquireSkillInteractive(gm.playerProfile, picked.skill, (resultMsg) =>
                        {
                            Debug.Log($"<color=#F2C14E>[#5-A 战后三选一·第{currentRound}轮] {resultMsg}</color>");
                            var owned = gm.playerProfile != null && gm.playerProfile.flatDeckSkills != null
                                ? gm.playerProfile.flatDeckSkills.Find(s => s != null && s.skillData == picked.skill)
                                : null;
                            int skLv = owned != null ? owned.level : 1;
                            var payload = LootRevealPayload.FromSkill(picked.skill, skLv, "战后战利", resultMsg, draftStatusDb);
                            ShowLootReveal(payload, advanceNext);
                        });
                        return;
                    }
                    string equipMsg = AcquireAndAutoEquipEquipment(gm.playerProfile, picked.equip, allowReplaceOccupied: false);
                    Debug.Log($"<color=#F2C14E>[#5-A 战后三选一·第{currentRound}轮] {equipMsg}</color>");
                    var eqPayload = LootRevealPayload.FromEquipment(picked.equip, gm.playerProfile, "战后战利", equipMsg, draftStatusDb);
                    ShowLootReveal(eqPayload, advanceNext);
                    return;
                }
            }

            Debug.Log($"[#5-A 战后三选一·第{currentRound}轮] 玩家选择跳过。");
            advanceNext();
        });
    }

    private void FinalizeNonBossStepAdvance()
    {
        gm.NotifyRunCurrencyOrProgressChanged();
        gm.RunSave.currentStepIndex++;
        ResetLockedStepState();
        gm.SyncProfileIntoRunSaveAndPersist();
        gm.ShowStageRouteUI();
    }

    private void OpenCampfire(StageNodeMapData stage)
    {
        if (gm.campfireUIManager != null)
        {
            bool canShowK1 = gm.MetaSave.hasNormalCleared &&
                             !gm.MetaSave.swordGatePermanentlyUnlocked &&
                             gm.RunSave.currentStageIndex < 3 &&
                             !gm.RunSave.emberSeedsLit[gm.RunSave.currentStageIndex];
            gm.campfireUIManager.ShowCampfire(stage, canShowK1, this);
        }
        else
        {
            ExecuteCampfireRestHeal(stage);
            AdvanceStepAfterNonCombatNode();
        }
    }

    // ==========================================
    // 第 5 步熄炉营地动作与 K1 投火点种
    // ==========================================

    public void ExecuteCampfireRestHeal(StageNodeMapData stage)
    {
        var profile = gm.playerProfile;
        int heal = Mathf.Max(5, Mathf.RoundToInt(profile.GetFinalMaxLife() * stage.campfireHealPct));
        profile.currentHp = Mathf.Min(profile.GetFinalMaxLife(), profile.currentHp + heal);
        profile.currentExtraLife = profile.GetArmorExtraLife() + Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));
        Debug.Log($"<color=#F2C14E>[熄炉营地·烤火喘息] 恢复 {heal} HP，护甲耐久已修满。</color>");
    }

    public bool ExecuteCampfireUpgradeRandomOrFirstSkill(StageNodeMapData stage, SkillSlot targetSlot = null)
    {
        var profile = gm.playerProfile;
        if (!profile.ConsumeGold(stage.campfireUpgradeCoalCost)) return false;

        SkillSlot chosen = targetSlot;
        if (chosen == null)
        {
            var deck = profile.GetEffectiveDeckSkills();
            chosen = deck.Find(s => s != null && s.skillData != null && s.skillData.skillType != SkillType.Item && s.level < 3);
        }
        if (chosen == null) return false;

        chosen.level = Mathf.Min(3, chosen.level + 1);
        Debug.Log($"<color=#F2C14E>[熄炉营地·炉边淬招] 《{chosen.skillData.skillName}》升至 Lv.{chosen.level}！</color>");
        return true;
    }

    public bool ExecuteCampfireDrinkWater(StageNodeMapData stage)
    {
        var profile = gm.playerProfile;
        if (!profile.ConsumeCleanWater(1)) return false;

        int heal = Mathf.Max(10, Mathf.RoundToInt(profile.GetFinalMaxLife() * stage.campfireWaterHealPct));
        profile.currentHp = Mathf.Min(profile.GetFinalMaxLife(), profile.currentHp + heal);
        // P1-Batch3 #5-F1：饮水调息同步修满护甲耐久
        profile.currentExtraLife = profile.GetArmorExtraLife() + Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));
        profile.hasCampfireFocusBuff = true;
        Debug.Log($"<color=#EAE6DC>[熄炉营地·饮水调息] 消耗 1 净水，恢复 {heal} HP，护甲已修满，下战开局获得【集中】！</color>");
        return true;
    }

    private void CompleteK1EmberSeedLighting()
    {
        if (gm.RunSave == null || gm.RunSave.currentStageIndex < 0 || gm.RunSave.currentStageIndex >= 3) return;
        gm.RunSave.emberSeedsLit[gm.RunSave.currentStageIndex] = true;
        Debug.Log($"<color=#D93829>[K1 投火点种] 第 {gm.RunSave.currentStageIndex + 1} 枚【余烬种】已点亮！远方传来一声镇岁剑低鸣！</color>");

        gm.SyncProfileIntoRunSaveAndPersist();
        gm.NotifyRunCurrencyOrProgressChanged();
    }

    /// <summary>
    /// P1-Batch3 #5-F3：K1 弃器投炉自选弹窗（取消不扣代价、不点炉、不耗营地行动权）。
    /// </summary>
    public void PresentK1SacrificePicker(K1SacrificeOption option, Action<bool, string> onResolved)
    {
        if (option == null || option.sacrificeType != K1SacrificeType.DestroyRelicOrDowngradeSkill || gm.inquiryDialogueUI == null)
        {
            ExecuteK1EmberSacrifice(option);
            onResolved?.Invoke(true, "余烬种燃起，镇岁剑发出低沉一鸣。");
            return;
        }

        var profile = gm.playerProfile;
        var seq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        seq.id = "DLG-K1-SACRIFICE-PICKER";
        seq.triggerContext = DialogueTriggerContext.EventEncounter;

        var relicIndices = new List<int>();
        if (profile.equippedAccessories != null)
        {
            for (int i = 0; i < profile.equippedAccessories.Count; i++)
                if (profile.equippedAccessories[i] != null) relicIndices.Add(i);
        }

        var highSkillRefs = new List<SkillSlot>();
        if (relicIndices.Count == 0)
        {
            var deck = profile.GetEffectiveDeckSkills();
            for (int i = 0; i < deck.Count; i++)
                if (deck[i] != null && deck[i].skillData != null && deck[i].level > 1) highSkillRefs.Add(deck[i]);
        }

        if (relicIndices.Count > 0)
        {
            StatusDatabase k1StatusDb = GetStatusDatabase();
            seq.lines.Add(new DialogueLineEntry { speakerName = "弃器投炉", text = "择一件已戴遗物投入旧炉：" });
            for (int k = 0; k < relicIndices.Count; k++)
            {
                int idx = relicIndices[k];
                var relic = profile.equippedAccessories[idx];
                seq.choices.Add(new DialogueChoiceEntry
                {
                    choiceText = $"投入遗物：{relic.equipName}",
                    rewardAssetId = $"K1_RELIC:{idx}",
                    runtimeTooltipPayload = SMDTooltipFormatter.BuildEquipmentPayload(
                        relic, profile, includeLoadPreview: false, k1StatusDb)
                });
            }
        }
        else if (highSkillRefs.Count > 0)
        {
            StatusDatabase k1StatusDb = GetStatusDatabase();
            seq.lines.Add(new DialogueLineEntry { speakerName = "弃器投炉", text = "无遗物可弃，择一门招式降阶：" });
            for (int k = 0; k < highSkillRefs.Count; k++)
            {
                var sl = highSkillRefs[k];
                seq.choices.Add(new DialogueChoiceEntry
                {
                    choiceText = $"降级招式：{sl.skillData.skillName} Lv.{sl.level}→Lv.{sl.level - 1}",
                    rewardAssetId = $"K1_SKILL:{k}",
                    runtimeTooltipPayload = SMDTooltipFormatter.BuildSkillPayload(
                        sl.skillData, sl.level, sl.skillData.GetStaminaCost(sl.level), k1StatusDb,
                        $"投炉后降为 Lv.{sl.level - 1}")
                });
            }
        }
        else
        {
            seq.lines.Add(new DialogueLineEntry { speakerName = "弃器投炉", text = "无遗物与高阶招，改割 8 点生命上限：" });
            seq.choices.Add(new DialogueChoiceEntry
            {
                choiceText = "断血燃种兜底（最大生命-8）",
                rewardAssetId = "K1_HP_FALLBACK"
            });
        }

        seq.choices.Add(new DialogueChoiceEntry
        {
            choiceText = "返回营地（取消）",
            rewardAssetId = "K1_CANCEL"
        });

        gm.inquiryDialogueUI.ShowDialogue(seq, gm.MetaSave, (chosen) =>
        {
            UnityEngine.Object.Destroy(seq);
            if (chosen == null || chosen.rewardAssetId == "K1_CANCEL")
            {
                onResolved?.Invoke(false, "");
                return;
            }

            if (chosen.rewardAssetId.StartsWith("K1_RELIC:", StringComparison.Ordinal) &&
                int.TryParse(chosen.rewardAssetId.Substring("K1_RELIC:".Length), out int rIdx) &&
                profile.equippedAccessories != null && rIdx >= 0 && rIdx < profile.equippedAccessories.Count &&
                profile.equippedAccessories[rIdx] != null)
            {
                string removedName = profile.equippedAccessories[rIdx].equipName;
                profile.equippedAccessories[rIdx] = null;
                Debug.Log($"[K1 弃器点种] 玩家自选投入遗物：{removedName}");
            }
            else if (chosen.rewardAssetId.StartsWith("K1_SKILL:", StringComparison.Ordinal) &&
                     int.TryParse(chosen.rewardAssetId.Substring("K1_SKILL:".Length), out int sIdx) &&
                     sIdx >= 0 && sIdx < highSkillRefs.Count)
            {
                highSkillRefs[sIdx].level = Mathf.Max(1, highSkillRefs[sIdx].level - 1);
                Debug.Log($"[K1 弃器点种] 玩家自选降级招式：{highSkillRefs[sIdx].skillData.skillName} → Lv.{highSkillRefs[sIdx].level}");
            }
            else if (chosen.rewardAssetId == "K1_HP_FALLBACK")
            {
                profile.maxHpSacrificePenalty += 8;
                profile.currentHp = Mathf.Clamp(profile.currentHp, 1, profile.GetFinalMaxLife());
                Debug.Log("[K1 弃器点种] 无遗物/高阶招兜底：最大生命 -8。");
            }

            CompleteK1EmberSeedLighting();
            onResolved?.Invoke(true, "余烬种燃起，镇岁剑发出低沉一鸣。");
        }, transparentUpperScene: true);
    }

    public void ExecuteK1EmberSacrifice(K1SacrificeOption option)
    {
        if (gm.RunSave == null || gm.RunSave.currentStageIndex < 0 || gm.RunSave.currentStageIndex >= 3) return;
        var profile = gm.playerProfile;

        if (option != null)
        {
            if (option.sacrificeType == K1SacrificeType.MaxHpPercent)
            {
                int loss = Mathf.Max(5, Mathf.RoundToInt(profile.GetFinalMaxLife() * (option.value / 100f)));
                profile.maxHpSacrificePenalty += loss;
                profile.currentHp = Mathf.Clamp(profile.currentHp, 1, profile.GetFinalMaxLife());
            }
            else if (option.sacrificeType == K1SacrificeType.DestroyRelicOrDowngradeSkill)
            {
                int accIdx = profile.equippedAccessories.FindIndex(a => a != null);
                if (accIdx >= 0)
                {
                    Debug.Log($"[K1 弃器点种] 投入遗物：{profile.equippedAccessories[accIdx].equipName}");
                    profile.equippedAccessories[accIdx] = null;
                }
                else
                {
                    var deck = profile.GetEffectiveDeckSkills();
                    var highSkill = deck.Find(s => s != null && s.level > 1);
                    if (highSkill != null) highSkill.level--;
                    else profile.maxHpSacrificePenalty += 8;
                }
            }
        }

        CompleteK1EmberSeedLighting();
    }

    public void AdvanceStepAfterNonCombatNode()
    {
        gm.RunSave.currentStepIndex++;
        ResetLockedStepState();
        gm.SyncProfileIntoRunSaveAndPersist();
        gm.ShowStageRouteUI();
    }

    // ==========================================
    // P1-Batch3 #8-F4：Editor 调试面板安全桥接方法
    // ==========================================

    public void DebugJumpToStageStep(int stepZeroBased, bool branchA)
    {
        if (gm == null) return;
        if (gm.RunSave == null || !gm.RunSave.hasActiveRun)
        {
            StartNewRunFromHub();
        }
        if (gm.RunSave == null) return;
        gm.RunSave.currentStepIndex = Mathf.Clamp(stepZeroBased, 0, 5);
        ResetLockedStepState();
        gm.SyncProfileIntoRunSaveAndPersist();
        EnterStepNode(gm.RunSave.currentStepIndex, branchA);
    }

    public void DebugTriggerEncounterEvent(EncounterEventData evt)
    {
        if (evt == null || gm == null || gm.inquiryDialogueUI == null) return;
        gm.HideAllRunOverlays();
        if (gm.battleManager != null) gm.battleManager.gameObject.SetActive(false);
        PresentEncounterEvent(evt, overrideDesc: null);
    }

    public void DebugSetBlacksmithMode(string mode)
    {
        if (gm == null || gm.MetaSave == null) return;
        switch (mode)
        {
            case "Present":
                gm.MetaSave.blacksmithPermanentDeparted = false;
                gm.MetaSave.lastHubBlacksmithWasAway = false;
                ActiveBlacksmithNpcId = SMDL1Registry.NPC_BLACKSMITH;
                break;
            case "Away":
                gm.MetaSave.blacksmithPermanentDeparted = false;
                gm.MetaSave.lastHubBlacksmithWasAway = true;
                ActiveBlacksmithNpcId = SMDL1Registry.NPC_ATAN;
                break;
            case "Departed":
                gm.MetaSave.blacksmithPermanentDeparted = true;
                gm.MetaSave.swordGatePermanentlyUnlocked = true;
                ActiveBlacksmithNpcId = SMDL1Registry.NPC_ATAN;
                break;
        }
        SaveSystem.SaveMeta(gm.MetaSave);
        if (gm.hubUIManager != null && gm.hubUIManager.gameObject.activeInHierarchy)
            gm.hubUIManager.RefreshAll();
    }

    // ==========================================
    // 战后结算：4A 双通货留存、K1+S1 剑门与 E2 终局
    // ==========================================

    public void OnBattleResolvedV2(bool isWin, bool wasInquirySurrender)
    {
        if (gm.RunSave != null)
        {
            int battleTurns = gm.battleManager != null ? Mathf.Max(0, gm.battleManager.currentTurnNumber) : 0;
            gm.RunSave.totalTurnsThisRun += battleTurns;
            if (isWin) gm.RunSave.enemiesDefeatedThisRun++;
        }

        if (!isWin)
        {
            HandleRunDefeat();
            return;
        }

        gm.SavePlayerBattleStatePublic();

        // 发放单场黑炭与净水奖励
        int coalGain = ActiveCombatStep != null
            ? UnityEngine.Random.Range(ActiveCombatStep.rewardCoalMin, ActiveCombatStep.rewardCoalMax + 1)
            : 25;
        int waterGain = ActiveCombatStep != null ? ActiveCombatStep.rewardWater : 0;

        if (gm.battleManager != null && gm.battleManager.enemyEntity != null && gm.battleManager.enemyEntity.roleData != null)
        {
            var eData = gm.battleManager.enemyEntity.roleData;
            if (ActiveCombatIsBoss || ActiveCombatIsGuestBoss)
            {
                coalGain = Mathf.Max(coalGain, eData.goldReward);
                waterGain = Mathf.Max(waterGain, eData.waterReward);
                if (ActiveCombatIsGuestBoss)
                {
                    int stgOrder = (gm.RunSave != null ? gm.RunSave.currentStageIndex + 1 : 1);
                    float rewardScale = CombatMath.ActiveConfig.GetGuestBossRewardScale(stgOrder);
                    coalGain = Mathf.RoundToInt(coalGain * rewardScale);
                    waterGain = Mathf.Max(1, Mathf.RoundToInt(waterGain * rewardScale));
                }
            }
        }

        // P1-Batch1：结算 RewardModifierEquipEffect（如 EQ-RLC-02 旧铜算盘 +30% 战利品黑炭）
        if (gm.playerProfile != null)
        {
            int bonusCoalPct = 0;
            var activeEquips = GetPlayerActiveEquipsForMeta(gm.playerProfile);
            for (int i = 0; i < activeEquips.Count; i++)
            {
                var eq = activeEquips[i];
                if (eq == null || eq.equipEffects == null) continue;
                for (int j = 0; j < eq.equipEffects.Count; j++)
                {
                    if (eq.equipEffects[j] is GlobalBattleRules.RewardModifierEquipEffect rm && rm.isGold && rm.bonusAmount > 0)
                        bonusCoalPct += rm.bonusAmount;
                }
            }
            if (bonusCoalPct > 0)
            {
                int bonusCoal = Mathf.RoundToInt(coalGain * (bonusCoalPct / 100f));
                coalGain += bonusCoal;
                Debug.Log($"<color=#F2C14E>[旧铜算盘] 战利品黑炭 +{bonusCoalPct}%（+{bonusCoal}）→ 共 +{coalGain}</color>");
            }
        }

        lastBattleCoalGain = coalGain;
        lastBattleWaterGain = waterGain;

        gm.playerProfile.totalGold += coalGain;
        gm.playerProfile.cleanWater += waterGain;
        if (waterGain > 0 && gm.RunSave != null) gm.RunSave.runCleanWaterEarned += waterGain;
        gm.NotifyRunCurrencyOrProgressChanged();
        Debug.Log($"<color=#F2C14E>[战后结算] 获得 黑炭 +{coalGain}，净水 +{waterGain}</color>");

        int extraLootDrafts = GetExtraLootDraftCount(gm.playerProfile);

        if (ActiveCombatIsFinalBoss)
        {
            // P1-Batch3 #5-F4：终局 Boss 保持直进 E2 结局抉择（不拖节奏）
            OnFinalBossCleared();
            return;
        }

        if (ActiveCombatIsBoss)
        {
            // P1-Batch3 #5-F4：非终局关底 Boss 保底 1 轮战利品三选一（戴《残炉回响匣》为 2 轮）
            if (gm.inquiryDialogueUI != null && gm.contentRegistry != null)
            {
                int totalRounds = 1 + extraLootDrafts;
                PresentPostBattleRewardDraftSequence(GetCurrentStageMap(), totalRounds, 1,
                    lastBattleCoalGain, lastBattleWaterGain,
                    new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal),
                    () => OnStageBossVictory(wasInquirySurrender));
                return;
            }
            OnStageBossVictory(wasInquirySurrender);
            return;
        }

        // P0-3(g): 非 Boss 战（普通/精英/悬赏）胜利后，若装备护甲则自动小幅补甲 max(4, floor(MaxArmor * 0.25f))，保纯内力流 6 步闯关节奏
        if (gm.playerProfile != null && gm.playerProfile.equippedArmor != null)
        {
            int maxArmor = gm.playerProfile.GetArmorExtraLife() +
                           Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));
            if (maxArmor > 0 && gm.playerProfile.currentExtraLife < maxArmor)
            {
                int armorRestore = Mathf.Max(4, Mathf.FloorToInt(maxArmor * 0.25f));
                int oldArmor = gm.playerProfile.currentExtraLife;
                gm.playerProfile.currentExtraLife = Mathf.Min(maxArmor, oldArmor + armorRestore);
                int gained = gm.playerProfile.currentExtraLife - oldArmor;
                if (gained > 0)
                {
                    Debug.Log($"<color=#F2C14E>[战后整备] 护甲自动修补 +{gained}（{gm.playerProfile.currentExtraLife}/{maxArmor}）</color>");
                }
            }
        }

        // #5-A + P1-Batch1: 精英(步3) / 悬赏(步4A) 支持【残炉回响匣】连续弹出 1 + extra 轮不重复三选一
        if (gm.inquiryDialogueUI != null && gm.contentRegistry != null)
        {
            bool eligibleForExtra = ActiveCombatNodeType == StageNodeType.EliteCombat ||
                                    ActiveCombatNodeType == StageNodeType.BountyCombat;
            int totalRounds = 1 + (eligibleForExtra ? extraLootDrafts : 0);
            PresentPostBattleRewardDraftSequence(GetCurrentStageMap(), totalRounds, 1,
                coalGain, waterGain,
                new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal),
                FinalizeNonBossStepAdvance);
            return;
        }

        // 无弹窗控制器兜底：直接推进到下一步
        FinalizeNonBossStepAdvance();
    }

    private void OnStageBossVictory(bool wasInquirySurrender)
    {
        int stageIdx = gm.RunSave.currentStageIndex;

        // 过关护甲自动回满（保留当前 HP 与构筑）
        gm.playerProfile.currentExtraLife = gm.playerProfile.GetArmorExtraLife() +
                                            Mathf.RoundToInt(SumHubUpgradeEffect(HubUpgradeEffectType.BonusInitArmorDurability));

        if (stageIdx < 2)
        {
            // m-02: 推进下一关前先检查目标 StageNodeMapData 是否已配置（M1 垂直切片仅建表 STG-01），缺关时安全走切片通关结算
            string nextStageId = GetStageIdByIndex(stageIdx + 1);
            StageNodeMapData nextStage = gm.contentRegistry != null ? gm.contentRegistry.GetStage(nextStageId) : null;
            if (nextStage == null)
            {
                Debug.Log($"<color=#F2C14E>[M1 焦煤关垂直切片通关] 目标关 {nextStageId} 尚未建表，进入通用凯旋结算卡。</color>");
                CompleteM1SliceVictoryWithSummary();
                return;
            }

            if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySound();

            // 进入下一道剑关 (STG-02 / STG-03)
            gm.RunSave.currentStageIndex++;
            gm.RunSave.currentStepIndex = 0;
            ResetLockedStepState();
            RollBossForCurrentStage();
            gm.SyncProfileIntoRunSaveAndPersist();
            gm.ShowStageRouteUI();
            return;
        }

        if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySound();

        // 第 3 关 (STG-03 断云关) Boss 击败 → K1 + S1 青铜剑门核心分支
        if (!gm.MetaSave.swordGatePermanentlyUnlocked && gm.MetaSave.hasNormalCleared && gm.RunSave.AreAllThreeEmberSeedsLit())
        {
            // 三声剑鸣当场开门 + S1 永久解锁 + 周铁头永久离去阿炭接班！
            gm.MetaSave.swordGatePermanentlyUnlocked = true;
            gm.MetaSave.blacksmithPermanentDeparted = true;
            SaveSystem.SaveMeta(gm.MetaSave);
            Debug.Log("<color=#D93829>[K1+S1 三声剑鸣] 三枚余烬种共鸣，青铜剑门当场永久开启！周铁头已离栈前往天剑之下！</color>");
            EnterFinalStageSTG04();
            return;
        }

        if (gm.MetaSave.swordGatePermanentlyUnlocked)
        {
            // 已永久解锁：弹出门前二选一（「踏入剑门」vs「止步结算」）
            if (gm.stageRouteUIManager != null)
            {
                gm.stageRouteUIManager.ShowSwordGateChoice(EnterFinalStageSTG04, CompleteNormalRunAndReturnHub);
            }
            else
            {
                EnterFinalStageSTG04();
            }
            return;
        }

        // 首通或未点亮三枚余烬种：门前止步普通通关
        CompleteNormalRunAndReturnHub();
    }

    public void EnterFinalStageSTG04()
    {
        gm.RunSave.currentStageIndex = 3;
        gm.RunSave.currentStepIndex = 0;
        gm.RunSave.activeStageBossId = SMDL1Registry.BS_FINAL;
        gm.SyncProfileIntoRunSaveAndPersist();
        StartBossWithOptionalInquiry();
    }

    /// <summary>
    /// M-06: 净水增量精准结算（保留单局全部新赚净水，并按实际局内消耗扣减，杜绝 Mathf.Max 吞收益或无限白嫖）。
    /// </summary>
    private int SettleRunCleanWaterIntoMeta(float earnRetainRate)
    {
        if (gm.MetaSave == null || gm.playerProfile == null) return 0;
        int carried = gm.RunSave != null ? gm.RunSave.runInitialWaterCarried : 1;
        int earned = gm.RunSave != null ? gm.RunSave.runCleanWaterEarned : 0;
        int endWater = Mathf.Max(0, gm.playerProfile.cleanWater);

        int consumed = Mathf.Max(0, (carried + earned) - endWater);
        int retainedEarned = Mathf.RoundToInt(earned * Mathf.Clamp01(earnRetainRate));
        int netDelta = retainedEarned - consumed;
        gm.MetaSave.metaCleanWater = Mathf.Max(0, gm.MetaSave.metaCleanWater + netDelta);
        return netDelta;
    }

    private RunSummaryPayload BuildRunSummaryPayload(bool isVictory, int coalBefore, float coalRate, int coalRetained, int waterNetDelta)
    {
        StageNodeMapData stage = GetCurrentStageMap();
        string stageName = (stage != null && !string.IsNullOrEmpty(stage.stageName)) ? stage.stageName : "焦煤关";
        int stepNum = gm.RunSave != null ? Mathf.Clamp(gm.RunSave.currentStepIndex + 1, 1, 6) : 1;
        string opponent = (gm.RunSave != null && !string.IsNullOrEmpty(gm.RunSave.lastOpponentName))
            ? gm.RunSave.lastOpponentName
            : "无名强敌";

        var profile = gm.playerProfile;
        var buildSb = new System.Text.StringBuilder();
        if (profile != null)
        {
            string weaponName = profile.equippedWeapon != null ? profile.equippedWeapon.equipName : "无";
            string armorName = profile.equippedArmor != null ? profile.equippedArmor.equipName : "无";
            string valveName = profile.equippedValve != null ? profile.equippedValve.equipName : "未装配";
            buildSb.AppendLine($"武器：{weaponName}　护具：{armorName}");
            buildSb.AppendLine($"气阀：{valveName}");

            var relicNames = new List<string>();
            if (profile.equippedAccessories != null)
            {
                for (int i = 0; i < profile.equippedAccessories.Count; i++)
                {
                    if (profile.equippedAccessories[i] != null && !string.IsNullOrEmpty(profile.equippedAccessories[i].equipName))
                        relicNames.Add(profile.equippedAccessories[i].equipName);
                }
            }
            buildSb.AppendLine($"遗物：{(relicNames.Count > 0 ? string.Join("、", relicNames) : "无")}");

            var skillNames = new List<string>();
            var deck = profile.GetEffectiveDeckSkills();
            if (deck != null)
            {
                for (int i = 0; i < deck.Count; i++)
                {
                    var sl = deck[i];
                    if (sl != null && sl.skillData != null && sl.skillData.skillType != SkillType.Item)
                        skillNames.Add($"{sl.skillData.skillName}Lv.{sl.level}");
                }
            }
            buildSb.Append($"招式：{(skillNames.Count > 0 ? string.Join(" / ", skillNames) : "无")}");
        }

        return new RunSummaryPayload
        {
            isVictory = isVictory,
            headerTitle = isVictory ? "焦煤关破 · 凯旋结算" : "断剑沉炉 · 战败结算",
            stageStepLine = isVictory ? $"通关节点：{stageName} · 第 {stepNum} 步" : $"止步节点：{stageName} · 第 {stepNum} 步",
            opponentLine = isVictory ? $"击败对手：{opponent}" : $"击倒你的对手：{opponent}",
            enemiesDefeated = gm.RunSave != null ? gm.RunSave.enemiesDefeatedThisRun : 0,
            totalTurns = gm.RunSave != null ? gm.RunSave.totalTurnsThisRun : 0,
            totalDamageDealt = gm.RunSave != null ? gm.RunSave.totalDamageDealtThisRun : 0,
            coalCarriedBeforeSettle = coalBefore,
            coalRetainRate = coalRate,
            coalRetained = coalRetained,
            metaCoalAfter = gm.MetaSave != null ? gm.MetaSave.metaBlackCoal : 0,
            waterNetDelta = waterNetDelta,
            metaWaterAfter = gm.MetaSave != null ? gm.MetaSave.metaCleanWater : 0,
            buildSummaryText = buildSb.ToString(),
            primaryButtonLabel = isVictory ? "携收获返回歇炭栈" : "携余炭返回歇炭栈"
        };
    }

    private void CompleteM1SliceVictoryWithSummary()
    {
        // 1. 先淡出 BGM 至静音，再完整播一次胜利音（此处不与 OnStageBossVictory 重复播放）
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.None);
            AudioManager.Instance.SetBgmContextDucking(1.0f, 0.25f);
            AudioManager.Instance.PlayVictorySound();
        }
        gm.SetBattleCanvasUiActive(false);

        // 2. 先结算持久化 MetaSave 与 ClearRunSave（防强退丢炭/SL），在清空前抓取统计快照
        var cfg = CombatMath.ActiveConfig;
        float retainRate = cfg != null ? cfg.coalRetainOnClearRate : 1.0f;
        int coalBefore = gm.playerProfile != null ? gm.playerProfile.totalGold : 0;
        int retainedCoal = Mathf.RoundToInt(coalBefore * retainRate);
        gm.MetaSave.metaBlackCoal += retainedCoal;
        int waterNetDelta = SettleRunCleanWaterIntoMeta(1.0f);
        gm.MetaSave.hasNormalCleared = true;
        gm.MetaSave.totalRunsCleared++;

        RunSummaryPayload payload = BuildRunSummaryPayload(true, coalBefore, retainRate, retainedCoal, waterNetDelta);

        if (gm.RunSave != null) gm.RunSave.hasActiveRun = false;
        SaveSystem.ClearRunSave();
        SaveSystem.SaveMeta(gm.MetaSave);
        Debug.Log($"<color=#F2C14E>[M1 切片凯旋结算] 带回黑炭 +{retainedCoal}，净水净变化 {waterNetDelta}，已落盘等待玩家点击返回歇炭栈。</color>");

        // 3. 弹通用凯旋结算卡，点击主按钮后再回歇炭栈淡入 Default BGM
        RunSummaryModalUI modal = RunSummaryModalUI.EnsureOrGetInstance();
        if (modal != null)
        {
            modal.Show(payload, () => gm.EnterHubSceneUI());
        }
        else
        {
            gm.EnterHubSceneUI();
        }
    }

    public void CompleteNormalRunAndReturnHub()
    {
        var cfg = CombatMath.ActiveConfig;
        int retainedCoal = Mathf.RoundToInt(gm.playerProfile.totalGold * cfg.coalRetainOnClearRate);
        gm.MetaSave.metaBlackCoal += retainedCoal;
        SettleRunCleanWaterIntoMeta(1.0f);
        gm.MetaSave.hasNormalCleared = true;
        gm.MetaSave.totalRunsCleared++;

        SaveSystem.ClearRunSave();
        SaveSystem.SaveMeta(gm.MetaSave);
        Debug.Log($"<color=#F2C14E>[普通通关·门前止步] 带回黑炭 +{retainedCoal}，净水留存 {gm.MetaSave.metaCleanWater}。回歇炭栈触发姜婆 K1 提示！</color>");
        gm.EnterHubSceneUI();
    }

    private void OnFinalBossCleared()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySound();
        // E2：弹出结局 A（放开巨剑）/ 结局 B（接替卡剑）二选一，绝不锁档
        if (gm.inquiryDialogueUI != null)
        {
            var endingChoice = ScriptableObject.CreateInstance<DialogueSequenceData>();
            endingChoice.id = "DLG-ENDING-CHOICE";
            endingChoice.lines.Add(new DialogueLineEntry
            {
                speakerId = SMDL1Registry.BS_FINAL,
                speakerName = "初代守剑 · 周铁",
                text = "剑撑不住了。你来选。"
            });
            endingChoice.choices.Add(new DialogueChoiceEntry { choiceText = "放开镇岁剑（结局 A）", isInquirySuccess = true });
            endingChoice.choices.Add(new DialogueChoiceEntry { choiceText = "接替卡住巨剑（结局 B）", isInquirySuccess = false });

            gm.inquiryDialogueUI.ShowDialogue(endingChoice, gm.MetaSave, (choice) =>
            {
                UnityEngine.Object.Destroy(endingChoice);
                FinalizeEndingAndReturnHub(choice != null && choice.isInquirySuccess);
            });
        }
        else
        {
            FinalizeEndingAndReturnHub(true);
        }
    }

    public void FinalizeEndingAndReturnHub(bool isEndingA)
    {
        if (isEndingA) gm.MetaSave.endingAReached = true;
        else gm.MetaSave.endingBReached = true;

        int retainedCoal = Mathf.RoundToInt(gm.playerProfile.totalGold * CombatMath.ActiveConfig.coalRetainOnClearRate);
        gm.MetaSave.metaBlackCoal += retainedCoal;
        SettleRunCleanWaterIntoMeta(1.0f);
        gm.MetaSave.totalRunsCleared++;

        SaveSystem.ClearRunSave();
        SaveSystem.SaveMeta(gm.MetaSave);
        Debug.Log($"<color=#F2C14E>[E2 终局达成] 已记录{(isEndingA ? "结局 A" : "结局 B")}，存档永不锁档，返回歇炭栈进入自由模式！</color>");
        gm.EnterHubSceneUI();
    }

    private void HandleRunDefeat()
    {
        // 1. 先平滑淡出 BGM 至静音，完整播完 2.2s 战败音，隐藏战斗 HUD
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.None);
            AudioManager.Instance.SetBgmContextDucking(1.0f, 0.25f);
            AudioManager.Instance.PlayDefeatSound();
        }
        gm.SetBattleCanvasUiActive(false);

        // 2. 先结算持久化 MetaSave 与 ClearRunSave（防强退丢炭/SL），在清空前抓取统计快照
        float retainRate = Mathf.Clamp(CombatMath.ActiveConfig.coalRetainOnDeathBaseRate + SumHubUpgradeEffect(HubUpgradeEffectType.BonusCoalRetainRate), 0.1f, 0.9f);
        int coalBefore = gm.playerProfile != null ? gm.playerProfile.totalGold : 0;
        int retainedCoal = Mathf.RoundToInt(coalBefore * retainRate);

        gm.MetaSave.metaBlackCoal += retainedCoal;
        int waterNetDelta = SettleRunCleanWaterIntoMeta(CombatMath.ActiveConfig.waterRetainOnDeathRate);

        RunSummaryPayload payload = BuildRunSummaryPayload(false, coalBefore, retainRate, retainedCoal, waterNetDelta);

        if (gm.RunSave != null) gm.RunSave.hasActiveRun = false;
        SaveSystem.ClearRunSave();
        SaveSystem.SaveMeta(gm.MetaSave);
        Debug.Log($"<color=#E88B2E>[倒回残年起点] 按 {retainRate:P0} 带回黑炭 +{retainedCoal}，净水净变化 {waterNetDelta}（局外余 {gm.MetaSave.metaCleanWater}），等待结算卡确认回歇炭栈。</color>");

        // 3. 弹通用战败结算卡，点击主按钮后再回歇炭栈淡入 Default BGM
        RunSummaryModalUI modal = RunSummaryModalUI.EnsureOrGetInstance();
        if (modal != null)
        {
            modal.Show(payload, () => gm.EnterHubSceneUI());
        }
        else
        {
            gm.EnterHubSceneUI();
        }
    }
}
