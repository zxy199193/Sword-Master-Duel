#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static GlobalBattleRules;

namespace SMD.EditorTools
{
    public enum ValidationSeverity { Info, Warning, Error }

    public class ValidationIssue
    {
        public ValidationSeverity severity;
        public string assetPath;
        public string category;
        public string message;
    }

    /// <summary>
    /// 全工程数据与红线校验工具（彻底解决基线隐患 #9：Armour_402 触发时机错配问题 + P1-2 L1 黑名单词自动扫描）：
    /// 一键扫描全工程所有 EquipmentData / SkillData / RoleData / StatusData / StageNodeMapData / EncounterEventData / DialogueSequenceData / HubUpgradeTreeData，
    /// 拦截 L1 锁名错拼、L1 世界观黑名单词、EquipEffect.triggerTiming 错配、空引用、重复 ID、Boss 标记漏勾、对白超 15 字等问题。
    /// 菜单入口：SMD/Validate Project Data
    /// </summary>
    public class SMDProjectValidator : EditorWindow
    {
        /// <summary>
        /// P1-2 L1 否决世界观黑名单词表（覆盖全部对白/关卡/装备/招式/事件/角色/局外文本）
        /// </summary>
        public static readonly string[] L1BlacklistedKeywords = new string[]
        {
            "轨道", "矿车", "钢轨",
            "飘雪", "白雪", "雪花", "飞雪",
            "赛博", "霓虹", "荧光青", "荧光蓝",
            "维多利亚", "精密齿轮",
            "教堂", "十字架",
            "仙侠", "修仙"
        };

        private Vector2 scrollPos;
        private List<ValidationIssue> issues = new List<ValidationIssue>();
        private bool showLegacyIssues = true;

        private static bool IsM1AssetPath(string assetPath)
        {
            return !string.IsNullOrEmpty(assetPath) &&
                   assetPath.StartsWith("Assets/Data/M1/", StringComparison.OrdinalIgnoreCase);
        }

        [MenuItem("SMD/Validate Project Data")]
        public static void ValidateProjectMenu()
        {
            var report = RunFullValidation(logToConsole: true);
            var win = GetWindow<SMDProjectValidator>("SMD 数据校验报告");
            win.minSize = new Vector2(680, 460);
            win.issues = report;
            win.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("《赤锈问剑》全工程配置与 L1 红线校验报告", EditorStyles.boldLabel);
            if (GUILayout.Button("重新扫描", GUILayout.Width(100)))
            {
                issues = RunFullValidation(logToConsole: true);
            }
            EditorGUILayout.EndHorizontal();

            int m1Err = 0, m1Warn = 0, legacyErr = 0, legacyWarn = 0;
            foreach (var i in issues)
            {
                bool isM1 = IsM1AssetPath(i.assetPath);
                if (i.severity == ValidationSeverity.Error)
                {
                    if (isM1) m1Err++; else legacyErr++;
                }
                else if (i.severity == ValidationSeverity.Warning)
                {
                    if (isM1) m1Warn++; else legacyWarn++;
                }
            }

            // m-01: 分区统计 M1 资产与历史遗留旧资产，避免旧原型 Armour_402 干扰 M1 0-Error 验收
            EditorGUILayout.HelpBox(
                $"【M1 资产 (Assets/Data/M1/)】Error = {m1Err}，Warning = {m1Warn}\n" +
                $"【历史遗留旧资产 (Legacy)】Error = {legacyErr}，Warning = {legacyWarn}（含历史隐患 #9 典型样本 Armour_402 等）",
                m1Err > 0 ? MessageType.Error : (m1Warn > 0 ? MessageType.Warning : MessageType.Info));

            showLegacyIssues = EditorGUILayout.ToggleLeft($"显示历史遗留旧资产问题 ({legacyErr} Error / {legacyWarn} Warning)", showLegacyIssues);

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            EditorGUILayout.LabelField($"── M1 资产 (Assets/Data/M1/) 校验明细 ──", EditorStyles.boldLabel);
            bool anyM1 = false;
            foreach (var issue in issues)
            {
                if (!IsM1AssetPath(issue.assetPath)) continue;
                anyM1 = true;
                DrawIssueRow(issue);
            }
            if (!anyM1)
                EditorGUILayout.HelpBox("M1 资产区 0 Error / 0 Warning，全部通过！", MessageType.Info);

            if (showLegacyIssues)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField($"── 历史遗留旧资产 (Legacy) 校验明细 ──", EditorStyles.boldLabel);
                foreach (var issue in issues)
                {
                    if (IsM1AssetPath(issue.assetPath)) continue;
                    DrawIssueRow(issue);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawIssueRow(ValidationIssue issue)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            MessageType mt = issue.severity == ValidationSeverity.Error ? MessageType.Error :
                (issue.severity == ValidationSeverity.Warning ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.HelpBox($"[{issue.category}] {issue.message}\n资产：{issue.assetPath}", mt);
            if (!string.IsNullOrEmpty(issue.assetPath) && GUILayout.Button("定位", GUILayout.Width(50), GUILayout.Height(36)))
            {
                var obj = AssetDatabase.LoadMainAssetAtPath(issue.assetPath);
                if (obj != null) { Selection.activeObject = obj; EditorGUIUtility.PingObject(obj); }
            }
            EditorGUILayout.EndHorizontal();
        }

        public static List<ValidationIssue> RunFullValidation(bool logToConsole)
        {
            var issues = new List<ValidationIssue>();

            ValidateM1AssetScriptIntegrity(issues);
            ValidateEquipments(issues);
            ValidateSkills(issues);
            ValidateRoles(issues);
            ValidateStatuses(issues);
            ValidateStages(issues);
            ValidateHubUpgrades(issues);
            ValidateEncounterEvents(issues);
            ValidateDialogues(issues);
            ValidateRegistries(issues);

            if (logToConsole)
            {
                int m1Errors = 0, m1Warnings = 0, legacyErrors = 0, legacyWarnings = 0;
                foreach (var it in issues)
                {
                    bool isM1 = IsM1AssetPath(it.assetPath);
                    string scopeTag = isM1 ? "M1" : "Legacy";
                    if (it.severity == ValidationSeverity.Error)
                    {
                        if (isM1) m1Errors++; else legacyErrors++;
                        Debug.LogError($"[SMDValidator][{scopeTag}][ERROR][{it.category}] {it.message} ({it.assetPath})");
                    }
                    else if (it.severity == ValidationSeverity.Warning)
                    {
                        if (isM1) m1Warnings++; else legacyWarnings++;
                        Debug.LogWarning($"[SMDValidator][{scopeTag}][WARN][{it.category}] {it.message} ({it.assetPath})");
                    }
                }
                Debug.Log($"<color=#F2C14E>[SMDValidator] 扫描结束 — M1 资产：Error={m1Errors}, Warning={m1Warnings} | Legacy 旧资产：Error={legacyErrors}, Warning={legacyWarnings}。</color>");
            }

            return issues;
        }

        // ==========================================
        // 0. M1 资产脚本引用完整性防呆校验（防 m_Script: {fileID: 0} 导致 FindAssets("t:...") 假绿）
        // ==========================================

        private static void ValidateM1AssetScriptIntegrity(List<ValidationIssue> issues)
        {
            const string m1Root = "Assets/Data/M1";
            const string registryPath = "Assets/Data/M1/Config/SMDContentRegistry.asset";

            bool m1FolderExists = AssetDatabase.IsValidFolder(m1Root);
            string fullDir = Path.Combine(Application.dataPath, "Data", "M1");

            if (m1FolderExists && Directory.Exists(fullDir))
            {
                string dataRoot = Path.GetFullPath(Application.dataPath);
                string[] assetFiles = Directory.GetFiles(fullDir, "*.asset", SearchOption.AllDirectories);

                for (int i = 0; i < assetFiles.Length; i++)
                {
                    string fullPath = Path.GetFullPath(assetFiles[i]);
                    string relToAssets = fullPath.StartsWith(dataRoot, StringComparison.OrdinalIgnoreCase)
                        ? fullPath.Substring(dataRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        : fullPath;
                    string assetPath = "Assets/" + relToAssets.Replace('\\', '/');

                    UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(assetPath);
                    bool missingMainAsset = mainAsset == null;
                    bool hasNullScriptRef = false;

                    try
                    {
                        string rawText = File.ReadAllText(fullPath);
                        if (!string.IsNullOrEmpty(rawText) &&
                            rawText.IndexOf("m_Script: {fileID: 0}", StringComparison.Ordinal) >= 0)
                        {
                            hasNullScriptRef = true;
                        }
                    }
                    catch (Exception ex)
                    {
                        Add(issues, ValidationSeverity.Warning, assetPath, "资产读取异常",
                            $"无法读取 .asset 文本以检查 m_Script 引用：{ex.Message}");
                    }

                    if (missingMainAsset && hasNullScriptRef)
                    {
                        Add(issues, ValidationSeverity.Error, assetPath, "资产脚本失联",
                            "AssetDatabase.LoadMainAssetAtPath 返回 null，且资产文本命中 m_Script: {fileID: 0}（ScriptableObject 类名与文件名不一致或脚本 GUID 丢失），请修复后重新导表！");
                    }
                    else if (missingMainAsset)
                    {
                        Add(issues, ValidationSeverity.Error, assetPath, "资产脚本失联",
                            "AssetDatabase.LoadMainAssetAtPath 返回 null（疑似 ScriptableObject 类名与文件名不一致或脚本 GUID 丢失）！");
                    }
                    else if (hasNullScriptRef)
                    {
                        Add(issues, ValidationSeverity.Error, assetPath, "资产脚本失联",
                            "资产文本命中 m_Script: {fileID: 0}（ScriptableObject 脚本引用已丢失），请修复后重新导表！");
                    }
                }
            }

            string fullRegistryPath = Path.Combine(Application.dataPath, "Data", "M1", "Config", "SMDContentRegistry.asset");
            if (m1FolderExists || File.Exists(fullRegistryPath))
            {
                var reg = AssetDatabase.LoadAssetAtPath<SMDContentRegistry>(registryPath);
                if (reg == null)
                {
                    Add(issues, ValidationSeverity.Error, registryPath, "核心注册表失联",
                        "Assets/Data/M1/Config/SMDContentRegistry.asset 未能成功加载为 SMDContentRegistry（缺失或脚本失联），请检查 SMDContentRegistry.cs 并重新导表！");
                }
            }
        }

        // ==========================================
        // 1. EquipmentData 校验（含隐患 #9：triggerTiming 与效果类型匹配度检测！）
        // ==========================================

        private static void ValidateEquipments(List<ValidationIssue> issues)
        {
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:EquipmentData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var eq = AssetDatabase.LoadAssetAtPath<EquipmentData>(path);
                if (eq == null) continue;

                string stableId = eq.GetStableId();
                if (!seenIds.Add(stableId))
                    Add(issues, ValidationSeverity.Error, path, "重复ID", $"EquipmentData 主键重复: {stableId}");

                ScanL1BlacklistText(issues, path, $"装备名称({stableId})", eq.equipName);
                ScanL1BlacklistText(issues, path, $"装备描述({stableId})", eq.description);

                if (eq.equipType == EquipmentType.Weapon && eq.atkFactor <= 0f)
                    Add(issues, ValidationSeverity.Warning, path, "字段越界", $"武器 {eq.equipName} 的 atkFactor={eq.atkFactor} 异常（应 > 0）");

                if (eq.equipType == EquipmentType.Armor && eq.durability <= 0)
                    Add(issues, ValidationSeverity.Warning, path, "字段越界", $"防具 {eq.equipName} 的 durability={eq.durability} 异常（应 > 0）");

                if (eq.equipType == EquipmentType.Armor && eq.enablesArmDiff)
                    Add(issues, ValidationSeverity.Error, path, "L1外观差分违例",
                        $"护具内衬《{eq.equipName}》禁止勾选 enablesArmDiff！全游主角唯一外观差分开关为 MC-01_arm_diff（仅由蒸汽/混修招式或 Valve 气阀组件触发），护具内衬不换素体。");

                if (eq.equipEffects == null) continue;
                for (int i = 0; i < eq.equipEffects.Count; i++)
                {
                    var eff = eq.equipEffects[i];
                    if (eff == null)
                    {
                        Add(issues, ValidationSeverity.Error, path, "空引用", $"{eq.equipName} 的 equipEffects[{i}] 为 null");
                        continue;
                    }

                    ValidateEquipEffectTiming(eq, eff, i, path, issues);
                }
            }
        }

        private static void ValidateEquipEffectTiming(EquipmentData eq, EquipEffect eff, int index, string path, List<ValidationIssue> issues)
        {
            var t = eff.triggerTiming;

            if (eff is ConditionalDamageEquipEffect)
            {
                if (t != EquipTriggerTiming.OnAttackHit && t != EquipTriggerTiming.OnDefendHit)
                {
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 ConditionalDamageEquipEffect，当前 triggerTiming={t}（会静默失效！典型历史事故如 Armour_402）。合法值仅限 OnAttackHit 或 OnDefendHit。");
                }
            }
            else if (eff is ThornsEquipEffect)
            {
                if (t != EquipTriggerTiming.OnDefendHit && t != EquipTriggerTiming.OnTakeAttackSkillDamage && t != EquipTriggerTiming.OnSteadyGuard)
                {
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 ThornsEquipEffect，当前 triggerTiming={t}。合法值：OnDefendHit / OnTakeAttackSkillDamage / OnSteadyGuard。");
                }
            }
            else if (eff is RecoverStaminaOnEvadeEquipEffect || eff is ApplyStatusOnEvadeEquipEffect)
            {
                if (t != EquipTriggerTiming.OnEvade && t != EquipTriggerTiming.OnPerfectIntercept)
                {
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 {eff.GetType().Name}，当前 triggerTiming={t}。合法值：OnEvade / OnPerfectIntercept。");
                }
            }
            else if (eff is RestoreHpOnBattleStartEquipEffect)
            {
                if (t != EquipTriggerTiming.OnBattleStart && t != EquipTriggerTiming.OnVictory &&
                    t != EquipTriggerTiming.OnPerfectIntercept && t != EquipTriggerTiming.OnWaterUsed)
                {
                    Add(issues, ValidationSeverity.Warning, path, "TriggerTiming核对",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 RestoreHpOnBattleStartEquipEffect，当前 triggerTiming={t}，请核对是否符合预期。");
                }
            }
            else if (eff is BloodTemperFireEquipEffect)
            {
                if (t != EquipTriggerTiming.OnTurnStart)
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 BloodTemperFireEquipEffect，当前 triggerTiming={t}。合法值仅限 OnTurnStart。");
            }
            else if (eff is RecoverStaminaInstantEquipEffect)
            {
                if (t != EquipTriggerTiming.OnHyperSense && t != EquipTriggerTiming.OnBlazeSteam)
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 RecoverStaminaInstantEquipEffect，当前 triggerTiming={t}。合法值：OnHyperSense / OnBlazeSteam。");
            }
            else if (eff is OverheatBombEnemyEquipEffect)
            {
                if (t != EquipTriggerTiming.OnOverheat)
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 OverheatBombEnemyEquipEffect，当前 triggerTiming={t}。合法值仅限 OnOverheat。");
            }
            else if (eff is ArmorRepairEquipEffect)
            {
                if (t != EquipTriggerTiming.OnSteadyGuard && t != EquipTriggerTiming.OnPerfectIntercept)
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 ArmorRepairEquipEffect，当前 triggerTiming={t}。合法值：OnSteadyGuard / OnPerfectIntercept。");
            }
            else if (eff is ArmorBreakOnHitLevelEquipEffect || eff is BonusDamageVsStatusEquipEffect)
            {
                if (t != EquipTriggerTiming.OnAttackHit)
                    Add(issues, ValidationSeverity.Error, path, "TriggerTiming错配",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 {eff.GetType().Name}，当前 triggerTiming={t}。合法值仅限 OnAttackHit。");
            }
            else if (eff is ExtraLootDraftEquipEffect)
            {
                if (t != EquipTriggerTiming.OnVictory)
                    Add(issues, ValidationSeverity.Warning, path, "TriggerTiming核对",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 ExtraLootDraftEquipEffect，推荐设为 OnVictory（当前 {t}）。");
            }
            else if (eff is EmergencyHealAndCleanseEquipEffect || eff is ArmorBreakPowerBoostEquipEffect || eff is ConsecutiveHitDamageEquipEffect)
            {
                if (t != EquipTriggerTiming.OnBattleStart)
                    Add(issues, ValidationSeverity.Warning, path, "TriggerTiming核对",
                        $"装备《{eq.equipName}》equipEffects[{index}] 为 {eff.GetType().Name}（被动查询型），建议设为 OnBattleStart（当前 {t}）。");
            }
        }

        // ==========================================
        // 2. SkillData 校验
        // ==========================================

        private static void ValidateSkills(List<ValidationIssue> issues)
        {
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:SkillData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sk = AssetDatabase.LoadAssetAtPath<SkillData>(path);
                if (sk == null) continue;

                string stableId = sk.GetStableId();
                if (!seenIds.Add(stableId))
                    Add(issues, ValidationSeverity.Error, path, "重复ID", $"SkillData 主键重复: {stableId}");

                ScanL1BlacklistText(issues, path, $"招式名称({stableId})", sk.skillName);
                ScanL1BlacklistText(issues, path, $"招式描述({stableId})", sk.description);

                if (sk.staminaCosts == null || sk.staminaCosts.Length < 1)
                    Add(issues, ValidationSeverity.Error, path, "字段越界", $"招式《{sk.skillName}》staminaCosts 数组为空");

                if (sk.skillType == SkillType.Attack)
                {
                    if (sk.hitTimes < 1)
                        Add(issues, ValidationSeverity.Error, path, "字段越界", $"攻击招式《{sk.skillName}》hitTimes={sk.hitTimes} 必须 >= 1");

                    if (sk.hitBarConfig.sections == null || sk.hitBarConfig.sections.Length == 0)
                    {
                        Add(issues, ValidationSeverity.Error, path, "打击条配置缺失", $"攻击招式《{sk.skillName}》未配置任何 hitBarConfig.sections");
                    }
                    else
                    {
                        foreach (var sec in sk.hitBarConfig.sections)
                        {
                            if (sec.width <= 0f || sec.axisPosition < 0f || sec.axisPosition > 100f)
                                Add(issues, ValidationSeverity.Error, path, "打击条区间越界",
                                    $"攻击招式《{sk.skillName}》区间 {sec.level} 参数非法 (axis={sec.axisPosition}, width={sec.width})");
                        }
                    }
                }

                if (sk.effects != null)
                {
                    for (int i = 0; i < sk.effects.Count; i++)
                    {
                        if (sk.effects[i] == null)
                            Add(issues, ValidationSeverity.Error, path, "空引用", $"招式《{sk.skillName}》effects[{i}] 为 null");
                    }
                }
            }
        }

        // ==========================================
        // 3. RoleData 与 L1 锁名/Boss 强校验
        // ==========================================

        private static HashSet<string> CollectAllSkillIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:SkillData"))
            {
                var sk = AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(guid));
                if (sk != null) ids.Add(sk.GetStableId());
            }
            return ids;
        }

        private static void ValidateRoles(List<ValidationIssue> issues)
        {
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var allSkillIds = CollectAllSkillIds();
            foreach (string guid in AssetDatabase.FindAssets("t:RoleData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var role = AssetDatabase.LoadAssetAtPath<RoleData>(path);
                if (role == null) continue;

                string stableId = role.GetStableId();
                if (!seenIds.Add(stableId))
                    Add(issues, ValidationSeverity.Error, path, "重复ID", $"RoleData 主键重复: {stableId}");

                ScanL1BlacklistText(issues, path, $"角色名称({stableId})", role.roleName);
                ScanL1BlacklistText(issues, path, $"角色描述({stableId})", role.roleDescription);

                // L1 锁定角色 ID 与中文名 100% 对齐校验
                if (SMDL1Registry.LockedRoleNames.TryGetValue(stableId, out string lockedName))
                {
                    if (role.roleName != lockedName)
                        Add(issues, ValidationSeverity.Error, path, "L1锁名违例",
                            $"角色 ID '{stableId}' 的锁定中文名必须为「{lockedName}」，当前为「{role.roleName}」！");
                }

                // Boss 标记强校验（覆盖全部 13 Boss + 跨关乱入「哈得三友」BS-EX01~03）
                if (SMDL1Registry.IsLockedBossId(stableId) && !role.IsAnyBoss)
                    Add(issues, ValidationSeverity.Error, path, "Boss标记缺失", $"锁定 Boss '{stableId}' 必须勾选 isBoss=true！");

                if (stableId == SMDL1Registry.BS_FINAL && !role.isFinalBoss)
                    Add(issues, ValidationSeverity.Error, path, "终局Boss标记缺失", "BS-FINAL 必须勾选 isFinalBoss=true！");

                if (SMDL1Registry.IsCrossStageGuestBossId(stableId))
                {
                    if (!role.isCrossStageGuestBoss)
                        Add(issues, ValidationSeverity.Error, path, "跨关乱入标记缺失", $"哈得三友成员 '{stableId}' 必须勾选 isCrossStageGuestBoss=true！");
                    if (role.isFinalBoss || role.hasInquiry)
                        Add(issues, ValidationSeverity.Error, path, "L1跨关乱入红线", $"哈得三友成员 '{stableId}' 与主线解耦，严禁勾选 isFinalBoss 或 hasInquiry！");
                }

                if ((stableId == SMDL1Registry.BS_02A || stableId == SMDL1Registry.BS_03A) && !role.hasInquiry)
                    Add(issues, ValidationSeverity.Warning, path, "问心标记缺失", $"{stableId} 按 L1 设定应勾选 hasInquiry=true。");

                if (stableId == SMDL1Registry.BS_01A && Mathf.Approximately(role.hitShiftAllowance.x, 0f))
                    Add(issues, ValidationSeverity.Warning, path, "BS-01A受击余量提醒",
                        "BS-01A 炉首·庞三在 STG-01 右侧仅留 7px，建议将 hitShiftAllowance.x 设为 -6 ~ -8（左移余量）。");

                int minVfxSlots = (stableId == SMDL1Registry.BS_EX01 || stableId == SMDL1Registry.BS_EX02) ? 2 : 3;
                if (role.IsAnyBoss && (role.chargeVfxSlotNames == null || role.chargeVfxSlotNames.Length < minVfxSlots))
                    Add(issues, ValidationSeverity.Warning, path, "Boss蓄力VFX槽位不足",
                        $"Boss '{stableId}' 应预留至少 {minVfxSlots} 处独立蓄力 VFX 挂点槽（如 mask_crack_vfx / chest_furnace_vfx / back_kiln_vfx）。");

                if (role.maxBasicLife <= 0 || role.maxStamina <= 0)
                    Add(issues, ValidationSeverity.Error, path, "字段越界", $"角色 {role.roleName} 基础生命或体力 <= 0");

                if (role.npcSkills != null)
                {
                    for (int i = 0; i < role.npcSkills.Count; i++)
                    {
                        var cfg = role.npcSkills[i];
                        if (cfg == null || cfg.skillSlot == null || cfg.skillSlot.skillData == null)
                            Add(issues, ValidationSeverity.Error, path, "空引用", $"角色 {role.roleName} npcSkills[{i}] 缺少 SkillData 引用");
                    }
                }

                // P1-Batch2：启用固定 Boss 脚本时校验引用的 4 招 + 必杀 ID 均存在于 SkillData 资产
                if (role.useFixedBossPattern)
                {
                    ValidatePatternSkillRef(issues, path, stableId, "bossChargeSkillId", role.bossChargeSkillId, allSkillIds);
                    ValidatePatternSkillRef(issues, path, stableId, "bossRepairSkillId", role.bossRepairSkillId, allSkillIds);
                    ValidatePatternSkillRef(issues, path, stableId, "bossPrimaryAttackSkillId", role.bossPrimaryAttackSkillId, allSkillIds);
                    ValidatePatternSkillRef(issues, path, stableId, "bossPhase2AttackSkillId", role.bossPhase2AttackSkillId, allSkillIds);
                    ValidatePatternSkillRef(issues, path, stableId, "bossUltimateSkillId", role.bossUltimateSkillId, allSkillIds);
                }
            }
        }

        private static void ValidatePatternSkillRef(List<ValidationIssue> issues, string path, string roleId, string fieldName, string skillId, HashSet<string> allSkillIds)
        {
            if (string.IsNullOrEmpty(skillId))
            {
                Add(issues, ValidationSeverity.Error, path, "Boss固定脚本字段缺失",
                    $"角色 '{roleId}' 启用了 useFixedBossPattern=true，但 {fieldName} 为空！");
                return;
            }
            if (!allSkillIds.Contains(skillId))
            {
                Add(issues, ValidationSeverity.Error, path, "Boss固定脚本引用无效",
                    $"角色 '{roleId}' 的 {fieldName}='{skillId}' 未在工程 SkillData 资产中找到！");
            }
        }

        // ==========================================
        // 4. StatusData / StageNodeMapData / DialogueSequenceData / Registry
        // ==========================================

        private static void ValidateStatuses(List<ValidationIssue> issues)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:StatusData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var st = AssetDatabase.LoadAssetAtPath<StatusData>(path);
                if (st == null) continue;

                // 16 项 L1 锁定术语核验（含 v1.19 新增「过热」）
                if (st.statusType == StatusType.HeartFireOverload && st.statusName != "心火过旺")
                    Add(issues, ValidationSeverity.Error, path, "L1专有名词违例", $"HeartFireOverload 锁定中文名必须为「心火过旺」，当前为「{st.statusName}」");
                if (st.statusType == StatusType.Overheated && st.statusName != "过热")
                    Add(issues, ValidationSeverity.Error, path, "L1专有名词违例", $"Overheated 锁定中文名必须为「过热」，当前为「{st.statusName}」");

                ScanL1BlacklistText(issues, path, $"状态名称({st.GetStableId()})", st.statusName);
                ScanL1BlacklistText(issues, path, $"状态描述({st.GetStableId()})", st.description);
            }
        }

        private static void ValidateStages(List<ValidationIssue> issues)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:StageNodeMapData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var stage = AssetDatabase.LoadAssetAtPath<StageNodeMapData>(path);
                if (stage == null) continue;

                if (SMDL1Registry.LockedStageNames.TryGetValue(stage.stageId, out string lockedName) && stage.stageName != lockedName)
                    Add(issues, ValidationSeverity.Error, path, "L1场景名违例", $"场景 '{stage.stageId}' 锁定名必须为「{lockedName}」，当前为「{stage.stageName}」");

                ScanL1BlacklistText(issues, path, $"关卡名称({stage.stageId})", stage.stageName);
                if (stage.k1SacrificeOptions != null)
                {
                    for (int i = 0; i < stage.k1SacrificeOptions.Count; i++)
                    {
                        var opt = stage.k1SacrificeOptions[i];
                        if (opt != null)
                            ScanL1BlacklistText(issues, path, $"关卡 {stage.stageId} K1选项[{i}]", opt.label);
                    }
                }

                // M6-v1.19 关卡轻雾开关核对（STG-01 开启；STG-02 告警已在 P1-Batch3 依据 sync17.1 清理）
                if (stage.stageId == SMDL1Registry.STG_01 && !stage.enableStageMist)
                    Add(issues, ValidationSeverity.Warning, path, "关卡雾带配置", "STG-01 焦煤关推荐 enableStageMist=true（暖灰轻雾 #CABAA8 托出主角）。");

                // P1-Batch3 #5-F5：拦截 2B Event 步乱入「哈得三友」配置
                if (stage.steps != null)
                {
                    for (int s = 0; s < stage.steps.Count; s++)
                    {
                        var st = stage.steps[s];
                        if (st == null) continue;
                        bool hasEvent = st.nodeTypeA == StageNodeType.Event || (st.isBranching && st.nodeTypeB == StageNodeType.Event);
                        if (!hasEvent) continue;

                        if (st.guestIntrusionChanceOverride > 0f)
                        {
                            Add(issues, ValidationSeverity.Error, path, "2B奇遇乱入违例",
                                $"关卡 {stage.stageId} 第 {st.stepIndex} 步含 Event 奇遇，严禁配置 guestIntrusionChanceOverride={st.guestIntrusionChanceOverride} > 0（哈得三友仅限 4A 悬赏节点）！");
                        }
                        if (st.eventPoolIdsB != null)
                        {
                            for (int eIdx = 0; eIdx < st.eventPoolIdsB.Count; eIdx++)
                            {
                                string eid = st.eventPoolIdsB[eIdx];
                                if (!string.IsNullOrEmpty(eid) &&
                                    (eid.StartsWith("BS-EX", StringComparison.Ordinal) || SMDL1Registry.IsCrossStageGuestBossId(eid)))
                                {
                                    Add(issues, ValidationSeverity.Error, path, "2B奇遇乱入违例",
                                        $"关卡 {stage.stageId} 第 {st.stepIndex} 步 eventPoolIdsB 含有跨关乱入 ID '{eid}'（哈得三友仅限 4A 悬赏节点）！");
                                }
                            }
                        }
                    }
                }

                if (!stage.isFinalStage)
                {
                    if (stage.bossPoolIds != null && stage.bossPoolIds.Contains(SMDL1Registry.BS_FINAL))
                        Add(issues, ValidationSeverity.Error, path, "L1终局红线违例", $"关卡 {stage.stageId} 的随机 Boss 池绝不可包含唯一终局 Boss BS-FINAL！");
                    if (stage.guestBossPoolIds != null && stage.guestBossPoolIds.Contains(SMDL1Registry.BS_FINAL))
                        Add(issues, ValidationSeverity.Error, path, "L1终局红线违例", $"关卡 {stage.stageId} 的跨关乱入池绝不可包含 BS-FINAL！");

                    if (stage.steps == null || stage.steps.Count != 6)
                        Add(issues, ValidationSeverity.Warning, path, "1A节点结构", $"关卡 {stage.stageId} 应配置 6 步节点（当前 {stage.steps?.Count ?? 0} 步）");
                    else
                    {
                        if (stage.steps[4].nodeTypeA != StageNodeType.Campfire)
                            Add(issues, ValidationSeverity.Error, path, "L2-6-1A红线", $"关卡 {stage.stageId} 第 5 步必须固定为熄炉营地 (Campfire)！");
                        if (stage.steps[5].nodeTypeA != StageNodeType.BossCombat)
                            Add(issues, ValidationSeverity.Error, path, "1A节点结构", $"关卡 {stage.stageId} 第 6 步必须为 BossCombat！");
                    }
                }
            }
        }

        private static void ValidateHubUpgrades(List<ValidationIssue> issues)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:HubUpgradeTreeData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var tree = AssetDatabase.LoadAssetAtPath<HubUpgradeTreeData>(path);
                if (tree == null || tree.upgrades == null) continue;

                foreach (var upg in tree.upgrades)
                {
                    if (upg == null) continue;
                    ScanL1BlacklistText(issues, path, $"歇炭栈升级名({upg.id})", upg.upgradeName);
                    ScanL1BlacklistText(issues, path, $"歇炭栈升级描述({upg.id})", upg.description);

                    // L1 铁律：HUB-01 歇炭栈固定仅 NPC-01 周铁头(阿炭) 与 NPC-02 姜婆；NPC-04/05/06 严禁入歇炭栈
                    if (upg.npcId != SMDL1Registry.NPC_BLACKSMITH && upg.npcId != SMDL1Registry.NPC_JIANGPO)
                        Add(issues, ValidationSeverity.Error, path, "L1据点NPC红线",
                            $"歇炭栈局外升级 '{upg.id}' 归属 npcId='{upg.npcId}' 违规！仅允许 NPC-01（周铁头/阿炭）或 NPC-02（姜婆）；NPC-04/05/06 仅限局内。");
                }
            }
        }

        private static void ValidateEncounterEvents(List<ValidationIssue> issues)
        {
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:EncounterEventData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var evt = AssetDatabase.LoadAssetAtPath<EncounterEventData>(path);
                if (evt == null) continue;

                string stableId = string.IsNullOrEmpty(evt.id) ? evt.name : evt.id;
                if (!seenIds.Add(stableId))
                    Add(issues, ValidationSeverity.Error, path, "重复ID", $"EncounterEventData 主键重复: {stableId}");

                ScanL1BlacklistText(issues, path, $"事件标题({stableId})", evt.eventTitle);
                ScanL1BlacklistText(issues, path, $"事件正文({stableId})", evt.eventDescription);

                if (evt.eventWeight < 0)
                    Add(issues, ValidationSeverity.Error, path, "字段越界", $"事件 '{stableId}' 的 eventWeight={evt.eventWeight} 不能为负数！");

                if (evt.choices != null)
                {
                    for (int i = 0; i < evt.choices.Count; i++)
                    {
                        var ch = evt.choices[i];
                        if (ch == null) continue;
                        ScanL1BlacklistText(issues, path, $"事件 {stableId} 选项[{i}]文案", ch.choiceText);
                        ScanL1BlacklistText(issues, path, $"事件 {stableId} 选项[{i}]结果", ch.resultLine);
                        if (string.IsNullOrWhiteSpace(ch.resultLine))
                        {
                            Add(issues, ValidationSeverity.Warning, path, "事件结果句缺失",
                                $"事件 '{stableId}' 选项[{i}] 的 resultLine 为空，请补齐简短结果句。");
                        }
                    }
                }
            }
        }

        private static void ValidateDialogues(List<ValidationIssue> issues)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:DialogueSequenceData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var dlg = AssetDatabase.LoadAssetAtPath<DialogueSequenceData>(path);
                if (dlg == null || dlg.lines == null) continue;

                for (int i = 0; i < dlg.lines.Count; i++)
                {
                    var line = dlg.lines[i];
                    if (line == null) continue;

                    // 校验 6 名锁定 NPC 与 25 敌/双主角说话人名称 100% 对齐
                    if (!string.IsNullOrEmpty(line.speakerId))
                    {
                        if (SMDL1Registry.LockedNpcNames.TryGetValue(line.speakerId, out string npcName) &&
                            !string.IsNullOrEmpty(line.speakerName) && line.speakerName != npcName)
                        {
                            Add(issues, ValidationSeverity.Error, path, "L1NPC锁名违例",
                                $"对话 {dlg.id} 第 {i + 1} 句 speakerId='{line.speakerId}' 锁定名必须为「{npcName}」，当前为「{line.speakerName}」！");
                        }
                        else if (SMDL1Registry.LockedRoleNames.TryGetValue(line.speakerId, out string roleName) &&
                                 !string.IsNullOrEmpty(line.speakerName) && line.speakerName != roleName)
                        {
                            Add(issues, ValidationSeverity.Error, path, "L1角色锁名违例",
                                $"对话 {dlg.id} 第 {i + 1} 句 speakerId='{line.speakerId}' 锁定名必须为「{roleName}」，当前为「{line.speakerName}」！");
                        }
                    }

                    string txt = line.text ?? "";
                    ScanL1BlacklistText(issues, path, $"对话 {dlg.id} 第{i + 1}句说话人", line.speakerName);
                    ScanL1BlacklistText(issues, path, $"对话 {dlg.id} 第{i + 1}句", txt);

                    if (txt.Length > 15)
                        Add(issues, ValidationSeverity.Warning, path, "L1对白长度提醒",
                            $"对话 {dlg.id} 第 {i + 1} 句长度为 {txt.Length} 字（超过 L1 建议上限 15 字）：\"{txt}\"");
                }

                if (dlg.choices != null)
                {
                    for (int i = 0; i < dlg.choices.Count; i++)
                    {
                        var ch = dlg.choices[i];
                        if (ch == null) continue;
                        ScanL1BlacklistText(issues, path, $"对话 {dlg.id} 选项[{i}]文案", ch.choiceText);
                        ScanL1BlacklistText(issues, path, $"对话 {dlg.id} 选项[{i}]结果", ch.resultLine);
                    }
                }
            }
        }

        private static void ScanL1BlacklistText(List<ValidationIssue> issues, string assetPath, string fieldLabel, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < L1BlacklistedKeywords.Length; i++)
            {
                string kw = L1BlacklistedKeywords[i];
                if (text.IndexOf(kw, StringComparison.Ordinal) >= 0)
                {
                    Add(issues, ValidationSeverity.Error, assetPath, "L1黑名单违例",
                        $"{fieldLabel} 命中 L1 禁止关键词「{kw}」！请立即替换违规文本：\"{text}\"");
                }
            }
        }

        private static void ValidateRegistries(List<ValidationIssue> issues)
        {
            // P1-Batch3：版权字体清理提醒（保持 Info，待 P2-A 迁完 OFL 字体后删除文件即可消去）
            string msyhPath = Path.Combine(Application.dataPath, "msyh.ttc");
            if (File.Exists(msyhPath))
            {
                Add(issues, ValidationSeverity.Info, "Assets/msyh.ttc", "字体版权清理提醒",
                    "检测到 Assets/msyh.ttc（微软雅黑商业字体），请在 P2-A 迁移完 OFL 开源像素/中文字体后移除，严禁打入正式发布包。");
            }

            foreach (string guid in AssetDatabase.FindAssets("t:SMDContentRegistry"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var reg = AssetDatabase.LoadAssetAtPath<SMDContentRegistry>(path);
                if (reg == null) continue;

                if (reg.combatMathConfig == null)
                    Add(issues, ValidationSeverity.Warning, path, "Registry缺失", "SMDContentRegistry 尚未绑定 CombatMathConfig");
                if (reg.statusDatabase == null)
                    Add(issues, ValidationSeverity.Warning, path, "Registry缺失", "SMDContentRegistry 尚未绑定 StatusDatabase");
            }
        }

        private static void Add(List<ValidationIssue> list, ValidationSeverity sev, string path, string cat, string msg)
        {
            list.Add(new ValidationIssue { severity = sev, assetPath = path, category = cat, message = msg });
        }
    }
}
#endif
