using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// M1 顶部状态 HUD 控制器（对应 UI_Contract_M1 第 1 节）：
/// 严格左右分置（y=0..52 / 4x 0..208px），正中避让镇岁剑。
/// </summary>
public class BattleHUDV2 : MonoBehaviour
{
    [Header("左右角色信息（复用 RoleInfoUI）")]
    public RoleInfoUI playerInfoUI;
    public RoleInfoUI enemyInfoUI;

    [Header("我方双道资源窄条 (心火 / 炉压 / 炽汽共鸣)")]
    public Slider heartFireSlider;
    public Image heartFireFillImage;
    public Text heartFireText;

    public Slider furnacePressureSlider;
    public Image furnacePressureFillImage;
    public Text furnacePressureText;

    public GameObject blazeSteamBadge;

    [Header("顶角单局与双通货信息")]
    public Text stageStepText;
    public Text blackCoalText;
    public Text cleanWaterText;

    [Header("K1 余烬种指示槽 (首通后显现)")]
    public Image[] emberSeedSlots = new Image[3];
    public Sprite emberSeedLitSprite;
    public Sprite emberSeedEmptySprite;

    [Header("P2-A 行囊双入口与双道长按浮窗 (2A / 3A)")]
    public Button openLoadoutBtn;
    public Button bottomRelicBagBtn;
    public Text bottomRelicCountText;
    public SMDLongPressTooltipTrigger heartFireTooltipTrigger;
    public SMDLongPressTooltipTrigger furnacePressureTooltipTrigger;

    private BattleManager boundBattleManager;
    private BattleEntity boundPlayer;
    private bool p2aListenersBound;

    // L1 锁定四色系
    private static readonly Color ColorIdle = new Color(0.42f, 0.39f, 0.36f);
    private static readonly Color ColorAmber = new Color(0.91f, 0.55f, 0.18f);      // 琥珀暖橘
    private static readonly Color ColorEmberRed = new Color(0.85f, 0.22f, 0.16f);   // 暗红炭火
    private static readonly Color ColorMoltenGold = new Color(0.95f, 0.76f, 0.31f); // 熔铜黄
    private static readonly Color ColorHotSteam = new Color(0.92f, 0.90f, 0.86f);   // 惨白热汽

    public void BindBattle(BattleManager bm)
    {
        UnbindCurrent();
        EnsureP2AListeners();
        boundBattleManager = bm;
        if (bm == null) return;

        boundPlayer = bm.playerEntity;
        if (playerInfoUI != null && bm.playerEntity != null) playerInfoUI.BindEntity(bm.playerEntity);
        if (enemyInfoUI != null && bm.enemyEntity != null) enemyInfoUI.BindEntity(bm.enemyEntity);

        if (boundPlayer != null) boundPlayer.OnDualPathChanged += OnPlayerDualPathChanged;
        if (GameManager.Instance != null) GameManager.Instance.OnRunCurrencyOrProgressChanged += RefreshRunHeader;

        EnsureDualPathTooltipTriggers();
        RefreshAll();
    }

    private void EnsureP2AListeners()
    {
        if (p2aListenersBound) return;
        p2aListenersBound = true;
        if (openLoadoutBtn != null) openLoadoutBtn.onClick.AddListener(CharacterLoadoutPanelUI.ToggleOrShow);
        if (bottomRelicBagBtn != null) bottomRelicBagBtn.onClick.AddListener(CharacterLoadoutPanelUI.ToggleOrShow);
    }

    private void EnsureDualPathTooltipTriggers()
    {
        if (heartFireTooltipTrigger == null && heartFireSlider != null)
            heartFireTooltipTrigger = heartFireSlider.GetComponent<SMDLongPressTooltipTrigger>()
                                      ?? heartFireSlider.gameObject.AddComponent<SMDLongPressTooltipTrigger>();
        if (heartFireTooltipTrigger != null)
            heartFireTooltipTrigger.SetPayloadProvider(() => SMDTooltipFormatter.BuildHeartFirePayload(boundPlayer));

        if (furnacePressureTooltipTrigger == null && furnacePressureSlider != null)
            furnacePressureTooltipTrigger = furnacePressureSlider.GetComponent<SMDLongPressTooltipTrigger>()
                                            ?? furnacePressureSlider.gameObject.AddComponent<SMDLongPressTooltipTrigger>();
        if (furnacePressureTooltipTrigger != null)
            furnacePressureTooltipTrigger.SetPayloadProvider(() => SMDTooltipFormatter.BuildFurnacePressurePayload(boundPlayer));
    }

    public void RefreshAll()
    {
        RefreshDualPath(boundPlayer);
        RefreshRunHeader();
    }

    private void OnPlayerDualPathChanged()
    {
        RefreshDualPath(boundPlayer);
    }

    public void RefreshDualPath(BattleEntity player)
    {
        if (player == null) return;

        int maxHf = player.GetMaxHeartFire();
        if (heartFireSlider != null)
        {
            heartFireSlider.maxValue = maxHf;
            heartFireSlider.value = player.heartFire;
        }
        if (heartFireFillImage != null)
        {
            heartFireFillImage.color = player.IsHeartFireOverloaded() ? ColorEmberRed :
                (player.IsHeartFireBlazing() ? ColorAmber : ColorIdle);
        }
        if (heartFireText != null)
        {
            heartFireText.text = player.IsHeartFireOverloaded()
                ? $"过旺 {player.heartFire}"
                : $"心火 {player.heartFire}";
        }

        int maxFp = player.GetMaxFurnacePressure();
        if (furnacePressureSlider != null)
        {
            furnacePressureSlider.maxValue = maxFp;
            furnacePressureSlider.value = player.furnacePressure;
        }
        if (furnacePressureFillImage != null)
        {
            furnacePressureFillImage.color = player.IsValveLocked ? ColorHotSteam :
                (player.IsFurnaceFullPressure() ? ColorMoltenGold : ColorIdle);
        }
        if (furnacePressureText != null)
        {
            furnacePressureText.text = player.IsValveLocked
                ? $"锁闭({player.valveLockedTurns})"
                : $"炉压 {player.furnacePressure}";
        }

        if (blazeSteamBadge != null)
            blazeSteamBadge.SetActive(player.IsBlazeSteamActive());
    }

    public void RefreshRunHeader()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        if (stageStepText != null)
            stageStepText.text = gm.GetCurrentStageStepDisplayText();

        if (blackCoalText != null && gm.playerProfile != null)
            blackCoalText.text = $"炭 {gm.playerProfile.totalGold}";

        if (cleanWaterText != null && gm.playerProfile != null)
            cleanWaterText.text = $"水 {gm.playerProfile.cleanWater}";

        if (bottomRelicCountText != null)
        {
            int relicCount = 0;
            var accs = gm.playerProfile != null ? gm.playerProfile.equippedAccessories : null;
            if (accs != null)
            {
                for (int i = 0; i < accs.Count; i++)
                    if (accs[i] != null) relicCount++;
            }
            bottomRelicCountText.text = $"器 {relicCount}";
        }

        bool showSeeds = gm.MetaSave != null && (gm.MetaSave.hasNormalCleared || gm.MetaSave.swordGatePermanentlyUnlocked);
        if (emberSeedSlots != null)
        {
            for (int i = 0; i < emberSeedSlots.Length; i++)
            {
                if (emberSeedSlots[i] == null) continue;
                emberSeedSlots[i].gameObject.SetActive(showSeeds);
                if (!showSeeds) continue;

                bool lit = gm.MetaSave.swordGatePermanentlyUnlocked ||
                           (gm.RunSave != null && gm.RunSave.emberSeedsLit != null && i < gm.RunSave.emberSeedsLit.Length && gm.RunSave.emberSeedsLit[i]);
                if (lit && emberSeedLitSprite != null) emberSeedSlots[i].sprite = emberSeedLitSprite;
                else if (!lit && emberSeedEmptySprite != null) emberSeedSlots[i].sprite = emberSeedEmptySprite;
                emberSeedSlots[i].color = lit ? ColorEmberRed : ColorIdle;
            }
        }
    }

    private void UnbindCurrent()
    {
        if (boundPlayer != null) boundPlayer.OnDualPathChanged -= OnPlayerDualPathChanged;
        if (GameManager.Instance != null) GameManager.Instance.OnRunCurrencyOrProgressChanged -= RefreshRunHeader;
        boundPlayer = null;
    }

    private void OnDestroy()
    {
        UnbindCurrent();
    }
}
