using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-A 人物属性与遗物/装备/招式行囊弹窗（#7-B / 2A 双入口）。
/// 战斗顶栏 [行囊]、底栏 [器 N]、6 步选路顶栏 [行囊]、HUB-01 顶栏 [行囊] 共用同一控制器。
/// 打开时置顶 SetAsLastSibling()，关闭即恢复，零丢失战斗状态。
/// </summary>
public class CharacterLoadoutPanelUI : MonoBehaviour
{
    public static CharacterLoadoutPanelUI Instance { get; private set; }

    [Header("面板根与交互")]
    public GameObject panelRoot;
    public Button closeBtn;
    public Button backdropCloseBtn;
    public ScrollRect contentScrollRect;

    [Header("1区：角色概览与四维负重")]
    public Text overviewTitleText;
    public Text overviewStatsText;
    public Text loadSummaryText;

    [Header("2区：主装备 3 槽")]
    public Text weaponSlotText;
    public Text armorSlotText;
    public Text valveSlotText;
    public SMDLongPressTooltipTrigger weaponTooltipTrigger;
    public SMDLongPressTooltipTrigger armorTooltipTrigger;
    public SMDLongPressTooltipTrigger valveTooltipTrigger;

    [Header("3区：遗物 3 槽")]
    public Text[] relicSlotTexts = new Text[3];
    public SMDLongPressTooltipTrigger[] relicTooltipTriggers = new SMDLongPressTooltipTrigger[3];

    [Header("4区：出战招式与消耗品")]
    public Text deckSummaryText;
    public Text itemsSummaryText;

    [Header("单文本回退容器（未拆分 4 区子节点时自动聚合渲染）")]
    public Text fullSummaryFallbackText;

    private bool listenersBound;

    private void Awake()
    {
        Instance = this;
        EnsureListeners();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static void ToggleOrShow()
    {
        var gm = GameManager.Instance;
        CharacterLoadoutPanelUI panel = (gm != null && gm.characterLoadoutPanelUI != null)
            ? gm.characterLoadoutPanelUI
            : (Instance != null ? Instance : FindObjectOfType<CharacterLoadoutPanelUI>(true));

        if (panel == null)
        {
            Debug.LogWarning("[CharacterLoadoutPanelUI] 场景中尚未挂载 UI_CharacterLoadoutPanel，无法打开行囊。");
            return;
        }
        panel.Toggle();
    }

    public bool IsVisible()
    {
        if (panelRoot != null && panelRoot != gameObject)
            return gameObject.activeSelf && panelRoot.activeSelf;
        return gameObject.activeSelf;
    }

    public void Toggle()
    {
        if (IsVisible()) Hide();
        else Show();
    }

    public void Show()
    {
        EnsureListeners();
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(true);
        transform.SetAsLastSibling();

        Refresh();

        if (contentScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            contentScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void Hide()
    {
        SMDDetailTooltipPanel.HideActive();

        if (panelRoot != null && panelRoot != gameObject)
            panelRoot.SetActive(false);

        bool isSharedHost = GetComponent<Canvas>() != null ||
                            GetComponent<GameManager>() != null ||
                            GetComponent<BattleManager>() != null;
        if (!isSharedHost && gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    public void Refresh()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.playerProfile == null) return;

        PlayerProfile profile = gm.playerProfile;
        BattleManager bm = gm.battleManager;
        bool inBattle = bm != null && bm.gameObject.activeInHierarchy && bm.playerEntity != null && bm.playerEntity.roleData != null;
        BattleEntity livePlayer = inBattle ? bm.playerEntity : null;
        StatusDatabase statusDb = bm != null ? bm.statusDatabase : null;
        var cfg = CombatMath.ActiveConfig;

        bool isFemale = gm.MetaSave != null && gm.MetaSave.selectedGenderFemale;
        string displayName = isFemale ? "拾铁的（女）" : "拾铁的（男）";

        int curHp = livePlayer != null ? livePlayer.currentBasicLife : profile.currentHp;
        int maxHp = livePlayer != null ? livePlayer.GetFinalMaxLife() : profile.GetFinalMaxLife();
        int curArmor = livePlayer != null ? livePlayer.currentExtraLife : profile.currentExtraLife;
        int maxArmor = livePlayer != null
            ? livePlayer.GetArmorMaxDurability()
            : (profile.GetArmorExtraLife() + gm.GetHubBonusInitArmorDurability());

        bool inRun = gm.RunSave != null && gm.RunSave.hasActiveRun;
        int coal = (inRun || inBattle) ? profile.totalGold : (gm.MetaSave != null ? gm.MetaSave.metaBlackCoal : profile.totalGold);
        int water = (inRun || inBattle) ? profile.cleanWater : (gm.MetaSave != null ? gm.MetaSave.metaCleanWater : profile.cleanWater);

        int vit = livePlayer != null ? livePlayer.GetFinalVitality() : profile.GetFinalVitality();
        int end = livePlayer != null ? livePlayer.GetFinalEndurance() : profile.GetFinalEndurance();
        int str = livePlayer != null ? livePlayer.GetFinalStrength() : profile.GetFinalStrength();
        int men = livePlayer != null ? livePlayer.GetFinalMentality() : profile.GetFinalMentality();

        int maxLoad = profile.GetMaxLoad();
        int curLoad = profile.GetCurrentLoadWeight();
        GlobalBattleRules.LoadWeightState loadState = livePlayer != null
            ? livePlayer.GetEffectiveLoadState()
            : CombatMath.EvaluateLoadState(curLoad, maxLoad);
        int loadIdx = Mathf.Clamp((int)loadState, 0, 3);
        float slowMult = (cfg.loadSlowdownMultipliers != null && cfg.loadSlowdownMultipliers.Length > loadIdx)
            ? cfg.loadSlowdownMultipliers[loadIdx] : 1f;
        int costMod = (cfg.loadStaminaCostMods != null && cfg.loadStaminaCostMods.Length > loadIdx)
            ? cfg.loadStaminaCostMods[loadIdx] : 0;

        int hsLimit = livePlayer != null ? livePlayer.GetFinalHyperSenseLimit() : profile.GetFinalHyperSenseLimit();
        int endDefBonus = end / Mathf.Max(1, cfg.endurancePerDefendBonus);
        int vitRegen = vit / Mathf.Max(1, cfg.vitalityPerHpRecover);
        string titleStr = $"{displayName}  ｜  血 {curHp}/{maxHp}  ｜  甲 {curArmor}/{maxArmor}  ｜  炭 {coal}  ｜  水 {water}";

        var statsSb = new StringBuilder();
        statsSb.AppendLine($"体魄 {vit}（生命 +{vit * cfg.hpPerVitality}，回血 +{vitRegen}/回）   耐力 {end}（负重上限 {maxLoad}，架防 +{endDefBonus}）");
        statsSb.Append($"膂力 {str}（攻击倍率 ×{CombatMath.CalculateStrengthDamageMultiplier(str):F2}）   心神 {men}（剑心洞察上限 {hsLimit}）");
        if (livePlayer != null)
        {
            statsSb.Append($"\n心火 {livePlayer.heartFire}/{livePlayer.GetMaxHeartFire()}   炉压 {livePlayer.furnacePressure}/{livePlayer.GetMaxFurnacePressure()}");
            if (livePlayer.IsValveLocked) statsSb.Append($"（锁闭 {livePlayer.valveLockedTurns} 回）");
        }
        string statsStr = statsSb.ToString();

        string costModStr = costMod == 0 ? "体耗不变" : (costMod > 0 ? $"体耗 +{costMod}" : $"体耗 {costMod}");
        string loadStr = $"负重：{curLoad} / {maxLoad}（{SMDTooltipFormatter.FormatLoadTier(loadState)} · 刹车 ×{slowMult:F1} · {costModStr}）";

        if (overviewTitleText != null) overviewTitleText.text = titleStr;
        if (overviewStatsText != null) overviewStatsText.text = statsStr;
        if (loadSummaryText != null) loadSummaryText.text = loadStr;

        // 2区：主装备 3 槽
        string weaponStr = FormatMainEquipLine("武器", profile.equippedWeapon, extra: profile.equippedWeapon != null ? $"×{profile.equippedWeapon.atkFactor:F2}" : null);
        string armorStr = FormatMainEquipLine("护具", profile.equippedArmor, extra: profile.equippedArmor != null ? $"耐久 {curArmor}/{maxArmor}" : null);
        bool armDiffOn = livePlayer != null
            ? livePlayer.ShouldDisplaySteamArmDiff()
            : (profile.equippedValve != null || HasSteamArmDiffInProfile(profile));
        string valveExtra = $"护臂差分：{(armDiffOn ? "显形" : "未显形")}";
        string valveStr = FormatMainEquipLine("气阀", profile.equippedValve, extra: valveExtra);

        if (weaponSlotText != null) weaponSlotText.text = weaponStr;
        if (armorSlotText != null) armorSlotText.text = armorStr;
        if (valveSlotText != null) valveSlotText.text = valveStr;

        BindEquipTrigger(ref weaponTooltipTrigger, weaponSlotText, profile.equippedWeapon, profile, statusDb);
        BindEquipTrigger(ref armorTooltipTrigger, armorSlotText, profile.equippedArmor, profile, statusDb);
        BindEquipTrigger(ref valveTooltipTrigger, valveSlotText, profile.equippedValve, profile, statusDb);

        // 3区：遗物 3 槽
        var relicsSb = new StringBuilder();
        for (int i = 0; i < 3; i++)
        {
            EquipmentData relic = (profile.equippedAccessories != null && i < profile.equippedAccessories.Count)
                ? profile.equippedAccessories[i]
                : null;
            string line = relic != null
                ? $"遗物 {i + 1}：{relic.equipName}（{SMDTooltipFormatter.FormatQualityLabel(relic.quality)}）\n  {relic.description}"
                : $"遗物 {i + 1}：空";

            if (relicSlotTexts != null && i < relicSlotTexts.Length && relicSlotTexts[i] != null)
            {
                relicSlotTexts[i].text = line;
                relicSlotTexts[i].color = relic != null ? SMDTooltipFormatter.GetQualityColor(relic.quality) : new Color(0.60f, 0.58f, 0.54f, 1f);
            }

            if (relicTooltipTriggers != null && i < relicTooltipTriggers.Length)
            {
                Text targetText = (relicSlotTexts != null && i < relicSlotTexts.Length) ? relicSlotTexts[i] : null;
                BindEquipTrigger(ref relicTooltipTriggers[i], targetText, relic, profile, statusDb);
            }

            if (relicsSb.Length > 0) relicsSb.AppendLine();
            relicsSb.Append(line);
        }

        // 4区：出战招式与消耗品
        var deckSb = new StringBuilder();
        List<SkillSlot> deck = livePlayer != null
            ? ExtractBattleDeck(livePlayer)
            : profile.GetEffectiveDeckSkills();
        if (deck == null || deck.Count == 0)
        {
            deckSb.Append("出战招式：无");
        }
        else
        {
            for (int i = 0; i < deck.Count; i++)
            {
                var slot = deck[i];
                if (slot == null || slot.skillData == null) continue;
                int cost = (livePlayer != null && bm != null)
                    ? bm.GetActualSkillCost(livePlayer, slot)
                    : slot.skillData.GetStaminaCost(slot.level);
                if (deckSb.Length > 0) deckSb.AppendLine();
                deckSb.Append($"• {slot.skillData.skillName} Lv.{slot.level}（{SMDTooltipFormatter.FormatSkillPathLabel(slot.skillData.skillPath)} · 体耗 {cost}）");
            }
        }

        var itemsSb = new StringBuilder();
        List<SkillSlot> items = livePlayer != null
            ? ExtractBattleItems(livePlayer)
            : profile.equippedItems;
        int validItemLines = 0;
        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var slot = items[i];
                if (slot == null || slot.skillData == null || slot.quantity <= 0) continue;
                if (itemsSb.Length > 0) itemsSb.AppendLine();
                itemsSb.Append($"• {slot.skillData.skillName} ×{slot.quantity}");
                validItemLines++;
            }
        }
        if (validItemLines == 0) itemsSb.Append("消耗品：无");

        if (deckSummaryText != null) deckSummaryText.text = deckSb.ToString();
        if (itemsSummaryText != null) itemsSummaryText.text = itemsSb.ToString();

        if (fullSummaryFallbackText != null)
        {
            var all = new StringBuilder();
            all.AppendLine(titleStr);
            all.AppendLine(statsStr);
            all.AppendLine(loadStr);
            all.AppendLine();
            all.AppendLine("【主装备】");
            all.AppendLine(weaponStr);
            all.AppendLine(armorStr);
            all.AppendLine(valveStr);
            all.AppendLine();
            all.AppendLine("【遗物】");
            all.AppendLine(relicsSb.ToString());
            all.AppendLine();
            all.AppendLine("【出战招式】");
            all.AppendLine(deckSb.ToString());
            all.AppendLine();
            all.AppendLine("【消耗品】");
            all.Append(itemsSb.ToString());
            fullSummaryFallbackText.text = all.ToString();
        }
    }

    private void EnsureListeners()
    {
        if (listenersBound) return;
        listenersBound = true;
        if (closeBtn != null) closeBtn.onClick.AddListener(Hide);
        if (backdropCloseBtn != null) backdropCloseBtn.onClick.AddListener(Hide);
    }

    private static string FormatMainEquipLine(string slotName, EquipmentData eq, string extra)
    {
        if (eq == null)
        {
            return string.IsNullOrEmpty(extra)
                ? $"{slotName}：空"
                : $"{slotName}：空（{extra}）";
        }
        string header = string.IsNullOrEmpty(extra)
            ? $"{slotName}：{eq.equipName}（负重 {eq.weight}）"
            : $"{slotName}：{eq.equipName}（{extra} · 负重 {eq.weight}）";
        return string.IsNullOrEmpty(eq.description) ? header : $"{header}\n  {eq.description}";
    }

    private static void BindEquipTrigger(
        ref SMDLongPressTooltipTrigger trigger, Text hostText, EquipmentData eq, PlayerProfile profile, StatusDatabase statusDb)
    {
        if (trigger == null && hostText != null && eq != null)
            trigger = hostText.GetComponent<SMDLongPressTooltipTrigger>() ?? hostText.gameObject.AddComponent<SMDLongPressTooltipTrigger>();

        if (trigger == null) return;
        if (eq == null)
        {
            trigger.ClearPayload();
            trigger.enabled = false;
            return;
        }

        trigger.enabled = true;
        EquipmentData capturedEq = eq;
        trigger.SetPayloadProvider(() => SMDTooltipFormatter.BuildEquipmentPayload(capturedEq, profile, includeLoadPreview: false, statusDb));
    }

    private static bool HasSteamArmDiffInProfile(PlayerProfile profile)
    {
        var deck = profile.GetEffectiveDeckSkills();
        if (deck == null) return false;
        for (int i = 0; i < deck.Count; i++)
        {
            var s = deck[i];
            if (s != null && s.skillData != null && s.skillData.TriggersSteamArmDiff()) return true;
        }
        return false;
    }

    private static List<SkillSlot> ExtractBattleDeck(BattleEntity player)
    {
        var result = new List<SkillSlot>();
        if (player.runtimeSkills == null) return result;
        for (int i = 0; i < player.runtimeSkills.Count; i++)
        {
            var s = player.runtimeSkills[i];
            if (s != null && s.skillData != null && s.skillData.skillType != SkillType.Item) result.Add(s);
        }
        return result;
    }

    private static List<SkillSlot> ExtractBattleItems(BattleEntity player)
    {
        var result = new List<SkillSlot>();
        if (player.runtimeSkills == null) return result;
        for (int i = 0; i < player.runtimeSkills.Count; i++)
        {
            var s = player.runtimeSkills[i];
            if (s != null && s.skillData != null && s.skillData.skillType == SkillType.Item && s.quantity > 0) result.Add(s);
        }
        return result;
    }
}
