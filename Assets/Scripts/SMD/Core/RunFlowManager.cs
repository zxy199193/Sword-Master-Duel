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
    public bool ActiveCombatIsBoss { get; private set; }
    public bool ActiveCombatIsFinalBoss { get; private set; }
    public bool ActiveCombatIsGuestBoss { get; private set; }

    public RunFlowManager(GameManager gameManager)
    {
        gm = gameManager;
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

        // 日常障眼法：未离去前按概率随机外出，由阿炭无缝代班（100% 同功能）
        float awayChance = CombatMath.ActiveConfig.blacksmithDailyAwayChance;
        bool isAway = gm.MetaSave.totalRunsStarted > 0 && UnityEngine.Random.value < awayChance;
        ActiveBlacksmithNpcId = isAway ? SMDL1Registry.NPC_ATAN : SMDL1Registry.NPC_BLACKSMITH;
        Debug.Log($"[HUB-01] 今日铁匠炉当班 NPC：{ActiveBlacksmithNpcId}（{(isAway ? "周铁头外出·阿炭代班" : "周铁头在栈")}）");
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

    private sealed class MerchantShelfOffer
    {
        public SkillData skill;
        public EquipmentData equip;
        public bool isArmorRepair;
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
        profile.currentStamina = profile.GetFinalMaxStamina();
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
            runCleanWaterEarned = 0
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
                // M6-v1.19：第 2B 步奇遇池预留「哈得三友」低概率跨关随机乱入
                if (TryRollGuestBossIntrusion(stage, step, isBountyNode: false, out RoleData eventGuest))
                {
                    StartGuestBossCombat(eventGuest, stage);
                }
                else
                {
                    StartEncounterEvent(step.eventPoolIdsB);
                }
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

        Debug.Log($"<color=#F2C14E>[哈得三友跨关乱入] 第 {stage.stageOrder} 关遭遇 {guestBoss.roleName} ({guestId})！</color>");
        gm.LaunchSingleBattleV2(guestBoss, inquiryWeakened: false, stageOrder: stage.stageOrder, enableStageMist: stage.enableStageMist);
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
        gm.LaunchSingleBattleV2(enemy, inquiryWeakened: false,
            stageOrder: stage != null ? stage.stageOrder : 1,
            enableStageMist: stage == null || stage.enableStageMist);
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
                gm.inquiryDialogueUI.ShowDialogue(inquirySeq, gm.MetaSave, (choice) =>
                {
                    bool success = choice != null && choice.isInquirySuccess;
                    gm.RunSave.currentBossInquirySucceeded = success;
                    if (choice != null && !string.IsNullOrEmpty(choice.grantClueId))
                        gm.MetaSave.UnlockClue(choice.grantClueId);
                    SaveSystem.SaveMeta(gm.MetaSave);
                    gm.LaunchSingleBattleV2(boss, inquiryWeakened: success, stageOrder: stageOrder, enableStageMist: enableMist);
                });
                return;
            }
        }

        gm.LaunchSingleBattleV2(boss, inquiryWeakened: false, stageOrder: stageOrder, enableStageMist: enableMist);
    }

    private void StartEncounterEvent(List<string> eventPoolIds)
    {
        EncounterEventData evt = null;
        if (eventPoolIds != null && eventPoolIds.Count > 0 && gm.contentRegistry != null)
        {
            string pickedId = eventPoolIds[UnityEngine.Random.Range(0, eventPoolIds.Count)];
            evt = gm.contentRegistry.GetEvent(pickedId);
        }

        if (evt != null && gm.inquiryDialogueUI != null)
        {
            gm.inquiryDialogueUI.ShowEvent(evt, gm.MetaSave, (choice) =>
            {
                ApplyDialogueChoiceOutcome(choice);
                AdvanceStepAfterNonCombatNode();
            });
            return;
        }

        // 无事件配置时直接发少量黑炭并推进
        gm.playerProfile.totalGold += 15;
        AdvanceStepAfterNonCombatNode();
    }

    private void ApplyDialogueChoiceOutcome(DialogueChoiceEntry choice)
    {
        if (choice == null) return;
        var profile = gm.playerProfile;
        if (choice.coalDelta != 0) profile.totalGold = Mathf.Max(0, profile.totalGold + choice.coalDelta);
        if (choice.waterDelta != 0)
        {
            profile.cleanWater = Mathf.Max(0, profile.cleanWater + choice.waterDelta);
            if (choice.waterDelta > 0 && gm.RunSave != null) gm.RunSave.runCleanWaterEarned += choice.waterDelta;
        }
        if (choice.hpDelta != 0) profile.currentHp = Mathf.Clamp(profile.currentHp + choice.hpDelta, 1, profile.GetFinalMaxLife());
        if (!string.IsNullOrEmpty(choice.grantClueId)) gm.MetaSave.UnlockClue(choice.grantClueId);

        if (!string.IsNullOrEmpty(choice.rewardAssetId) && gm.contentRegistry != null)
        {
            var eq = gm.contentRegistry.GetEquipment(choice.rewardAssetId);
            if (eq != null) profile.storageEquipments.Add(eq);
            var sk = gm.contentRegistry.GetSkill(choice.rewardAssetId);
            if (sk != null) profile.storageSkillsAndItems.Add(new SkillSlot { skillData = sk, level = 1, quantity = 1 });
        }

        SaveSystem.SaveMeta(gm.MetaSave);
    }

    private void OpenStageMerchant(StageNodeMapData stage)
    {
        // 优先使用完整版 TravelMerchantUI；若为 M1 切片场景（无 RestUIManager），则复用 InquiryDialogueUI 接通 NPC-04 笑语轻量货架
        if (gm.restUIManager != null && gm.restUIManager.travelMerchantUI != null)
        {
            gm.RefreshMerchantFromStagePool(stage);
            gm.restUIManager.travelMerchantUI.OpenMerchant();
            return;
        }

        if (gm.inquiryDialogueUI != null && stage != null)
        {
            List<MerchantShelfOffer> offers = BuildSliceMerchantOffers(stage);
            PresentSliceMerchantShelf(stage, offers, "刀钝了买点货，别空手见庞三。");
            return;
        }

        AdvanceStepAfterNonCombatNode();
    }

    /// <summary>
    /// M-06: 从 stage.shopSkillPoolIds / shopEquipPoolIds 抽 2 件可购商品 + 1 项「炭炉修甲」，接入 NPC-04 笑语 4B 货架。
    /// </summary>
    private List<MerchantShelfOffer> BuildSliceMerchantOffers(StageNodeMapData stage)
    {
        var offers = new List<MerchantShelfOffer>();
        var profile = gm.playerProfile;

        if (gm.contentRegistry != null && stage.shopSkillPoolIds != null && stage.shopSkillPoolIds.Count > 0)
        {
            var skillCandidates = new List<SkillData>();
            foreach (string id in stage.shopSkillPoolIds)
            {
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
                var eq = gm.contentRegistry.GetEquipment(id);
                if (eq == null) continue;
                if (eq == profile.equippedWeapon || eq == profile.equippedArmor || eq == profile.equippedValve) continue;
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

        offers.Add(new MerchantShelfOffer
        {
            isArmorRepair = true,
            price = MerchantArmorRepairCost
        });

        return offers;
    }

    private void PresentSliceMerchantShelf(StageNodeMapData stage, List<MerchantShelfOffer> offers, string npcLine)
    {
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
            if (offer.sold) continue;

            string label;
            if (offer.isArmorRepair)
            {
                label = $"炭炉修甲：护甲回满（{offer.price}炭 | 现{profile.currentExtraLife}/{maxArmor}）";
            }
            else if (offer.skill != null)
            {
                label = $"买招：{offer.skill.skillName}（{offer.price}炭）";
            }
            else
            {
                label = $"买器：{offer.equip.equipName}（{offer.price}炭）";
            }

            seq.choices.Add(new DialogueChoiceEntry
            {
                choiceText = label,
                rewardAssetId = $"MERCHANT_OFFER:{i}"
            });
        }

        seq.choices.Add(new DialogueChoiceEntry
        {
            choiceText = $"告别离去（持有 {profile.totalGold} 黑炭）",
            rewardAssetId = "MERCHANT_LEAVE"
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
                    string feedback = TryPurchaseSliceMerchantOffer(offers[idx], maxArmor);
                    PresentSliceMerchantShelf(stage, offers, feedback);
                    return;
                }
            }

            AdvanceStepAfterNonCombatNode();
        });
    }

    private string TryPurchaseSliceMerchantOffer(MerchantShelfOffer offer, int maxArmor)
    {
        var profile = gm.playerProfile;
        if (offer == null || offer.sold) return "这件已经卖出去了。";

        if (offer.isArmorRepair)
        {
            if (maxArmor <= 0 || profile.currentExtraLife >= maxArmor) return "甲还完好，省着炭吧。";
            if (!profile.ConsumeGold(offer.price)) return $"黑炭不够，还差 {offer.price - profile.totalGold}。";
            profile.currentExtraLife = maxArmor;
            offer.sold = true;
            gm.NotifyRunCurrencyOrProgressChanged();
            Debug.Log($"<color=#F2C14E>[4B 笑语行商] 炭炉修甲完成，护甲回满至 {maxArmor}（剩余黑炭 {profile.totalGold}）。</color>");
            return $"甲补好了，余 {profile.totalGold} 黑炭。";
        }

        if (!profile.ConsumeGold(offer.price))
            return $"黑炭不够，还差 {offer.price - profile.totalGold}。";

        if (offer.skill != null)
        {
            string equipMsg = AcquireAndAutoEquipSkill(profile, offer.skill);
            offer.sold = true;
            gm.NotifyRunCurrencyOrProgressChanged();
            Debug.Log($"<color=#F2C14E>[4B 笑语行商] 购入招式《{offer.skill.skillName}》→ {equipMsg}（剩余黑炭 {profile.totalGold}）。</color>");
            return $"{equipMsg}，余 {profile.totalGold} 黑炭。";
        }

        if (offer.equip != null)
        {
            string equipMsg = AcquireAndAutoEquipEquipment(profile, offer.equip, allowReplaceOccupied: true);
            offer.sold = true;
            gm.NotifyRunCurrencyOrProgressChanged();
            Debug.Log($"<color=#F2C14E>[4B 笑语行商] 购入《{offer.equip.equipName}》→ {equipMsg}（剩余黑炭 {profile.totalGold}）。</color>");
            return $"{equipMsg}，余 {profile.totalGold} 黑炭。";
        }

        return "挑好了就早些上路。";
    }

    // ==========================================
    // #5-A 统一构筑自动装配服务（战后三选一 & 4B 行商复用）
    // ==========================================

    private sealed class PostBattleRewardOption
    {
        public SkillData skill;
        public EquipmentData equip;
    }

    private string AcquireAndAutoEquipSkill(PlayerProfile profile, SkillData skill)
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

    private string AcquireAndAutoEquipEquipment(PlayerProfile profile, EquipmentData eq, bool allowReplaceOccupied)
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

    private List<PostBattleRewardOption> BuildPostBattleRewardOptions(StageNodeMapData stage)
    {
        var results = new List<PostBattleRewardOption>();
        var profile = gm.playerProfile;
        if (stage == null || gm.contentRegistry == null || profile == null) return results;

        var candidateSkills = new List<SkillData>();
        if (stage.shopSkillPoolIds != null)
        {
            var seenSkillIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in stage.shopSkillPoolIds)
            {
                if (string.IsNullOrEmpty(id) || !seenSkillIds.Add(id)) continue;
                var sk = gm.contentRegistry.GetSkill(id);
                if (sk == null) continue;
                var owned = profile.flatDeckSkills != null ? profile.flatDeckSkills.Find(s => s != null && s.skillData == sk) : null;
                if (owned != null && owned.level >= 3) continue;
                candidateSkills.Add(sk);
            }
        }

        var candidateEquips = new List<EquipmentData>();
        if (stage.shopEquipPoolIds != null)
        {
            var seenEquipIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in stage.shopEquipPoolIds)
            {
                if (string.IsNullOrEmpty(id) || !seenEquipIds.Add(id)) continue;
                var eq = gm.contentRegistry.GetEquipment(id);
                if (eq == null) continue;
                if (eq == profile.equippedWeapon || eq == profile.equippedArmor || eq == profile.equippedValve) continue;
                if (profile.equippedAccessories != null && profile.equippedAccessories.Contains(eq)) continue;
                candidateEquips.Add(eq);
            }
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

    private void PresentPostBattleRewardDraft(StageNodeMapData stage, int coalGain, int waterGain, Action onDone)
    {
        List<PostBattleRewardOption> options = BuildPostBattleRewardOptions(stage);
        if (options.Count == 0 || gm.inquiryDialogueUI == null)
        {
            onDone?.Invoke();
            return;
        }

        gm.battleManager?.HideBroadcast();

        var seq = ScriptableObject.CreateInstance<DialogueSequenceData>();
        seq.id = "DLG-POST-BATTLE-REWARD-DRAFT";
        seq.triggerContext = DialogueTriggerContext.EventEncounter;

        string waterNote = waterGain > 0 ? $"，净水+{waterGain}" : "";
        seq.lines.Add(new DialogueLineEntry
        {
            speakerName = "战利整备",
            text = $"胜出！黑炭+{coalGain}{waterNote}，择一构筑（自动装配）："
        });

        for (int i = 0; i < options.Count; i++)
        {
            seq.choices.Add(new DialogueChoiceEntry
            {
                choiceText = FormatRewardOptionLabel(options[i]),
                rewardAssetId = $"BATTLE_REWARD:{i}"
            });
        }

        seq.choices.Add(new DialogueChoiceEntry
        {
            choiceText = "跳过保留（继续前路）",
            rewardAssetId = "BATTLE_REWARD_SKIP"
        });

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
                    string resultMsg = picked.skill != null
                        ? AcquireAndAutoEquipSkill(gm.playerProfile, picked.skill)
                        : AcquireAndAutoEquipEquipment(gm.playerProfile, picked.equip, allowReplaceOccupied: false);
                    Debug.Log($"<color=#F2C14E>[#5-A 战后三选一] {resultMsg}</color>");
                }
            }
            else
            {
                Debug.Log("[#5-A 战后三选一] 玩家选择跳过保留，继续前路。");
            }
            onDone?.Invoke();
        });
    }

    private void FinalizeNonBossStepAdvance()
    {
        gm.NotifyRunCurrencyOrProgressChanged();
        gm.RunSave.currentStepIndex++;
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
        profile.hasCampfireFocusBuff = true;
        Debug.Log($"<color=#EAE6DC>[熄炉营地·饮水调息] 消耗 1 净水，恢复 {heal} HP，下战开局获得【集中】！</color>");
        return true;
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

        gm.RunSave.emberSeedsLit[gm.RunSave.currentStageIndex] = true;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayLevelUpSound();
        Debug.Log($"<color=#D93829>[K1 投火点种] 第 {gm.RunSave.currentStageIndex + 1} 枚【余烬种】已点亮！远方传来一声镇岁剑低鸣！</color>");

        gm.SyncProfileIntoRunSaveAndPersist();
        gm.NotifyRunCurrencyOrProgressChanged();
    }

    public void AdvanceStepAfterNonCombatNode()
    {
        gm.RunSave.currentStepIndex++;
        gm.SyncProfileIntoRunSaveAndPersist();
        gm.ShowStageRouteUI();
    }

    // ==========================================
    // 战后结算：4A 双通货留存、K1+S1 剑门与 E2 终局
    // ==========================================

    public void OnBattleResolvedV2(bool isWin, bool wasInquirySurrender)
    {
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

        gm.playerProfile.totalGold += coalGain;
        gm.playerProfile.cleanWater += waterGain;
        if (waterGain > 0 && gm.RunSave != null) gm.RunSave.runCleanWaterEarned += waterGain;
        gm.NotifyRunCurrencyOrProgressChanged();
        Debug.Log($"<color=#F2C14E>[战后结算] 获得 黑炭 +{coalGain}，净水 +{waterGain}</color>");

        if (ActiveCombatIsFinalBoss)
        {
            OnFinalBossCleared();
            return;
        }

        if (ActiveCombatIsBoss)
        {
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

        // #5-A: 非 Boss 战胜利后弹出战后三选一构筑掉落（复用现有池 + 自动装配），随后推进下一步
        if (gm.inquiryDialogueUI != null && gm.contentRegistry != null)
        {
            PresentPostBattleRewardDraft(GetCurrentStageMap(), coalGain, waterGain, FinalizeNonBossStepAdvance);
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
            // m-02: 推进下一关前先检查目标 StageNodeMapData 是否已配置（M1 垂直切片仅建表 STG-01），缺关时安全走切片通关结算返回歇炭栈
            string nextStageId = GetStageIdByIndex(stageIdx + 1);
            StageNodeMapData nextStage = gm.contentRegistry != null ? gm.contentRegistry.GetStage(nextStageId) : null;
            if (nextStage == null)
            {
                Debug.Log($"<color=#F2C14E>[M1 焦煤关垂直切片通关] 目标关 {nextStageId} 尚未建表，安全进入切片通关结算并返回歇炭栈。</color>");
                if (gm.inquiryDialogueUI != null)
                {
                    var sliceClearSeq = ScriptableObject.CreateInstance<DialogueSequenceData>();
                    sliceClearSeq.id = "DLG-M1-SLICE-CLEAR";
                    sliceClearSeq.lines.Add(new DialogueLineEntry
                    {
                        speakerId = SMDL1Registry.NPC_JIANGPO,
                        speakerName = "姜婆",
                        text = "焦煤关过了，先回歇炭栈歇脚。"
                    });
                    sliceClearSeq.choices.Add(new DialogueChoiceEntry { choiceText = "带着收获返回歇炭栈（M1 切片通关）" });
                    gm.inquiryDialogueUI.ShowDialogue(sliceClearSeq, gm.MetaSave, (_) =>
                    {
                        UnityEngine.Object.Destroy(sliceClearSeq);
                        CompleteNormalRunAndReturnHub();
                    });
                }
                else
                {
                    CompleteNormalRunAndReturnHub();
                }
                return;
            }

            // 进入下一道剑关 (STG-02 / STG-03)
            gm.RunSave.currentStageIndex++;
            gm.RunSave.currentStepIndex = 0;
            RollBossForCurrentStage();
            gm.SyncProfileIntoRunSaveAndPersist();
            gm.ShowStageRouteUI();
            return;
        }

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
    private void SettleRunCleanWaterIntoMeta(float earnRetainRate)
    {
        if (gm.MetaSave == null || gm.playerProfile == null) return;
        int carried = gm.RunSave != null ? gm.RunSave.runInitialWaterCarried : 1;
        int earned = gm.RunSave != null ? gm.RunSave.runCleanWaterEarned : 0;
        int endWater = Mathf.Max(0, gm.playerProfile.cleanWater);

        int consumed = Mathf.Max(0, (carried + earned) - endWater);
        int retainedEarned = Mathf.RoundToInt(earned * Mathf.Clamp01(earnRetainRate));
        int netDelta = retainedEarned - consumed;
        gm.MetaSave.metaCleanWater = Mathf.Max(0, gm.MetaSave.metaCleanWater + netDelta);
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
        // 4A 战败折损带回黑炭 + 100% 保留净水（增量结算不吞收益），无倒计时倒回歇炭栈
        float retainRate = Mathf.Clamp(CombatMath.ActiveConfig.coalRetainOnDeathBaseRate + SumHubUpgradeEffect(HubUpgradeEffectType.BonusCoalRetainRate), 0.1f, 0.9f);
        int retainedCoal = Mathf.RoundToInt(gm.playerProfile.totalGold * retainRate);

        gm.MetaSave.metaBlackCoal += retainedCoal;
        SettleRunCleanWaterIntoMeta(CombatMath.ActiveConfig.waterRetainOnDeathRate);

        SaveSystem.ClearRunSave();
        SaveSystem.SaveMeta(gm.MetaSave);
        Debug.Log($"<color=#E88B2E>[倒回残年起点] 战死返回歇炭栈：按 {retainRate:P0} 带回黑炭 +{retainedCoal}，净水增量留存（当前 {gm.MetaSave.metaCleanWater}）。</color>");
        gm.EnterHubSceneUI();
    }
}
