#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SMD.EditorTools
{
    /// <summary>
    /// P2-A #10 开源字体一键幂等迁移工具（拍板 1A：仅使用 Fusion Pixel 12px / 可选 10px / SourceHanSerifCN-Bold）。
    /// 遍历 Assets/Prefab/ 与 Assets/Scenes/STG01_VerticalSlice.unity 全部 UnityEngine.UI.Text 组件，
    /// 替换闭源 msyh.ttc（GUID 76acc3da1e95b9d489c3b3c8073790a6）或空字体引用，并输出残余引用数报告。
    /// </summary>
    public static class SMDP2AFontAndUIMigrator
    {
        private const string BodyFontPath       = "Assets/Resource/Fonts/fusion-pixel-12px-proportional-zh_hans.ttf";
        private const string SmallBadgeFontPath = "Assets/Resource/Fonts/fusion-pixel-10px-proportional-zh_hans.ttf";
        private const string TitleFontPath      = "Assets/Resource/Fonts/SourceHanSerifCN-Bold.otf";
        private const string LegacyMsyhGuid     = "76acc3da1e95b9d489c3b3c8073790a6";
        private const string VerticalSliceScenePath = "Assets/Scenes/STG01_VerticalSlice.unity";

        private static readonly HashSet<string> TitleNodeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HubTitleText",
            "StageTitleText",
            "GateTitle",
            "ModeBannerText",
            "BossIntroTitle",
            "EndingTitle"
        };

        private static readonly HashSet<string> SmallBadgeNodeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ResourceBadgeText",
            "HyperSenseCountText",
            "WaterCountText",
            "QuickItemCountText",
            "BottomRelicCountText"
        };

        private static readonly HashSet<string> FlatActionBarSmallNodeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ResourceBadgeText",
            "HyperSenseCountText",
            "WaterCountText",
            "QuickItemCountText",
            "SpeedText",
            "SlowdownText",
            "CountdownText",
            "DefenseDamageNode",
            "HitWidthAmendNode",
            "BadgeText"
        };

        private static readonly KeyValuePair<string, string>[] InternalCodeReplacements = new KeyValuePair<string, string>[]
        {
            new KeyValuePair<string, string>("歇炭栈 · HUB-01", "歇炭栈"),
            new KeyValuePair<string, string>("NPC-01 周铁头", "周铁头"),
            new KeyValuePair<string, string>("NPC-02 姜婆", "姜婆"),
            new KeyValuePair<string, string>("NPC-03 阿炭", "阿炭"),
            new KeyValuePair<string, string>(" (NPC-06)", ""),
            new KeyValuePair<string, string>(" (NPC-04)", ""),
            new KeyValuePair<string, string>(" (NPC-05)", ""),
            new KeyValuePair<string, string>(" (BS-01A)", ""),
            new KeyValuePair<string, string>("（进 STG-04 天剑之下）", "（天剑之下）")
        };

        private static readonly Regex ResidualInternalCodeRegex = new Regex(
            @"(HUB-\d+|NPC-\d+|BS-\d+[A-Z]?|STG-\d+)",
            RegexOptions.Compiled);

        private sealed class PolishStats
        {
            public int prefabsModified;
            public int sceneSaved;
            public int boldFixedCount;
            public int fontLayerAdjustedCount;
            public int fontSizeSnappedCount;
            public int outlineAdjustedCount;
            public int internalCodeStrippedCount;
        }

        [MenuItem("SMD/P2-A/Apply OFL Fonts Across Project")]
        public static void ApplyOflFontsAcrossProjectMenu()
        {
            Font bodyFont = AssetDatabase.LoadAssetAtPath<Font>(BodyFontPath);
            if (bodyFont == null)
            {
                Debug.LogError($"[SMDP2AFontAndUIMigrator] 未找到主力像素字体：{BodyFontPath}。请先将 OFL 字体及许可文件迁入 Assets/Resource/Fonts/ 后再执行本菜单！");
                return;
            }

            Font smallFont = AssetDatabase.LoadAssetAtPath<Font>(SmallBadgeFontPath);
            if (smallFont == null)
            {
                smallFont = bodyFont;
                Debug.Log($"[SMDP2AFontAndUIMigrator] 未检测到可选小字角标字体 {SmallBadgeFontPath}，已自动回退使用 Fusion Pixel 12px。");
            }

            Font titleFont = AssetDatabase.LoadAssetAtPath<Font>(TitleFontPath);
            if (titleFont == null)
            {
                titleFont = bodyFont;
                Debug.LogWarning($"[SMDP2AFontAndUIMigrator] 未检测到标题字体 {TitleFontPath}，已临时回退使用 Fusion Pixel 12px。");
            }

            int prefabsModified = 0;
            int prefabTextsReplaced = 0;
            int sceneTextsReplaced = 0;

            // 1. 遍历 Assets/Prefab/ 下全部预制体
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new string[] { "Assets/Prefab" });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (string.IsNullOrEmpty(path)) continue;

                GameObject root = null;
                bool dirty = false;
                try
                {
                    root = PrefabUtility.LoadPrefabContents(path);
                    if (root == null) continue;

                    Text[] texts = root.GetComponentsInChildren<Text>(true);
                    for (int t = 0; t < texts.Length; t++)
                    {
                        Text txt = texts[t];
                        if (txt == null || !ShouldReplaceFont(txt.font)) continue;

                        Font targetFont = ResolveTargetFont(txt, path, bodyFont, smallFont, titleFont);
                        if (txt.font != targetFont)
                        {
                            txt.font = targetFont;
                            EditorUtility.SetDirty(txt);
                            dirty = true;
                            prefabTextsReplaced++;
                        }
                    }

                    if (dirty)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        prefabsModified++;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SMDP2AFontAndUIMigrator] 处理预制体失败 {path}：{ex.Message}");
                }
                finally
                {
                    if (root != null) PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // 2. 处理主场景 STG01_VerticalSlice.unity
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(VerticalSliceScenePath)))
            {
                Scene scene = EditorSceneManager.OpenScene(VerticalSliceScenePath, OpenSceneMode.Single);
                if (scene.IsValid())
                {
                    bool sceneDirty = false;
                    GameObject[] roots = scene.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        if (roots[r] == null) continue;
                        Text[] texts = roots[r].GetComponentsInChildren<Text>(true);
                        for (int t = 0; t < texts.Length; t++)
                        {
                            Text txt = texts[t];
                            if (txt == null || !ShouldReplaceFont(txt.font)) continue;

                            Font targetFont = ResolveTargetFont(txt, VerticalSliceScenePath, bodyFont, smallFont, titleFont);
                            if (txt.font != targetFont)
                            {
                                txt.font = targetFont;
                                EditorUtility.SetDirty(txt);
                                sceneDirty = true;
                                sceneTextsReplaced++;
                            }
                        }
                    }

                    if (sceneDirty)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[SMDP2AFontAndUIMigrator] 未找到场景：{VerticalSliceScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. 扫描全工程残余 msyh.ttc GUID 引用
            List<string> residualFiles = ScanResidualLegacyFontGuid(LegacyMsyhGuid);

            var sb = new StringBuilder();
            sb.AppendLine("<color=#F2C14E>========== [SMD/P2-A/Apply OFL Fonts Across Project] 报告 ==========</color>");
            sb.AppendLine($"已修改 Prefab：{prefabsModified} 份（替换 Text：{prefabTextsReplaced} 处） | 场景替换 Text：{sceneTextsReplaced} 处");
            sb.AppendLine($"残余 msyh.ttc ({LegacyMsyhGuid}) 引用文件数：{residualFiles.Count}");
            for (int i = 0; i < residualFiles.Count; i++)
            {
                sb.AppendLine($"  • {residualFiles[i]}");
            }
            if (residualFiles.Count == 0)
                sb.AppendLine("  ✓ 全工程残余引用 = 0，可由 T3 安全删除 Assets/msyh.ttc 及其 .meta。");

            Debug.Log(sb.ToString());
        }

        [MenuItem("SMD/P2-A/Polish Pixel Font Clarity & Strip Internal Codes")]
        public static void PolishPixelFontClarityAndStripCodesMenu()
        {
            Font bodyFont = AssetDatabase.LoadAssetAtPath<Font>(BodyFontPath);
            if (bodyFont == null)
            {
                Debug.LogError($"[SMDP2AFontAndUIMigrator] 未找到主力像素字体：{BodyFontPath}。请先将 OFL 字体及许可文件迁入 Assets/Resource/Fonts/ 后再执行本菜单！");
                return;
            }

            Font smallFont = AssetDatabase.LoadAssetAtPath<Font>(SmallBadgeFontPath);
            if (smallFont == null)
            {
                smallFont = bodyFont;
                Debug.LogWarning($"[SMDP2AFontAndUIMigrator] 未检测到 {SmallBadgeFontPath}，小字角标将回退使用 Fusion Pixel 12px。");
            }

            Font titleFont = AssetDatabase.LoadAssetAtPath<Font>(TitleFontPath);
            if (titleFont == null)
            {
                titleFont = bodyFont;
                Debug.LogWarning($"[SMDP2AFontAndUIMigrator] 未检测到 {TitleFontPath}，大标题将回退使用 Fusion Pixel 12px。");
            }

            var stats = new PolishStats();

            // 1. 遍历 Assets/Prefab/SMD_V2/ 与 Assets/Prefab/Battle/ 下全部 Prefab
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new string[] { "Assets/Prefab/SMD_V2", "Assets/Prefab/Battle" });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (string.IsNullOrEmpty(path)) continue;

                GameObject root = null;
                bool dirty = false;
                try
                {
                    root = PrefabUtility.LoadPrefabContents(path);
                    if (root == null) continue;

                    bool stripCodes = path.StartsWith("Assets/Prefab/SMD_V2/", StringComparison.OrdinalIgnoreCase);
                    Text[] texts = root.GetComponentsInChildren<Text>(true);
                    for (int t = 0; t < texts.Length; t++)
                    {
                        if (PolishSingleText(texts[t], path, bodyFont, smallFont, titleFont, stripCodes, recordPrefabMod: false, stats))
                            dirty = true;
                    }

                    if (dirty)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        stats.prefabsModified++;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SMDP2AFontAndUIMigrator] 抛光预制体失败 {path}：{ex.Message}");
                }
                finally
                {
                    if (root != null) PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // 2. 处理主场景 STG01_VerticalSlice.unity
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(VerticalSliceScenePath)))
            {
                Scene scene = EditorSceneManager.OpenScene(VerticalSliceScenePath, OpenSceneMode.Single);
                if (scene.IsValid())
                {
                    bool sceneDirty = false;
                    GameObject[] roots = scene.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        if (roots[r] == null) continue;
                        Text[] texts = roots[r].GetComponentsInChildren<Text>(true);
                        for (int t = 0; t < texts.Length; t++)
                        {
                            if (PolishSingleText(texts[t], VerticalSliceScenePath, bodyFont, smallFont, titleFont, stripCodes: true, recordPrefabMod: true, stats))
                                sceneDirty = true;
                        }
                    }

                    if (sceneDirty)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (EditorSceneManager.SaveScene(scene)) stats.sceneSaved = 1;
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[SMDP2AFontAndUIMigrator] 未找到场景：{VerticalSliceScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. 保存后重新扫描 SMD_V2 Prefab 与 STG01_VerticalSlice.unity 做残余检查
            RunPolishSelfCheck(stats);
        }

        private static bool PolishSingleText(
            Text txt,
            string assetPath,
            Font bodyFont,
            Font smallFont,
            Font titleFont,
            bool stripCodes,
            bool recordPrefabMod,
            PolishStats stats)
        {
            if (txt == null) return false;

            bool textDirty = false;
            bool anyDirty = false;
            string hierarchyPath = GetHierarchyPath(txt.transform);
            int origSize = txt.fontSize;

            // 规则 A：全工程清除伪加粗（含 SourceHanSerifCN-Bold.otf）
            if (txt.fontStyle != FontStyle.Normal)
            {
                txt.fontStyle = FontStyle.Normal;
                stats.boldFixedCount++;
                textDirty = true;
            }

            // 规则 B：字体分层升级（保留既有 SourceHanSerifCN-Bold.otf 大标题）
            Font desiredFont;
            if (IsTitleFontNode(txt, assetPath, titleFont, bodyFont))
            {
                desiredFont = titleFont;
            }
            else if (ShouldUseSmall10pxFont(txt, hierarchyPath, origSize))
            {
                desiredFont = smallFont;
            }
            else
            {
                desiredFont = bodyFont;
            }

            if (txt.font != desiredFont)
            {
                txt.font = desiredFont;
                stats.fontLayerAdjustedCount++;
                textDirty = true;
            }

            // 规则 C：像素字号严格整数倍吸附
            int targetSize = origSize;
            if (desiredFont == titleFont && titleFont != bodyFont)
            {
                targetSize = origSize;
            }
            else if (desiredFont == smallFont && smallFont != bodyFont)
            {
                targetSize = origSize < 30 ? 20 : 30;
            }
            else
            {
                if (IsBodyEmphasis36Node(txt, hierarchyPath))
                {
                    targetSize = 36;
                }
                else if (origSize <= 30)
                {
                    targetSize = 24;
                }
                else if (origSize <= 42)
                {
                    targetSize = 36;
                }
                else if (origSize <= 59)
                {
                    targetSize = 48;
                }
                else
                {
                    targetSize = Mathf.RoundToInt(origSize / 12f) * 12;
                }
            }

            if (txt.fontSize != targetSize)
            {
                txt.fontSize = targetSize;
                stats.fontSizeSnappedCount++;
                textDirty = true;
            }

            // 规则 E：幂等清除 9 处内部代号（仅限 SMD_V2 Prefab 与 STG01_VerticalSlice.unity）
            if (stripCodes && !string.IsNullOrEmpty(txt.text))
            {
                string updatedText = txt.text;
                for (int i = 0; i < InternalCodeReplacements.Length; i++)
                {
                    var pair = InternalCodeReplacements[i];
                    if (updatedText.IndexOf(pair.Key, StringComparison.Ordinal) >= 0)
                    {
                        updatedText = updatedText.Replace(pair.Key, pair.Value);
                    }
                }

                if (!string.Equals(updatedText, txt.text, StringComparison.Ordinal))
                {
                    txt.text = updatedText;
                    stats.internalCodeStrippedCount++;
                    textDirty = true;
                }
            }

            if (textDirty)
            {
                EditorUtility.SetDirty(txt);
                if (recordPrefabMod) PrefabUtility.RecordPrefabInstancePropertyModifications(txt);
                anyDirty = true;
            }

            // 规则 D：清理深黑底板多余 Outline / 白名单收细为 (1, -1)（不销毁组件）
            Outline[] outlines = txt.GetComponents<Outline>();
            if (outlines != null && outlines.Length > 0)
            {
                bool keepThin = ShouldKeepThinOutline(txt, assetPath, hierarchyPath);
                Vector2 targetDist = new Vector2(1f, -1f);
                for (int o = 0; o < outlines.Length; o++)
                {
                    Outline ol = outlines[o];
                    if (ol == null) continue;
                    bool olDirty = false;
                    if (keepThin)
                    {
                        if (!ol.enabled)
                        {
                            ol.enabled = true;
                            olDirty = true;
                        }
                        if (ol.effectDistance != targetDist)
                        {
                            ol.effectDistance = targetDist;
                            olDirty = true;
                        }
                    }
                    else
                    {
                        if (ol.enabled)
                        {
                            ol.enabled = false;
                            olDirty = true;
                        }
                    }

                    if (olDirty)
                    {
                        EditorUtility.SetDirty(ol);
                        if (recordPrefabMod) PrefabUtility.RecordPrefabInstancePropertyModifications(ol);
                        stats.outlineAdjustedCount++;
                        anyDirty = true;
                    }
                }
            }

            return anyDirty;
        }

        private static bool IsTitleFontNode(Text txt, string assetPath, Font titleFont, Font bodyFont)
        {
            if (titleFont != bodyFont && txt.font == titleFont) return true;

            if (txt.font != null)
            {
                string currentFontPath = AssetDatabase.GetAssetPath(txt.font);
                if (string.Equals(currentFontPath, TitleFontPath, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            if (assetPath.EndsWith("ui_text_title.prefab", StringComparison.OrdinalIgnoreCase))
                return true;

            string nodeName = txt.gameObject != null ? txt.gameObject.name : "";
            return TitleNodeNames.Contains(nodeName);
        }

        private static bool ShouldUseSmall10pxFont(Text txt, string hierarchyPath, int origSize)
        {
            string nodeName = txt.gameObject != null ? txt.gameObject.name : "";

            // 显式排除：StaminaCostText 与 HUB NPC 名牌必须使用 Fusion Pixel 12px
            if (string.Equals(nodeName, "StaminaCostText", StringComparison.OrdinalIgnoreCase))
                return false;
            if (IsHubNpcNameplate(hierarchyPath))
                return false;

            if (IsInScope(hierarchyPath, "UI_BattleHUD_V2"))
            {
                if (hierarchyPath.IndexOf("/RunHeaderRow/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    (string.Equals(nodeName, "StageStepText", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(nodeName, "BlackCoalText", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(nodeName, "CleanWaterText", StringComparison.OrdinalIgnoreCase) ||
                     hierarchyPath.EndsWith("/OpenLoadoutBtn/Label", StringComparison.OrdinalIgnoreCase) ||
                     hierarchyPath.EndsWith("/OpenAudioSettingsBtn/Label", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
                if (hierarchyPath.EndsWith("/BasicHpSlider/ValueText", StringComparison.OrdinalIgnoreCase) ||
                    hierarchyPath.EndsWith("/ExtraHpSlider/ValueText", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (IsInScope(hierarchyPath, "UI_FlatActionBar_V2") && FlatActionBarSmallNodeNames.Contains(nodeName))
                return true;

            if (IsInScope(hierarchyPath, "UI_DetailTooltipPanel") &&
                (string.Equals(nodeName, "SubtitleText", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(nodeName, "StatusHintText", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (IsInScope(hierarchyPath, "UI_EnemyIntent_V2") &&
                string.Equals(nodeName, "IntentSubTagText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (IsInScope(hierarchyPath, "UI_StageRoute_6Step") &&
                string.Equals(nodeName, "Label", StringComparison.OrdinalIgnoreCase) &&
                origSize <= 20)
            {
                return true;
            }

            // P2-B：获得物展示卡、升级弹窗与常驻顶栏分层保护
            if (IsInScope(hierarchyPath, "UI_LootRevealCard") &&
                string.Equals(nodeName, "SourceBadgeText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "UI_HubUpgradeModal") &&
                (string.Equals(nodeName, "DescText", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(nodeName, "CostText", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "InRunTopBar") && origSize <= 20)
            {
                return true;
            }

            return false;
        }

        private static bool IsBodyEmphasis36Node(Text txt, string hierarchyPath)
        {
            string nodeName = txt.gameObject != null ? txt.gameObject.name : "";
            string textVal = txt.text ?? "";

            if (IsInScope(hierarchyPath, "UI_EnemyIntent_V2") &&
                string.Equals(nodeName, "IntentValueText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "UI_DetailTooltipPanel") &&
                string.Equals(nodeName, "TitleText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "UI_InquiryDialogue_V2") &&
                string.Equals(nodeName, "SpeakerNameText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "UI_AudioSettingsModal") &&
                string.Equals(nodeName, "TitleText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "UI_LootRevealCard") &&
                string.Equals(nodeName, "TitleText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "UI_HubUpgradeModal") &&
                string.Equals(nodeName, "ModalNpcNameText", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (IsInScope(hierarchyPath, "UI_StageRoute_6Step") &&
                string.Equals(nodeName, "Label", StringComparison.OrdinalIgnoreCase) &&
                hierarchyPath.IndexOf("/StepRow_", StringComparison.OrdinalIgnoreCase) >= 0 &&
                hierarchyPath.IndexOf("/RouteHeader/OpenLoadoutBtn/", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return true;
            }
            if (hierarchyPath.EndsWith("/EndTurnBtn/Label", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(textVal.Trim(), "结束回合", StringComparison.Ordinal))
            {
                return true;
            }
            if (hierarchyPath.EndsWith("/NextLineBtn/Label", StringComparison.OrdinalIgnoreCase) &&
                textVal.IndexOf("继续", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            return false;
        }

        private static bool ShouldKeepThinOutline(Text txt, string assetPath, string hierarchyPath)
        {
            // 1. Assets/Prefab/Battle/ 下全部飘字预制体（ui_battle_dmg_*、ui_battle_info*）
            if (assetPath.StartsWith("Assets/Prefab/Battle/", StringComparison.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileNameWithoutExtension(assetPath);
                if (fileName.StartsWith("ui_battle_dmg_", StringComparison.OrdinalIgnoreCase) ||
                    fileName.StartsWith("ui_battle_info", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            // 2. UI_BattleHUD_V2 内的 RoleNameText 及血/甲值文本
            if (IsInScope(hierarchyPath, "UI_BattleHUD_V2"))
            {
                string nodeName = txt.gameObject != null ? txt.gameObject.name : "";
                if (string.Equals(nodeName, "RoleNameText", StringComparison.OrdinalIgnoreCase) ||
                    hierarchyPath.EndsWith("/BasicHpSlider/ValueText", StringComparison.OrdinalIgnoreCase) ||
                    hierarchyPath.EndsWith("/ExtraHpSlider/ValueText", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            // 3. UI_EnemyIntent_V2 内的 IntentValueText / IntentSubTagText
            if (IsInScope(hierarchyPath, "UI_EnemyIntent_V2"))
            {
                string nodeName = txt.gameObject != null ? txt.gameObject.name : "";
                if (string.Equals(nodeName, "IntentValueText", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(nodeName, "IntentSubTagText", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            // 4. UI_Hub_XieTanZhan 客栈场景图上的 NPC 名牌
            if (IsHubNpcNameplate(hierarchyPath))
                return true;

            return false;
        }

        private static bool IsHubNpcNameplate(string hierarchyPath)
        {
            if (!IsInScope(hierarchyPath, "UI_Hub_XieTanZhan")) return false;
            return hierarchyPath.EndsWith("/BlacksmithNpcRoot/Label", StringComparison.OrdinalIgnoreCase) ||
                   hierarchyPath.EndsWith("/AtanNpcRoot/Label", StringComparison.OrdinalIgnoreCase) ||
                   hierarchyPath.EndsWith("/JiangPoNpcRoot/Label", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInScope(string hierarchyPath, string scopeName)
        {
            if (string.IsNullOrEmpty(hierarchyPath)) return false;
            return hierarchyPath.StartsWith(scopeName + "/", StringComparison.OrdinalIgnoreCase) ||
                   hierarchyPath.IndexOf("/" + scopeName + "/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetHierarchyPath(Transform t)
        {
            if (t == null) return "";
            var stack = new List<string>();
            Transform cur = t;
            while (cur != null)
            {
                stack.Add(cur.name);
                cur = cur.parent;
            }
            stack.Reverse();
            return string.Join("/", stack);
        }

        private static void RunPolishSelfCheck(PolishStats stats)
        {
            var residualBoldNodes = new List<string>();
            var residualCodeNodes = new List<string>();

            // 重新扫描 Assets/Prefab/SMD_V2/ 全部 Prefab
            string[] smdGuids = AssetDatabase.FindAssets("t:Prefab", new string[] { "Assets/Prefab/SMD_V2" });
            for (int i = 0; i < smdGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(smdGuids[i]);
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) continue;
                CollectResidualHits(asset.GetComponentsInChildren<Text>(true), path, residualBoldNodes, residualCodeNodes);
            }

            // 重新扫描主场景 STG01_VerticalSlice.unity
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && string.Equals(activeScene.path, VerticalSliceScenePath, StringComparison.OrdinalIgnoreCase))
            {
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    if (roots[r] == null) continue;
                    CollectResidualHits(roots[r].GetComponentsInChildren<Text>(true), VerticalSliceScenePath, residualBoldNodes, residualCodeNodes);
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("<color=#F2C14E>========== [SMD/P2-A/Polish Pixel Font Clarity & Strip Internal Codes] 报告 ==========</color>");
            sb.AppendLine($"已修改 Prefab：{stats.prefabsModified} 份 | 主场景保存：{stats.sceneSaved} | 修正 Bold→Normal：{stats.boldFixedCount} 处");
            sb.AppendLine($"调整字体层级：{stats.fontLayerAdjustedCount} 处 | 吸附字号：{stats.fontSizeSnappedCount} 处 | 清理/收细 Outline：{stats.outlineAdjustedCount} 处 | 清除内部代号：{stats.internalCodeStrippedCount} 处");
            sb.AppendLine($"自检残余 Bold：{residualBoldNodes.Count} 处 | 自检残余内部代号：{residualCodeNodes.Count} 处");
            if (residualBoldNodes.Count == 0 && residualCodeNodes.Count == 0)
                sb.AppendLine("  ✓ SMD_V2 Prefab 与 STG01_VerticalSlice.unity 自检全清（0 残余 Bold / 0 残余内部代号）。");

            Debug.Log(sb.ToString());

            for (int i = 0; i < residualBoldNodes.Count; i++)
                Debug.LogWarning($"[SMDP2AFontAndUIMigrator][残余 Bold] {residualBoldNodes[i]}");
            for (int i = 0; i < residualCodeNodes.Count; i++)
                Debug.LogWarning($"[SMDP2AFontAndUIMigrator][残余内部代号] {residualCodeNodes[i]}");
        }

        private static void CollectResidualHits(Text[] texts, string assetPath, List<string> boldHits, List<string> codeHits)
        {
            if (texts == null) return;
            for (int i = 0; i < texts.Length; i++)
            {
                Text txt = texts[i];
                if (txt == null) continue;
                string hPath = GetHierarchyPath(txt.transform);
                if (txt.fontStyle != FontStyle.Normal)
                {
                    boldHits.Add($"{assetPath} :: {hPath} (style={txt.fontStyle})");
                }
                if (!string.IsNullOrEmpty(txt.text) && ResidualInternalCodeRegex.IsMatch(txt.text))
                {
                    codeHits.Add($"{assetPath} :: {hPath} (text=\"{txt.text}\")");
                }
            }
        }

        private static bool ShouldReplaceFont(Font current)
        {
            if (current == null) return true;
            string assetPath = AssetDatabase.GetAssetPath(current);
            if (string.IsNullOrEmpty(assetPath)) return false;
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            return string.Equals(guid, LegacyMsyhGuid, StringComparison.OrdinalIgnoreCase);
        }

        private static Font ResolveTargetFont(Text txt, string assetPath, Font bodyFont, Font smallFont, Font titleFont)
        {
            if (assetPath.EndsWith("ui_text_title.prefab", StringComparison.OrdinalIgnoreCase))
                return titleFont;

            string nodeName = txt.gameObject != null ? txt.gameObject.name : "";
            if (TitleNodeNames.Contains(nodeName) ||
                (nodeName.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 && txt.fontSize >= 36))
            {
                return titleFont;
            }

            if (SmallBadgeNodeNames.Contains(nodeName) || (txt.fontSize > 0 && txt.fontSize <= 20))
            {
                return smallFont;
            }

            return bodyFont;
        }

        private static List<string> ScanResidualLegacyFontGuid(string guid)
        {
            var hits = new List<string>();
            string dataDir = Path.GetFullPath(Application.dataPath);
            if (!Directory.Exists(dataDir)) return hits;

            string[] exts = new string[] { "*.prefab", "*.unity" };
            for (int e = 0; e < exts.Length; e++)
            {
                string[] files = Directory.GetFiles(dataDir, exts[e], SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string fullPath = Path.GetFullPath(files[i]);
                    string content = File.ReadAllText(fullPath);
                    if (content.IndexOf(guid, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string rel = fullPath.StartsWith(dataDir, StringComparison.OrdinalIgnoreCase)
                            ? "Assets/" + fullPath.Substring(dataDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/')
                            : fullPath;
                        hits.Add(rel);
                    }
                }
            }
            return hits;
        }
    }
}
#endif
