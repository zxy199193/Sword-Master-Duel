#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SMD.EditorTools
{
    /// <summary>
    /// P1-Batch3 #8-F4：制作人专属 Editor 调试测试快捷面板（整文件受 #if UNITY_EDITOR 包裹，打包正式版 100% 自动剔除）。
    /// 菜单入口：SMD/Debug Test Panel
    /// </summary>
    public class SMDDebugTestPanel : EditorWindow
    {
        private Vector2 scrollPos;
        private int selectedSkillIdx = 0;
        private int selectedEquipIdx = 0;
        private int selectedRoleIdx = 0;
        private int selectedEventIdx = 0;
        private string lastFeedback = "";

        [MenuItem("SMD/Debug Test Panel")]
        public static void OpenWindow()
        {
            var win = GetWindow<SMDDebugTestPanel>("SMD 调试面板");
            win.minSize = new Vector2(360, 560);
            win.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("《赤锈问剑》Editor 调试测试面板", EditorStyles.boldLabel);

            if (!Application.isPlaying || GameManager.Instance == null)
            {
                EditorGUILayout.HelpBox("请先点击 Unity Play 进入运行态后再使用调试按钮（避免误改 .asset 静态资产）。", MessageType.Info);
                return;
            }

            var gm = GameManager.Instance;
            var rf = gm.RunFlow;
            var reg = gm.contentRegistry;
            var profile = gm.playerProfile;
            var meta = gm.MetaSave;

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            // 1. 跳关与节点直达
            EditorGUILayout.LabelField("1. 跳关与节点直达", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("HUB-01"))
            {
                gm.EnterHubSceneUI();
                lastFeedback = "已返回 HUB-01 歇炭栈";
            }
            if (GUILayout.Button("1 普通")) JumpStep(rf, 0, true, "1 普通");
            if (GUILayout.Button("2A 普通")) JumpStep(rf, 1, true, "2A 普通");
            if (GUILayout.Button("2B 奇遇")) JumpStep(rf, 1, false, "2B 奇遇");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("3 进阶")) JumpStep(rf, 2, true, "3 进阶恶战");
            if (GUILayout.Button("4A 悬赏")) JumpStep(rf, 3, true, "4A 悬赏");
            if (GUILayout.Button("4B 行商")) JumpStep(rf, 3, false, "4B 行商");
            if (GUILayout.Button("5 营地")) JumpStep(rf, 4, true, "5 熄炉营地");
            if (GUILayout.Button("6 Boss")) JumpStep(rf, 5, true, "6 关底Boss");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);

            // 2. 战斗神装辅助
            EditorGUILayout.LabelField("2. 战斗神装辅助（仅运行态，不改资产）", EditorStyles.boldLabel);
            if (profile != null)
            {
                bool highAtkOn = profile.debugBonusStrength >= 99;
                bool nextHighAtk = EditorGUILayout.ToggleLeft("高攻测试（主角力量临时 +99）", highAtkOn);
                if (nextHighAtk != highAtkOn)
                {
                    profile.debugBonusStrength = nextHighAtk ? 99 : 0;
                    lastFeedback = nextHighAtk ? "已开启高攻测试 (+99 临时力量)" : "已关闭高攻测试";
                }
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("回满血甲"))
            {
                if (profile != null)
                {
                    int maxHp = profile.GetFinalMaxLife();
                    int maxArm = profile.GetArmorExtraLife() + gm.GetHubBonusInitArmorDurability();
                    profile.currentHp = maxHp;
                    profile.currentExtraLife = maxArm;
                }
                if (gm.battleManager != null && gm.battleManager.playerEntity != null)
                {
                    var pe = gm.battleManager.playerEntity;
                    pe.currentBasicLife = pe.GetFinalMaxLife();
                    pe.currentExtraLife = pe.GetArmorMaxDurability();
                    pe.OnHpChanged?.Invoke();
                }
                lastFeedback = "主角血量与护甲已回满";
            }
            if (GUILayout.Button("一键秒杀当前敌人"))
            {
                var bm = gm.battleManager;
                if (bm != null && bm.gameObject.activeInHierarchy && bm.enemyEntity != null)
                {
                    var ee = bm.enemyEntity;
                    ee.currentExtraLife = 0;
                    ee.TakeDamage(99999, ignoreShield: true, ignoreClone: true);
                    if (ee.currentBasicLife <= 0)
                        bm.ChangeState(new BattleEndState(bm));
                    lastFeedback = "已秒杀当前敌人并触发胜场结算";
                }
                else
                {
                    lastFeedback = "当前未处于战斗场景";
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);

            // 3. 发资源与招式/装备
            EditorGUILayout.LabelField("3. 发资源与招式 / 装备", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+100 黑炭"))
            {
                if (profile != null) profile.totalGold += 100;
                if (meta != null) meta.metaBlackCoal += 100;
                gm.NotifyRunCurrencyOrProgressChanged();
                lastFeedback = "已发放 +100 黑炭（局内/局外）";
            }
            if (GUILayout.Button("+5 净水"))
            {
                if (profile != null) profile.cleanWater += 5;
                if (meta != null) meta.metaCleanWater += 5;
                gm.NotifyRunCurrencyOrProgressChanged();
                lastFeedback = "已发放 +5 净水（局内/局外）";
            }
            EditorGUILayout.EndHorizontal();

            if (reg != null && rf != null && profile != null)
            {
                if (reg.skills != null && reg.skills.Count > 0)
                {
                    var skillLabels = BuildSkillLabels(reg.skills);
                    selectedSkillIdx = Mathf.Clamp(selectedSkillIdx, 0, skillLabels.Length - 1);
                    EditorGUILayout.BeginHorizontal();
                    selectedSkillIdx = EditorGUILayout.Popup("招式", selectedSkillIdx, skillLabels);
                    if (GUILayout.Button("发放", GUILayout.Width(58)))
                    {
                        var sk = reg.skills[selectedSkillIdx];
                        lastFeedback = rf.AcquireAndAutoEquipSkill(profile, sk);
                        gm.NotifyRunCurrencyOrProgressChanged();
                    }
                    EditorGUILayout.EndHorizontal();
                }

                if (reg.equipments != null && reg.equipments.Count > 0)
                {
                    var eqLabels = BuildEquipLabels(reg.equipments);
                    selectedEquipIdx = Mathf.Clamp(selectedEquipIdx, 0, eqLabels.Length - 1);
                    EditorGUILayout.BeginHorizontal();
                    selectedEquipIdx = EditorGUILayout.Popup("装备", selectedEquipIdx, eqLabels);
                    if (GUILayout.Button("发放", GUILayout.Width(58)))
                    {
                        var eq = reg.equipments[selectedEquipIdx];
                        lastFeedback = rf.AcquireAndAutoEquipEquipment(profile, eq, allowReplaceOccupied: true);
                        gm.NotifyRunCurrencyOrProgressChanged();
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.Space(8);

            // 4. K1 / S1 与角色状态
            EditorGUILayout.LabelField("4. K1 / S1 与角色状态切换", EditorStyles.boldLabel);
            if (meta != null && rf != null)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(meta.selectedGenderFemale ? "切回男主 (MC-01M)" : "切至女主 (MC-01F)"))
                {
                    meta.selectedGenderFemale = !meta.selectedGenderFemale;
                    SaveSystem.SaveMeta(meta);
                    if (gm.hubUIManager != null && gm.hubUIManager.gameObject.activeInHierarchy) gm.hubUIManager.RefreshAll();
                    lastFeedback = meta.selectedGenderFemale ? "已切为女主 MC-01F_v2" : "已切为男主 MC-01M_v2";
                }
                if (GUILayout.Button(meta.hasNormalCleared ? "取消首通标记" : "置为已首通"))
                {
                    meta.hasNormalCleared = !meta.hasNormalCleared;
                    SaveSystem.SaveMeta(meta);
                    if (gm.hubUIManager != null && gm.hubUIManager.gameObject.activeInHierarchy) gm.hubUIManager.RefreshAll();
                    lastFeedback = $"hasNormalCleared = {meta.hasNormalCleared}";
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("点亮全部 3 余烬种"))
                {
                    if (gm.RunSave == null) gm.RunSave = new RunSaveData { hasActiveRun = true };
                    gm.RunSave.emberSeedsLit = new bool[3] { true, true, true };
                    gm.NotifyRunCurrencyOrProgressChanged();
                    lastFeedback = "已点亮 3 枚余烬种";
                }
                if (GUILayout.Button("清空余烬种"))
                {
                    if (gm.RunSave != null) gm.RunSave.emberSeedsLit = new bool[3] { false, false, false };
                    gm.NotifyRunCurrencyOrProgressChanged();
                    lastFeedback = "已清空 3 枚余烬种";
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("周铁头在栈")) { rf.DebugSetBlacksmithMode("Present"); lastFeedback = "铁匠已置为周铁头在栈"; }
                if (GUILayout.Button("阿炭代班")) { rf.DebugSetBlacksmithMode("Away"); lastFeedback = "铁匠已置为阿炭代班"; }
                if (GUILayout.Button("S1 永久离去")) { rf.DebugSetBlacksmithMode("Departed"); lastFeedback = "已触发 S1 周铁头永久离去"; }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(8);

            // 5. 指定敌人 / 奇遇直达
            EditorGUILayout.LabelField("5. 指定敌人 / 奇遇直达", EditorStyles.boldLabel);
            if (reg != null && rf != null)
            {
                if (reg.roles != null && reg.roles.Count > 0)
                {
                    var roleLabels = BuildRoleLabels(reg.roles);
                    selectedRoleIdx = Mathf.Clamp(selectedRoleIdx, 0, roleLabels.Length - 1);
                    EditorGUILayout.BeginHorizontal();
                    selectedRoleIdx = EditorGUILayout.Popup("敌人", selectedRoleIdx, roleLabels);
                    if (GUILayout.Button("开战", GUILayout.Width(58)))
                    {
                        var role = reg.roles[selectedRoleIdx];
                        gm.LaunchSingleBattleV2(role, inquiryWeakened: false, stageOrder: 1, enableStageMist: true, isEliteCombat: false);
                        lastFeedback = $"已开战：{role.GetStableId()} {role.roleName}";
                    }
                    EditorGUILayout.EndHorizontal();
                }

                if (reg.events != null && reg.events.Count > 0)
                {
                    var evtLabels = BuildEventLabels(reg.events);
                    selectedEventIdx = Mathf.Clamp(selectedEventIdx, 0, evtLabels.Length - 1);
                    EditorGUILayout.BeginHorizontal();
                    selectedEventIdx = EditorGUILayout.Popup("奇遇", selectedEventIdx, evtLabels);
                    if (GUILayout.Button("触发", GUILayout.Width(58)))
                    {
                        var evt = reg.events[selectedEventIdx];
                        rf.DebugTriggerEncounterEvent(evt);
                        lastFeedback = $"已触发奇遇：{evt.id} {evt.eventTitle}";
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.Space(8);

            // 6. 存档重置（带二次确认）
            EditorGUILayout.LabelField("6. 存档重置（二次确认保护）", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("仅清 RunSave"))
            {
                if (EditorUtility.DisplayDialog("确认清空单局存档", "将删除当前 RunSave（保留 MetaSave 永久进度），确定继续？", "确认清空", "取消"))
                {
                    SaveSystem.ClearRunSave();
                    gm.RunSave = new RunSaveData();
                    gm.EnterHubSceneUI();
                    lastFeedback = "已清空 RunSave 并返回歇炭栈";
                }
            }
            if (GUILayout.Button("清空 Meta + Run"))
            {
                if (EditorUtility.DisplayDialog("确认清空全部存档", "将彻底删除 MetaSave 与 RunSave 全部本地进度，此操作不可撤销！确定继续？", "彻底清空", "取消"))
                {
                    SaveSystem.ClearAllSaves();
                    gm.MetaSave = new MetaSaveData();
                    gm.RunSave = new RunSaveData();
                    gm.EnterHubSceneUI();
                    lastFeedback = "已清空全部本地存档并返回歇炭栈";
                }
            }
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(lastFeedback))
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(lastFeedback, MessageType.None);
            }

            EditorGUILayout.EndScrollView();
        }

        private void JumpStep(RunFlowManager rf, int stepIdx, bool branchA, string label)
        {
            if (rf == null) return;
            rf.DebugJumpToStageStep(stepIdx, branchA);
            lastFeedback = $"已直达 {label}";
        }

        private static string[] BuildSkillLabels(List<SkillData> list)
        {
            var arr = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i] != null ? $"{list[i].GetStableId()} {list[i].skillName}" : "(null)";
            return arr;
        }

        private static string[] BuildEquipLabels(List<EquipmentData> list)
        {
            var arr = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i] != null ? $"{list[i].GetStableId()} {list[i].equipName}" : "(null)";
            return arr;
        }

        private static string[] BuildRoleLabels(List<RoleData> list)
        {
            var arr = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i] != null ? $"{list[i].GetStableId()} {list[i].roleName}" : "(null)";
            return arr;
        }

        private static string[] BuildEventLabels(List<EncounterEventData> list)
        {
            var arr = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i] != null ? $"{list[i].id} {list[i].eventTitle}" : "(null)";
            return arr;
        }
    }
}
#endif
