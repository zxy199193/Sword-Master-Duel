#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using static GlobalBattleRules;

namespace SMD.EditorTools
{
    /// <summary>
    /// M1 一键自动化导表工具：读取 D:\SMD\docs\design\balance\tables_m1\（兼容 JSON 与 CSV），
    /// 幂等生成/更新 Assets/Data/M1/ 下全部 ScriptableObject，并 100% 保留既有美术/Prefab/Audio 引用。
    /// 菜单入口：SMD/Import Tables (M1)
    /// </summary>
    public class SMDTableImporter : EditorWindow
    {
        private const string OutputRoot = "Assets/Data/M1";
        private string sourceFolderPath;
        private Vector2 logScroll;
        private readonly List<string> importLogs = new List<string>();

        [MenuItem("SMD/Import Tables (M1)")]
        public static void OpenWindow()
        {
            var win = GetWindow<SMDTableImporter>("SMD M1 导表工具");
            win.minSize = new Vector2(560, 420);
            win.Show();
        }

        [MenuItem("SMD/Import Tables (M1) - Quick Run")]
        public static void QuickRunFromMenu()
        {
            string defaultPath = GetDefaultSourceFolder();
            var logs = new List<string>();
            RunFullImport(defaultPath, logs);
            foreach (var l in logs) Debug.Log(l);
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(sourceFolderPath))
                sourceFolderPath = GetDefaultSourceFolder();
        }

        private static string GetDefaultSourceFolder()
        {
            // Unity Application.dataPath = D:\SMD\code\Sword-Master-Duel\Assets
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? "";
            string smdRoot = Directory.GetParent(Directory.GetParent(projectRoot)?.FullName ?? "")?.FullName ?? "";
            string candidate = Path.Combine(smdRoot, "docs", "design", "balance", "tables_m1");
            return candidate;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("《赤锈问剑》M1 结构化配置导表工具 (JSON / CSV)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "幂等更新规则：按稳定 id 匹配更新 Assets/Data/M1/ 下 .asset 数值与效果，100% 保留既有 Sprite / Animator / Prefab / Audio 引用。\n" +
                "详细字段契约请见 D:\\SMD\\docs\\tech\\DataSchema_M1.md。",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            sourceFolderPath = EditorGUILayout.TextField("源表目录", sourceFolderPath);
            if (GUILayout.Button("浏览...", GUILayout.Width(70)))
            {
                string picked = EditorUtility.OpenFolderPanel("选择 tables_m1 目录", sourceFolderPath, "");
                if (!string.IsNullOrEmpty(picked)) sourceFolderPath = picked;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);

            if (GUILayout.Button("一键导入全部 M1 配置表 + 自动全量校验", GUILayout.Height(36)))
            {
                importLogs.Clear();
                RunFullImport(sourceFolderPath, importLogs);
            }

            EditorGUILayout.Space(6);
            if (GUILayout.Button("仅运行全工程数据校验 (SMD/Validate Project Data)", GUILayout.Height(26)))
            {
                SMDProjectValidator.ValidateProjectMenu();
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("导入日志", EditorStyles.boldLabel);
            logScroll = EditorGUILayout.BeginScrollView(logScroll, EditorStyles.helpBox);
            foreach (var line in importLogs) EditorGUILayout.LabelField(line, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndScrollView();
        }

        public static void RunFullImport(string srcDir, List<string> logs)
        {
            if (string.IsNullOrEmpty(srcDir) || !Directory.Exists(srcDir))
            {
                string err = $"[SMDTableImporter] 源表目录不存在: {srcDir}";
                logs?.Add(err);
                Debug.LogError(err);
                return;
            }

            EnsureFolder($"{OutputRoot}/Config");
            EnsureFolder($"{OutputRoot}/Status");
            EnsureFolder($"{OutputRoot}/Skill");
            EnsureFolder($"{OutputRoot}/Equipment");
            EnsureFolder($"{OutputRoot}/Role");
            EnsureFolder($"{OutputRoot}/Stage");
            EnsureFolder($"{OutputRoot}/Hub");
            EnsureFolder($"{OutputRoot}/Event");
            EnsureFolder($"{OutputRoot}/Dialogue");

            var registry = LoadOrCreateAsset<SMDContentRegistry>($"{OutputRoot}/Config/SMDContentRegistry.asset");

            // Pass 1：全局公式、状态、招式、装备
            var mathCfg = ImportCombatMathConfig(srcDir, logs);
            if (mathCfg != null) registry.combatMathConfig = mathCfg;

            var statusDb = ImportStatuses(srcDir, logs);
            if (statusDb != null) registry.statusDatabase = statusDb;

            var skillDict = ImportSkills(srcDir, logs);
            if (skillDict.Count > 0) registry.skills = new List<SkillData>(skillDict.Values);

            var equipDict = ImportEquipments(srcDir, logs);
            if (equipDict.Count > 0) registry.equipments = new List<EquipmentData>(equipDict.Values);

            // Pass 2：角色/敌人（解析技能与装备引用）、关卡节点、局外升级、事件与对话
            var roleDict = ImportRoles(srcDir, skillDict, equipDict, logs);
            if (roleDict.Count > 0) registry.roles = new List<RoleData>(roleDict.Values);

            var stages = ImportStages(srcDir, logs);
            if (stages.Count > 0) registry.stages = stages;

            var hubTree = ImportHubUpgrades(srcDir, logs);
            if (hubTree != null) registry.hubUpgradeTree = hubTree;

            ImportEventsAndDialogues(srcDir, registry, logs);

            registry.RebuildLookup();
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            logs?.Add("[SMDTableImporter] 导表完成，正在自动触发全工程数据校验...");
            SMDProjectValidator.RunFullValidation(logToConsole: true);
        }

        // ==========================================
        // 表 1：CombatMathConfig
        // ==========================================

        private static CombatMathConfig ImportCombatMathConfig(string srcDir, List<string> logs)
        {
            string jsonPath = Path.Combine(srcDir, "combat_math_config.json");
            if (!File.Exists(jsonPath))
            {
                logs?.Add("[跳过] 未发现 combat_math_config.json");
                return null;
            }

            var dto = JsonUtility.FromJson<CombatMathConfigDTO>(File.ReadAllText(jsonPath));
            if (dto == null) return null;

            var asset = LoadOrCreateAsset<CombatMathConfig>($"{OutputRoot}/Config/CombatMathConfig.asset");
            asset.hpPerVitality = dto.hpPerVitality;
            asset.vitalityPerHpRecover = dto.vitalityPerHpRecover;
            asset.endurancePerMaxStamina = dto.endurancePerMaxStamina;
            asset.endurancePerStaminaRecover = dto.endurancePerStaminaRecover;
            asset.endurancePerDefendBonus = dto.endurancePerDefendBonus;
            asset.baseMaxLoad = dto.baseMaxLoad;
            asset.loadPerEndurance = dto.loadPerEndurance;
            asset.useFixedTurnResetStamina = dto.useFixedTurnResetStamina;
            asset.fixedTurnResetBaseStamina = dto.fixedTurnResetBaseStamina;
            asset.fixedTurnResetMaxOverflowStamina = dto.fixedTurnResetMaxOverflowStamina;
            asset.useSingleStrengthCurve = dto.useSingleStrengthCurve;
            asset.strengthFlatDivisor = dto.strengthFlatDivisor;
            asset.strengthDamageScalePerPoint = dto.strengthDamageScalePerPoint;
            asset.strengthSoftCapFactor = dto.strengthSoftCapFactor;
            if (dto.hitMultipliers != null && dto.hitMultipliers.Length == 7) asset.hitMultipliers = dto.hitMultipliers;
            asset.globalHitBarBaseSpeed = dto.globalHitBarBaseSpeed;
            asset.globalHitBarBaseSlowdown = dto.globalHitBarBaseSlowdown;
            asset.mentalitySpeedReductionPerPoint = dto.mentalitySpeedReductionPerPoint;
            asset.minSpeedMultiplier = dto.minSpeedMultiplier;
            asset.loadLightRatioMax = dto.loadLightRatioMax;
            asset.loadMediumRatioMax = dto.loadMediumRatioMax;
            asset.loadHeavyRatioMax = dto.loadHeavyRatioMax;
            if (dto.loadSlowdownMultipliers != null && dto.loadSlowdownMultipliers.Length == 4) asset.loadSlowdownMultipliers = dto.loadSlowdownMultipliers;
            if (dto.loadStaminaCostMods != null && dto.loadStaminaCostMods.Length == 4) asset.loadStaminaCostMods = dto.loadStaminaCostMods;
            asset.impatientAttackTimeLimit = dto.impatientAttackTimeLimit;
            asset.defaultInterceptWindow = dto.defaultInterceptWindow;
            asset.bossUltInterceptWindow = dto.bossUltInterceptWindow;
            asset.interceptMentalityBonusPerPoint = dto.interceptMentalityBonusPerPoint;
            asset.maxInterceptWindowBonus = dto.maxInterceptWindowBonus;
            asset.perfectInterceptDamageMultiplier = dto.perfectInterceptDamageMultiplier;
            asset.steadyGuardExtraMitigationRatio = dto.steadyGuardExtraMitigationRatio;
            asset.perfectInterceptStaminaGain = dto.perfectInterceptStaminaGain;
            asset.perfectInterceptHeartFireGain = dto.perfectInterceptHeartFireGain;
            asset.perfectInterceptFurnaceGain = dto.perfectInterceptFurnaceGain;
            asset.defaultInterceptSteadyWidth = dto.defaultInterceptSteadyWidth;
            asset.defaultInterceptPerfectWidth = dto.defaultInterceptPerfectWidth;
            asset.hyperSenseBaseLimit = dto.hyperSenseBaseLimit;
            asset.hyperSenseMentalityDivisor = dto.hyperSenseMentalityDivisor;
            asset.hyperSenseSpeedMultiplier = dto.hyperSenseSpeedMultiplier;
            asset.hyperSenseWidthBonus = dto.hyperSenseWidthBonus;
            asset.hyperSenseFlawSectionLevel = (SectionLevel)Mathf.Clamp(dto.hyperSenseFlawSectionLevel, 0, 6);
            asset.hyperSenseFlawSectionWidth = dto.hyperSenseFlawSectionWidth;
            asset.heartFireMax = dto.heartFireMax;
            asset.heartFireBlazingThreshold = dto.heartFireBlazingThreshold;
            asset.heartFireOverloadThreshold = dto.heartFireOverloadThreshold;
            asset.heartFireBlazingDmgPct = dto.heartFireBlazingDmgPct;
            asset.heartFireBlazingHighSecWidth = dto.heartFireBlazingHighSecWidth;
            asset.heartFireOverloadDmgPct = dto.heartFireOverloadDmgPct;
            asset.heartFireOverloadSpeedPenalty = dto.heartFireOverloadSpeedPenalty;
            asset.heartFireOverloadSelfHpDmg = dto.heartFireOverloadSelfHpDmg;
            asset.heartFireOverloadTakenDmgPct = dto.heartFireOverloadTakenDmgPct;
            asset.furnacePressureMax = dto.furnacePressureMax;
            asset.furnaceFullThreshold = dto.furnaceFullThreshold;
            asset.furnaceOverheatThreshold = dto.furnaceOverheatThreshold;
            asset.furnaceFullSlowdownMult = dto.furnaceFullSlowdownMult;
            asset.furnaceFullArmorBreakBonus = dto.furnaceFullArmorBreakBonus;
            asset.furnaceFullArmorRepairBonus = dto.furnaceFullArmorRepairBonus;
            asset.furnaceOverheatScaldDmg = dto.furnaceOverheatScaldDmg;
            asset.furnaceOverheatResetValue = dto.furnaceOverheatResetValue;
            asset.furnaceOverheatLockTurns = dto.furnaceOverheatLockTurns;
            asset.furnaceTakeHitPassiveGain = dto.furnaceTakeHitPassiveGain;
            asset.qiToFurnaceMinHeartFire = dto.qiToFurnaceMinHeartFire;
            asset.qiToFurnaceHeartFireCost = dto.qiToFurnaceHeartFireCost;
            asset.qiToFurnacePressureGain = dto.qiToFurnacePressureGain;
            asset.ventSteamHeartFireReduce = dto.ventSteamHeartFireReduce;
            asset.blazeSteamMinHeartFire = dto.blazeSteamMinHeartFire;
            asset.blazeSteamMinPressure = dto.blazeSteamMinPressure;
            asset.blazeSteamDmgPct = dto.blazeSteamDmgPct;
            asset.waterBattleHealHp = dto.waterBattleHealHp;
            asset.waterBattleHeartFireReduce = dto.waterBattleHeartFireReduce;
            asset.waterBattlePressureReduce = dto.waterBattlePressureReduce;
            asset.coalRetainOnDeathBaseRate = dto.coalRetainOnDeathBaseRate;
            asset.coalRetainOnClearRate = dto.coalRetainOnClearRate;
            asset.waterRetainOnDeathRate = dto.waterRetainOnDeathRate;
            asset.blacksmithDailyAwayChance = dto.blacksmithDailyAwayChance;
            asset.defaultBountyGuestIntrusionChance = dto.defaultBountyGuestIntrusionChance;
            asset.defaultEventGuestIntrusionChance = dto.defaultEventGuestIntrusionChance;
            if (dto.guestBossHpScaleByStage != null && dto.guestBossHpScaleByStage.Length == 3) asset.guestBossHpScaleByStage = dto.guestBossHpScaleByStage;
            if (dto.guestBossArmorScaleByStage != null && dto.guestBossArmorScaleByStage.Length == 3) asset.guestBossArmorScaleByStage = dto.guestBossArmorScaleByStage;
            if (dto.guestBossDamageScaleByStage != null && dto.guestBossDamageScaleByStage.Length == 3) asset.guestBossDamageScaleByStage = dto.guestBossDamageScaleByStage;
            if (dto.guestBossRewardScaleByStage != null && dto.guestBossRewardScaleByStage.Length == 3) asset.guestBossRewardScaleByStage = dto.guestBossRewardScaleByStage;
            asset.blacksmithGuaranteedPresentVisits = dto.blacksmithGuaranteedPresentVisits;
            asset.blacksmithPreventConsecutiveAway = dto.blacksmithPreventConsecutiveAway;
            asset.eliteCombatHpScale = dto.eliteCombatHpScale > 0f ? dto.eliteCombatHpScale : 1.15f;
            asset.eliteCombatArmorScale = dto.eliteCombatArmorScale > 0f ? dto.eliteCombatArmorScale : 1.15f;
            asset.eliteCombatDamageScale = dto.eliteCombatDamageScale > 0f ? dto.eliteCombatDamageScale : 1.10f;

            EditorUtility.SetDirty(asset);
            logs?.Add("[导入成功] CombatMathConfig.asset");
            return asset;
        }

        // ==========================================
        // 表 2：Statuses (JSON / CSV)
        // ==========================================

        private static StatusDatabase ImportStatuses(string srcDir, List<string> logs)
        {
            List<StatusRowDTO> rows = LoadStatusRows(srcDir);
            if (rows == null || rows.Count == 0)
            {
                logs?.Add("[跳过] 未发现 statuses.json / statuses.csv");
                return null;
            }

            var db = LoadOrCreateAsset<StatusDatabase>($"{OutputRoot}/Status/StatusDatabase_M1.asset");
            db.allStatuses = new List<StatusData>();

            foreach (var r in rows)
            {
                if (string.IsNullOrEmpty(r.statusType) || !TryParseEnum(r.statusType, out StatusType st))
                {
                    Debug.LogError($"[SMDTableImporter] 无效 StatusType: '{r.statusType}' (id={r.id})");
                    continue;
                }

                string fileName = string.IsNullOrEmpty(r.id) ? $"Status_{st}" : SanitizeFileName(r.id);
                var asset = LoadOrCreateAsset<StatusData>($"{OutputRoot}/Status/{fileName}.asset");
                asset.id = string.IsNullOrEmpty(r.id) ? $"STS-{st}" : r.id;
                asset.statusType = st;
                asset.statusName = r.statusName;
                asset.isNegative = r.isNegative;
                asset.enemyIntentDamagePctMod = r.enemyIntentDamagePctMod;
                asset.playerInterceptWidthBonus = r.playerInterceptWidthBonus;
                asset.turnStartHpDelta = r.turnStartHpDelta;
                asset.turnEndArmorDelta = r.turnEndArmorDelta;
                asset.description = r.description;
                // 保留 asset.icon 不覆盖！
                EditorUtility.SetDirty(asset);
                db.allStatuses.Add(asset);
            }

            EditorUtility.SetDirty(db);
            logs?.Add($"[导入成功] StatusData 共 {db.allStatuses.Count} 条 -> StatusDatabase_M1.asset");
            return db;
        }

        private static List<StatusRowDTO> LoadStatusRows(string srcDir)
        {
            string jsonPath = Path.Combine(srcDir, "statuses.json");
            if (File.Exists(jsonPath))
                return JsonUtility.FromJson<StatusTableDTO>(File.ReadAllText(jsonPath))?.items;

            string csvPath = Path.Combine(srcDir, "statuses.csv");
            if (!File.Exists(csvPath)) return null;

            var list = new List<StatusRowDTO>();
            foreach (var row in SMDCsvParser.Parse(File.ReadAllText(csvPath)))
            {
                list.Add(new StatusRowDTO
                {
                    id = GetStr(row, "id"),
                    statusType = GetStr(row, "statusType"),
                    statusName = GetStr(row, "statusName"),
                    isNegative = GetBool(row, "isNegative"),
                    enemyIntentDamagePctMod = GetFloat(row, "enemyIntentDamagePctMod"),
                    playerInterceptWidthBonus = GetFloat(row, "playerInterceptWidthBonus"),
                    turnStartHpDelta = GetInt(row, "turnStartHpDelta"),
                    turnEndArmorDelta = GetInt(row, "turnEndArmorDelta"),
                    description = GetStr(row, "description")
                });
            }
            return list;
        }

        // ==========================================
        // 表 3：Skills (JSON / CSV)
        // ==========================================

        private static Dictionary<string, SkillData> ImportSkills(string srcDir, List<string> logs)
        {
            var dict = new Dictionary<string, SkillData>(StringComparer.Ordinal);
            List<SkillRowDTO> rows = LoadSkillRows(srcDir);
            if (rows == null || rows.Count == 0)
            {
                logs?.Add("[跳过] 未发现 skills.json / skills.csv");
                return dict;
            }

            foreach (var r in rows)
            {
                if (string.IsNullOrEmpty(r.id)) continue;
                var asset = LoadOrCreateAsset<SkillData>($"{OutputRoot}/Skill/{SanitizeFileName(r.id)}.asset");
                asset.id = r.id;
                asset.skillName = r.skillName;
                asset.description = r.description;
                if (TryParseEnum(r.skillType, out SkillType sType)) asset.skillType = sType;
                if (TryParseEnum(r.skillPath, out SkillPath sPath)) asset.skillPath = sPath;
                asset.animationTriggerName = string.IsNullOrEmpty(r.animationTriggerName) ? "Attack" : r.animationTriggerName;
                asset.isConsumable = r.isConsumable;
                asset.isFreeUtility = r.isFreeUtility;
                asset.endsPlayerTurn = r.endsPlayerTurn;
                asset.triggersInterceptOnDefend = r.triggersInterceptOnDefend;
                asset.isSteamVentSkill = r.isSteamVentSkill;
                asset.consumesBlazeSteam = r.consumesBlazeSteam;
                asset.enablesArmDiff = r.enablesArmDiff || asset.skillPath == SkillPath.Steam || asset.skillPath == SkillPath.Hybrid;
                asset.price = r.price;
                asset.coalBoostCost = r.coalBoostCost;
                asset.staminaCosts = NormalizeInt3(r.staminaCosts);
                asset.basicDamages = NormalizeFloat3(r.basicDamages);
                asset.basicDefends = NormalizeFloat3(r.basicDefends);
                asset.hitAmends = NormalizeFloat3(r.hitAmends);
                asset.heartFireDeltas = NormalizeInt3(r.heartFireDeltas);
                asset.furnacePressureDeltas = NormalizeInt3(r.furnacePressureDeltas);
                asset.interceptSteadyWidths = NormalizeFloat3(r.interceptSteadyWidths, 36f);
                asset.interceptPerfectWidths = NormalizeFloat3(r.interceptPerfectWidths, 14f);
                asset.hitTimes = Mathf.Max(1, r.hitTimes);

                var secs = new List<HitSection>();
                if (r.hitBarSections != null)
                {
                    foreach (var s in r.hitBarSections)
                    {
                        if (!TryParseEnum(s.level, out SectionLevel lvl)) lvl = SectionLevel.Level1;
                        secs.Add(new HitSection { level = lvl, axisPosition = s.axisPosition, width = s.width });
                    }
                }
                asset.hitBarConfig = new HitBarConfig
                {
                    baseSpeed = GlobalBattleRules.globalHitBarBaseSpeed,
                    baseSlowdown = GlobalBattleRules.globalHitBarBaseSlowdown,
                    actionTime = r.hitBarActionTime,
                    sections = secs.ToArray()
                };

                asset.effects = new List<SkillEffect>();
                if (r.effects != null)
                {
                    foreach (var effDto in r.effects)
                    {
                        var built = BuildSkillEffect(effDto);
                        if (built != null) asset.effects.Add(built);
                    }
                }

                // 保留 asset.skillIcon / castEffectPrefab / castSoundEffect！
                EditorUtility.SetDirty(asset);
                dict[asset.id] = asset;
            }

            logs?.Add($"[导入成功] SkillData 共 {dict.Count} 条");
            return dict;
        }

        private static List<SkillRowDTO> LoadSkillRows(string srcDir)
        {
            string jsonPath = Path.Combine(srcDir, "skills.json");
            if (File.Exists(jsonPath))
                return JsonUtility.FromJson<SkillTableDTO>(File.ReadAllText(jsonPath))?.items;

            string csvPath = Path.Combine(srcDir, "skills.csv");
            if (!File.Exists(csvPath)) return null;

            var list = new List<SkillRowDTO>();
            foreach (var row in SMDCsvParser.Parse(File.ReadAllText(csvPath)))
            {
                var dto = new SkillRowDTO
                {
                    id = GetStr(row, "id"),
                    skillName = GetStr(row, "skillName"),
                    description = GetStr(row, "description"),
                    skillType = GetStr(row, "skillType", "Attack"),
                    skillPath = GetStr(row, "skillPath", "Basic"),
                    animationTriggerName = GetStr(row, "animationTriggerName", "Attack"),
                    isConsumable = GetBool(row, "isConsumable"),
                    isFreeUtility = GetBool(row, "isFreeUtility"),
                    endsPlayerTurn = GetBool(row, "endsPlayerTurn"),
                    triggersInterceptOnDefend = GetBool(row, "triggersInterceptOnDefend"),
                    isSteamVentSkill = GetBool(row, "isSteamVentSkill"),
                    consumesBlazeSteam = GetBool(row, "consumesBlazeSteam"),
                    enablesArmDiff = GetBool(row, "enablesArmDiff"),
                    price = GetInt(row, "price", 40),
                    coalBoostCost = GetInt(row, "coalBoostCost"),
                    staminaCosts = ParseIntArray(GetStr(row, "staminaCosts")),
                    basicDamages = ParseFloatArray(GetStr(row, "basicDamages")),
                    basicDefends = ParseFloatArray(GetStr(row, "basicDefends")),
                    hitAmends = ParseFloatArray(GetStr(row, "hitAmends")),
                    heartFireDeltas = ParseIntArray(GetStr(row, "heartFireDeltas")),
                    furnacePressureDeltas = ParseIntArray(GetStr(row, "furnacePressureDeltas")),
                    interceptSteadyWidths = ParseFloatArray(GetStr(row, "interceptSteadyWidths")),
                    interceptPerfectWidths = ParseFloatArray(GetStr(row, "interceptPerfectWidths")),
                    hitTimes = GetInt(row, "hitTimes", 1),
                    hitBarActionTime = GetFloat(row, "hitBarActionTime", 0f),
                    hitBarSections = ParseCsvSections(GetStr(row, "hitBarSections"))
                };
                list.Add(dto);
            }
            return list;
        }

        private static SkillEffect BuildSkillEffect(SkillEffectDTO dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.type)) return null;
            TryParseEnum(dto.statusType, out StatusType st);
            TryParseEnum(dto.sectionLevel, out SectionLevel sl);
            TryParseEnum(dto.attributeType, out AttributeType attr);

            switch (dto.type)
            {
                case nameof(HealEffect): return new HealEffect { healAmounts = NormalizeInt3(dto.intValues) };
                case nameof(ArmorRepairEffect): return new ArmorRepairEffect { amount = dto.intValue, repairAmounts = NormalizeInt3(dto.intValues), applyToSelf = dto.boolValue || dto.intValue >= 0 };
                case nameof(RecoverStaminaEffect): return new RecoverStaminaEffect { staminaAmounts = NormalizeInt3(dto.intValues) };
                case nameof(RemoveStatusEffect):
                    var rem = new RemoveStatusEffect { applyToSelf = dto.boolValue, removeAllNegative = dto.boolValue2 };
                    if (dto.statusTypes != null)
                        foreach (var s in dto.statusTypes) if (TryParseEnum(s, out StatusType parsed)) rem.specificTypes.Add(parsed);
                    return rem;
                case nameof(DirectDamageEffect): return new DirectDamageEffect { damageAmounts = NormalizeInt3(dto.intValues) };
                case nameof(AttributeModifierEffect): return new AttributeModifierEffect { targetAttribute = attr, modifierValues = NormalizeInt3(dto.intValues), applyToSelf = dto.boolValue };
                case nameof(HitBarInterferenceEffect): return new HitBarInterferenceEffect { reduceWidthAmounts = NormalizeFloat3(dto.floatValues) };
                case nameof(ApplyStatusEffect): return new ApplyStatusEffect { statusType = st, baseDurations = NormalizeInt3(dto.intValues, 1), applyToSelf = dto.boolValue, ignoreMentalityBonus = dto.boolValue2 };
                case nameof(CounterExtraDamageEffect): return new CounterExtraDamageEffect { extraDamages = NormalizeInt3(dto.intValues) };
                case nameof(CriticalDefenseEffect): return new CriticalDefenseEffect { extraDefends = NormalizeInt3(dto.intValues), minTriggerLevel = sl };
                case nameof(SubSkillImmunityEffect): return new SubSkillImmunityEffect();
                case nameof(CounterStatusOnEvadeEffect): return new CounterStatusOnEvadeEffect { statusToApply = st, durations = NormalizeInt3(dto.intValues, 1) };
                case nameof(CounterAttackOnEvadeEffect): return new CounterAttackOnEvadeEffect { counterDamages = NormalizeInt3(dto.intValues) };
                case nameof(AntiShieldDamageEffect): return new AntiShieldDamageEffect { extraShieldDamages = NormalizeInt3(dto.intValues) };
                case nameof(HeavyLoadExtraDamageEffect): return new HeavyLoadExtraDamageEffect { heavyLoadDamages = NormalizeInt3(dto.intValues) };
                case nameof(ChargeAttackEffect): return new ChargeAttackEffect { defenseWidthModifiers = NormalizeFloat3(dto.floatValues), chargeDefendBonuses = NormalizeInt3(dto.intValues) };
                case nameof(ApplyStatusOnHitLevelEffect): return new ApplyStatusOnHitLevelEffect { statusType = st, minTriggerLevel = sl, durations = NormalizeInt3(dto.intValues, 1) };
                case nameof(ApplyStatusOnBeingHitEffect): return new ApplyStatusOnBeingHitEffect { statusType = st, durations = NormalizeInt3(dto.intValues, 1) };
                case nameof(DrainAttackerStaminaOnHitEffect): return new DrainAttackerStaminaOnHitEffect { drainAmounts = NormalizeInt3(dto.intValues) };
                case nameof(CounterAttackOnDefendEffect): return new CounterAttackOnDefendEffect { counterDamages = NormalizeInt3(dto.intValues) };
                case nameof(RestoreHyperSenseEffect): return new RestoreHyperSenseEffect { restoreAmounts = NormalizeInt3(dto.intValues, 1) };
                case nameof(DualResourceShiftEffect): return new DualResourceShiftEffect { heartFireDeltas = NormalizeInt3(dto.intValues), furnaceDeltas = NormalizeInt3(dto.intValues2) };
                case nameof(VentSteamBurstEffect): return new VentSteamBurstEffect { pressureVentAmounts = NormalizeInt3(dto.intValues, 30), enemyDebuff = st, debuffDuration = Mathf.Max(1, dto.intValue) };
                case nameof(BlazeSteamFinisherEffect): return new BlazeSteamFinisherEffect { bonusDamagePer10Resource = NormalizeFloat3(dto.floatValues, 2f), extraArmorBreaks = NormalizeInt3(dto.intValues, 6), heartFireCost = 40, furnacePressureCost = 40 };
                case nameof(OverloadVentBonusEffect): return new OverloadVentBonusEffect { bonusDamages = NormalizeInt3(dto.intValues, 4), bonusHeals = NormalizeInt3(dto.intValues2, 5) };
                case nameof(HealOnEvadeEffect): return new HealOnEvadeEffect { healAmounts = NormalizeInt3(dto.intValues, 4) };
                case nameof(UnlockValveAndShredOnBlockEffect): return new UnlockValveAndShredOnBlockEffect { shredAmounts = NormalizeInt3(dto.intValues, 6), statusDurations = NormalizeInt3(dto.intValues2, 1), statusToApply = string.IsNullOrEmpty(dto.statusType) ? StatusType.Tension : st };
                case nameof(ShedArmorIgniteEffect): return new ShedArmorIgniteEffect { armorStep = dto.intValue > 0 ? dto.intValue : 4, heartFirePerStep = NormalizeInt3(dto.intValues, 6), nextAtkBonusPerStep = NormalizeInt3(dto.intValues2, 2), maxNextAtkBonus = dto.floatValue > 0f ? dto.floatValue : 18f, zeroArmorBaseHeartFire = dto.intValue2 > 0 ? dto.intValue2 : 15 };
                case nameof(AddCleanWaterEffect): return new AddCleanWaterEffect { waterAmounts = NormalizeInt3(dto.intValues, 1) };
                default:
                    Debug.LogError($"[SMDTableImporter] 未识别的 SkillEffect 类型: '{dto.type}'");
                    return null;
            }
        }

        // ==========================================
        // 表 4：Equipments (JSON / CSV)
        // ==========================================

        private static Dictionary<string, EquipmentData> ImportEquipments(string srcDir, List<string> logs)
        {
            var dict = new Dictionary<string, EquipmentData>(StringComparer.Ordinal);
            List<EquipmentRowDTO> rows = LoadEquipmentRows(srcDir);
            if (rows == null || rows.Count == 0)
            {
                logs?.Add("[跳过] 未发现 equipments.json / equipments.csv");
                return dict;
            }

            foreach (var r in rows)
            {
                if (string.IsNullOrEmpty(r.id)) continue;
                var asset = LoadOrCreateAsset<EquipmentData>($"{OutputRoot}/Equipment/{SanitizeFileName(r.id)}.asset");
                asset.id = r.id;
                asset.equipName = r.equipName;
                asset.description = r.description;
                if (TryParseEnum(r.equipType, out EquipmentType eType)) asset.equipType = eType;
                if (TryParseEnum(r.quality, out ItemQuality q)) asset.quality = q;
                if (TryParseEnum(r.pathTag, out SkillPath pTag)) asset.pathTag = pTag;
                // M6-v1.19 红线：护具内衬（Armor）绝不更换素体，也不触发 MC-01_arm_diff 护臂差分
                asset.enablesArmDiff = asset.equipType != EquipmentType.Armor &&
                                       (r.enablesArmDiff || asset.equipType == EquipmentType.Valve || asset.pathTag == SkillPath.Steam || asset.pathTag == SkillPath.Hybrid);
                asset.weight = r.weight;
                asset.price = r.price;
                asset.bonusLife = r.bonusLife;
                asset.bonusStamina = r.bonusStamina;
                asset.bonusVitality = r.bonusVitality;
                asset.bonusEndurance = r.bonusEndurance;
                asset.bonusStrength = r.bonusStrength;
                asset.bonusMentality = r.bonusMentality;
                asset.atkFactor = r.atkFactor > 0f ? r.atkFactor : 1.0f;
                asset.durability = r.durability;
                asset.maxFurnacePressureBonus = r.maxFurnacePressureBonus;
                asset.slowdownBonusMultiplier = r.slowdownBonusMultiplier;
                asset.qiToFurnaceBonus = r.qiToFurnaceBonus;

                asset.equipEffects = new List<EquipEffect>();
                if (r.effects != null)
                {
                    foreach (var effDto in r.effects)
                    {
                        var built = BuildEquipEffect(effDto);
                        if (built != null) asset.equipEffects.Add(built);
                    }
                }

                // 保留 asset.icon 不覆盖！
                EditorUtility.SetDirty(asset);
                dict[asset.id] = asset;
            }

            logs?.Add($"[导入成功] EquipmentData 共 {dict.Count} 条");
            return dict;
        }

        private static List<EquipmentRowDTO> LoadEquipmentRows(string srcDir)
        {
            string jsonPath = Path.Combine(srcDir, "equipments.json");
            if (File.Exists(jsonPath))
                return JsonUtility.FromJson<EquipmentTableDTO>(File.ReadAllText(jsonPath))?.items;

            string csvPath = Path.Combine(srcDir, "equipments.csv");
            if (!File.Exists(csvPath)) return null;

            var list = new List<EquipmentRowDTO>();
            foreach (var row in SMDCsvParser.Parse(File.ReadAllText(csvPath)))
            {
                list.Add(new EquipmentRowDTO
                {
                    id = GetStr(row, "id"),
                    equipName = GetStr(row, "equipName"),
                    description = GetStr(row, "description"),
                    equipType = GetStr(row, "equipType", "Weapon"),
                    quality = GetStr(row, "quality", "Common"),
                    pathTag = GetStr(row, "pathTag", "Basic"),
                    enablesArmDiff = GetBool(row, "enablesArmDiff"),
                    weight = GetInt(row, "weight", 5),
                    price = GetInt(row, "price", 50),
                    bonusLife = GetInt(row, "bonusLife"),
                    bonusStamina = GetInt(row, "bonusStamina"),
                    bonusVitality = GetInt(row, "bonusVitality"),
                    bonusEndurance = GetInt(row, "bonusEndurance"),
                    bonusStrength = GetInt(row, "bonusStrength"),
                    bonusMentality = GetInt(row, "bonusMentality"),
                    atkFactor = GetFloat(row, "atkFactor", 1f),
                    durability = GetInt(row, "durability"),
                    maxFurnacePressureBonus = GetInt(row, "maxFurnacePressureBonus"),
                    slowdownBonusMultiplier = GetFloat(row, "slowdownBonusMultiplier"),
                    qiToFurnaceBonus = GetInt(row, "qiToFurnaceBonus")
                });
            }
            return list;
        }

        private static EquipEffect BuildEquipEffect(EquipEffectDTO dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.type)) return null;
            if (!TryParseEnum(dto.triggerTiming, out EquipTriggerTiming timing)) timing = EquipTriggerTiming.OnBattleStart;
            TryParseEnum(dto.statusType, out StatusType st);
            TryParseEnum(dto.skillType, out SkillType skType);
            TryParseEnum(dto.sectionLevel, out SectionLevel sl);
            TryParseEnum(dto.sectionLevelMin, out SectionLevel slMin);
            TryParseEnum(dto.sectionLevelMax, out SectionLevel slMax);

            EquipEffect eff = null;
            switch (dto.type)
            {
                case nameof(ConditionalDamageEquipEffect): eff = new ConditionalDamageEquipEffect { targetLevelMin = slMin, targetLevelMax = slMax, damageModifier = dto.intValue }; break;
                case nameof(ApplyStatusEquipEffect): eff = new ApplyStatusEquipEffect { statusType = st, duration = Mathf.Max(1, dto.intValue), applyToSelf = dto.boolValue }; break;
                case nameof(StatusImmunityEquipEffect): eff = new StatusImmunityEquipEffect { immuneStatus = st }; break;
                case nameof(RewardModifierEquipEffect): eff = new RewardModifierEquipEffect { isGold = dto.boolValue, bonusAmount = dto.intValue }; break;
                case nameof(SkillTypeModifierEquipEffect): eff = new SkillTypeModifierEquipEffect { targetSkillType = skType, bonusValue = dto.intValue }; break;
                case nameof(ExtraHitSectionEquipEffect): eff = new ExtraHitSectionEquipEffect { sectionLevel = sl, axisPosition = dto.floatValue, width = dto.floatValue2 }; break;
                case nameof(SkillUpgradeEquipEffect): eff = new SkillUpgradeEquipEffect(); break;
                case nameof(RecoverStaminaOnEvadeEquipEffect): eff = new RecoverStaminaOnEvadeEquipEffect { recoverAmount = Mathf.Max(1, dto.intValue) }; break;
                case nameof(ApplyStatusOnEvadeEquipEffect): eff = new ApplyStatusOnEvadeEquipEffect { statusType = st, duration = Mathf.Max(1, dto.intValue) }; break;
                case nameof(FirstDamageImmunityEquipEffect): eff = new FirstDamageImmunityEquipEffect(); break;
                case nameof(ThornsEquipEffect): eff = new ThornsEquipEffect { reflectDamage = Mathf.Max(1, dto.intValue) }; break;
                case nameof(ReduceDebuffDurationEquipEffect): eff = new ReduceDebuffDurationEquipEffect { reduceTurns = Mathf.Max(1, dto.intValue) }; break;
                case nameof(ApplyStatusOnLowHealthEquipEffect): eff = new ApplyStatusOnLowHealthEquipEffect { hpThresholdPercent = dto.floatValue > 0 ? dto.floatValue : 30f, statusType = st, duration = Mathf.Max(1, dto.intValue) }; break;
                case nameof(ItemCapacityEquipEffect): eff = new ItemCapacityEquipEffect { extraCapacity = Mathf.Max(1, dto.intValue) }; break;
                case nameof(ModifyHitSectionWidthEquipEffect): eff = new ModifyHitSectionWidthEquipEffect { targetLevel = sl, extraWidth = dto.floatValue }; break;
                case nameof(DirectBasicLifeDamageEquipEffect): eff = new DirectBasicLifeDamageEquipEffect { minLevel = slMin, maxLevel = slMax }; break;
                case nameof(DoubleDamageOnDefendEquipEffect): eff = new DoubleDamageOnDefendEquipEffect(); break;
                case nameof(MissDamageEquipEffect): eff = new MissDamageEquipEffect(); break;
                case nameof(ReduceSpecialSkillCostEquipEffect): eff = new ReduceSpecialSkillCostEquipEffect { costReduction = Mathf.Max(1, dto.intValue) }; break;
                case nameof(SubSkillDamageBoostEquipEffect): eff = new SubSkillDamageBoostEquipEffect { damageBoost = dto.intValue }; break;
                case nameof(ItemDamageBoostEquipEffect): eff = new ItemDamageBoostEquipEffect { damageBoost = dto.intValue }; break;
                case nameof(RestoreHpOnBattleStartEquipEffect): eff = new RestoreHpOnBattleStartEquipEffect { restoreAmount = Mathf.Max(1, dto.intValue) }; break;
                case nameof(FirstAttackSkillCostReductionEquipEffect): eff = new FirstAttackSkillCostReductionEquipEffect { costReduction = Mathf.Max(1, dto.intValue) }; break;
                case nameof(PoisonEnhanceEquipEffect): eff = new PoisonEnhanceEquipEffect(); break;
                case nameof(ConsecutiveHitDamageEquipEffect): eff = new ConsecutiveHitDamageEquipEffect { bonusPerHit = dto.intValue > 0 ? dto.intValue : 1, maxBonusCap = Mathf.Max(0, dto.intValue2), halveOnMiss = dto.boolValue }; break;
                case nameof(HyperSenseLimitEquipEffect): eff = new HyperSenseLimitEquipEffect { extraLimit = Mathf.Max(1, dto.intValue) }; break;
                case nameof(DualResourceEquipEffect): eff = new DualResourceEquipEffect { heartFireDelta = dto.intValue, furnacePressureDelta = dto.intValue2 }; break;
                case nameof(BloodTemperFireEquipEffect): eff = new BloodTemperFireEquipEffect { selfHpLoss = dto.intValue > 0 ? dto.intValue : 3, heartFireGain = dto.intValue2 != 0 ? dto.intValue2 : 25, extraSectionLevel = string.IsNullOrEmpty(dto.sectionLevel) ? SectionLevel.Level4 : sl, extraSectionWidth = dto.floatValue > 0f ? dto.floatValue : 6f }; break;
                case nameof(EmergencyHealAndCleanseEquipEffect): eff = new EmergencyHealAndCleanseEquipEffect { hpThresholdPercent = dto.floatValue > 0f ? dto.floatValue : 50f, healAmount = dto.intValue > 0 ? dto.intValue : 12 }; break;
                case nameof(ArmorBreakPowerBoostEquipEffect): eff = new ArmorBreakPowerBoostEquipEffect { damageBonusMultiplier = dto.floatValue > 0f ? dto.floatValue : 0.40f, perfectInterceptHeartFireBonus = dto.intValue > 0 ? dto.intValue : 10 }; break;
                case nameof(ArmorBreakOnHitLevelEquipEffect): eff = new ArmorBreakOnHitLevelEquipEffect { minLevel = string.IsNullOrEmpty(dto.sectionLevel) ? SectionLevel.Level3 : sl, extraArmorBreak = dto.intValue > 0 ? dto.intValue : 4 }; break;
                case nameof(BonusDamageVsStatusEquipEffect): eff = new BonusDamageVsStatusEquipEffect { targetStatus = string.IsNullOrEmpty(dto.statusType) ? StatusType.Smoked : st, bonusDamage = dto.intValue > 0 ? dto.intValue : 4, alsoMatchObscured = dto.boolValue }; break;
                case nameof(RecoverStaminaInstantEquipEffect): eff = new RecoverStaminaInstantEquipEffect { recoverAmount = dto.intValue > 0 ? dto.intValue : 1, maxUsesPerBattle = Mathf.Max(0, dto.intValue2) }; break;
                case nameof(OverheatBombEnemyEquipEffect): eff = new OverheatBombEnemyEquipEffect { directDamage = dto.intValue > 0 ? dto.intValue : 18, armorBreak = dto.intValue2 > 0 ? dto.intValue2 : 12, burnStatus = string.IsNullOrEmpty(dto.statusType) ? StatusType.Burn : st, burnTurns = dto.floatValue > 0f ? Mathf.RoundToInt(dto.floatValue) : 2 }; break;
                case nameof(ExtraLootDraftEquipEffect): eff = new ExtraLootDraftEquipEffect { extraDraftCount = dto.intValue > 0 ? dto.intValue : 1 }; break;
                case nameof(ArmorRepairEquipEffect): eff = new ArmorRepairEquipEffect { repairAmount = dto.intValue > 0 ? dto.intValue : 2 }; break;
                default:
                    Debug.LogError($"[SMDTableImporter] 未识别的 EquipEffect 类型: '{dto.type}'");
                    return null;
            }
            eff.triggerTiming = timing;
            return eff;
        }

        // ==========================================
        // 表 5：Roles (JSON / CSV)
        // ==========================================

        private static Dictionary<string, RoleData> ImportRoles(string srcDir, Dictionary<string, SkillData> skills, Dictionary<string, EquipmentData> equips, List<string> logs)
        {
            var dict = new Dictionary<string, RoleData>(StringComparer.Ordinal);
            string jsonPath = Path.Combine(srcDir, "roles.json");
            if (!File.Exists(jsonPath))
            {
                logs?.Add("[跳过] 未发现 roles.json");
                return dict;
            }

            var table = JsonUtility.FromJson<RoleTableDTO>(File.ReadAllText(jsonPath));
            if (table == null || table.items == null) return dict;

            foreach (var r in table.items)
            {
                if (string.IsNullOrEmpty(r.id)) continue;
                var asset = LoadOrCreateAsset<RoleData>($"{OutputRoot}/Role/{SanitizeFileName(r.id)}.asset");
                asset.id = r.id;
                asset.roleName = r.roleName;
                asset.roleDescription = r.roleDescription;
                asset.stageId = r.stageId;
                if (TryParseEnum(r.archetype, out RoleArchetype arch)) asset.archetype = arch;
                asset.isBoss = r.isBoss;
                asset.isFinalBoss = r.isFinalBoss;
                asset.isCrossStageGuestBoss = r.isCrossStageGuestBoss || SMDL1Registry.IsCrossStageGuestBossId(r.id);
                asset.hasInquiry = r.hasInquiry;
                asset.hitShiftAllowance = new Vector2(r.hitShiftAllowanceX, r.hitShiftAllowanceY);
                if (r.chargeVfxSlotNames != null && r.chargeVfxSlotNames.Length == 3)
                    asset.chargeVfxSlotNames = r.chargeVfxSlotNames;
                asset.maxBasicLife = r.maxBasicLife;
                asset.maxStamina = r.maxStamina;
                asset.vitality = r.vitality;
                asset.endurance = r.endurance;
                asset.strength = r.strength;
                asset.mentality = r.mentality;
                asset.staminaRecoverPerTurn = r.staminaRecoverPerTurn;
                asset.aiReactionTolerance = r.aiReactionTolerance;
                asset.aiMaxBounces = r.aiMaxBounces;
                asset.difficultyLevel = Mathf.Clamp(r.difficultyLevel, 1, 5);
                asset.goldReward = r.coalReward;
                asset.waterReward = r.waterReward;
                asset.expReward = r.expReward;
                asset.bossChargeCycleTurns = r.bossChargeCycleTurns;
                asset.bossUltimateSkillId = r.bossUltimateSkillId;
                asset.bossShieldBreakInterruptsCharge = r.bossShieldBreakInterruptsCharge;
                asset.inquiryWeakenedArmorPct = r.inquiryWeakenedArmorPct;
                asset.inquiryDisablesRepair = r.inquiryDisablesRepair;
                asset.inquiryInterceptBonusWidth = r.inquiryInterceptBonusWidth;
                // P1-Batch2 Boss 3回合固定脚本参数
                asset.useFixedBossPattern = r.useFixedBossPattern;
                asset.bossChargeTriggersAfterCount = r.bossChargeTriggersAfterCount > 0 ? r.bossChargeTriggersAfterCount : 1;
                asset.bossRepairArmorThreshold = r.bossRepairArmorThreshold;
                asset.bossChargeSkillId = r.bossChargeSkillId ?? "";
                asset.bossRepairSkillId = r.bossRepairSkillId ?? "";
                asset.bossPrimaryAttackSkillId = r.bossPrimaryAttackSkillId ?? "";
                asset.bossPhase2AttackSkillId = r.bossPhase2AttackSkillId ?? "";

                if (r.subSkillProbabilities != null && r.subSkillProbabilities.Length == 4)
                    asset.subSkillProbabilities = r.subSkillProbabilities;

                asset.equippedWeapon = LookupEquip(equips, r.equippedWeaponId);
                asset.equippedArmor = LookupEquip(equips, r.equippedArmorId);
                asset.equippedValve = LookupEquip(equips, r.equippedValveId);
                asset.equippedAccessories = new List<EquipmentData>();
                if (r.equippedAccessoryIds != null)
                {
                    foreach (var accId in r.equippedAccessoryIds)
                    {
                        var eq = LookupEquip(equips, accId);
                        if (eq != null) asset.equippedAccessories.Add(eq);
                    }
                }

                asset.npcSkills = new List<NPCActionConfig>();
                if (r.npcSkills != null)
                {
                    foreach (var nsk in r.npcSkills)
                    {
                        SkillData sk = LookupSkill(skills, nsk.skillId);
                        if (sk == null)
                        {
                            Debug.LogWarning($"[SMDTableImporter] 角色 {r.id} 引用了未知技能 '{nsk.skillId}'");
                            continue;
                        }
                        TryParseEnum(nsk.intentType, out EnemyIntentType intentType);
                        asset.npcSkills.Add(new NPCActionConfig
                        {
                            skillSlot = new SkillSlot { skillData = sk, level = Mathf.Clamp(nsk.level, 1, 3), quantity = nsk.quantity },
                            phaseWeights = (nsk.phaseWeights != null && nsk.phaseWeights.Length == 4) ? nsk.phaseWeights : new int[4] { 10, -1, -1, -1 },
                            intentType = intentType,
                            isBossUltimate = nsk.isBossUltimate
                        });
                    }
                }

                // 保留已有非空 asset.roleModel / animatorController 不覆盖；仅当 roleModel 为空时按 ID 自动绑定 PixelV2 真图
                TryAutoBindRoleSprite(asset);
                EditorUtility.SetDirty(asset);
                dict[asset.id] = asset;
            }

            logs?.Add($"[导入成功] RoleData 共 {dict.Count} 条");
            return dict;
        }

        private static readonly Dictionary<string, string> RoleSpriteFallbackPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { SMDL1Registry.MC_MALE, "Assets/Resource/PixelV2/Protagonists/MC-01M_v2_px47x76.png" },
            { SMDL1Registry.MC_FEMALE, "Assets/Resource/PixelV2/Protagonists/MC-01F_v2_px66x76.png" },
            { "EN-01A", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01A_px76x76.png" },
            { "EN-01A-ELITE", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01A_px76x76.png" },
            { "EN-01B", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01B_px73x76.png" },
            { "EN-01B-ELITE", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01B_px73x76.png" },
            { "EN-01C", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01C_px65x77.png" },
            { "EN-01C-ELITE", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01C_px65x77.png" },
            { "EN-01D", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01D_px73x69.png" },
            { "EN-01D-ELITE", "Assets/Resource/PixelV2/Enemies/STG-01/EN-01D_px73x69.png" },
            { SMDL1Registry.BS_01A, "Assets/Resource/PixelV2/Bosses/BS-01A_px103x140.png" }
        };

        private static void TryAutoBindRoleSprite(RoleData asset)
        {
            if (asset == null || asset.roleModel != null) return;
            string stableId = asset.GetStableId();
            if (RoleSpriteFallbackPaths.TryGetValue(stableId, out string spritePath))
            {
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (sp != null) asset.roleModel = sp;
            }
        }

        // ==========================================
        // 表 6：Stages
        // ==========================================

        private static List<StageNodeMapData> ImportStages(string srcDir, List<string> logs)
        {
            var result = new List<StageNodeMapData>();
            string jsonPath = Path.Combine(srcDir, "stages.json");
            if (!File.Exists(jsonPath))
            {
                logs?.Add("[跳过] 未发现 stages.json");
                return result;
            }

            var table = JsonUtility.FromJson<StageTableDTO>(File.ReadAllText(jsonPath));
            if (table == null || table.items == null) return result;

            foreach (var r in table.items)
            {
                if (string.IsNullOrEmpty(r.stageId)) continue;
                var asset = LoadOrCreateAsset<StageNodeMapData>($"{OutputRoot}/Stage/{SanitizeFileName(r.stageId)}.asset");
                asset.stageId = r.stageId;
                asset.stageName = r.stageName;
                asset.stageOrder = r.stageOrder;
                asset.isFinalStage = r.isFinalStage;
                asset.enableStageMist = r.enableStageMist;
                asset.guaranteedFirstBossId = r.guaranteedFirstBossId;
                asset.bossPoolIds = r.bossPoolIds ?? new List<string>();
                asset.guestBossPoolIds = r.guestBossPoolIds ?? new List<string>();
                asset.campfireHealPct = r.campfireHealPct;
                asset.campfireUpgradeCoalCost = r.campfireUpgradeCoalCost;
                asset.campfireWaterHealPct = r.campfireWaterHealPct;
                if (TryParseEnum(r.campfireWaterBuffStatus, out StatusType buffSt)) asset.campfireWaterBuffStatus = buffSt;
                asset.shopSkillPoolIds = r.shopSkillPoolIds ?? new List<string>();
                asset.shopEquipPoolIds = r.shopEquipPoolIds ?? new List<string>();
                asset.shopItemPoolIds = r.shopItemPoolIds ?? new List<string>();

                asset.k1SacrificeOptions = new List<K1SacrificeOption>();
                if (r.k1SacrificeOptions != null)
                {
                    foreach (var opt in r.k1SacrificeOptions)
                    {
                        TryParseEnum(opt.sacrificeType, out K1SacrificeType sType);
                        asset.k1SacrificeOptions.Add(new K1SacrificeOption { sacrificeType = sType, value = opt.value, label = opt.label });
                    }
                }

                asset.steps = new List<StageStepConfig>();
                if (r.steps != null)
                {
                    foreach (var st in r.steps)
                    {
                        TryParseEnum(st.nodeTypeA, out StageNodeType nA);
                        TryParseEnum(st.nodeTypeB, out StageNodeType nB);
                        asset.steps.Add(new StageStepConfig
                        {
                            stepIndex = st.stepIndex,
                            isBranching = st.isBranching,
                            nodeTypeA = nA,
                            nodeTypeB = nB,
                            enemyPoolIdsA = st.enemyPoolIdsA ?? new List<string>(),
                            enemyPoolIdsB = st.enemyPoolIdsB ?? new List<string>(),
                            eventPoolIdsB = st.eventPoolIdsB ?? new List<string>(),
                            guestIntrusionChanceOverride = st.guestIntrusionChanceOverride,
                            rewardCoalMin = st.rewardCoalMin,
                            rewardCoalMax = st.rewardCoalMax,
                            rewardWater = st.rewardWater
                        });
                    }
                }

                EditorUtility.SetDirty(asset);
                result.Add(asset);
            }

            logs?.Add($"[导入成功] StageNodeMapData 共 {result.Count} 关");
            return result;
        }

        // ==========================================
        // 表 7：HubUpgrades (JSON / CSV)
        // ==========================================

        private static HubUpgradeTreeData ImportHubUpgrades(string srcDir, List<string> logs)
        {
            List<HubUpgradeRowDTO> rows = LoadHubUpgradeRows(srcDir);
            if (rows == null || rows.Count == 0)
            {
                logs?.Add("[跳过] 未发现 hub_upgrades.json / hub_upgrades.csv");
                return null;
            }

            var tree = LoadOrCreateAsset<HubUpgradeTreeData>($"{OutputRoot}/Hub/HubUpgradeTree_M1.asset");
            tree.upgrades = new List<HubUpgradeNode>();

            foreach (var r in rows)
            {
                if (string.IsNullOrEmpty(r.id)) continue;
                TryParseEnum(r.currencyType, out HubCurrencyType cur);
                TryParseEnum(r.effectType, out HubUpgradeEffectType eff);
                tree.upgrades.Add(new HubUpgradeNode
                {
                    id = r.id,
                    npcId = r.npcId,
                    upgradeName = r.upgradeName,
                    description = r.description,
                    currencyType = cur,
                    maxLevel = Mathf.Max(1, r.maxLevel),
                    costsPerLevel = r.costsPerLevel ?? new int[1] { 30 },
                    effectType = eff,
                    valuesPerLevel = r.valuesPerLevel ?? new float[1] { 1f },
                    unlockAssetId = r.unlockAssetId,
                    prerequisiteUpgradeId = r.prerequisiteUpgradeId
                });
            }

            EditorUtility.SetDirty(tree);
            logs?.Add($"[导入成功] HubUpgradeTree_M1.asset 共 {tree.upgrades.Count} 项");
            return tree;
        }

        private static List<HubUpgradeRowDTO> LoadHubUpgradeRows(string srcDir)
        {
            string jsonPath = Path.Combine(srcDir, "hub_upgrades.json");
            if (File.Exists(jsonPath))
                return JsonUtility.FromJson<HubUpgradeTableDTO>(File.ReadAllText(jsonPath))?.items;

            string csvPath = Path.Combine(srcDir, "hub_upgrades.csv");
            if (!File.Exists(csvPath)) return null;

            var list = new List<HubUpgradeRowDTO>();
            foreach (var row in SMDCsvParser.Parse(File.ReadAllText(csvPath)))
            {
                list.Add(new HubUpgradeRowDTO
                {
                    id = GetStr(row, "id"),
                    npcId = GetStr(row, "npcId", "NPC-01"),
                    upgradeName = GetStr(row, "upgradeName"),
                    description = GetStr(row, "description"),
                    currencyType = GetStr(row, "currencyType", "BlackCoal"),
                    maxLevel = GetInt(row, "maxLevel", 3),
                    costsPerLevel = ParseIntArray(GetStr(row, "costsPerLevel")),
                    effectType = GetStr(row, "effectType", "BonusMaxHp"),
                    valuesPerLevel = ParseFloatArray(GetStr(row, "valuesPerLevel")),
                    unlockAssetId = GetStr(row, "unlockAssetId"),
                    prerequisiteUpgradeId = GetStr(row, "prerequisiteUpgradeId")
                });
            }
            return list;
        }

        // ==========================================
        // 表 8：Events & Dialogues
        // ==========================================

        private static void ImportEventsAndDialogues(string srcDir, SMDContentRegistry registry, List<string> logs)
        {
            string jsonPath = Path.Combine(srcDir, "events_and_dialogues.json");
            if (!File.Exists(jsonPath))
            {
                logs?.Add("[跳过] 未发现 events_and_dialogues.json");
                return;
            }

            var table = JsonUtility.FromJson<EventsAndDialoguesTableDTO>(File.ReadAllText(jsonPath));
            if (table == null) return;

            if (table.events != null)
            {
                registry.events = new List<EncounterEventData>();
                foreach (var ev in table.events)
                {
                    if (string.IsNullOrEmpty(ev.id)) continue;
                    var asset = LoadOrCreateAsset<EncounterEventData>($"{OutputRoot}/Event/{SanitizeFileName(ev.id)}.asset");
                    asset.id = ev.id;
                    asset.eventTitle = ev.eventTitle;
                    asset.eventDescription = ev.eventDescription;
                    asset.isEasterEggNpcEvent = ev.isEasterEggNpcEvent;
                    asset.eventWeight = ev.eventWeight;
                    asset.choices = ConvertChoices(ev.choices);
                    EditorUtility.SetDirty(asset);
                    registry.events.Add(asset);
                }
            }

            if (table.dialogues != null)
            {
                registry.dialogues = new List<DialogueSequenceData>();
                foreach (var dlg in table.dialogues)
                {
                    if (string.IsNullOrEmpty(dlg.id)) continue;
                    var asset = LoadOrCreateAsset<DialogueSequenceData>($"{OutputRoot}/Dialogue/{SanitizeFileName(dlg.id)}.asset");
                    asset.id = dlg.id;
                    asset.speakerNpcOrRoleId = dlg.speakerNpcOrRoleId;
                    if (TryParseEnum(dlg.triggerContext, out DialogueTriggerContext ctx)) asset.triggerContext = ctx;
                    asset.requiredClueId = dlg.requiredClueId;
                    asset.lines = new List<DialogueLineEntry>();
                    if (dlg.lines != null)
                    {
                        foreach (var l in dlg.lines)
                            asset.lines.Add(new DialogueLineEntry { speakerId = l.speakerId, speakerName = l.speakerName, text = l.text });
                    }
                    asset.choices = ConvertChoices(dlg.choices);
                    EditorUtility.SetDirty(asset);
                    registry.dialogues.Add(asset);
                }
            }

            logs?.Add($"[导入成功] 事件 {registry.events.Count} 条 / 对话 {registry.dialogues.Count} 条");
        }

        private static List<DialogueChoiceEntry> ConvertChoices(List<DialogueChoiceDTO> dtos)
        {
            var list = new List<DialogueChoiceEntry>();
            if (dtos == null) return list;
            foreach (var c in dtos)
            {
                list.Add(new DialogueChoiceEntry
                {
                    choiceText = c.choiceText,
                    requiredClueId = c.requiredClueId,
                    isInquirySuccess = c.isInquirySuccess,
                    grantClueId = c.grantClueId,
                    coalDelta = c.coalDelta,
                    waterDelta = c.waterDelta,
                    hpDelta = c.hpDelta,
                    mentalityDelta = c.mentalityDelta,
                    grantNextBattleFocus = c.grantNextBattleFocus,
                    fallbackWaterCost = c.fallbackWaterCost,
                    fallbackRareRelicIfValveEquipped = c.fallbackRareRelicIfValveEquipped,
                    rewardAssetId = c.rewardAssetId,
                    resultLine = c.resultLine
                });
            }
            return list;
        }

        // ==========================================
        // Asset & Parsing Helpers
        // ==========================================

        private static T LoadOrCreateAsset<T>(string assetPath) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null) return existing;
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        private static void EnsureFolder(string unityFolderPath)
        {
            if (AssetDatabase.IsValidFolder(unityFolderPath)) return;
            string[] parts = unityFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static SkillData LookupSkill(Dictionary<string, SkillData> imported, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (imported != null && imported.TryGetValue(id, out var s)) return s;
            string[] guids = AssetDatabase.FindAssets($"t:SkillData {id}");
            foreach (var g in guids)
            {
                var candidate = AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(g));
                if (candidate != null && (candidate.GetStableId() == id || candidate.name == id)) return candidate;
            }
            return null;
        }

        private static EquipmentData LookupEquip(Dictionary<string, EquipmentData> imported, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (imported != null && imported.TryGetValue(id, out var e)) return e;
            string[] guids = AssetDatabase.FindAssets($"t:EquipmentData {id}");
            foreach (var g in guids)
            {
                var candidate = AssetDatabase.LoadAssetAtPath<EquipmentData>(AssetDatabase.GUIDToAssetPath(g));
                if (candidate != null && (candidate.GetStableId() == id || candidate.name == id)) return candidate;
            }
            return null;
        }

        private static string SanitizeFileName(string raw)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) raw = raw.Replace(c, '_');
            return raw.Trim();
        }

        private static bool TryParseEnum<T>(string raw, out T value) where T : struct
        {
            if (string.IsNullOrEmpty(raw)) { value = default; return false; }
            return Enum.TryParse(raw.Trim(), ignoreCase: true, out value);
        }

        private static int[] NormalizeInt3(int[] src, int fallback = 0)
        {
            int[] arr = new int[3] { fallback, fallback, fallback };
            if (src == null || src.Length == 0) return arr;
            for (int i = 0; i < 3; i++) arr[i] = i < src.Length ? src[i] : src[src.Length - 1];
            return arr;
        }

        private static float[] NormalizeFloat3(float[] src, float fallback = 0f)
        {
            float[] arr = new float[3] { fallback, fallback, fallback };
            if (src == null || src.Length == 0) return arr;
            for (int i = 0; i < 3; i++) arr[i] = i < src.Length ? src[i] : src[src.Length - 1];
            return arr;
        }

        private static string GetStr(Dictionary<string, string> row, string key, string def = "")
            => row.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : def;

        private static int GetInt(Dictionary<string, string> row, string key, int def = 0)
            => row.TryGetValue(key, out var v) && int.TryParse(v, out int res) ? res : def;

        private static float GetFloat(Dictionary<string, string> row, string key, float def = 0f)
            => row.TryGetValue(key, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float res) ? res : def;

        private static bool GetBool(Dictionary<string, string> row, string key, bool def = false)
            => row.TryGetValue(key, out var v) && (v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1") ? true : def;

        private static int[] ParseIntArray(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new int[0];
            var parts = raw.Split('|');
            var list = new List<int>();
            foreach (var p in parts) if (int.TryParse(p.Trim(), out int v)) list.Add(v);
            return list.ToArray();
        }

        private static float[] ParseFloatArray(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new float[0];
            var parts = raw.Split('|');
            var list = new List<float>();
            foreach (var p in parts)
                if (float.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) list.Add(v);
            return list.ToArray();
        }

        private static List<HitSectionDTO> ParseCsvSections(string raw)
        {
            var list = new List<HitSectionDTO>();
            if (string.IsNullOrWhiteSpace(raw)) return list;
            foreach (var token in raw.Split(';'))
            {
                var p = token.Trim().Split(':');
                if (p.Length >= 3 &&
                    float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float axis) &&
                    float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float width))
                {
                    list.Add(new HitSectionDTO { level = p[0].Trim(), axisPosition = axis, width = width });
                }
            }
            return list;
        }
    }
}
#endif
