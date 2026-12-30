#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace SMD.EditorTools
{
    /// <summary>
    /// M1 竖屏联调一键装配工具（对应 P0-4 需求与 UI_Contract_M1.md）：
    /// 在 Unity 2022.3.62f1c1 首次打开工程后，点击菜单 SMD/Finalize M1 Scene Wiring 一键完成：
    /// 1) 给 STG01_VerticalSlice.unity 的 Main Camera 挂载并校准 Built-in PixelPerfectCamera (PPU=16, 270x480)；
    /// 2) 幂等挂载并精准绑定全部 9 个 Assets/Prefab/SMD_V2/ Prefab 与 STG01_VerticalSlice.unity 中的 10 个 SMD/UI 脚本
    ///    及 BattleManager / GameManager / HitBarManager / RoleInfoUI 引用（含 BossVfxController.pixelToLocalUnitScale=0.0625f、
    ///    BattleManager.stageMistOverlayRoot=STG01_MistBand_Toggle）；
    /// 3) 自动校准 ProjectSettings（全部 Quality 档 antiAliasing=0、anisotropicTextures=Disabled、默认竖屏 1080x1920）；
    /// 4) 自动保存全部修改的 Prefab / Scene / Asset 并在 Console 输出详细绑定报告，支持重复点击幂等执行。
    /// </summary>
    public static class SMDM1SceneWiringFinalizer
    {
        private const string VerticalSliceScenePath = "Assets/Scenes/STG01_VerticalSlice.unity";

        private const string PrefabBattleStage     = "Assets/Prefab/SMD_V2/Stage/STG-01_BattleStage.prefab";
        private const string PrefabBattleHud       = "Assets/Prefab/SMD_V2/UI/UI_BattleHUD_V2.prefab";
        private const string PrefabEnemyIntent     = "Assets/Prefab/SMD_V2/UI/UI_EnemyIntent_V2.prefab";
        private const string PrefabFlatActionBar   = "Assets/Prefab/SMD_V2/UI/UI_FlatActionBar_V2.prefab";
        private const string PrefabHub             = "Assets/Prefab/SMD_V2/UI/UI_Hub_XieTanZhan.prefab";
        private const string PrefabHubUpgradeItem  = "Assets/Prefab/SMD_V2/UI/UI_HubUpgradeItem.prefab";
        private const string PrefabStageRoute      = "Assets/Prefab/SMD_V2/UI/UI_StageRoute_6Step.prefab";
        private const string PrefabCampfire        = "Assets/Prefab/SMD_V2/UI/UI_Campfire_Xilu.prefab";
        private const string PrefabInquiryDialogue = "Assets/Prefab/SMD_V2/UI/UI_InquiryDialogue_V2.prefab";

        private const string LegacyHitSectionPrefab     = "Assets/Prefab/Battle/ui_battle_hit_section.prefab";
        private const string LegacyStaminaPointPrefab   = "Assets/Prefab/Battle/ui_battle_stamina_point.prefab";
        private const string LegacyStatusIconPrefab     = "Assets/Prefab/Battle/ui_battle_status.prefab";
        private const string LegacyHitEffectPrefab      = "Assets/Prefab/Effect/Hit 1.prefab";
        private const string LegacyActionInfoPrefab     = "Assets/Prefab/Battle/ui_battle_info.prefab";
        private const string LegacyNormalDamagePrefab   = "Assets/Prefab/Battle/ui_battle_dmg_normal.prefab";
        private const string LegacyCritDamagePrefab     = "Assets/Prefab/Battle/ui_battle_dmg_critical.prefab";
        private const string LegacyInfoPopupPrefab      = "Assets/Prefab/Battle/ui_battle_info_simple.prefab";

        private const string M1CombatMathConfigPath   = "Assets/Data/M1/Config/CombatMathConfig.asset";
        private const string M1ContentRegistryPath    = "Assets/Data/M1/Config/SMDContentRegistry.asset";
        private const string M1StatusDatabasePath     = "Assets/Data/M1/Status/StatusDatabase_M1.asset";

        private const string SpriteMaleIdle         = "Assets/Resource/PixelV2/Protagonists/MC-01M_v2_px47x76.png";
        private const string SpriteFemaleIdle       = "Assets/Resource/PixelV2/Protagonists/MC-01F_v2_px66x76.png";
        private const string SpriteEn01A            = "Assets/Resource/PixelV2/Enemies/STG-01/EN-01A_px76x76.png";
        private const string SpriteEn01B            = "Assets/Resource/PixelV2/Enemies/STG-01/EN-01B_px73x76.png";
        private const string SpriteEn01C            = "Assets/Resource/PixelV2/Enemies/STG-01/EN-01C_px65x77.png";
        private const string SpriteEn01D            = "Assets/Resource/PixelV2/Enemies/STG-01/EN-01D_px73x69.png";
        private const string SpriteBs01A            = "Assets/Resource/PixelV2/Bosses/BS-01A_px103x140.png";
        private const string SpriteEmberLit         = "Assets/Resource/PixelV2/UI/UI_EmberSeed_Lit_16x16.png";
        private const string SpriteEmberEmpty       = "Assets/Resource/PixelV2/UI/UI_EmberSeed_Empty_16x16.png";

        private const string IntentSpriteAttack     = "Assets/Resource/PixelV2/UI/UI_Intent_Attack_16x16.png";
        private const string IntentSpriteHeavy      = "Assets/Resource/PixelV2/UI/UI_Intent_HeavyAttack_16x16.png";
        private const string IntentSpriteBossUlt    = "Assets/Resource/PixelV2/UI/UI_Intent_BossUltimate_16x16.png";
        private const string IntentSpriteDefend     = "Assets/Resource/PixelV2/UI/UI_Intent_Defend_16x16.png";
        private const string IntentSpriteBuff       = "Assets/Resource/PixelV2/UI/UI_Intent_Buff_16x16.png";
        private const string IntentSpriteDebuff     = "Assets/Resource/PixelV2/UI/UI_Intent_Debuff_16x16.png";
        private const string IntentSpriteCharge     = "Assets/Resource/PixelV2/UI/UI_Intent_Charge_16x16.png";
        private const string IntentSpriteRepair     = "Assets/Resource/PixelV2/UI/UI_Intent_RepairArmor_16x16.png";

        private const float TargetPixelToLocalUnitScale = 0.0625f; // PPU = 16 -> 1/16 world units per pixel

        private sealed class WiringReport
        {
            public int boundFields;
            public int componentsAdded;
            public int prefabsSaved;
            public int scenesSaved;
            public int qualityTiersFixed;
            public readonly List<string> sectionLogs = new List<string>();
            public readonly List<string> warnings = new List<string>();

            public void LogSection(string msg) => sectionLogs.Add(msg);
            public void Warn(string msg) => warnings.Add(msg);
        }

        [MenuItem("SMD/Finalize M1 Scene Wiring")]
        public static void FinalizeM1SceneWiringMenu()
        {
            var report = new WiringReport();

            // 1. 校准 ProjectSettings（Quality 全档零抗锯齿/禁各向异性 + 默认竖屏 1080x1920）
            ConfigureProjectSettings(report);

            // 1.5 M-04: 若 M1 RoleData 已导表存在且 roleModel 为空，按 ID 自动匹配 PixelV2 对应静帧（EN-01B-ELITE 复用 EN-01B）
            AutoBindM1RoleSprites(report);

            // 2. 幂等挂载并绑定全部 9 个 Assets/Prefab/SMD_V2/ Prefab
            WirePrefabAsset(PrefabBattleStage, root => WireBattleStageHierarchy(root, report), report);
            WirePrefabAsset(PrefabBattleHud, root => WireBattleHudHierarchy(root, null, null, report), report);
            WirePrefabAsset(PrefabEnemyIntent, root => WireEnemyIntentHierarchy(root, report), report);
            WirePrefabAsset(PrefabFlatActionBar, root => WireFlatActionBarHierarchy(root, null, report), report);
            WirePrefabAsset(PrefabHub, root => WireHubHierarchy(root, report), report);
            WirePrefabAsset(PrefabHubUpgradeItem, root => VerifyHubUpgradeItemHierarchy(root, report), report);
            WirePrefabAsset(PrefabStageRoute, root => WireStageRouteHierarchy(root, report), report);
            WirePrefabAsset(PrefabCampfire, root => WireCampfireHierarchy(root, report), report);
            WirePrefabAsset(PrefabInquiryDialogue, root => WireInquiryDialogueHierarchy(root, report), report);

            // 3. 打开并绑定 STG01_VerticalSlice.unity（含 Main Camera PixelPerfectCamera + 场景 UI/Stage/Manager 全绑定）
            WireVerticalSliceScene(report);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            PrintReport(report);
        }

        // ==========================================
        // 1. ProjectSettings 自动校准
        // ==========================================

        private static void ConfigureProjectSettings(WiringReport report)
        {
            // (a) QualitySettings 全档位：antiAliasing = 0, anisotropicTextures = Disabled (0)
            UnityEngine.Object[] qualityAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qualityAssets != null && qualityAssets.Length > 0 && qualityAssets[0] != null)
            {
                var so = new SerializedObject(qualityAssets[0]);
                SerializedProperty tiersProp = so.FindProperty("m_QualitySettings");
                if (tiersProp != null && tiersProp.isArray)
                {
                    for (int i = 0; i < tiersProp.arraySize; i++)
                    {
                        SerializedProperty tier = tiersProp.GetArrayElementAtIndex(i);
                        SerializedProperty aaProp = tier.FindPropertyRelative("antiAliasing");
                        SerializedProperty anisoProp = tier.FindPropertyRelative("anisotropicTextures");
                        if (aaProp != null) aaProp.intValue = 0;
                        if (anisoProp != null) anisoProp.intValue = 0;
                        report.qualityTiersFixed++;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(qualityAssets[0]);
                }
            }
            else
            {
                report.Warn("未能通过 AssetDatabase 读取 ProjectSettings/QualitySettings.asset，已回退设置当前活跃档。");
            }

            QualitySettings.antiAliasing = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;

            // (b) PlayerSettings 默认竖屏分辨率 1080x1920（4x of 270x480）
            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            report.LogSection($"[ProjectSettings] 已校准 {report.qualityTiersFixed} 个 Quality 档位 (antiAliasing=0, anisotropicTextures=Disabled) 及 PlayerSettings 默认竖屏 1080×1920。");
        }

        // ==========================================
        // 2. Prefab 幂等装配辅助入口
        // ==========================================

        private static void WirePrefabAsset(string assetPath, Action<GameObject> wireAction, WiringReport report)
        {
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(assetPath)))
            {
                report.Warn($"未找到预制体，跳过：{assetPath}");
                return;
            }

            GameObject root = null;
            try
            {
                root = PrefabUtility.LoadPrefabContents(assetPath);
                if (root == null)
                {
                    report.Warn($"加载预制体失败：{assetPath}");
                    return;
                }

                wireAction(root);
                PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                report.prefabsSaved++;
                report.LogSection($"[Prefab 已装配并保存] {assetPath}");
            }
            catch (Exception ex)
            {
                report.Warn($"装配预制体 {assetPath} 时出现异常：{ex.Message}");
            }
            finally
            {
                if (root != null) PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ==========================================
        // 3. 场景 STG01_VerticalSlice.unity 装配
        // ==========================================

        private static void WireVerticalSliceScene(WiringReport report)
        {
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(VerticalSliceScenePath)))
            {
                report.Warn($"未找到场景文件：{VerticalSliceScenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(VerticalSliceScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                report.Warn($"打开场景失败：{VerticalSliceScenePath}");
                return;
            }

            // 3.1 Main Camera -> Built-in PixelPerfectCamera (assetsPPU=16, 270x480)
            GameObject camGo = FindRootObject(scene, "Main Camera");
            if (camGo != null)
            {
                ConfigureMainCameraPixelPerfect(camGo, report);
            }
            else
            {
                report.Warn("场景中未找到 Main Camera 节点，无法挂载 PixelPerfectCamera。");
            }

            // 3.2 STG-01_BattleStage（场景实例）
            GameObject stageRoot = FindRootObject(scene, "STG-01_BattleStage");
            ArmDiffVisualController armDiffCtrl = null;
            BossVfxController bossVfxCtrl = null;
            BattleEntity playerEntity = null;
            BattleEntity enemyEntity = null;
            GameObject stageMistToggle = null;

            if (stageRoot != null)
            {
                WireBattleStageHierarchy(stageRoot, report);
                Transform pHang = FindChild(stageRoot.transform, "Player HangPoint", report);
                Transform eHang = FindChild(stageRoot.transform, "Enemy HangPoint", report);
                if (pHang != null)
                {
                    playerEntity = pHang.GetComponent<BattleEntity>();
                    armDiffCtrl = pHang.GetComponent<ArmDiffVisualController>();
                }
                if (eHang != null)
                {
                    enemyEntity = eHang.GetComponent<BattleEntity>();
                    Transform bsRoot = FindChild(eHang, "BS01A_Placeholder_Root", report);
                    if (bsRoot != null) bossVfxCtrl = bsRoot.GetComponent<BossVfxController>();
                }
                Transform mistT = FindChild(stageRoot.transform, "Readability_Layer/STG01_MistBand_Toggle", report);
                if (mistT != null) stageMistToggle = mistT.gameObject;
            }
            else
            {
                report.Warn("场景中未找到 STG-01_BattleStage 根节点。");
            }

            // 3.3 Canvas_1080x1920 下全部 7 个核心 UI 控制器
            GameObject canvasRoot = FindRootObject(scene, "Canvas_1080x1920");
            BattleHUDV2 battleHud = null;
            EnemyIntentUI enemyIntent = null;
            FlatActionBarUI flatActionBar = null;
            HitBarManager hitBarMgr = null;
            HubUIManager hubUi = null;
            StageRouteUIManager stageRouteUi = null;
            CampfireUIManager campfireUi = null;
            InquiryDialogueUI inquiryUi = null;
            Transform popupAnchorsRoot = null;

            if (canvasRoot != null)
            {
                Transform canvasT = canvasRoot.transform;
                Transform battleUiRoot = FindChild(canvasT, "BattleUI_Root", report);

                Transform staminaStripInScene = battleUiRoot != null
                    ? FindChildOptional(battleUiRoot, "UI_FlatActionBar_V2/StaminaCliffStrip")
                    : null;
                Transform staminaContainerInScene = staminaStripInScene != null
                    ? FindChildOptional(staminaStripInScene, "StaminaIconContainer")
                    : null;

                if (battleUiRoot != null)
                {
                    popupAnchorsRoot = FindChild(battleUiRoot, "BattlePopupAnchors", report);

                    Transform hudT = FindChild(battleUiRoot, "UI_BattleHUD_V2", report);
                    if (hudT != null) battleHud = WireBattleHudHierarchy(hudT.gameObject, staminaContainerInScene, staminaStripInScene, report);

                    Transform intentT = FindChild(battleUiRoot, "UI_EnemyIntent_V2", report);
                    if (intentT != null) enemyIntent = WireEnemyIntentHierarchy(intentT.gameObject, report);

                    Transform barT = FindChild(battleUiRoot, "UI_FlatActionBar_V2", report);
                    if (barT != null)
                    {
                        RoleInfoUI playerInfoRef = battleHud != null ? battleHud.playerInfoUI : null;
                        flatActionBar = WireFlatActionBarHierarchy(barT.gameObject, playerInfoRef, report);
                        Transform hitBarT = FindChild(barT, "HitBar_V2", report);
                        if (hitBarT != null) hitBarMgr = hitBarT.GetComponent<HitBarManager>();
                    }
                }

                Transform hubT = FindChild(canvasT, "UI_Hub_XieTanZhan", report);
                if (hubT != null) hubUi = WireHubHierarchy(hubT.gameObject, report);

                Transform routeT = FindChild(canvasT, "UI_StageRoute_6Step", report);
                if (routeT != null) stageRouteUi = WireStageRouteHierarchy(routeT.gameObject, report);

                Transform campT = FindChild(canvasT, "UI_Campfire_Xilu", report);
                if (campT != null) campfireUi = WireCampfireHierarchy(campT.gameObject, report);

                Transform dlgT = FindChild(canvasT, "UI_InquiryDialogue_V2", report);
                if (dlgT != null) inquiryUi = WireInquiryDialogueHierarchy(dlgT.gameObject, report);

                // P2-A 可选新面板：若 T3 已落盘挂载则自动确保组件存在并引用
                Transform tooltipT = FindChildOptional(canvasT, "UI_DetailTooltipPanel");
                if (tooltipT != null) EnsureComponent<SMDDetailTooltipPanel>(tooltipT.gameObject, report);
            }
            else
            {
                report.Warn("场景中未找到 Canvas_1080x1920 根节点。");
            }

            CharacterLoadoutPanelUI loadoutUi = null;
            LootRevealCardUI lootRevealUi = null;
            if (canvasRoot != null)
            {
                Transform loadoutT = FindChildOptional(canvasRoot.transform, "UI_CharacterLoadoutPanel");
                if (loadoutT != null)
                {
                    loadoutUi = EnsureComponent<CharacterLoadoutPanelUI>(loadoutT.gameObject, report);
                    EditorUtility.SetDirty(loadoutUi);
                }

                Transform lootT = FindChildOptional(canvasRoot.transform, "UI_LootRevealCard");
                if (lootT != null)
                {
                    lootRevealUi = EnsureComponent<LootRevealCardUI>(lootT.gameObject, report);
                    EditorUtility.SetDirty(lootRevealUi);
                }
            }

            // 3.4 BattleManager 引用全绑定
            GameObject bmGo = FindRootObject(scene, "BattleManager");
            BattleManager bm = bmGo != null ? bmGo.GetComponent<BattleManager>() : null;
            if (bm != null)
            {
                bm.useFusionModeV2 = true;
                Bind(ref bm.hitBarManager, hitBarMgr, report);
                Bind(ref bm.playerEntity, playerEntity, report);
                Bind(ref bm.enemyEntity, enemyEntity, report);
                Bind(ref bm.battleHUDV2, battleHud, report);
                Bind(ref bm.enemyIntentUI, enemyIntent, report);
                Bind(ref bm.flatActionBarUI, flatActionBar, report);
                Bind(ref bm.playerVisualController, armDiffCtrl, report);
                Bind(ref bm.bossVfxController, bossVfxCtrl, report);
                Bind(ref bm.stageMistOverlayRoot, stageMistToggle, report);

                if (battleHud != null)
                {
                    Bind(ref bm.playerInfoUI, battleHud.playerInfoUI, report);
                    Bind(ref bm.enemyInfoUI, battleHud.enemyInfoUI, report);
                }

                if (popupAnchorsRoot != null)
                {
                    Bind(ref bm.playerGeneralAnchor, FindChild(popupAnchorsRoot, "PlayerGeneralAnchor", report), report);
                    Bind(ref bm.enemyGeneralAnchor, FindChild(popupAnchorsRoot, "EnemyGeneralAnchor", report), report);
                    Bind(ref bm.playerDamageAnchor, FindChild(popupAnchorsRoot, "PlayerDamageAnchor", report), report);
                    Bind(ref bm.enemyDamageAnchor, FindChild(popupAnchorsRoot, "EnemyDamageAnchor", report), report);
                    Bind(ref bm.playerRecoverAnchor, FindChild(popupAnchorsRoot, "PlayerRecoverAnchor", report), report);
                    Bind(ref bm.enemyRecoverAnchor, FindChild(popupAnchorsRoot, "EnemyRecoverAnchor", report), report);
                    Bind(ref bm.playerActionInfoAnchor, FindChild(popupAnchorsRoot, "PlayerActionInfoAnchor", report), report);
                    Bind(ref bm.enemyActionInfoAnchor, FindChild(popupAnchorsRoot, "EnemyActionInfoAnchor", report), report);
                }

                StatusDatabase statusDb = FindPreferredStatusDatabase(out bool isM1StatusDb);
                if (isM1StatusDb) Bind(ref bm.statusDatabase, statusDb, report); // B-04: 强制覆写场景中旧 StatusDatabase GUID
                else
                {
                    BindIfNull(ref bm.statusDatabase, statusDb, report);
                    report.Warn("未找到 Assets/Data/M1/Status/StatusDatabase_M1.asset（请先运行 SMD/Import Tables (M1)，再重新点击本装配菜单即可强制替换为 M1 状态库）。");
                }
                BindIfNull(ref bm.hitEffectPrefab, LoadAsset<GameObject>(LegacyHitEffectPrefab), report);
                // #1 修复：飘字预制体改为强制 Bind，覆写场景中反绑的旧引用（ui_battle_info=ActionInfoPopup，ui_battle_info_simple=DamagePopup）
                Bind(ref bm.actionInfoPrefab, LoadAsset<GameObject>(LegacyActionInfoPrefab), report);
                Bind(ref bm.normalDamagePrefab, LoadAsset<GameObject>(LegacyNormalDamagePrefab), report);
                Bind(ref bm.critDamagePrefab, LoadAsset<GameObject>(LegacyCritDamagePrefab), report);
                Bind(ref bm.infoPopupPrefab, LoadAsset<GameObject>(LegacyInfoPopupPrefab), report);

                EditorUtility.SetDirty(bm);
                report.LogSection("[Scene/BattleManager] 已绑定 V2 战斗系统引用、8 个飘字挂点与 STG01_MistBand_Toggle。");
            }
            else
            {
                report.Warn("场景中未找到 BattleManager 节点或组件。");
            }

            // 3.5 GameManager 引用全绑定
            GameObject gmGo = FindRootObject(scene, "GameManager");
            GameManager gm = gmGo != null ? gmGo.GetComponent<GameManager>() : null;
            if (gm != null)
            {
                gm.useRunNodeModeV2 = true;
                Bind(ref gm.battleManager, bm, report);
                Bind(ref gm.hubUIManager, hubUi, report);
                Bind(ref gm.stageRouteUIManager, stageRouteUi, report);
                Bind(ref gm.campfireUIManager, campfireUi, report);
                Bind(ref gm.inquiryDialogueUI, inquiryUi, report);
                if (loadoutUi != null) Bind(ref gm.characterLoadoutPanelUI, loadoutUi, report);
                if (lootRevealUi != null) Bind(ref gm.lootRevealCardUI, lootRevealUi, report);
                if (stageRoot != null)
                {
                    Transform npcLayerT = FindChildOptional(stageRoot.transform, "InRun_NPC_StageLayer");
                    if (npcLayerT != null) Bind(ref gm.inRunNpcStageLayer, npcLayerT, report);
                }

                // B-04: 精准查找 Assets/Data/M1/Config/ 下的 CombatMathConfig 与 SMDContentRegistry
                CombatMathConfig mathCfg = FindFirstAsset<CombatMathConfig>(M1CombatMathConfigPath);
                SMDContentRegistry registry = FindFirstAsset<SMDContentRegistry>(M1ContentRegistryPath);
                if (mathCfg != null) Bind(ref gm.combatMathConfig, mathCfg, report);
                else report.Warn($"未找到 {M1CombatMathConfigPath}（请先运行菜单 SMD/Import Tables (M1)，再重新点击本装配菜单即可自动绑定）。");

                if (registry != null)
                {
                    Bind(ref gm.contentRegistry, registry, report);
                    // B-01: 同步为 GameManager.playerProfile 预绑初始主角/武器/护甲与基础 4 招兜底
                    PrebindDefaultPlayerProfile(gm, registry, report);
                }
                else
                {
                    report.Warn($"未找到 {M1ContentRegistryPath}（请先运行菜单 SMD/Import Tables (M1)，再重新点击本装配菜单即可自动绑定）。");
                }

                EditorUtility.SetDirty(gm);
                report.LogSection("[Scene/GameManager] 已绑定 V2 流程 UI 控制器与 BattleManager/数据注册表。");
            }
            else
            {
                report.Warn("场景中未找到 GameManager 节点或组件。");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (EditorSceneManager.SaveScene(scene))
            {
                report.scenesSaved++;
                report.LogSection($"[Scene 已保存] {VerticalSliceScenePath}");
            }
            else
            {
                report.Warn($"场景保存失败：{VerticalSliceScenePath}");
            }
        }

        private static void ConfigureMainCameraPixelPerfect(GameObject camGo, WiringReport report)
        {
            Camera cam = camGo.GetComponent<Camera>();
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = (480f / 2f) / 16f; // 15f
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.allowDynamicResolution = false;
                EditorUtility.SetDirty(cam);
            }

            PixelPerfectCamera ppc = EnsureComponent<PixelPerfectCamera>(camGo, report);
            ppc.assetsPPU = 16;
            ppc.refResolutionX = 270;
            ppc.refResolutionY = 480;
            ppc.upscaleRT = false;
            ppc.pixelSnapping = true;
            ppc.cropFrameX = true;
            ppc.cropFrameY = true;
            ppc.stretchFill = false;
            EditorUtility.SetDirty(ppc);

            report.boundFields += 8;
            report.LogSection("[Main Camera] Built-in PixelPerfectCamera 已校准：assetsPPU=16, refResolution=270×480, pixelSnapping=true, cropFrameX/Y=true, orthoSize=15。");
        }

        // ==========================================
        // 4. 各模块共享绑定逻辑（Prefab 与 Scene 复用，严格幂等）
        // ==========================================

        private static void WireBattleStageHierarchy(GameObject stageRoot, WiringReport report)
        {
            Transform rootT = stageRoot.transform;

            // (1) Player HangPoint -> ArmDiffVisualController + BattleEntity
            Transform playerHang = FindChild(rootT, "Player HangPoint", report);
            if (playerHang != null)
            {
                BattleEntity playerEntity = playerHang.GetComponent<BattleEntity>();
                if (playerEntity != null)
                {
                    playerEntity.isPlayer = true;
                    Animator pAnim = playerHang.GetComponentInChildren<Animator>(true);
                    if (pAnim != null) Bind(ref playerEntity.animator, pAnim, report);
                    EditorUtility.SetDirty(playerEntity);
                }

                ArmDiffVisualController armCtrl = EnsureComponent<ArmDiffVisualController>(playerHang.gameObject, report);
                Bind(ref armCtrl.bodySpriteRenderer, FindComponent<SpriteRenderer>(playerHang, "Role", report), report);
                Bind(ref armCtrl.maleIdleSprite, LoadAsset<Sprite>(SpriteMaleIdle), report);
                Bind(ref armCtrl.femaleIdleSprite, LoadAsset<Sprite>(SpriteFemaleIdle), report);
                Bind(ref armCtrl.armDiffRenderer, FindComponent<SpriteRenderer>(playerHang, "ArmDiff_Mount_Male", report), report);
                Bind(ref armCtrl.femaleArmDiffRenderer, FindComponent<SpriteRenderer>(playerHang, "ArmDiff_Mount_Female", report), report);
                Bind(ref armCtrl.steamVentNozzleAnchor, FindChild(playerHang, "ArmDiff_Mount_Male/SteamVent_Nozzle_Male", report), report);
                Bind(ref armCtrl.femaleSteamVentNozzleAnchor, FindChild(playerHang, "ArmDiff_Mount_Female/SteamVent_Nozzle_Female", report), report);
                Bind(ref armCtrl.heartFireOverloadVfx, FindGameObject(playerHang, "VFX_Player_Root/VFX_HeartFireOverload", report), report);
                Bind(ref armCtrl.steamOverheatVfx, FindGameObject(playerHang, "VFX_Player_Root/VFX_SteamOverheat", report), report);
                Bind(ref armCtrl.blazeSteamAuraVfx, FindGameObject(playerHang, "VFX_Player_Root/VFX_BlazeSteamAura", report), report);
                Bind(ref armCtrl.slashVfxAnchor, FindChild(playerHang, "VFX_Player_Root/VFX_SlashAnchor", report), report);
                EditorUtility.SetDirty(armCtrl);
            }

            // (2) Enemy HangPoint/BS01A_Placeholder_Root -> BossVfxController (pixelToLocalUnitScale = 0.0625f)
            Transform enemyHang = FindChild(rootT, "Enemy HangPoint", report);
            if (enemyHang != null)
            {
                BattleEntity enemyEntity = enemyHang.GetComponent<BattleEntity>();
                if (enemyEntity != null)
                {
                    enemyEntity.isPlayer = false;
                    Animator eAnim = enemyHang.GetComponentInChildren<Animator>(true);
                    if (eAnim != null) Bind(ref enemyEntity.animator, eAnim, report);
                    EditorUtility.SetDirty(enemyEntity);
                }

                Transform bs01aRoot = FindChild(enemyHang, "BS01A_Placeholder_Root", report);
                if (bs01aRoot != null)
                {
                    BossVfxController bossVfx = EnsureComponent<BossVfxController>(bs01aRoot.gameObject, report);
                    Bind(ref bossVfx.chargeStage1VfxRoot, FindGameObject(bs01aRoot, "VFX_ChargeStage1_Root", report), report);
                    Bind(ref bossVfx.chargeReadyUltimateVfxRoot, FindGameObject(bs01aRoot, "VFX_ChargeUltimateReady_Root", report), report);

                    Transform maskSlot = FindChild(bs01aRoot, "VFX_ChargeStage1_Root/mask_crack_vfx", report);
                    Transform chestSlot = FindChild(bs01aRoot, "VFX_ChargeStage1_Root/chest_furnace_vfx", report);
                    Transform backSlot = FindChild(bs01aRoot, "VFX_ChargeStage1_Root/back_kiln_vfx", report);
                    Bind(ref bossVfx.maskCrackVfxSlot, maskSlot, report);
                    Bind(ref bossVfx.chestFurnaceVfxSlot, chestSlot, report);
                    Bind(ref bossVfx.backKilnVfxSlot, backSlot, report);
                    bossVfx.chargeSlotVfxRoots = new GameObject[]
                    {
                        maskSlot != null ? maskSlot.gameObject : null,
                        chestSlot != null ? chestSlot.gameObject : null,
                        backSlot != null ? backSlot.gameObject : null
                    };
                    report.boundFields += 3;

                    Bind(ref bossVfx.visualShiftRoot, bs01aRoot, report);
                    bossVfx.pixelToLocalUnitScale = TargetPixelToLocalUnitScale; // P0-2 强校 0.0625f (PPU=16)
                    report.boundFields++;

                    Bind(ref bossVfx.vfxSpawnPoint, FindChild(bs01aRoot, "VFX_BossSpawnPoint", report), report);
                    Bind(ref bossVfx.targetSpriteRenderer, FindComponent<SpriteRenderer>(bs01aRoot, "BS01A_Sprite", report), report);
                    // M-04: 绑定 Boss 与常规敌人占位根及脚底接触影，实现运行期按 role.IsAnyBoss 自动显隐切换
                    Bind(ref bossVfx.bossVisualRoot, bs01aRoot.gameObject, report);
                    Bind(ref bossVfx.standardEnemyVisualRoot, FindGameObject(enemyHang, "Role", report), report);
                    Bind(ref bossVfx.bossContactShadow, FindGameObject(rootT, "Readability_Layer/ContactShadow_Boss", report), report);
                    Bind(ref bossVfx.standardEnemyContactShadow, FindGameObject(rootT, "Readability_Layer/ContactShadow_Enemy", report), report);
                    Animator bossAnim = bs01aRoot.GetComponentInChildren<Animator>(true);
                    if (bossAnim != null) Bind(ref bossVfx.targetAnimator, bossAnim, report);

                    EditorUtility.SetDirty(bossVfx);
                }
            }
        }

        private static BattleHUDV2 WireBattleHudHierarchy(GameObject hudRoot, Transform externalStaminaContainer, Transform externalStaminaStrip, WiringReport report)
        {
            Transform rootT = hudRoot.transform;
            BattleHUDV2 hud = EnsureComponent<BattleHUDV2>(hudRoot, report);

            Transform pBlock = FindChild(rootT, "PlayerHUD_LeftBlock", report);
            Transform eBlock = FindChild(rootT, "EnemyHUD_RightBlock", report);

            RoleInfoUI playerInfo = pBlock != null ? EnsureComponent<RoleInfoUI>(pBlock.gameObject, report) : null;
            RoleInfoUI enemyInfo = eBlock != null ? EnsureComponent<RoleInfoUI>(eBlock.gameObject, report) : null;

            StatusDatabase statusDb = FindPreferredStatusDatabase(out bool isM1StatusDb);
            GameObject staminaPrefab = LoadAsset<GameObject>(LegacyStaminaPointPrefab);
            GameObject statusPrefab = LoadAsset<GameObject>(LegacyStatusIconPrefab);

            if (playerInfo != null)
            {
                WireRoleInfoBlock(playerInfo, pBlock, reverseOrder: false, externalStaminaContainer, staminaPrefab, statusPrefab, statusDb, isM1StatusDb, report);

                // P2-A 兼容：若底部 StaminaCliffStrip 已放置 NumericStaminaBadge，自动切至数字体力模式（#14）
                Transform numericBadgeT = externalStaminaStrip != null ? FindChildOptional(externalStaminaStrip, "NumericStaminaBadge") : null;
                if (numericBadgeT != null)
                {
                    Text numText = numericBadgeT.GetComponent<Text>() ?? numericBadgeT.GetComponentInChildren<Text>(true);
                    Image numBg = numericBadgeT.GetComponent<Image>();
                    Bind(ref playerInfo.numericStaminaText, numText, report);
                    if (numBg != null) Bind(ref playerInfo.numericStaminaBg, numBg, report);
                    playerInfo.useNumericStaminaBadge = (numText != null);
                    EditorUtility.SetDirty(playerInfo);
                }
            }
            if (enemyInfo != null)
            {
                WireRoleInfoBlock(enemyInfo, eBlock, reverseOrder: true, null, staminaPrefab, statusPrefab, statusDb, isM1StatusDb, report);
            }

            Bind(ref hud.playerInfoUI, playerInfo, report);
            Bind(ref hud.enemyInfoUI, enemyInfo, report);

            // P2-A 兼容：优先从底部 StaminaCliffStrip 查找心火/炉压/炽汽徽标，未迁移时回退旧 pBlock
            Slider hfSlider = FindComponentOptional<Slider>(externalStaminaStrip, "HeartFireSlider")
                              ?? FindComponentOptional<Slider>(pBlock, "HeartFireSlider");
            Image hfFill = FindComponentOptional<Image>(externalStaminaStrip, "HeartFireSlider/Fill Area/Fill")
                           ?? FindComponentOptional<Image>(pBlock, "HeartFireSlider/Fill Area/Fill");
            Text hfText = FindComponentOptional<Text>(externalStaminaStrip, "HeartFireSlider/ValueText")
                          ?? FindComponentOptional<Text>(pBlock, "HeartFireSlider/ValueText");

            Slider fpSlider = FindComponentOptional<Slider>(externalStaminaStrip, "FurnacePressureSlider")
                              ?? FindComponentOptional<Slider>(pBlock, "FurnacePressureSlider");
            Image fpFill = FindComponentOptional<Image>(externalStaminaStrip, "FurnacePressureSlider/Fill Area/Fill")
                           ?? FindComponentOptional<Image>(pBlock, "FurnacePressureSlider/Fill Area/Fill");
            Text fpText = FindComponentOptional<Text>(externalStaminaStrip, "FurnacePressureSlider/ValueText")
                          ?? FindComponentOptional<Text>(pBlock, "FurnacePressureSlider/ValueText");

            Transform blazeT = FindChildOptional(externalStaminaStrip, "BlazeSteamBadge")
                               ?? FindChildOptional(pBlock, "BlazeSteamBadge");

            Bind(ref hud.heartFireSlider, hfSlider, report);
            Bind(ref hud.heartFireFillImage, hfFill, report);
            Bind(ref hud.heartFireText, hfText, report);
            Bind(ref hud.furnacePressureSlider, fpSlider, report);
            Bind(ref hud.furnacePressureFillImage, fpFill, report);
            Bind(ref hud.furnacePressureText, fpText, report);
            Bind(ref hud.blazeSteamBadge, blazeT != null ? blazeT.gameObject : null, report);

            // P2-A 2A 双入口行囊按钮（均可选，缺失不报错）
            Button topBagBtn = FindComponentOptional<Button>(eBlock, "RunHeaderRow/OpenLoadoutBtn")
                               ?? FindComponentOptional<Button>(eBlock, "OpenLoadoutBtn")
                               ?? FindComponentOptional<Button>(rootT, "OpenLoadoutBtn");
            if (topBagBtn != null) Bind(ref hud.openLoadoutBtn, topBagBtn, report);

            if (externalStaminaStrip != null)
            {
                Transform relicBagT = FindChildOptional(externalStaminaStrip, "RelicCountBagBtn");
                if (relicBagT != null)
                {
                    Bind(ref hud.bottomRelicBagBtn, relicBagT.GetComponent<Button>(), report);
                    Text relicTxt = FindComponentOptional<Text>(relicBagT, "Text") ?? relicBagT.GetComponentInChildren<Text>(true);
                    if (relicTxt != null) Bind(ref hud.bottomRelicCountText, relicTxt, report);
                }
            }

            if (eBlock != null)
            {
                Transform runRow = FindChild(eBlock, "RunHeaderRow", report);
                if (runRow != null)
                {
                    Bind(ref hud.stageStepText, FindComponent<Text>(runRow, "StageStepText", report), report);
                    Bind(ref hud.blackCoalText, FindComponent<Text>(runRow, "BlackCoalText", report), report);
                    Bind(ref hud.cleanWaterText, FindComponent<Text>(runRow, "CleanWaterText", report), report);

                    hud.emberSeedSlots = new Image[3];
                    for (int i = 0; i < 3; i++)
                    {
                        hud.emberSeedSlots[i] = FindComponent<Image>(runRow, $"EmberSeedSlot_{i}", report);
                        if (hud.emberSeedSlots[i] != null) report.boundFields++;
                    }
                }
            }

            Bind(ref hud.emberSeedLitSprite, LoadAsset<Sprite>(SpriteEmberLit), report);
            Bind(ref hud.emberSeedEmptySprite, LoadAsset<Sprite>(SpriteEmberEmpty), report);

            EditorUtility.SetDirty(hud);
            return hud;
        }

        private static void WireRoleInfoBlock(
            RoleInfoUI roleInfo, Transform blockT, bool reverseOrder, Transform staminaContainer,
            GameObject staminaPrefab, GameObject statusPrefab, StatusDatabase statusDb, bool isM1StatusDb, WiringReport report)
        {
            roleInfo.reverseOrder = reverseOrder;
            // B-02: M1 竖屏 Stretch 锚点血条强制关闭动态改宽，彻底保护中轴 x=452..628 镇岁剑零遮挡红线
            roleInfo.autoResizeHpBars = false;
            report.boundFields++;

            Bind(ref roleInfo.roleNameText, FindComponent<Text>(blockT, "RoleNameText", report), report);
            Bind(ref roleInfo.basicHpSlider, FindComponent<Slider>(blockT, "BasicHpSlider", report), report);
            Bind(ref roleInfo.basicHpText, FindComponent<Text>(blockT, "BasicHpSlider/ValueText", report), report);
            Bind(ref roleInfo.extraHpSlider, FindComponent<Slider>(blockT, "ExtraHpSlider", report), report);
            Bind(ref roleInfo.extraHpText, FindComponent<Text>(blockT, "ExtraHpSlider/ValueText", report), report);
            Bind(ref roleInfo.statusContainer, FindChild(blockT, "StatusContainer", report), report);

            if (staminaContainer != null) Bind(ref roleInfo.staminaIconContainer, staminaContainer, report);
            BindIfNull(ref roleInfo.staminaIconPrefab, staminaPrefab, report);
            BindIfNull(ref roleInfo.statusIconPrefab, statusPrefab, report);
            // B-04: 只要发现 StatusDatabase_M1，一律强制覆盖旧库引用
            if (isM1StatusDb) Bind(ref roleInfo.statusDatabase, statusDb, report);
            else BindIfNull(ref roleInfo.statusDatabase, statusDb, report);

            EditorUtility.SetDirty(roleInfo);
        }

        private static EnemyIntentUI WireEnemyIntentHierarchy(GameObject intentGo, WiringReport report)
        {
            Transform rootT = intentGo.transform;
            EnemyIntentUI ui = EnsureComponent<EnemyIntentUI>(intentGo, report);

            Transform intentRootT = FindChild(rootT, "IntentRoot", report);
            Bind(ref ui.intentRoot, intentRootT != null ? intentRootT.gameObject : null, report);
            if (intentRootT != null)
            {
                Bind(ref ui.intentIconImage, FindComponent<Image>(intentRootT, "IntentIconImage", report), report);
                Bind(ref ui.intentValueText, FindComponent<Text>(intentRootT, "IntentValueText", report), report);
                Bind(ref ui.intentSubTagText, FindComponent<Text>(intentRootT, "IntentSubTagText", report), report);
                Bind(ref ui.bossUrgentFrame, FindGameObject(intentRootT, "BossUrgentFrame", report), report);
            }

            ui.intentIcons = new EnemyIntentUI.IntentIconEntry[]
            {
                MakeIntentEntry(EnemyIntentType.Attack, IntentSpriteAttack, Color.white),
                MakeIntentEntry(EnemyIntentType.HeavyAttack, IntentSpriteHeavy, Color.white),
                MakeIntentEntry(EnemyIntentType.BossUltimate, IntentSpriteBossUlt, Color.white),
                MakeIntentEntry(EnemyIntentType.Defend, IntentSpriteDefend, Color.white),
                MakeIntentEntry(EnemyIntentType.Buff, IntentSpriteBuff, Color.white),
                MakeIntentEntry(EnemyIntentType.Debuff, IntentSpriteDebuff, Color.white),
                MakeIntentEntry(EnemyIntentType.Charge, IntentSpriteCharge, Color.white),
                MakeIntentEntry(EnemyIntentType.RepairArmor, IntentSpriteRepair, Color.white)
            };
            report.boundFields += ui.intentIcons.Length;

            EditorUtility.SetDirty(ui);
            return ui;
        }

        private static EnemyIntentUI.IntentIconEntry MakeIntentEntry(EnemyIntentType type, string spritePath, Color tint)
        {
            return new EnemyIntentUI.IntentIconEntry
            {
                intentType = type,
                icon = LoadAsset<Sprite>(spritePath),
                tintColor = tint
            };
        }

        private static FlatActionBarUI WireFlatActionBarHierarchy(GameObject barGo, RoleInfoUI playerStaminaUi, WiringReport report)
        {
            Transform rootT = barGo.transform;
            FlatActionBarUI bar = EnsureComponent<FlatActionBarUI>(barGo, report);

            Transform decisionT = FindChild(rootT, "DecisionPanelRoot", report);
            Bind(ref bar.decisionPanelRoot, decisionT != null ? decisionT.gameObject : null, report);
            if (playerStaminaUi != null) Bind(ref bar.staminaDisplayUI, playerStaminaUi, report);

            if (decisionT != null)
            {
                Transform slotsRow = FindChild(decisionT, "SkillSlotsRow", report);
                bar.skillSlots = new FlatSkillSlotUI[5];
                if (slotsRow != null)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        Transform slotT = FindChild(slotsRow, $"FlatSkillSlot_{i}", report);
                        if (slotT == null) continue;
                        FlatSkillSlotUI slotUi = WireFlatSkillSlot(slotT.gameObject, report);
                        bar.skillSlots[i] = slotUi;
                        report.boundFields++;
                    }
                }

                Transform utilRow = FindChild(decisionT, "UtilityBarRow", report);
                if (utilRow != null)
                {
                    Bind(ref bar.hyperSenseBtn, FindComponent<Button>(utilRow, "HyperSenseBtn", report), report);
                    Bind(ref bar.hyperSenseCountText, FindComponent<Text>(utilRow, "HyperSenseBtn/HyperSenseCountText", report), report);
                    Bind(ref bar.hyperSenseActiveGlow, FindGameObject(utilRow, "HyperSenseBtn/HyperSenseActiveGlow", report), report);

                    Bind(ref bar.endTurnBtn, FindComponent<Button>(utilRow, "EndTurnBtn", report), report);
                    Bind(ref bar.endTurnLabel, FindComponent<Text>(utilRow, "EndTurnBtn/Label", report), report);

                    Bind(ref bar.useWaterBtn, FindComponent<Button>(utilRow, "UseWaterBtn", report), report);
                    Bind(ref bar.waterCountText, FindComponent<Text>(utilRow, "UseWaterBtn/WaterCountText", report), report);

                    Bind(ref bar.quickItemBtn, FindComponent<Button>(utilRow, "QuickItemBtn", report), report);
                    Bind(ref bar.quickItemIcon, FindComponent<Image>(utilRow, "QuickItemBtn/QuickItemIcon", report), report);
                    Bind(ref bar.quickItemCountText, FindComponent<Text>(utilRow, "QuickItemBtn/QuickItemCountText", report), report);

                    Bind(ref bar.retreatBtn, FindComponent<Button>(utilRow, "RetreatBtn", report), report);
                }

                Transform tooltipT = FindChild(decisionT, "DetailTooltipRoot", report);
                Bind(ref bar.detailTooltipRoot, tooltipT != null ? tooltipT.gameObject : null, report);
                if (tooltipT != null)
                {
                    Bind(ref bar.detailTitleText, FindComponent<Text>(tooltipT, "DetailTitleText", report), report);
                    Bind(ref bar.detailBodyText, FindComponent<Text>(tooltipT, "DetailBodyText", report), report);
                }
            }

            // 同步绑定同根下的 HitBar_V2（含 M1 扩展 UI 字段与旧 sectionPrefab）
            Transform hitBarT = FindChild(rootT, "HitBar_V2", report);
            if (hitBarT != null)
            {
                WireHitBarManager(hitBarT.gameObject, report);
            }

            EditorUtility.SetDirty(bar);
            return bar;
        }

        private static FlatSkillSlotUI WireFlatSkillSlot(GameObject slotGo, WiringReport report)
        {
            Transform t = slotGo.transform;
            FlatSkillSlotUI slot = EnsureComponent<FlatSkillSlotUI>(slotGo, report);

            Bind(ref slot.slotButton, slotGo.GetComponent<Button>(), report);
            Bind(ref slot.pathFrameImage, slotGo.GetComponent<Image>(), report);
            Bind(ref slot.iconImage, FindComponent<Image>(t, "IconImage", report), report);
            Bind(ref slot.nameText, FindComponent<Text>(t, "NameText", report), report);
            Bind(ref slot.staminaCostText, FindComponent<Text>(t, "StaminaCostBadge/StaminaCostText", report), report);
            Bind(ref slot.resourceBadgeText, FindComponent<Text>(t, "ResourceBadgeText", report), report);
            Bind(ref slot.unavailableOverlay, FindGameObject(t, "UnavailableOverlay", report), report);
            Bind(ref slot.stanceActiveHighlight, FindGameObject(t, "StanceActiveHighlight", report), report);

            EditorUtility.SetDirty(slot);
            return slot;
        }

        private static void WireHitBarManager(GameObject hitBarGo, WiringReport report)
        {
            Transform t = hitBarGo.transform;
            HitBarManager hb = EnsureComponent<HitBarManager>(hitBarGo, report);

            Bind(ref hb.backgroundMask, FindGameObject(t, "BackgroundMask", report), report);
            Bind(ref hb.baseBarRect, FindComponent<RectTransform>(t, "BaseBarRect", report), report);
            Bind(ref hb.sliderRect, FindComponent<RectTransform>(t, "BaseBarRect/SliderRect", report), report);
            Bind(ref hb.sectionsRoot, FindChild(t, "BaseBarRect/SectionsRoot", report), report);
            Bind(ref hb.slashButton, FindComponent<Button>(t, "SlashButton", report), report);
            Bind(ref hb.slashButtonLabel, FindComponent<Text>(t, "SlashButton/Label", report), report);

            Bind(ref hb.countdownRoot, FindGameObject(t, "CountdownRoot", report), report);
            Bind(ref hb.countdownFillImage, FindComponent<Image>(t, "CountdownRoot/CountdownFillImage", report), report);
            Bind(ref hb.countdownText, FindComponent<Text>(t, "CountdownRoot/CountdownText", report), report);

            Bind(ref hb.titleText, FindComponent<Text>(t, "TitleText", report), report);
            Bind(ref hb.speedText, FindComponent<Text>(t, "SpeedText", report), report);
            Bind(ref hb.slowdownText, FindComponent<Text>(t, "SlowdownText", report), report);

            Transform defNode = FindChild(t, "DefenseDamageNode", report);
            Bind(ref hb.defenseDamageNode, defNode != null ? defNode.gameObject : null, report);
            Bind(ref hb.defenseDamageText, defNode != null ? defNode.GetComponent<Text>() : null, report);

            Transform widthNode = FindChild(t, "HitWidthAmendNode", report);
            Bind(ref hb.hitWidthAmendNode, widthNode != null ? widthNode.gameObject : null, report);
            Bind(ref hb.hitWidthAmendText, widthNode != null ? widthNode.GetComponent<Text>() : null, report);

            Bind(ref hb.modeBannerText, FindComponent<Text>(t, "ModeBannerText", report), report);
            Bind(ref hb.attackBarFrame, FindGameObject(t, "AttackBarFrame", report), report);
            Bind(ref hb.interceptBarFrame, FindGameObject(t, "InterceptBarFrame", report), report);
            Bind(ref hb.hyperSenseOverlayEffect, FindGameObject(t, "HyperSenseOverlayEffect", report), report);
            BindIfNull(ref hb.sectionPrefab, LoadAsset<GameObject>(LegacyHitSectionPrefab), report);

            EditorUtility.SetDirty(hb);
        }

        private static HubUIManager WireHubHierarchy(GameObject hubGo, WiringReport report)
        {
            Transform t = hubGo.transform;
            HubUIManager hub = EnsureComponent<HubUIManager>(hubGo, report);

            Bind(ref hub.blackCoalText, FindComponent<Text>(t, "HubHeader/BlackCoalText", report), report);
            Bind(ref hub.cleanWaterText, FindComponent<Text>(t, "HubHeader/CleanWaterText", report), report);

            Bind(ref hub.genderToggleBtn, FindComponent<Button>(t, "GenderToggleBtn", report), report);
            Bind(ref hub.genderLabel, FindComponent<Text>(t, "GenderToggleBtn/Label", report), report);

            Bind(ref hub.blacksmithNpcRoot, FindGameObject(t, "HubNpcArea/BlacksmithNpcRoot", report), report);
            Bind(ref hub.atanNpcRoot, FindGameObject(t, "HubNpcArea/AtanNpcRoot", report), report);
            Bind(ref hub.blacksmithNoteObject, FindGameObject(t, "HubNpcArea/BlacksmithNoteObject", report), report);
            Bind(ref hub.jiangPoHintBadge, FindGameObject(t, "HubNpcArea/JiangPoNpcRoot/JiangPoHintBadge", report), report);

            Bind(ref hub.blacksmithBtn, FindComponent<Button>(t, "HubBottomButtons/BlacksmithBtn", report), report);
            Bind(ref hub.jiangPoBtn, FindComponent<Button>(t, "HubBottomButtons/JiangPoBtn", report), report);
            Bind(ref hub.ledgerBtn, FindComponent<Button>(t, "HubBottomButtons/LedgerBtn", report), report);
            Bind(ref hub.departBtn, FindComponent<Button>(t, "DepartBtn", report), report);

            Bind(ref hub.upgradeListRoot, FindChild(t, "UpgradeListRoot", report), report);
            Bind(ref hub.upgradeItemPrefab, LoadAsset<GameObject>(PrefabHubUpgradeItem), report);
            Bind(ref hub.npcLineText, FindComponent<Text>(t, "NpcLinePanel/NpcLineText", report), report);

            Button hubBagBtn = FindComponentOptional<Button>(t, "HubHeader/OpenLoadoutBtn")
                               ?? FindComponentOptional<Button>(t, "OpenLoadoutBtn");
            if (hubBagBtn != null) Bind(ref hub.openLoadoutBtn, hubBagBtn, report);

            // P2-B 可选实景双态层与模块化升级弹窗
            Transform anvilFg = FindChildOptional(t, "HubNpcArea/HubAnvilCornerFg") ?? FindChildOptional(t, "HubAnvilCornerFg");
            if (anvilFg != null) Bind(ref hub.hubAnvilCornerFg, anvilFg.gameObject, report);
            Transform anvilRelic = FindChildOptional(t, "HubNpcArea/HubAnvilRelicDiff") ?? FindChildOptional(t, "HubAnvilRelicDiff");
            if (anvilRelic != null) Bind(ref hub.hubAnvilRelicDiff, anvilRelic.gameObject, report);
            Transform atanBack = FindChildOptional(t, "HubNpcArea/AtanNpcBackRoot") ?? FindChildOptional(t, "AtanNpcBackRoot");
            if (atanBack != null) Bind(ref hub.atanNpcBackRoot, atanBack.gameObject, report);
            Transform atanFront = FindChildOptional(t, "HubNpcArea/AtanNpcFrontRoot") ?? FindChildOptional(t, "AtanNpcFrontRoot");
            if (atanFront != null) Bind(ref hub.atanNpcFrontRoot, atanFront.gameObject, report);
            Transform jpRoot = FindChildOptional(t, "HubNpcArea/JiangPoNpcRoot") ?? FindChildOptional(t, "JiangPoNpcRoot");
            if (jpRoot != null) Bind(ref hub.jiangPoNpcRoot, jpRoot.gameObject, report);
            Transform jpBubble = FindChildOptional(t, "HubNpcArea/JiangPoNpcRoot/JiangPoHintBubble") ?? FindChildOptional(t, "JiangPoHintBubble");
            if (jpBubble != null) Bind(ref hub.jiangPoHintBubble, jpBubble.gameObject, report);

            Button bsHotspot = FindComponentOptional<Button>(t, "BlacksmithHotspotBtn") ?? FindComponentOptional<Button>(t, "HubNpcArea/BlacksmithHotspotBtn");
            if (bsHotspot != null) Bind(ref hub.blacksmithHotspotBtn, bsHotspot, report);
            Button atanHotspot = FindComponentOptional<Button>(t, "AtanHotspotBtn") ?? FindComponentOptional<Button>(t, "HubNpcArea/AtanHotspotBtn");
            if (atanHotspot != null) Bind(ref hub.atanHotspotBtn, atanHotspot, report);
            Button jpHotspot = FindComponentOptional<Button>(t, "JiangPoHotspotBtn") ?? FindComponentOptional<Button>(t, "HubNpcArea/JiangPoHotspotBtn");
            if (jpHotspot != null) Bind(ref hub.jiangPoHotspotBtn, jpHotspot, report);

            Transform modalT = FindChildOptional(t, "UI_HubUpgradeModal");
            if (modalT != null)
            {
                Bind(ref hub.upgradeModalRoot, modalT.gameObject, report);
                Text mName = FindComponentOptional<Text>(modalT, "ModalNpcNameText");
                if (mName != null) Bind(ref hub.modalNpcNameText, mName, report);
                Text mLine = FindComponentOptional<Text>(modalT, "ModalNpcLineText");
                if (mLine != null) Bind(ref hub.modalNpcLineText, mLine, report);
                Text mCur = FindComponentOptional<Text>(modalT, "ModalCurrencyText");
                if (mCur != null) Bind(ref hub.modalCurrencyText, mCur, report);
                Text mCost = FindComponentOptional<Text>(modalT, "ModalPreviewCostText");
                if (mCost != null) Bind(ref hub.modalPreviewCostText, mCost, report);
                Button mConfirm = FindComponentOptional<Button>(modalT, "ModalConfirmBtn");
                if (mConfirm != null) Bind(ref hub.modalConfirmBtn, mConfirm, report);
                Button mReset = FindComponentOptional<Button>(modalT, "ModalResetBtn");
                if (mReset != null) Bind(ref hub.modalResetBtn, mReset, report);
                Button mClose = FindComponentOptional<Button>(modalT, "ModalCloseBtn");
                if (mClose != null) Bind(ref hub.modalCloseBtn, mClose, report);
            }

            EditorUtility.SetDirty(hub);
            return hub;
        }

        private static void VerifyHubUpgradeItemHierarchy(GameObject itemGo, WiringReport report)
        {
            if (itemGo.GetComponent<Button>() == null)
                report.Warn($"{PrefabHubUpgradeItem} 根节点缺少 Button 组件。");
            if (itemGo.GetComponentInChildren<Text>(true) == null)
                report.Warn($"{PrefabHubUpgradeItem} 子树缺少 Text 组件。");
            else
                report.boundFields += 2;
        }

        private static StageRouteUIManager WireStageRouteHierarchy(GameObject routeGo, WiringReport report)
        {
            Transform t = routeGo.transform;
            StageRouteUIManager ui = EnsureComponent<StageRouteUIManager>(routeGo, report);

            Bind(ref ui.stageTitleText, FindComponent<Text>(t, "RouteHeader/StageTitleText", report), report);
            Bind(ref ui.coalText, FindComponent<Text>(t, "RouteHeader/RouteStatsRow/CoalText", report), report);
            Bind(ref ui.waterText, FindComponent<Text>(t, "RouteHeader/RouteStatsRow/WaterText", report), report);
            Bind(ref ui.hpText, FindComponent<Text>(t, "RouteHeader/RouteStatsRow/HpText", report), report);
            Bind(ref ui.armorText, FindComponent<Text>(t, "RouteHeader/RouteStatsRow/ArmorText", report), report);

            ui.stepButtonsA = new Button[6];
            ui.stepButtonsB = new Button[6];
            ui.stepLabelsA = new Text[6];
            ui.stepLabelsB = new Text[6];
            for (int i = 0; i < 6; i++)
            {
                string rowPath = $"StepRow_{i}";
                ui.stepButtonsA[i] = FindComponent<Button>(t, $"{rowPath}/StepButtonA_{i}", report);
                ui.stepLabelsA[i] = FindComponent<Text>(t, $"{rowPath}/StepButtonA_{i}/Label", report);
                ui.stepButtonsB[i] = FindComponent<Button>(t, $"{rowPath}/StepButtonB_{i}", report);
                ui.stepLabelsB[i] = FindComponent<Text>(t, $"{rowPath}/StepButtonB_{i}/Label", report);
                report.boundFields += 4;
            }

            ui.emberSeedIcons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                ui.emberSeedIcons[i] = FindComponent<Image>(t, $"RouteHeader/RouteStatsRow/EmberSeedIcon_{i}", report);
                if (ui.emberSeedIcons[i] != null) report.boundFields++;
            }

            Bind(ref ui.swordGateChoicePanel, FindGameObject(t, "SwordGateChoicePanel", report), report);
            Bind(ref ui.enterSwordGateBtn, FindComponent<Button>(t, "SwordGateChoicePanel/GateDialogBox/EnterSwordGateBtn", report), report);
            Bind(ref ui.stopAndClearBtn, FindComponent<Button>(t, "SwordGateChoicePanel/GateDialogBox/StopAndClearBtn", report), report);

            Button routeBagBtn = FindComponentOptional<Button>(t, "RouteHeader/OpenLoadoutBtn")
                                 ?? FindComponentOptional<Button>(t, "OpenLoadoutBtn");
            if (routeBagBtn != null) Bind(ref ui.openLoadoutBtn, routeBagBtn, report);

            EditorUtility.SetDirty(ui);
            return ui;
        }

        private static CampfireUIManager WireCampfireHierarchy(GameObject campGo, WiringReport report)
        {
            Transform t = campGo.transform;
            CampfireUIManager ui = EnsureComponent<CampfireUIManager>(campGo, report);

            Bind(ref ui.restHealBtn, FindComponent<Button>(t, "CampActionStack/RestHealBtn", report), report);
            Bind(ref ui.upgradeSkillBtn, FindComponent<Button>(t, "CampActionStack/UpgradeSkillBtn", report), report);
            Bind(ref ui.drinkWaterBtn, FindComponent<Button>(t, "CampActionStack/DrinkWaterBtn", report), report);

            Bind(ref ui.k1EmberSacrificeBtn, FindComponent<Button>(t, "CampActionStack/K1EmberSacrificeBtn", report), report);
            Bind(ref ui.k1ChoicePanel, FindGameObject(t, "K1ChoicePanel", report), report);
            Bind(ref ui.k1OptionABtn, FindComponent<Button>(t, "K1ChoicePanel/K1DialogBox/K1OptionABtn", report), report);
            Bind(ref ui.k1OptionBBtn, FindComponent<Button>(t, "K1ChoicePanel/K1DialogBox/K1OptionBBtn", report), report);
            Bind(ref ui.k1OptionALabel, FindComponent<Text>(t, "K1ChoicePanel/K1DialogBox/K1OptionABtn/Label", report), report);
            Bind(ref ui.k1OptionBLabel, FindComponent<Text>(t, "K1ChoicePanel/K1DialogBox/K1OptionBBtn/Label", report), report);

            Bind(ref ui.stoveLitVisual, FindGameObject(t, "CampVisualArea/StoveLitVisual", report), report);
            Bind(ref ui.stoveUnlitVisual, FindGameObject(t, "CampVisualArea/StoveUnlitVisual", report), report);
            Bind(ref ui.campNpcLineText, FindComponent<Text>(t, "CampLineBox/CampNpcLineText", report), report);
            Bind(ref ui.leaveCampBtn, FindComponent<Button>(t, "LeaveCampBtn", report), report);

            // P2-B 可选常驻顶栏、快速离开与旧遮罩收起引用
            Transform campTopBarT = FindChildOptional(t, "InRunTopBar");
            if (campTopBarT != null) Bind(ref ui.inRunTopBar, WireInRunTopBar(campTopBarT, report), report);
            Button quickLeave = FindComponentOptional<Button>(t, "QuickLeaveBtn");
            if (quickLeave != null) Bind(ref ui.quickLeaveBtn, quickLeave, report);
            Transform oldBackdrop = FindChildOptional(t, "Backdrop_DimSTG01");
            if (oldBackdrop != null) Bind(ref ui.legacyBackdropToHide, oldBackdrop.gameObject, report);
            Transform oldVisual = FindChildOptional(t, "CampVisualArea");
            if (oldVisual != null) Bind(ref ui.legacyVisualAreaToHide, oldVisual.gameObject, report);

            EditorUtility.SetDirty(ui);
            return ui;
        }

        private static InquiryDialogueUI WireInquiryDialogueHierarchy(GameObject dlgGo, WiringReport report)
        {
            Transform t = dlgGo.transform;
            InquiryDialogueUI ui = EnsureComponent<InquiryDialogueUI>(dlgGo, report);

            Transform panelT = FindChild(t, "DialoguePanelRoot", report);
            Bind(ref ui.dialoguePanelRoot, panelT != null ? panelT.gameObject : null, report);

            if (panelT != null)
            {
                Bind(ref ui.portraitImage, FindComponent<Image>(panelT, "PortraitImage", report), report);
                Bind(ref ui.speakerNameText, FindComponent<Text>(panelT, "SpeakerTag/SpeakerNameText", report), report);
                Bind(ref ui.lineText, FindComponent<Text>(panelT, "LineBox/LineText", report), report);
                Bind(ref ui.nextLineBtn, FindComponent<Button>(panelT, "NextLineBtn", report), report);

                Transform choiceRoot = FindChild(panelT, "ChoiceContainer", report);
                Bind(ref ui.choiceContainer, choiceRoot != null ? choiceRoot.gameObject : null, report);

                ui.choiceButtons = new Button[3];
                ui.choiceLabels = new Text[3];
                if (choiceRoot != null)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        ui.choiceButtons[i] = FindComponent<Button>(choiceRoot, $"ChoiceButton_{i}", report);
                        ui.choiceLabels[i] = FindComponent<Text>(choiceRoot, $"ChoiceButton_{i}/Label", report);
                        report.boundFields += 2;
                    }
                }
            }

            // P2-B 可选常驻顶栏与上半屏暗幕分离节点
            Transform dlgTopBarT = FindChildOptional(t, "InRunTopBar");
            if (dlgTopBarT != null) Bind(ref ui.inRunTopBar, WireInRunTopBar(dlgTopBarT, report), report);
            Transform upperDimT = FindChildOptional(t, "UpperSceneDimOverlay");
            if (upperDimT != null) Bind(ref ui.upperSceneDimOverlay, upperDimT.gameObject, report);

            EditorUtility.SetDirty(ui);
            return ui;
        }

        private static InRunTopBarUI WireInRunTopBar(Transform barT, WiringReport report)
        {
            InRunTopBarUI bar = EnsureComponent<InRunTopBarUI>(barT.gameObject, report);
            Text hp = FindComponentOptional<Text>(barT, "HpText");
            if (hp != null) Bind(ref bar.hpText, hp, report);
            Text armor = FindComponentOptional<Text>(barT, "ArmorText");
            if (armor != null) Bind(ref bar.armorText, armor, report);
            Text coal = FindComponentOptional<Text>(barT, "CoalText");
            if (coal != null) Bind(ref bar.coalText, coal, report);
            Text water = FindComponentOptional<Text>(barT, "WaterText");
            if (water != null) Bind(ref bar.waterText, water, report);
            Button bag = FindComponentOptional<Button>(barT, "OpenLoadoutBtn");
            if (bag != null) Bind(ref bar.openLoadoutBtn, bag, report);
            EditorUtility.SetDirty(bar);
            return bar;
        }

        // ==========================================
        // 5. 通用查找、加载与报告工具
        // ==========================================

        private static T EnsureComponent<T>(GameObject go, WiringReport report) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = go.AddComponent<T>();
                report.componentsAdded++;
            }
            return comp;
        }

        private static GameObject FindRootObject(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName) return roots[i];
            }
            return null;
        }

        private static Transform FindChildOptional(Transform parent, string relativePath)
        {
            if (parent == null || string.IsNullOrEmpty(relativePath)) return null;
            return parent.Find(relativePath);
        }

        private static T FindComponentOptional<T>(Transform parent, string relativePath) where T : Component
        {
            Transform found = FindChildOptional(parent, relativePath);
            return found != null ? found.GetComponent<T>() : null;
        }

        private static Transform FindChild(Transform parent, string relativePath, WiringReport report)
        {
            if (parent == null) return null;
            Transform found = parent.Find(relativePath);
            if (found == null)
                report.Warn($"未找到节点：{parent.name}/{relativePath}");
            return found;
        }

        private static GameObject FindGameObject(Transform parent, string relativePath, WiringReport report)
        {
            Transform found = FindChild(parent, relativePath, report);
            return found != null ? found.gameObject : null;
        }

        private static T FindComponent<T>(Transform parent, string relativePath, WiringReport report) where T : Component
        {
            Transform found = FindChild(parent, relativePath, report);
            if (found == null) return null;
            T comp = found.GetComponent<T>();
            if (comp == null)
                report.Warn($"节点 {parent.name}/{relativePath} 缺少组件 {typeof(T).Name}");
            return comp;
        }

        private static T LoadAsset<T>(string assetPath) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(assetPath);
        }

        private static T FindFirstAsset<T>(string preferredPath) where T : UnityEngine.Object
        {
            T direct = AssetDatabase.LoadAssetAtPath<T>(preferredPath);
            if (direct != null) return direct;
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids != null && guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            return null;
        }

        private static StatusDatabase FindPreferredStatusDatabase(out bool isM1)
        {
            StatusDatabase m1 = AssetDatabase.LoadAssetAtPath<StatusDatabase>(M1StatusDatabasePath);
            if (m1 != null) { isM1 = true; return m1; }

            string[] m1Guids = AssetDatabase.FindAssets("StatusDatabase_M1 t:StatusDatabase");
            if (m1Guids != null && m1Guids.Length > 0)
            {
                m1 = AssetDatabase.LoadAssetAtPath<StatusDatabase>(AssetDatabase.GUIDToAssetPath(m1Guids[0]));
                if (m1 != null) { isM1 = true; return m1; }
            }

            isM1 = false;
            return FindFirstAsset<StatusDatabase>("Assets/Data/Status/StatusDatabase.asset");
        }

        private static void PrebindDefaultPlayerProfile(GameManager gm, SMDContentRegistry registry, WiringReport report)
        {
            if (gm == null || registry == null) return;
            registry.RebuildLookup();
            if (gm.playerProfile == null) gm.playerProfile = new PlayerProfile();
            var profile = gm.playerProfile;

            RoleData starterRole = registry.GetRole(SMDL1Registry.MC_MALE);
            if (starterRole != null)
            {
                Bind(ref profile.playerRoleAsset, starterRole, report);
                profile.baseMaxLife = starterRole.maxBasicLife;
                profile.baseMaxStamina = starterRole.maxStamina;
                profile.vitality = starterRole.vitality;
                profile.endurance = starterRole.endurance;
                profile.baseStrength = starterRole.strength;
                profile.baseMentality = starterRole.mentality;
            }

            EquipmentData starterWpn = (starterRole != null && starterRole.equippedWeapon != null)
                ? starterRole.equippedWeapon
                : registry.GetEquipment("EQ-WPN-01");
            EquipmentData starterArm = (starterRole != null && starterRole.equippedArmor != null)
                ? starterRole.equippedArmor
                : registry.GetEquipment("EQ-ARM-01");

            if (starterWpn != null) Bind(ref profile.equippedWeapon, starterWpn, report);
            if (starterArm != null) Bind(ref profile.equippedArmor, starterArm, report);

            if (profile.flatDeckSkills == null) profile.flatDeckSkills = new List<SkillSlot>();
            profile.flatDeckSkills.RemoveAll(s => s == null || s.skillData == null);
            if (profile.flatDeckSkills.Count == 0)
            {
                string[] starterIds = new string[] { "SK-BAS-01", "SK-BAS-02", "SK-BAS-03", "SK-BAS-04" };
                for (int i = 0; i < starterIds.Length; i++)
                {
                    SkillData sk = registry.GetSkill(starterIds[i]);
                    if (sk != null)
                    {
                        profile.flatDeckSkills.Add(new SkillSlot { skillData = sk, level = 1, quantity = 1 });
                        report.boundFields++;
                    }
                }
            }
        }

        private static void AutoBindM1RoleSprites(WiringReport report)
        {
            var idToSpritePath = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { SMDL1Registry.MC_MALE, SpriteMaleIdle },
                { SMDL1Registry.MC_FEMALE, SpriteFemaleIdle },
                { "EN-01A", SpriteEn01A },
                { "EN-01A-ELITE", SpriteEn01A }, // 精英复用 EN-01A
                { "EN-01B", SpriteEn01B },
                { "EN-01B-ELITE", SpriteEn01B }, // 精英复用 EN-01B
                { "EN-01C", SpriteEn01C },
                { "EN-01C-ELITE", SpriteEn01C }, // 精英复用 EN-01C
                { "EN-01D", SpriteEn01D },
                { "EN-01D-ELITE", SpriteEn01D }, // 精英复用 EN-01D
                { SMDL1Registry.BS_01A, SpriteBs01A }
            };

            if (!AssetDatabase.IsValidFolder("Assets/Data/M1/Role")) return;

            string[] roleGuids = AssetDatabase.FindAssets("t:RoleData", new string[] { "Assets/Data/M1/Role" });
            if (roleGuids == null || roleGuids.Length == 0) return;

            int boundSprites = 0;
            for (int i = 0; i < roleGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(roleGuids[i]);
                RoleData role = AssetDatabase.LoadAssetAtPath<RoleData>(path);
                if (role == null || role.roleModel != null) continue;

                string stableId = role.GetStableId();
                if (idToSpritePath.TryGetValue(stableId, out string spPath))
                {
                    Sprite sp = LoadAsset<Sprite>(spPath);
                    if (sp != null)
                    {
                        role.roleModel = sp;
                        EditorUtility.SetDirty(role);
                        boundSprites++;
                        report.boundFields++;
                    }
                }
            }

            if (boundSprites > 0)
            {
                report.LogSection($"[M1 RoleData 静帧] 已自动为 {boundSprites} 份未配图 M1 RoleData 匹配 Assets/Resource/PixelV2/ 真图（EN-01A/B/C/D-ELITE 复用对应基础小兵）。");
            }
        }

        private static void Bind<T>(ref T field, T value, WiringReport report) where T : UnityEngine.Object
        {
            field = value;
            if (value != null) report.boundFields++;
        }

        private static void BindIfNull<T>(ref T field, T value, WiringReport report) where T : UnityEngine.Object
        {
            if (field == null && value != null)
            {
                field = value;
                report.boundFields++;
            }
            else if (field != null)
            {
                report.boundFields++;
            }
        }

        private static void PrintReport(WiringReport report)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<color=#F2C14E>========== [SMD/Finalize M1 Scene Wiring] 装配报告 ==========</color>");
            sb.AppendLine($"新增挂载组件：{report.componentsAdded} | 已绑定/校验字段：{report.boundFields} | 保存 Prefab：{report.prefabsSaved}/9 | 保存 Scene：{report.scenesSaved}/1 | 告警：{report.warnings.Count}");
            foreach (string line in report.sectionLogs)
            {
                sb.AppendLine("  • " + line);
            }
            Debug.Log(sb.ToString());

            foreach (string warn in report.warnings)
            {
                Debug.LogWarning("[SMDM1SceneWiringFinalizer][WARN] " + warn);
            }
        }
    }
}
#endif
