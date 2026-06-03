using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class PlayerProfile
{
    [Header("角色原始资产")]
    public RoleData playerRoleAsset;

    [Header("成长与属性 (Level & Attributes)")]
    public int level = 1;
    public int currentExp = 0;
    public int unallocatedPoints = 0;

    public int baseMaxLife;
    public int baseMaxStamina;
    public int vitality;
    public int endurance;
    public int baseStrength;
    public int baseMentality;

    [Header("战斗与实时资源 (Combat Resources)")]
    public int currentHp;
    public int currentStamina;
    public int currentExtraLife; // 护甲耐久度
    public int totalGold;

    [Header("休息场景 (Rest Scene)")]
    public int maxRestDays = 3;
    public int currentRestDays = 3;

    [Header("当前装备 (Equipped)")]
    public EquipmentData equippedWeapon;
    public EquipmentData equippedArmor;
    public List<EquipmentData> equippedAccessories = new List<EquipmentData>();

    [Header("当前战斗配置 (Loadout)")]
    public List<SkillSlot> equippedAttackSkills = new List<SkillSlot>();
    public List<SkillSlot> equippedDefendSkills = new List<SkillSlot>();
    public List<SkillSlot> equippedSpecialSkills = new List<SkillSlot>();
    public List<SkillSlot> equippedItems = new List<SkillSlot>();

    [Header("仓库 (Storage)")]
    public List<EquipmentData> storageEquipments = new List<EquipmentData>();
    public List<SkillSlot> storageSkillsAndItems = new List<SkillSlot>();

    [Header("场景 Buff")]
    public bool hasMassageBuff = false;
    public bool hasPurchasedOpponentInfo = false;
    public bool hasFeastBuff = false;
    public int merchantRefreshTimes = 0;

    [Header("商店等级")]
    public int shopLevel = 1;

    // ==========================================
    // Public Methods
    // ==========================================

    public void AddExp(int amount)
    {
        if (level >= 12) return;

        currentExp += amount;

        while (currentExp >= 100 && level < 12)
        {
            currentExp -= 100;
            level++;
            unallocatedPoints += 3;
            Debug.Log($"<color=lime>升级！当前等级 Lv.{level}，获得 3 点属性点！</color>");
        }

        if (level >= 12) currentExp = 0;
    }

    public int GetMaxLoad() => 10 + GetFinalEndurance() * 3;

    public int GetCurrentLoadWeight()
    {
        int weight = 0;
        if (equippedWeapon != null) weight += equippedWeapon.weight;
        if (equippedArmor != null) weight += equippedArmor.weight;
        foreach (var acc in equippedAccessories) if (acc != null) weight += acc.weight;
        return weight;
    }

    public int GetFinalMaxLife()
    {
        int total = baseMaxLife + GetFinalVitality() * 6;
        if (equippedWeapon != null) total += equippedWeapon.bonusLife;
        if (equippedArmor != null && currentExtraLife > 0) total += equippedArmor.bonusLife;
        foreach (var acc in equippedAccessories) if (acc != null) total += acc.bonusLife;
        return total;
    }

    public int GetFinalMaxStamina()
    {
        int total = baseMaxStamina + Mathf.FloorToInt(GetFinalEndurance() / 4f);
        if (equippedWeapon != null) total += equippedWeapon.bonusStamina;
        if (equippedArmor != null && currentExtraLife > 0) total += equippedArmor.bonusStamina;
        foreach (var acc in equippedAccessories) if (acc != null) total += acc.bonusStamina;
        return total;
    }

    public int GetFinalVitality()
    {
        int total = vitality;
        if (equippedWeapon != null) total += equippedWeapon.bonusVitality;
        if (equippedArmor != null && currentExtraLife > 0) total += equippedArmor.bonusVitality;
        foreach (var acc in equippedAccessories) if (acc != null) total += acc.bonusVitality;
        return total;
    }

    public int GetFinalEndurance()
    {
        int total = endurance;
        if (equippedWeapon != null) total += equippedWeapon.bonusEndurance;
        if (equippedArmor != null && currentExtraLife > 0) total += equippedArmor.bonusEndurance;
        foreach (var acc in equippedAccessories) if (acc != null) total += acc.bonusEndurance;
        return total;
    }

    public int GetFinalStrength()
    {
        int total = baseStrength;
        if (equippedWeapon != null) total += equippedWeapon.bonusStrength;
        if (equippedArmor != null && currentExtraLife > 0) total += equippedArmor.bonusStrength;
        foreach (var acc in equippedAccessories) if (acc != null) total += acc.bonusStrength;
        return total;
    }

    public int GetFinalMentality()
    {
        int total = baseMentality;
        if (equippedWeapon != null) total += equippedWeapon.bonusMentality;
        if (equippedArmor != null && currentExtraLife > 0) total += equippedArmor.bonusMentality;
        foreach (var acc in equippedAccessories) if (acc != null) total += acc.bonusMentality;
        return total;
    }

    public int GetFinalHyperSenseLimit()
    {
        int baseLimit = 2 + GetFinalMentality() / 8;
        int extra = 0;
        if (equippedWeapon != null && equippedWeapon.equipEffects != null)
        {
            foreach (var effect in equippedWeapon.equipEffects)
            {
                if (effect is GlobalBattleRules.HyperSenseLimitEquipEffect hEffect)
                    extra += hEffect.extraLimit;
            }
        }
        if (equippedArmor != null && currentExtraLife > 0 && equippedArmor.equipEffects != null)
        {
            foreach (var effect in equippedArmor.equipEffects)
            {
                if (effect is GlobalBattleRules.HyperSenseLimitEquipEffect hEffect)
                    extra += hEffect.extraLimit;
            }
        }
        foreach (var acc in equippedAccessories)
        {
            if (acc != null && acc.equipEffects != null)
            {
                foreach (var effect in acc.equipEffects)
                {
                    if (effect is GlobalBattleRules.HyperSenseLimitEquipEffect hEffect)
                        extra += hEffect.extraLimit;
                }
            }
        }
        return baseLimit + extra;
    }

    public float GetFinalHitBarSpeed()
    {
        int mentality = GetFinalMentality();
        float speedReduction = mentality * 0.03f;
        float mentalMultiplier = Mathf.Max(0.2f, 1.0f - speedReduction);
        return GlobalBattleRules.globalHitBarBaseSpeed * mentalMultiplier;
    }

    public float GetFinalHitBarSlowdown()
    {
        float loadMultiplier = 1.0f;
        var loadState = GetLoadWeightState();
        switch (loadState)
        {
            case GlobalBattleRules.LoadWeightState.Light: loadMultiplier = 1.3f; break;
            case GlobalBattleRules.LoadWeightState.Medium: loadMultiplier = 1.0f; break;
            case GlobalBattleRules.LoadWeightState.Heavy: loadMultiplier = 0.7f; break;
            case GlobalBattleRules.LoadWeightState.Extreme: loadMultiplier = 0.4f; break;
        }
        return GlobalBattleRules.globalHitBarBaseSlowdown * loadMultiplier;
    }

    public float GetWeaponAtkFactor()
    {
        return equippedWeapon != null ? equippedWeapon.atkFactor : 1.0f;
    }

    public int GetArmorExtraLife()
    {
        return equippedArmor != null ? equippedArmor.durability : 0;
    }

    public int GetHpRecoverPerTurn()
    {
        return (GetFinalVitality() / 4);  // 每4点活力 +1 生命恢复
    }

    public int GetStaminaRecoverPerTurn()
    {
        int baseRecover = playerRoleAsset != null ? playerRoleAsset.staminaRecoverPerTurn : 2;
        return baseRecover + Mathf.FloorToInt(GetFinalEndurance() / 8f);
    }

    public GlobalBattleRules.LoadWeightState GetLoadWeightState()
    {
        int currentLoad = GetCurrentLoadWeight();
        int maxLoad = GetMaxLoad();
        float ratio = maxLoad > 0 ? (float)currentLoad / maxLoad : 0f;

        if (ratio < 0.3f) return GlobalBattleRules.LoadWeightState.Light;
        if (ratio <= 1.0f) return GlobalBattleRules.LoadWeightState.Medium;
        if (ratio <= 1.5f) return GlobalBattleRules.LoadWeightState.Heavy;
        return GlobalBattleRules.LoadWeightState.Extreme;
    }

    public bool ConsumeGold(int amount)
    {
        if (totalGold >= amount) 
        { 
            totalGold -= amount; 
            return true; 
        }
        return false;
    }

    public bool ConsumeHpSafely(int amount)
    {
        if (currentHp > 1) 
        { 
            currentHp -= amount; 
            if (currentHp < 1) currentHp = 1; 
            return true; 
        }
        return false;
    }

    public bool HasSkillUpgradeEffect()
    {
        List<EquipmentData> equips = new List<EquipmentData>();
        if (equippedWeapon != null) equips.Add(equippedWeapon);
        if (equippedArmor != null && currentExtraLife > 0) equips.Add(equippedArmor);
        if (equippedAccessories != null) equips.AddRange(equippedAccessories);

        foreach (var eq in equips)
        {
            if (eq == null || eq.equipEffects == null) continue;
            foreach (var effect in eq.equipEffects)
            {
                if (effect is GlobalBattleRules.SkillUpgradeEquipEffect) return true;
            }
        }
        return false;
    }

    public int GetMaxItemCapacity()
    {
        int cap = 3; // 初始上限为3
        List<EquipmentData> equips = new List<EquipmentData>();
        if (equippedWeapon != null) equips.Add(equippedWeapon);
        if (equippedArmor != null && currentExtraLife > 0) equips.Add(equippedArmor);
        if (equippedAccessories != null) equips.AddRange(equippedAccessories);

        foreach (var eq in equips)
        {
            if (eq == null || eq.equipEffects == null) continue;
            foreach (var effect in eq.equipEffects)
            {
                if (effect is GlobalBattleRules.ItemCapacityEquipEffect capEffect)
                {
                    cap += capEffect.extraCapacity;
                }
            }
        }
        return cap;
    }

    public bool HasSkill(SkillData skillData)
    {
        if (skillData == null) return false;
        if (equippedAttackSkills != null && equippedAttackSkills.Exists(s => s != null && s.skillData == skillData)) return true;
        if (equippedDefendSkills != null && equippedDefendSkills.Exists(s => s != null && s.skillData == skillData)) return true;
        if (equippedSpecialSkills != null && equippedSpecialSkills.Exists(s => s != null && s.skillData == skillData)) return true;
        if (storageSkillsAndItems != null && storageSkillsAndItems.Exists(s => s != null && s.skillData == skillData)) return true;
        return false;
    }

    public bool HasEquipment(EquipmentData equipData)
    {
        if (equipData == null) return false;
        if (equippedWeapon == equipData || equippedArmor == equipData) return true;
        if (equippedAccessories != null && equippedAccessories.Contains(equipData)) return true;
        if (storageEquipments != null && storageEquipments.Contains(equipData)) return true;
        return false;
    }
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    private EquipmentData defaultEquippedWeapon;
    private EquipmentData defaultEquippedArmor;
    private List<EquipmentData> defaultEquippedAccessories = new List<EquipmentData>();
    private List<SkillSlot> defaultEquippedAttackSkills = new List<SkillSlot>();
    private List<SkillSlot> defaultEquippedDefendSkills = new List<SkillSlot>();
    private List<SkillSlot> defaultEquippedSpecialSkills = new List<SkillSlot>();
    private List<SkillSlot> defaultEquippedItems = new List<SkillSlot>();
    private List<EquipmentData> defaultStorageEquipments = new List<EquipmentData>();
    private List<SkillSlot> defaultStorageSkillsAndItems = new List<SkillSlot>();

    [Header("主菜单 UI (Main Menu UI)")]
    public GameObject mainMenuPanel;
    public UnityEngine.UI.Button startNewGameBtn;
    public UnityEngine.UI.Button continueGameBtn;

    [Header("时光神像特殊读档 UI (Time Statue UI)")]
    public GameObject specialSaveRestorePanel;
    public UnityEngine.UI.Button specialSaveConfirmBtn;
    public UnityEngine.UI.Button specialSaveCancelBtn;

    [Header("全局数据 (Global Data)")]
    public PlayerProfile playerProfile;
    public int initialGold = 20; // 玩家初始金币
    public List<LevelData> allLevels;
    public TaskDatabase taskDatabase;

    [Tooltip("按强度分级的全局敌人数据库")]
    public EnemyDifficultyDatabase enemyDatabase;

    [Header("核心管理器引用 (Managers Reference)")]
    public BattleManager battleManager;
    public LevelUIManager levelUIManager;
    public RestUIManager restUIManager;
    public BattleResultUI battleResultUI;
    public GameObject intermediateResultUI; // 过渡节点

    [Header("运行进度 (Runtime Progress)")]
    public int currentMainLevelIndex = 0;
    public int currentNodeIndex = 0;

    // 当前大关 AB 两组敌人（各3个）
    [HideInInspector] public List<RoleData> currentGroupA = new List<RoleData>();
    [HideInInspector] public List<RoleData> currentGroupB = new List<RoleData>();

    // 玩家选择后，当前进行中的组
    [HideInInspector] public List<RoleData> currentLevelEnemies = new List<RoleData>();
    [HideInInspector] public bool selectedGroupIsA = true;

    // 本关 AB 组各自抽到的额外奖励词条
    [HideInInspector] public LevelExtraRewardEntry currentGroupAExtraReward;
    [HideInInspector] public LevelExtraRewardEntry currentGroupBExtraReward;

    [Header("任务系统 (Task System)")]
    [HideInInspector] public bool isDoingTask = false;
    [HideInInspector] public TaskDifficulty currentTaskDifficulty;
    [HideInInspector] public LevelExtraRewardEntry taskEasyReward;
    [HideInInspector] public LevelExtraRewardEntry taskMediumReward;
    [HideInInspector] public LevelExtraRewardEntry taskHardReward;
    [HideInInspector] public LevelExtraRewardEntry taskExtremeReward;
    [HideInInspector] public bool isEasyTaskCompleted = false;
    [HideInInspector] public bool isMediumTaskCompleted = false;
    [HideInInspector] public bool isHardTaskCompleted = false;
    [HideInInspector] public bool isExtremeTaskCompleted = false;

    /// <summary>
    /// 玩家从关卡选择界面返回休息场景时为 true，
    /// 此时点击"继续"应回到关卡界面而非推进到下一关。
    /// </summary>
    [HideInInspector] public bool isReturnedFromLevelSelect = false;

    [HideInInspector] public List<SkillData> currentDojoSkills = new List<SkillData>();  // 常驻招式
    [HideInInspector] public List<SkillData> randDojoSkills   = new List<SkillData>();  // 随机招式

    // 武器商店 (运行时)
    [HideInInspector] public List<EquipmentData> permWeapons = new List<EquipmentData>();
    [HideInInspector] public List<EquipmentData> randWeapons = new List<EquipmentData>();
    // 防具商店 (运行时)
    [HideInInspector] public List<EquipmentData> permArmors = new List<EquipmentData>();
    [HideInInspector] public List<EquipmentData> randArmors = new List<EquipmentData>();
    // 饰品商店 (运行时)
    [HideInInspector] public List<EquipmentData> permAccessories = new List<EquipmentData>();
    [HideInInspector] public List<EquipmentData> randAccessories = new List<EquipmentData>();
    // 道具商店 (运行时)
    [HideInInspector] public List<SkillData> permItems = new List<SkillData>();
    [HideInInspector] public List<SkillData> randItems = new List<SkillData>();

    // ==========================================
    // Unity Lifecycle
    // ==========================================

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        // 移动端帧率设置：默认 Android 是 30fps，这里统一设为 60fps
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0; // 移动端关闭垂直同步，由 targetFrameRate 控制
    }

    private void Start()
    {
        InitializeDataDictionaries();

        // 捕获初始默认玩家配置以供重置新游戏使用
        if (playerProfile != null)
        {
            defaultEquippedWeapon = playerProfile.equippedWeapon;
            defaultEquippedArmor = playerProfile.equippedArmor;
            
            if (playerProfile.equippedAccessories != null)
                defaultEquippedAccessories = new List<EquipmentData>(playerProfile.equippedAccessories);
                
            if (playerProfile.equippedAttackSkills != null)
                defaultEquippedAttackSkills = DeepCopySkillSlotList(playerProfile.equippedAttackSkills);
                
            if (playerProfile.equippedDefendSkills != null)
                defaultEquippedDefendSkills = DeepCopySkillSlotList(playerProfile.equippedDefendSkills);
                
            if (playerProfile.equippedSpecialSkills != null)
                defaultEquippedSpecialSkills = DeepCopySkillSlotList(playerProfile.equippedSpecialSkills);
                
            if (playerProfile.equippedItems != null)
                defaultEquippedItems = DeepCopySkillSlotList(playerProfile.equippedItems);
                
            if (playerProfile.storageEquipments != null)
                defaultStorageEquipments = new List<EquipmentData>(playerProfile.storageEquipments);
                
            if (playerProfile.storageSkillsAndItems != null)
                defaultStorageSkillsAndItems = DeepCopySkillSlotList(playerProfile.storageSkillsAndItems);
        }

        if (intermediateResultUI != null)
        {
            UnityEngine.UI.Button[] buttons = intermediateResultUI.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            UnityEngine.UI.Button foundBtn = null;
            foreach (var btn in buttons)
            {
                if (btn.name.ToLower().Contains("continue") || btn.name.Contains("继续") || btn.name.ToLower().Contains("next"))
                {
                    foundBtn = btn;
                    break;
                }
            }
            if (foundBtn == null && buttons.Length > 0)
            {
                foundBtn = buttons[0];
            }

            if (foundBtn != null)
            {
                foundBtn.onClick.RemoveAllListeners();
                foundBtn.onClick.AddListener(ContinueFromIntermediateNode);
                Debug.Log($"[GameManager] Dynamically bound button '{foundBtn.name}' on intermediateResultUI to ContinueFromIntermediateNode.");
            }
            else
            {
                Debug.LogError("[GameManager] No button found on intermediateResultUI!");
            }
        }

        if (startNewGameBtn != null)
        {
            startNewGameBtn.onClick.AddListener(() => {
                if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
                StartNewGame();
            });
        }
        if (continueGameBtn != null)
        {
            continueGameBtn.onClick.AddListener(() => {
                if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
                LoadGame();
            });
        }

        if (specialSaveConfirmBtn != null)
        {
            specialSaveConfirmBtn.onClick.AddListener(() => {
                if (specialSaveRestorePanel != null) specialSaveRestorePanel.SetActive(false);
                ExecuteTimeTravelFlow();
            });
        }
        if (specialSaveCancelBtn != null)
        {
            specialSaveCancelBtn.onClick.AddListener(() => {
                if (specialSaveRestorePanel != null) specialSaveRestorePanel.SetActive(false);
                ExecuteDefaultDefeatFlow();
            });
        }

        if (mainMenuPanel != null)
        {
            mainMenuPanel.SetActive(true);
            RefreshMainMenuButtons();
        }
        else
        {
            StartNewGame();
        }
    }

    // ==========================================
    // Public Methods - Game Flow
    // ==========================================

    public void StartNewGame()
    {
        PlayerPrefs.DeleteKey("SwordMasterDuel_SpecialSaveData");
        PlayerPrefs.Save();

        // 恢复初始装备与技能库以彻底重置角色状态
        if (playerProfile != null)
        {
            playerProfile.equippedWeapon = defaultEquippedWeapon;
            playerProfile.equippedArmor = defaultEquippedArmor;
            playerProfile.equippedAccessories = new List<EquipmentData>(defaultEquippedAccessories);
            playerProfile.equippedAttackSkills = DeepCopySkillSlotList(defaultEquippedAttackSkills);
            playerProfile.equippedDefendSkills = DeepCopySkillSlotList(defaultEquippedDefendSkills);
            playerProfile.equippedSpecialSkills = DeepCopySkillSlotList(defaultEquippedSpecialSkills);
            playerProfile.equippedItems = DeepCopySkillSlotList(defaultEquippedItems);
            playerProfile.storageEquipments = new List<EquipmentData>(defaultStorageEquipments);
            playerProfile.storageSkillsAndItems = DeepCopySkillSlotList(defaultStorageSkillsAndItems);
            playerProfile.hasMassageBuff = false;
            playerProfile.hasPurchasedOpponentInfo = false;
            playerProfile.hasFeastBuff = false;
            playerProfile.merchantRefreshTimes = 0;
            playerProfile.shopLevel = 1;
        }

        playerProfile.level = 1;
        playerProfile.currentExp = 0;
        playerProfile.unallocatedPoints = 0;
        playerProfile.totalGold = initialGold;

        if (playerProfile.playerRoleAsset != null)
        {
            playerProfile.baseMaxLife = playerProfile.playerRoleAsset.maxBasicLife;
            playerProfile.baseMaxStamina = playerProfile.playerRoleAsset.maxStamina;
            playerProfile.vitality = playerProfile.playerRoleAsset.vitality;
            playerProfile.endurance = playerProfile.playerRoleAsset.endurance;
            playerProfile.baseStrength = playerProfile.playerRoleAsset.strength;
            playerProfile.baseMentality = playerProfile.playerRoleAsset.mentality;
        }
        else
        {
            playerProfile.baseMaxLife = 10;
            playerProfile.baseMaxStamina = 5;
            playerProfile.vitality = 0;
            playerProfile.endurance = 0;
            playerProfile.baseStrength = 0;
            playerProfile.baseMentality = 0;
        }

        playerProfile.currentHp = playerProfile.GetFinalMaxLife();
        playerProfile.currentStamina = playerProfile.GetFinalMaxStamina();
        playerProfile.currentExtraLife = playerProfile.equippedArmor != null ? playerProfile.equippedArmor.durability : 0;
        playerProfile.currentRestDays = playerProfile.maxRestDays;

        currentMainLevelIndex = 0;
        currentNodeIndex = 0;
        isEasyTaskCompleted = false;
        isMediumTaskCompleted = false;
        isHardTaskCompleted = false;
        isExtremeTaskCompleted = false;

        RollEnemiesForCurrentLevel();
        RefreshShopAndDojo();
        RollTaskRewards();
        EnterLevelNodeUI();
    }

    public void AdvanceToNextNode()
    {
        currentNodeIndex++;

        // 因为在 OnBattleResolution 里已经拦截了最后一场去调用 EndCurrentLevelGroup，
        // 这里理论上只会是前两场继续
        if (currentNodeIndex < 3) StartCombatNode();
    }

    public void AdvanceToNextMainLevel()
    {
        currentMainLevelIndex++;
        currentNodeIndex = 0;
        isEasyTaskCompleted = false;
        isMediumTaskCompleted = false;
        isHardTaskCompleted = false;
        isExtremeTaskCompleted = false;

        if (currentMainLevelIndex >= allLevels.Count) return;

        // 进入新关卡时，回复100%体力，重置护甲耐久
        playerProfile.currentStamina = playerProfile.GetFinalMaxStamina();
        playerProfile.currentExtraLife = playerProfile.equippedArmor != null ? playerProfile.equippedArmor.durability : 0;
        playerProfile.currentRestDays = playerProfile.maxRestDays;

        RollEnemiesForCurrentLevel();
        RefreshShopAndDojo();
        EnterLevelNodeUI();
    }

    /// <summary>
    /// 玩家在关卡UI选择A组或B组后调用，将对应组赋给 currentLevelEnemies 并开始第一场战斗。
    /// </summary>
    public void SelectGroupAndStartCombat(bool isGroupA)
    {
        selectedGroupIsA = isGroupA;
        currentLevelEnemies = isGroupA ? new List<RoleData>(currentGroupA) : new List<RoleData>(currentGroupB);
        currentNodeIndex = 0;

        levelUIManager.gameObject.SetActive(false);
        StartCombatNode();
    }

    public void StartCombatNode()
    {
        if (currentLevelEnemies == null || currentNodeIndex >= currentLevelEnemies.Count)
        {
            Debug.LogError($"战斗加载失败：当前敌人列表为空或越界。currentNodeIndex: {currentNodeIndex}");
            return;
        }

        RoleData currentEnemyData = currentLevelEnemies[currentNodeIndex];

        // 保证体力规则：
        if (playerProfile != null)
        {
            if (isDoingTask || currentNodeIndex == 0)
            {
                // 第一场战斗或任务战斗：体力直接全满
                playerProfile.currentStamina = playerProfile.GetFinalMaxStamina();
            }
            else
            {
                // 连战中的后续场次：延续上一场剩余体力，并根据自身的被动恢复属性进行恢复
                int recoverAmount = playerProfile.GetStaminaRecoverPerTurn();
                playerProfile.currentStamina = Mathf.Min(playerProfile.GetFinalMaxStamina(), playerProfile.currentStamina + recoverAmount);
                Debug.Log($"<color=cyan>[连战体力恢复] 延续上一场体力，加上被动恢复 {recoverAmount}，当前体力为：{playerProfile.currentStamina}/{playerProfile.GetFinalMaxStamina()}</color>");
            }
        }

        battleManager.gameObject.SetActive(true);
        battleManager.SetupNewBattle(playerProfile.playerRoleAsset, currentEnemyData);

        if (AudioManager.Instance != null)
        {
            if (currentMainLevelIndex == 7 && currentNodeIndex == 2 && !isDoingTask)
            {
                AudioManager.Instance.SwitchBGM(AudioManager.BgmType.Boss);
            }
            else
            {
                AudioManager.Instance.SwitchBGM(AudioManager.BgmType.Battle);
            }
        }
    }

    public void StartTaskBattle(TaskDifficulty difficulty)
    {
        if (taskDatabase == null) { Debug.LogError("TaskDatabase is null!"); return; }
        if (playerProfile.currentRestDays < 1) { Debug.LogWarning("天数不足！"); return; }

        var config = taskDatabase.GetConfig(difficulty);
        if (config == null || config.enemyPool.Count == 0) { Debug.LogError($"Task config for {difficulty} is invalid!"); return; }

        isDoingTask = true;
        currentTaskDifficulty = difficulty;
        playerProfile.currentRestDays -= 1;

        // 随机选择一个敌人
        RoleData enemyData = config.enemyPool[Random.Range(0, config.enemyPool.Count)];
        
        // 准备单场战斗环境
        currentLevelEnemies = new List<RoleData> { enemyData };
        currentNodeIndex = 0;

        if (restUIManager != null)
        {
            if (restUIManager.transitionUI != null) restUIManager.transitionUI.ForceClear();
            restUIManager.ClosePanel();
        }
        StartCombatNode();
    }

    // ==========================================
    // Public Methods - Battle Callbacks
    // ==========================================

    public void OnBattleResolution(bool isWin)
    {
        if (isDoingTask)
        {
            EndTaskBattle(isWin);
            return;
        }

        if (isWin)
        {
            SavePlayerBattleState();

            if (currentNodeIndex < 2)
            {
                // 还有下一场战斗，弹出过渡节点
                if (intermediateResultUI != null)
                {
                    intermediateResultUI.SetActive(true);
                }
                else
                {
                    AdvanceToNextNode();
                }
            }
            else
            {
                // 第3场打完，直接进入关卡结算
                EndCurrentLevelGroup();
            }
        }
        else
        {
            if (HasSpecialSave())
            {
                ShowSpecialSaveRestoreDialog();
            }
            else
            {
                ExecuteDefaultDefeatFlow();
            }
        }
    }

    private void ShowSpecialSaveRestoreDialog()
    {
        if (specialSaveRestorePanel != null)
        {
            specialSaveRestorePanel.SetActive(true);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayDefeatSound();
            }
        }
        else
        {
            ExecuteDefaultDefeatFlow();
        }
    }

    private void ExecuteTimeTravelFlow()
    {
        if (restUIManager != null)
        {
            restUIManager.gameObject.SetActive(true);
            if (restUIManager.transitionUI != null)
            {
                restUIManager.transitionUI.gameObject.SetActive(true);
                restUIManager.transitionUI.ShowTransition("神奇的事情发生了，时光倒流，你回到了决斗之前", onMaskFull: () =>
                {
                    LoadSpecialGame();
                    SaveGame(); // 写入自动存档槽
                });
            }
            else
            {
                LoadSpecialGame();
                SaveGame();
            }
        }
        else
        {
            LoadSpecialGame();
            SaveGame();
        }
    }

    private void ExecuteDefaultDefeatFlow()
    {
        Debug.Log("Game Over! 玩家阵亡。");
        int currentPlayCount = PlayerPrefs.GetInt("SwordMasterDuel_PlayCount", 1);
        PlayerPrefs.SetInt("SwordMasterDuel_PlayCount", currentPlayCount + 1);
        PlayerPrefs.Save();
        ClearSave();
        if (battleManager != null && battleManager.gameDefeatPanel != null)
        {
            battleManager.gameObject.SetActive(true);
            battleManager.gameDefeatPanel.SetActive(true);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayDefeatSound();
            }
        }
        else
        {
            ReturnToMainMenu();
        }
    }

    /// <summary>
    /// 供中间过渡节点的“继续”按钮调用，隐藏节点并开始下一场战斗。
    /// </summary>
    public void ContinueFromIntermediateNode()
    {
        if (intermediateResultUI != null) intermediateResultUI.SetActive(false);
        AdvanceToNextNode();
    }

    /// <summary>
    /// 供大结算弹窗（BattleResultUI）动画播完点击继续时调用，正式回到休息区。
    /// </summary>
    public void EnterRestFromBattleResult()
    {
        EnterRestUI();
    }

    public void OnBattleRetreat()
    {
        SavePlayerBattleState();
        if (isDoingTask) EndTaskBattle(false);
        else AdvanceToNextNode();
    }

    private void EndTaskBattle(bool isWin)
    {
        isDoingTask = false;
        
        if (isWin)
        {
            SavePlayerBattleState();
            
            if (currentTaskDifficulty == TaskDifficulty.Easy) isEasyTaskCompleted = true;
            else if (currentTaskDifficulty == TaskDifficulty.Medium) isMediumTaskCompleted = true;
            else if (currentTaskDifficulty == TaskDifficulty.Hard) isHardTaskCompleted = true;
            else if (currentTaskDifficulty == TaskDifficulty.Extreme) isExtremeTaskCompleted = true;
            
            // 任务战斗结束自动恢复护甲耐久（额外生命值）
            playerProfile.currentExtraLife = playerProfile.equippedArmor != null ? playerProfile.equippedArmor.durability : 0;
            
            var config = taskDatabase.GetConfig(currentTaskDifficulty);
            int oldLevel = playerProfile.level;
            int oldExp = playerProfile.currentExp;

            playerProfile.totalGold += config.goldReward;
            playerProfile.AddExp(config.expReward);

            // 抽取随机奖励（已预先确定并存储在 GameManager 中）
            LevelExtraRewardEntry extra = null;
            if (currentTaskDifficulty == TaskDifficulty.Easy) { extra = taskEasyReward; taskEasyReward = null; }
            else if (currentTaskDifficulty == TaskDifficulty.Medium) { extra = taskMediumReward; taskMediumReward = null; }
            else if (currentTaskDifficulty == TaskDifficulty.Hard) { extra = taskHardReward; taskHardReward = null; }
            else if (currentTaskDifficulty == TaskDifficulty.Extreme) { extra = taskExtremeReward; taskExtremeReward = null; }

            if (extra != null)
            {
                AwardLevelReward(extra);
            }

            SaveGame();

            if (battleResultUI != null)
            {
                battleResultUI.ShowResult(oldLevel, oldExp, config.expReward, config.goldReward, extra);
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayRewardPopupSound();
                }
            }
            else
            {
                EnterRestUI();
            }
        }
        else
        {
            // 失败：保留1点生命回到休息区，同时恢复护甲耐久
            playerProfile.currentHp = 1;
            playerProfile.currentStamina = 0;
            playerProfile.currentExtraLife = playerProfile.equippedArmor != null ? playerProfile.equippedArmor.durability : 0;
            Debug.Log("任务失败：玩家重伤返回休息区。");
            SaveGame();
            EnterRestUI();
        }
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void RollEnemiesForCurrentLevel()
    {
        if (enemyDatabase == null)
        {
            Debug.LogError("[GameManager] EnemyDifficultyDatabase 未赋值！请在 Inspector 中配置。");
            currentGroupA = new List<RoleData>();
            currentGroupB = new List<RoleData>();
            currentLevelEnemies = new List<RoleData>();
            return;
        }

        if (allLevels == null || allLevels.Count == 0)
        {
            Debug.LogError("[GameManager] allLevels is null or empty!");
            return;
        }

        if (currentMainLevelIndex < 0 || currentMainLevelIndex >= allLevels.Count)
        {
            Debug.LogError($"[GameManager] currentMainLevelIndex {currentMainLevelIndex} is out of bounds (allLevels count: {allLevels.Count}). clamping to last level.");
            currentMainLevelIndex = Mathf.Clamp(currentMainLevelIndex, 0, allLevels.Count - 1);
        }

        LevelData currentLevel = allLevels[currentMainLevelIndex];
        currentGroupA = new List<RoleData>();
        currentGroupB = new List<RoleData>();

        // 生成 A 组（3个节点）
        for (int i = 0; i < 3; i++)
        {
            int difficulty = currentLevel.GetGroupANodeDifficulty(i);
            RoleData enemy = enemyDatabase.GetRandomEnemy(difficulty);
            if (enemy != null)
            {
                currentGroupA.Add(enemy);
                Debug.Log($"<color=orange>[A组 敌人生成] 节点{i + 1} 强度{difficulty} → {enemy.roleName}</color>");
            }
            else
            {
                Debug.LogError($"[GameManager] A组节点{i + 1} 强度{difficulty} 的敌人池为空！");
            }
        }

        // 生成 B 组（3个节点）
        for (int i = 0; i < 3; i++)
        {
            int difficulty = currentLevel.GetGroupBNodeDifficulty(i);
            RoleData enemy = enemyDatabase.GetRandomEnemy(difficulty);
            if (enemy != null)
            {
                currentGroupB.Add(enemy);
                Debug.Log($"<color=cyan>[B组 敌人生成] 节点{i + 1} 强度{difficulty} → {enemy.roleName}</color>");
            }
            else
            {
                Debug.LogError($"[GameManager] B组节点{i + 1} 强度{difficulty} 的敌人池为空！");
            }
        }

        // ── 为 AB 组各抽取额外奖励（保证不重复，池只有1项时相同）──
        RollExtraRewards(currentLevel);
    }

    /// <summary>
    /// 从当前关卡的额外奖励池中为 A 组、B 组各抽一项。
    /// A 先随机；B 从剩余中随机（池≤1项时两组相同）。
    /// </summary>
    private void RollExtraRewards(LevelData levelData)
    {
        currentGroupAExtraReward = null;
        currentGroupBExtraReward = null;

        var pool = levelData.extraRewardPool;
        if (pool == null || pool.Count == 0)
        {
            Debug.LogWarning("[GameManager] 额外奖励池为空，本关无额外奖励。");
            return;
        }

        // 过滤掉玩家已经持有的技能与装备
        List<LevelExtraRewardEntry> validPool = new List<LevelExtraRewardEntry>();
        foreach (var entry in pool)
        {
            if (entry == null) continue;
            if (entry.rewardType == LevelExtraRewardEntry.RewardType.Skill && entry.skill != null)
            {
                if (playerProfile.HasSkill(entry.skill)) continue;
            }
            if (entry.rewardType == LevelExtraRewardEntry.RewardType.Equipment && entry.equipment != null)
            {
                if (playerProfile.HasEquipment(entry.equipment)) continue;
            }
            validPool.Add(entry);
        }

        // 如果全部被过滤了，则退回原池避免越界
        if (validPool.Count == 0)
        {
            validPool = new List<LevelExtraRewardEntry>(pool);
        }

        // A 组：从完整池随机
        int idxA = Random.Range(0, validPool.Count);
        currentGroupAExtraReward = validPool[idxA];

        // B 组：从剩余项目中随机（池只有1项则与 A 相同）
        if (validPool.Count >= 2)
        {
            // 构建不包含 A 那项的候选列表
            List<LevelExtraRewardEntry> remaining = new List<LevelExtraRewardEntry>(validPool);
            remaining.RemoveAt(idxA);
            int idxB = Random.Range(0, remaining.Count);
            currentGroupBExtraReward = remaining[idxB];
        }
        else
        {
            currentGroupBExtraReward = validPool[0];
        }

        Debug.Log($"<color=orange>[奖励抽签] A组额外奖励: {currentGroupAExtraReward?.GetDisplayName() ?? "无"}</color>");
        Debug.Log($"<color=cyan>[奖励抽签] B组额外奖励: {currentGroupBExtraReward?.GetDisplayName() ?? "无"}</color>");
    }

    public void RollTaskRewards()
    {
        if (taskDatabase == null) 
        { 
            Debug.LogError("TaskDatabase is null, cannot roll task rewards!"); 
            return; 
        }

        taskEasyReward = RollSingleTaskReward(TaskDifficulty.Easy);
        taskMediumReward = RollSingleTaskReward(TaskDifficulty.Medium);
        taskHardReward = RollSingleTaskReward(TaskDifficulty.Hard);
        taskExtremeReward = RollSingleTaskReward(TaskDifficulty.Extreme);

        Debug.Log($"[任务奖励刷新] 简单:{taskEasyReward?.GetDisplayName() ?? "无"}, 中等:{taskMediumReward?.GetDisplayName() ?? "无"}, 困难:{taskHardReward?.GetDisplayName() ?? "无"}, 极难:{taskExtremeReward?.GetDisplayName() ?? "无"}");
    }

    private LevelExtraRewardEntry RollSingleTaskReward(TaskDifficulty difficulty)
    {
        var config = taskDatabase.GetConfig(difficulty);
        if (config == null || config.rewardPool == null || config.rewardPool.Count == 0) return null;

        // 过滤已拥有的技能与装备 (去重)
        List<LevelExtraRewardEntry> validPool = new List<LevelExtraRewardEntry>();
        foreach (var entry in config.rewardPool)
        {
            if (entry == null) continue;
            if (entry.rewardType == LevelExtraRewardEntry.RewardType.Skill && entry.skill != null)
            {
                if (playerProfile.HasSkill(entry.skill)) continue;
            }
            if (entry.rewardType == LevelExtraRewardEntry.RewardType.Equipment && entry.equipment != null)
            {
                if (playerProfile.HasEquipment(entry.equipment)) continue;
            }
            validPool.Add(entry);
        }

        if (validPool.Count == 0)
        {
            validPool = new List<LevelExtraRewardEntry>(config.rewardPool);
        }

        return validPool[Random.Range(0, validPool.Count)];
    }

    private void RefreshShopAndDojo()
    {
        if (restUIManager == null)
        {
            restUIManager = FindObjectOfType<RestUIManager>(true);
            if (restUIManager != null)
            {
                Debug.Log("[RefreshShopAndDojo] restUIManager was null, successfully found it using FindObjectOfType.");
            }
        }

        if (restUIManager == null)
        {
            Debug.LogError("[RefreshShopAndDojo] restUIManager is null! Cannot refresh shop and dojo.");
            return;
        }

        if (restUIManager.currentShopConfig == null)
        {
            Debug.LogError("[RefreshShopAndDojo] restUIManager.currentShopConfig is null! Cannot refresh shop and dojo.");
            return;
        }

        var shopConfig = restUIManager.currentShopConfig;
        var dojo = shopConfig.dojoSkillShop;

        // 1. 道场常驻招式
        currentDojoSkills = dojo.permanentSkills != null
            ? new List<SkillData>(dojo.permanentSkills)
            : new List<SkillData>();

        // 2. 道场随机招式（每大关刷新，设置为 true 确保大关刷新后玩家看到不同的商品）
        randDojoSkills = RollRandomSkills(dojo.randomSkillsPool, randDojoSkills, 2, true);

        // 3. 刷新所有分类商店 (设置为 true 确保大关刷新后武器/防具/饰品/道具发生变化)
        RefreshAllCategorizedShops(true);

        Debug.Log($"[RefreshShopAndDojo] Refreshed Shop & Dojo items for level index: {currentMainLevelIndex}. RandWeapons: {randWeapons.Count}, RandArmors: {randArmors.Count}, RandAccessories: {randAccessories.Count}, RandItems: {randItems.Count}");
    }

    public bool ManualRefreshShop()
    {
        if (restUIManager == null || restUIManager.currentShopConfig == null) return false;
        var shopConfig = restUIManager.currentShopConfig;

        if (playerProfile.ConsumeGold(shopConfig.refreshCost))
        {
            RefreshAllCategorizedShops(true);
            return true;
        }
        return false;
    }

    public void RefreshTravelMerchantProducts()
    {
        if (restUIManager == null || restUIManager.currentShopConfig == null) return;
        var shopConfig = restUIManager.currentShopConfig;
        var dojo = shopConfig.dojoSkillShop;

        randDojoSkills = RollRandomSkills(dojo.randomSkillsPool, randDojoSkills, 2, true);
        RefreshAllCategorizedShops(true);
    }

    public void RefreshAllCategorizedShops(bool ensureDifferent)
    {
        var config = restUIManager.currentShopConfig;

        // 武器
        permWeapons = new List<EquipmentData>(config.weaponShop.permanentEquips);
        if (playerProfile.shopLevel >= 2 && config.weaponShop.permanentEquips2 != null)
        {
            permWeapons.AddRange(config.weaponShop.permanentEquips2);
        }
        randWeapons = RollRandomEquips(config.weaponShop.randomEquipsPool, randWeapons, 2, ensureDifferent);

        // 防具
        permArmors = new List<EquipmentData>(config.armorShop.permanentEquips);
        if (playerProfile.shopLevel >= 2 && config.armorShop.permanentEquips2 != null)
        {
            permArmors.AddRange(config.armorShop.permanentEquips2);
        }
        randArmors = RollRandomEquips(config.armorShop.randomEquipsPool, randArmors, 2, ensureDifferent);

        // 饰品
        permAccessories = new List<EquipmentData>(config.accessoryShop.permanentEquips);
        if (playerProfile.shopLevel >= 2 && config.accessoryShop.permanentEquips2 != null)
        {
            permAccessories.AddRange(config.accessoryShop.permanentEquips2);
        }
        randAccessories = RollRandomEquips(config.accessoryShop.randomEquipsPool, randAccessories, 2, ensureDifferent);

        // 道具
        permItems = new List<SkillData>(config.itemShop.permanentItems);
        if (playerProfile.shopLevel >= 2 && config.itemShop.permanentItems2 != null)
        {
            permItems.AddRange(config.itemShop.permanentItems2);
        }
        randItems = RollRandomSkills(config.itemShop.randomItemsPool, randItems, 2, ensureDifferent);
        
        Debug.Log("所有分类商店商品已刷新 (直接类型)");
    }

    private List<EquipmentData> RollRandomEquips(List<EquipmentData> pool, List<EquipmentData> current, int count, bool ensureDifferent)
    {
        if (pool == null || pool.Count == 0) return new List<EquipmentData>();
        
        // 过滤掉玩家已持有的装备
        List<EquipmentData> workingPool = new List<EquipmentData>();
        foreach (var eq in pool)
        {
            if (eq == null) continue;
            if (playerProfile != null && playerProfile.HasEquipment(eq)) continue;
            workingPool.Add(eq);
        }

        // 若所有装备都已持有，fallback 恢复使用 pool 的所有非空元素，保证有货可卖
        if (workingPool.Count == 0)
        {
            workingPool = pool.FindAll(eq => eq != null);
        }

        int finalCount = Mathf.Min(count, workingPool.Count);
        if (ensureDifferent && workingPool.Count > finalCount)
        {
            foreach (var item in current) workingPool.Remove(item);
        }
        List<EquipmentData> result = new List<EquipmentData>();
        for (int i = 0; i < finalCount && workingPool.Count > 0; i++)
        {
            int idx = Random.Range(0, workingPool.Count);
            result.Add(workingPool[idx]);
            workingPool.RemoveAt(idx);
        }
        return result;
    }

    private List<SkillData> RollRandomSkills(List<SkillData> pool, List<SkillData> current, int count, bool ensureDifferent)
    {
        if (pool == null || pool.Count == 0) return new List<SkillData>();
        
        // 过滤掉已持有的技能（注意：道具允许重复，所以不予过滤）
        List<SkillData> workingPool = new List<SkillData>();
        foreach (var skill in pool)
        {
            if (skill == null) continue;
            if (skill.skillType != SkillType.Item && playerProfile != null && playerProfile.HasSkill(skill))
            {
                continue;
            }
            workingPool.Add(skill);
        }

        // 若所有技能都已持有，fallback 恢复使用 pool 的所有非空元素，保证有货可卖
        if (workingPool.Count == 0)
        {
            workingPool = pool.FindAll(s => s != null);
        }

        int finalCount = Mathf.Min(count, workingPool.Count);
        if (ensureDifferent && workingPool.Count > finalCount)
        {
            foreach (var item in current) workingPool.Remove(item);
        }
        List<SkillData> result = new List<SkillData>();
        for (int i = 0; i < finalCount && workingPool.Count > 0; i++)
        {
            int idx = Random.Range(0, workingPool.Count);
            result.Add(workingPool[idx]);
            workingPool.RemoveAt(idx);
        }
        return result;
    }

    private void SavePlayerBattleState()
    {
        playerProfile.currentHp = battleManager.playerEntity.currentBasicLife;
        playerProfile.currentStamina = battleManager.playerEntity.currentStamina;
        playerProfile.currentExtraLife = battleManager.playerEntity.currentExtraLife;
    }

    private void EnterLevelNodeUI()
    {
        if (allLevels == null || allLevels.Count == 0)
        {
            Debug.LogError("[GameManager] allLevels is null or empty!");
            ReturnToMainMenu();
            return;
        }

        if (currentMainLevelIndex < 0 || currentMainLevelIndex >= allLevels.Count)
        {
            Debug.LogError($"[GameManager] currentMainLevelIndex {currentMainLevelIndex} is out of bounds! allLevels count is {allLevels.Count}. returning to main menu.");
            ReturnToMainMenu();
            return;
        }

        if (currentGroupA == null || currentGroupA.Count == 0) RollEnemiesForCurrentLevel();

        battleManager.gameObject.SetActive(false);
        LevelData currentLevel = allLevels[currentMainLevelIndex];
        levelUIManager.UpdateAndShow(currentLevel, currentGroupA, currentGroupB,
                                     currentGroupAExtraReward, currentGroupBExtraReward);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.None);
        }
    }

    private void EndCurrentLevelGroup()
    {
        if (allLevels == null || allLevels.Count == 0)
        {
            Debug.LogError("[GameManager] allLevels is null or empty!");
            ReturnToMainMenu();
            return;
        }

        if (currentMainLevelIndex < 0 || currentMainLevelIndex >= allLevels.Count)
        {
            Debug.LogError($"[GameManager] currentMainLevelIndex {currentMainLevelIndex} is out of bounds in EndCurrentLevelGroup! Returning to main menu.");
            ReturnToMainMenu();
            return;
        }

        LevelData currentLevel = allLevels[currentMainLevelIndex];
        string groupLabel = selectedGroupIsA ? "A" : "B";

        int oldLevel = playerProfile.level;
        int oldExp = playerProfile.currentExp;

        // ── 基础奖励 ──
        int finalGold = currentLevel.baseGoldReward;
        int finalExp  = currentLevel.baseExpReward;

        int goldBonusPct = 0;
        int expBonusPct = 0;

        // 扫描饰品奖励加成
        if (playerProfile.equippedAccessories != null)
        {
            foreach (var acc in playerProfile.equippedAccessories)
            {
                if (acc == null || acc.equipEffects == null) continue;
                foreach (var effect in acc.equipEffects)
                {
                    if (effect is GlobalBattleRules.RewardModifierEquipEffect rewardMod)
                    {
                        if (rewardMod.isGold) goldBonusPct += rewardMod.bonusAmount;
                        else expBonusPct += rewardMod.bonusAmount;
                    }
                }
            }
        }

        if (goldBonusPct > 0)
        {
            finalGold += Mathf.RoundToInt(currentLevel.baseGoldReward * (goldBonusPct / 100f));
        }

        if (expBonusPct > 0)
        {
            finalExp += Mathf.RoundToInt(currentLevel.baseExpReward * (expBonusPct / 100f));
        }

        playerProfile.totalGold += finalGold;
        playerProfile.AddExp(finalExp);
        Debug.Log($"<color=lime>[关卡结算] 基础奖励：+{finalGold}金币 +{finalExp}经验</color>");

        // ── 额外奖励（本关已在生成时抽好的词条）──
        LevelExtraRewardEntry extra = selectedGroupIsA ? currentGroupAExtraReward : currentGroupBExtraReward;

        if (extra != null)
        {
            AwardLevelReward(extra);
        }

        // 推进大关卡索引
        currentMainLevelIndex++;
        currentNodeIndex = 0;
        isEasyTaskCompleted = false;
        isMediumTaskCompleted = false;
        isHardTaskCompleted = false;
        isExtremeTaskCompleted = false;
        playerProfile.hasPurchasedOpponentInfo = false;
        playerProfile.hasFeastBuff = false;
        playerProfile.merchantRefreshTimes = 0;

        if (currentMainLevelIndex >= allLevels.Count)
        {
            // 通过所有关卡，游戏胜利！
            int currentPlayCount = PlayerPrefs.GetInt("SwordMasterDuel_PlayCount", 1);
            PlayerPrefs.SetInt("SwordMasterDuel_PlayCount", currentPlayCount + 1);
            PlayerPrefs.Save();
            ClearSave();
            
            // 直接显示胜利面板，不用经过结算奖励弹窗
            if (battleManager != null && battleManager.gameVictoryPanel != null)
            {
                battleManager.gameObject.SetActive(true);
                battleManager.gameVictoryPanel.SetActive(true);
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayVictorySound();
                }
            }
            else
            {
                ReturnToMainMenu();
            }
            return;
        }

        // 否则进入下一个关卡的准备阶段（天数重置、敌人与商店预先生成）
        playerProfile.currentStamina = playerProfile.GetFinalMaxStamina();
        playerProfile.currentExtraLife = playerProfile.equippedArmor != null ? playerProfile.equippedArmor.durability : 0;
        playerProfile.currentRestDays = playerProfile.maxRestDays;

        RollEnemiesForCurrentLevel();
        RefreshShopAndDojo();
        RollTaskRewards();

        // 此时通关并准备好下一关环境，立刻存档！
        SaveGame();

        if (battleResultUI != null)
        {
            battleResultUI.continueBtn.onClick.RemoveAllListeners();
            battleResultUI.continueBtn.onClick.AddListener(() => {
                battleResultUI.gameObject.SetActive(false);
                EnterRestFromBattleResult();
            });
            battleResultUI.ShowResult(oldLevel, oldExp, finalExp, finalGold, extra);
            
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayRewardPopupSound();
            }
        }
        else
        {
            EnterRestUI();
        }
    }

    /// <summary>
    /// 由关卡选择界面的"返回休息"按钮调用（第一关不可用）。
    /// 标记来源为关卡界面，进入休息场景后"继续"时会回到当前关卡而非推进到下一关。
    /// </summary>
    public void EnterRestFromLevelUI()
    {
        isReturnedFromLevelSelect = true;
        EnterRestUI();
    }

    /// <summary>
    /// 由 RestUIManager 在 isReturnedFromLevelSelect=true 时调用：
    /// 清除标志位并重新显示当前关卡选择界面（不重新抽敌人和奖励）。
    /// </summary>
    public void ReturnToLevelUIFromRest()
    {
        if (allLevels == null || allLevels.Count == 0)
        {
            Debug.LogError("[GameManager] allLevels is null or empty!");
            ReturnToMainMenu();
            return;
        }

        if (currentMainLevelIndex < 0 || currentMainLevelIndex >= allLevels.Count)
        {
            Debug.LogError($"[GameManager] currentMainLevelIndex {currentMainLevelIndex} is out of bounds in ReturnToLevelUIFromRest! Returning to main menu.");
            ReturnToMainMenu();
            return;
        }

        isReturnedFromLevelSelect = false;
        battleManager.gameObject.SetActive(false);
        LevelData currentLevel = allLevels[currentMainLevelIndex];
        levelUIManager.UpdateAndShow(currentLevel, currentGroupA, currentGroupB,
                                     currentGroupAExtraReward, currentGroupBExtraReward);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.None);
        }
    }

    private void EnterRestUI()
    {
        battleManager.gameObject.SetActive(false);
        levelUIManager.gameObject.SetActive(false);
        restUIManager.ShowPanel();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopSFX();
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.Default);
        }
    }

    private void AwardLevelReward(LevelExtraRewardEntry extra)
    {
        if (extra == null) return;

        if (extra.rewardType == LevelExtraRewardEntry.RewardType.Equipment && extra.equipment != null)
        {
            EquipmentData equip = extra.equipment;
            bool equipped = false;

            if (equip.equipType == EquipmentType.Weapon && playerProfile.equippedWeapon == null)
            {
                playerProfile.equippedWeapon = equip;
                equipped = true;
            }
            else if (equip.equipType == EquipmentType.Armor && playerProfile.equippedArmor == null)
            {
                playerProfile.equippedArmor = equip;
                playerProfile.currentExtraLife = equip.durability;
                equipped = true;
            }
            else if (equip.equipType == EquipmentType.Accessory)
            {
                int emptyIdx = -1;
                for (int i = 0; i < 2; i++)
                {
                    if (i >= playerProfile.equippedAccessories.Count || playerProfile.equippedAccessories[i] == null)
                    {
                        emptyIdx = i;
                        break;
                    }
                }
                if (emptyIdx != -1)
                {
                    while (playerProfile.equippedAccessories.Count <= emptyIdx) playerProfile.equippedAccessories.Add(null);
                    playerProfile.equippedAccessories[emptyIdx] = equip;
                    equipped = true;
                }
            }

            if (!equipped)
            {
                playerProfile.storageEquipments.Add(equip);
                Debug.Log($"<color=yellow>[奖励结算] 槽位已满或不匹配，{equip.equipName} 放入仓库</color>");
            }
            else
            {
                Debug.Log($"<color=lime>[奖励结算] 自动装备：{equip.equipName}</color>");
            }
        }
        else if (extra.rewardType == LevelExtraRewardEntry.RewardType.Item && extra.item != null)
        {
            SkillData item = extra.item;
            int qty = extra.quantity;
            if (qty <= 0) qty = 1;
            int maxCap = playerProfile.GetMaxItemCapacity();

            SkillSlot existingEquip = playerProfile.equippedItems.Find(s => s != null && s.skillData == item);
            SkillSlot existingStorage = playerProfile.storageSkillsAndItems.Find(s => s != null && s.skillData == item);

            if (existingEquip != null)
            {
                existingEquip.quantity = Mathf.Min(existingEquip.quantity + qty, maxCap);
                Debug.Log($"<color=lime>[奖励结算] 已有装备道具叠加：{item.skillName} ×{qty}</color>");
            }
            else if (existingStorage != null)
            {
                existingStorage.quantity = Mathf.Min(existingStorage.quantity + qty, maxCap);
                Debug.Log($"<color=lime>[奖励结算] 已有仓库道具叠加：{item.skillName} ×{qty}</color>");
            }
            else
            {
                int emptyIdx = -1;
                for (int i = 0; i < 4; i++)
                {
                    // 检查 i 是否超出 Count，或者该位置为 null，或者该位置的 skillData 为空
                    if (i >= playerProfile.equippedItems.Count || playerProfile.equippedItems[i] == null || playerProfile.equippedItems[i].skillData == null)
                    {
                        emptyIdx = i;
                        break;
                    }
                }

                if (emptyIdx != -1)
                {
                    while (playerProfile.equippedItems.Count <= emptyIdx) playerProfile.equippedItems.Add(null);
                    playerProfile.equippedItems[emptyIdx] = new SkillSlot { skillData = item, level = 1, quantity = Mathf.Min(qty, maxCap) };
                    Debug.Log($"<color=lime>[奖励结算] 自动装备道具到槽位{emptyIdx + 1}：{item.skillName}</color>");
                }
                else
                {
                    playerProfile.storageSkillsAndItems.Add(new SkillSlot { skillData = item, level = 1, quantity = Mathf.Min(qty, maxCap) });
                    Debug.Log($"<color=yellow>[奖励结算] 道具槽已满，{item.skillName} 放入仓库</color>");
                }
            }
        }
        else if (extra.rewardType == LevelExtraRewardEntry.RewardType.Skill && extra.skill != null)
        {
            SkillData skill = extra.skill;
            int level = extra.skillLevel;
            
            bool equipped = false;
            List<SkillSlot> targetList = null;

            if (skill.skillType == SkillType.Attack)
            {
                targetList = playerProfile.equippedAttackSkills;
            }
            else if (skill.skillType == SkillType.Defend || skill.skillType == SkillType.Dodge)
            {
                targetList = playerProfile.equippedDefendSkills;
            }
            else if (skill.skillType == SkillType.Special)
            {
                targetList = playerProfile.equippedSpecialSkills;
            }

            if (targetList != null)
            {
                int emptyIdx = -1;
                for (int i = 0; i < 4; i++)
                {
                    if (i >= targetList.Count || targetList[i] == null || targetList[i].skillData == null)
                    {
                        emptyIdx = i;
                        break;
                    }
                }

                if (emptyIdx != -1)
                {
                    while (targetList.Count <= emptyIdx) targetList.Add(null);
                    targetList[emptyIdx] = new SkillSlot { skillData = skill, level = level, quantity = 1 };
                    equipped = true;
                    Debug.Log($"<color=lime>[奖励结算] 自动装备技能到槽位{emptyIdx + 1}：{skill.skillName} (Lv.{level})</color>");
                }
            }

            if (!equipped)
            {
                playerProfile.storageSkillsAndItems.Add(new SkillSlot { skillData = skill, level = level, quantity = 1 });
                Debug.Log($"<color=yellow>[奖励结算] 槽位已满，{skill.skillName} (Lv.{level}) 放入仓库</color>");
            }
        }
    }

    public void EnterLevelNodeUIFromRest()
    {
        EnterLevelNodeUI();
    }

    // ==========================================
    // Save / Load System & Dictionaries Registry
    // ==========================================

    private Dictionary<string, EquipmentData> allEquipsDict = new Dictionary<string, EquipmentData>();
    private Dictionary<string, SkillData> allSkillsDict = new Dictionary<string, SkillData>();
    private Dictionary<string, RoleData> allRolesDict = new Dictionary<string, RoleData>();

    public void InitializeDataDictionaries()
    {
        allEquipsDict.Clear();
        allSkillsDict.Clear();
        allRolesDict.Clear();

        if (playerProfile != null)
        {
            RegisterRole(playerProfile.playerRoleAsset);
            RegisterEquip(playerProfile.equippedWeapon);
            RegisterEquip(playerProfile.equippedArmor);
            if (playerProfile.equippedAccessories != null)
            {
                foreach (var acc in playerProfile.equippedAccessories) RegisterEquip(acc);
            }
            if (playerProfile.storageEquipments != null)
            {
                foreach (var eq in playerProfile.storageEquipments) RegisterEquip(eq);
            }
            RegisterSkillSlotList(playerProfile.equippedAttackSkills);
            RegisterSkillSlotList(playerProfile.equippedDefendSkills);
            RegisterSkillSlotList(playerProfile.equippedSpecialSkills);
            RegisterSkillSlotList(playerProfile.equippedItems);
            RegisterSkillSlotList(playerProfile.storageSkillsAndItems);
        }

        if (allLevels != null)
        {
            foreach (var lvl in allLevels)
            {
                if (lvl == null) continue;
                RegisterRewardList(lvl.extraRewardPool);
            }
        }

        if (enemyDatabase != null && enemyDatabase.tiers != null)
        {
            foreach (var tier in enemyDatabase.tiers)
            {
                if (tier != null) RegisterRoleList(tier.enemies);
            }
        }

        if (taskDatabase != null)
        {
            foreach (TaskDifficulty diff in System.Enum.GetValues(typeof(TaskDifficulty)))
            {
                var cfg = taskDatabase.GetConfig(diff);
                if (cfg != null)
                {
                    RegisterRoleList(cfg.enemyPool);
                    RegisterRewardList(cfg.rewardPool);
                }
            }
        }

        if (restUIManager != null && restUIManager.currentShopConfig != null)
        {
            var shop = restUIManager.currentShopConfig;
            if (shop.weaponShop != null)
            {
                RegisterEquipList(shop.weaponShop.permanentEquips);
                RegisterEquipList(shop.weaponShop.randomEquipsPool);
            }
            if (shop.armorShop != null)
            {
                RegisterEquipList(shop.armorShop.permanentEquips);
                RegisterEquipList(shop.armorShop.randomEquipsPool);
            }
            if (shop.accessoryShop != null)
            {
                RegisterEquipList(shop.accessoryShop.permanentEquips);
                RegisterEquipList(shop.accessoryShop.randomEquipsPool);
            }
            if (shop.itemShop != null)
            {
                RegisterSkillList(shop.itemShop.permanentItems);
                RegisterSkillList(shop.itemShop.randomItemsPool);
            }
            if (shop.dojoSkillShop != null)
            {
                RegisterSkillList(shop.dojoSkillShop.permanentSkills);
                RegisterSkillList(shop.dojoSkillShop.randomSkillsPool);
            }
        }
    }

    private void RegisterEquip(EquipmentData eq)
    {
        if (eq != null && !string.IsNullOrEmpty(eq.name) && !allEquipsDict.ContainsKey(eq.name))
            allEquipsDict[eq.name] = eq;
    }

    private void RegisterSkill(SkillData sk)
    {
        if (sk != null && !string.IsNullOrEmpty(sk.name) && !allSkillsDict.ContainsKey(sk.name))
            allSkillsDict[sk.name] = sk;
    }

    private void RegisterRole(RoleData rd)
    {
        if (rd != null && !string.IsNullOrEmpty(rd.name) && !allRolesDict.ContainsKey(rd.name))
        {
            allRolesDict[rd.name] = rd;
            if (rd.npcSkills != null)
            {
                foreach (var skillCfg in rd.npcSkills)
                {
                    if (skillCfg != null && skillCfg.skillSlot != null) 
                        RegisterSkill(skillCfg.skillSlot.skillData);
                }
            }
        }
    }

    private void RegisterEquipList(List<EquipmentData> list)
    {
        if (list == null) return;
        foreach (var eq in list) RegisterEquip(eq);
    }

    private void RegisterSkillList(List<SkillData> list)
    {
        if (list == null) return;
        foreach (var sk in list) RegisterSkill(sk);
    }

    private void RegisterRoleList(List<RoleData> list)
    {
        if (list == null) return;
        foreach (var rd in list) RegisterRole(rd);
    }

    private void RegisterSkillSlotList(List<SkillSlot> list)
    {
        if (list == null) return;
        foreach (var slot in list)
        {
            if (slot != null) RegisterSkill(slot.skillData);
        }
    }

    private void RegisterRewardList(List<LevelExtraRewardEntry> list)
    {
        if (list == null) return;
        foreach (var entry in list)
        {
            if (entry == null) continue;
            if (entry.rewardType == LevelExtraRewardEntry.RewardType.Equipment) RegisterEquip(entry.equipment);
            else if (entry.rewardType == LevelExtraRewardEntry.RewardType.Item) RegisterSkill(entry.item);
        }
    }

    private List<SkillSlotSaveData> ToSaveDataList(List<SkillSlot> slots)
    {
        var list = new List<SkillSlotSaveData>();
        if (slots == null) return list;
        foreach (var slot in slots)
        {
            if (slot == null)
            {
                list.Add(null);
                continue;
            }
            list.Add(new SkillSlotSaveData
            {
                skillDataName = slot.skillData != null ? slot.skillData.name : "",
                level = slot.level,
                quantity = slot.quantity
            });
        }
        return list;
    }

    private List<SkillSlot> FromSaveDataList(List<SkillSlotSaveData> saveDataList)
    {
        var list = new List<SkillSlot>();
        if (saveDataList == null) return list;
        foreach (var sd in saveDataList)
        {
            if (sd == null || string.IsNullOrEmpty(sd.skillDataName))
            {
                list.Add(null);
                continue;
            }
            allSkillsDict.TryGetValue(sd.skillDataName, out var skill);
            list.Add(new SkillSlot
            {
                skillData = skill,
                level = sd.level,
                quantity = sd.quantity
            });
        }
        return list;
    }

    private LevelExtraRewardSaveData ToSaveData(LevelExtraRewardEntry entry)
    {
        if (entry == null) return null;
        string nameStr = "";
        if (entry.rewardType == LevelExtraRewardEntry.RewardType.Equipment)
            nameStr = entry.equipment != null ? entry.equipment.name : "";
        else if (entry.rewardType == LevelExtraRewardEntry.RewardType.Item)
            nameStr = entry.item != null ? entry.item.name : "";
        else if (entry.rewardType == LevelExtraRewardEntry.RewardType.Skill)
            nameStr = entry.skill != null ? entry.skill.name : "";

        return new LevelExtraRewardSaveData
        {
            rewardType = (int)entry.rewardType,
            assetName = nameStr,
            quantity = entry.quantity,
            skillLevel = entry.skillLevel
        };
    }

    private LevelExtraRewardEntry FromSaveData(LevelExtraRewardSaveData sd)
    {
        if (sd == null || string.IsNullOrEmpty(sd.assetName)) return null;
        var entry = new LevelExtraRewardEntry
        {
            rewardType = (LevelExtraRewardEntry.RewardType)sd.rewardType,
            quantity = sd.quantity,
            skillLevel = sd.skillLevel
        };
        if (entry.rewardType == LevelExtraRewardEntry.RewardType.Equipment)
        {
            allEquipsDict.TryGetValue(sd.assetName, out var eq);
            entry.equipment = eq;
        }
        else if (entry.rewardType == LevelExtraRewardEntry.RewardType.Item)
        {
            allSkillsDict.TryGetValue(sd.assetName, out var sk);
            entry.item = sk;
        }
        else if (entry.rewardType == LevelExtraRewardEntry.RewardType.Skill)
        {
            allSkillsDict.TryGetValue(sd.assetName, out var sk);
            entry.skill = sk;
        }
        return entry;
    }

    public void SaveGame()
    {
        SaveGameWithKey("SwordMasterDuel_SaveData");
    }

    public void SaveGameWithKey(string key)
    {
        SaveData data = new SaveData();

        data.currentMainLevelIndex = currentMainLevelIndex;
        data.currentNodeIndex = currentNodeIndex;
        data.isReturnedFromLevelSelect = isReturnedFromLevelSelect;

        data.level = playerProfile.level;
        data.currentExp = playerProfile.currentExp;
        data.unallocatedPoints = playerProfile.unallocatedPoints;
        data.baseMaxLife = playerProfile.baseMaxLife;
        data.baseMaxStamina = playerProfile.baseMaxStamina;
        data.vitality = playerProfile.vitality;
        data.endurance = playerProfile.endurance;
        data.baseStrength = playerProfile.baseStrength;
        data.baseMentality = playerProfile.baseMentality;
        data.currentHp = playerProfile.currentHp;
        data.currentStamina = playerProfile.currentStamina;
        data.currentExtraLife = playerProfile.currentExtraLife;
        data.totalGold = playerProfile.totalGold;
        data.currentRestDays = playerProfile.currentRestDays;
        data.maxRestDays = playerProfile.maxRestDays;
        data.hasMassageBuff = playerProfile.hasMassageBuff;
        data.hasPurchasedOpponentInfo = playerProfile.hasPurchasedOpponentInfo;
        data.hasFeastBuff = playerProfile.hasFeastBuff;
        data.merchantRefreshTimes = playerProfile.merchantRefreshTimes;
        data.shopLevel = playerProfile.shopLevel;

        data.playerRoleAssetName = playerProfile.playerRoleAsset != null ? playerProfile.playerRoleAsset.name : "";
        data.equippedWeaponName = playerProfile.equippedWeapon != null ? playerProfile.equippedWeapon.name : "";
        data.equippedArmorName = playerProfile.equippedArmor != null ? playerProfile.equippedArmor.name : "";

        if (playerProfile.equippedAccessories != null)
        {
            foreach (var acc in playerProfile.equippedAccessories)
                data.equippedAccessoriesNames.Add(acc != null ? acc.name : "");
        }

        data.equippedAttackSkills = ToSaveDataList(playerProfile.equippedAttackSkills);
        data.equippedDefendSkills = ToSaveDataList(playerProfile.equippedDefendSkills);
        data.equippedSpecialSkills = ToSaveDataList(playerProfile.equippedSpecialSkills);
        data.equippedItems = ToSaveDataList(playerProfile.equippedItems);

        if (playerProfile.storageEquipments != null)
        {
            foreach (var eq in playerProfile.storageEquipments)
                data.storageEquipmentsNames.Add(eq != null ? eq.name : "");
        }
        data.storageSkillsAndItems = ToSaveDataList(playerProfile.storageSkillsAndItems);

        if (currentGroupA != null)
        {
            foreach (var enemy in currentGroupA)
                data.currentGroupANames.Add(enemy != null ? enemy.name : "");
        }
        if (currentGroupB != null)
        {
            foreach (var enemy in currentGroupB)
                data.currentGroupBNames.Add(enemy != null ? enemy.name : "");
        }
        data.currentGroupAExtraReward = ToSaveData(currentGroupAExtraReward);
        data.currentGroupBExtraReward = ToSaveData(currentGroupBExtraReward);
        data.taskEasyReward = ToSaveData(taskEasyReward);
        data.taskMediumReward = ToSaveData(taskMediumReward);
        data.taskHardReward = ToSaveData(taskHardReward);
        data.taskExtremeReward = ToSaveData(taskExtremeReward);
        data.isEasyTaskCompleted = isEasyTaskCompleted;
        data.isMediumTaskCompleted = isMediumTaskCompleted;
        data.isHardTaskCompleted = isHardTaskCompleted;
        data.isExtremeTaskCompleted = isExtremeTaskCompleted;

        if (currentDojoSkills != null)
        {
            foreach (var sk in currentDojoSkills) data.currentDojoSkillsNames.Add(sk != null ? sk.name : "");
        }
        if (randDojoSkills != null)
        {
            foreach (var sk in randDojoSkills) data.randDojoSkillsNames.Add(sk != null ? sk.name : "");
        }

        if (permWeapons != null)
        {
            foreach (var eq in permWeapons) data.permWeaponsNames.Add(eq != null ? eq.name : "");
        }
        if (randWeapons != null)
        {
            foreach (var eq in randWeapons) data.randWeaponsNames.Add(eq != null ? eq.name : "");
        }

        if (permArmors != null)
        {
            foreach (var eq in permArmors) data.permArmorsNames.Add(eq != null ? eq.name : "");
        }
        if (randArmors != null)
        {
            foreach (var eq in randArmors) data.randArmorsNames.Add(eq != null ? eq.name : "");
        }

        if (permAccessories != null)
        {
            foreach (var eq in permAccessories) data.permAccessoriesNames.Add(eq != null ? eq.name : "");
        }
        if (randAccessories != null)
        {
            foreach (var eq in randAccessories) data.randAccessoriesNames.Add(eq != null ? eq.name : "");
        }

        if (permItems != null)
        {
            foreach (var sk in permItems) data.permItemsNames.Add(sk != null ? sk.name : "");
        }
        if (randItems != null)
        {
            foreach (var sk in randItems) data.randItemsNames.Add(sk != null ? sk.name : "");
        }

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(key, json);
        PlayerPrefs.Save();
        Debug.Log($"<color=lime>[GameManager] Game Saved Successfully to key: {key}!</color>");
    }

    public void SaveSpecialGame()
    {
        SaveGameWithKey("SwordMasterDuel_SpecialSaveData");
    }

    public void LoadSpecialGame()
    {
        LoadGameWithKey("SwordMasterDuel_SpecialSaveData");
    }

    public bool HasSpecialSave()
    {
        return PlayerPrefs.HasKey("SwordMasterDuel_SpecialSaveData");
    }

    public void ClearSpecialSave()
    {
        PlayerPrefs.DeleteKey("SwordMasterDuel_SpecialSaveData");
        PlayerPrefs.Save();
    }

    public void LoadGame()
    {
        LoadGameWithKey("SwordMasterDuel_SaveData");
    }

    public void LoadGameWithKey(string key)
    {
        if (!PlayerPrefs.HasKey(key))
        {
            Debug.LogWarning($"No save data found for key: {key}!");
            return;
        }

        InitializeDataDictionaries();

        string json = PlayerPrefs.GetString(key);
        SaveData data = JsonUtility.FromJson<SaveData>(json);

        currentMainLevelIndex = data.currentMainLevelIndex;
        if (allLevels != null && allLevels.Count > 0)
        {
            if (currentMainLevelIndex < 0 || currentMainLevelIndex >= allLevels.Count)
            {
                Debug.LogWarning($"[GameManager] loaded currentMainLevelIndex {currentMainLevelIndex} is out of bounds (allLevels count: {allLevels.Count}). Resetting to 0.");
                currentMainLevelIndex = 0;
            }
        }
        currentNodeIndex = data.currentNodeIndex;
        isReturnedFromLevelSelect = data.isReturnedFromLevelSelect;

        playerProfile.level = data.level;
        playerProfile.currentExp = data.currentExp;
        playerProfile.unallocatedPoints = data.unallocatedPoints;
        playerProfile.baseMaxLife = data.baseMaxLife;
        playerProfile.baseMaxStamina = data.baseMaxStamina;
        playerProfile.vitality = data.vitality;
        playerProfile.endurance = data.endurance;
        playerProfile.baseStrength = data.baseStrength;
        playerProfile.baseMentality = data.baseMentality;
        playerProfile.currentHp = data.currentHp;
        playerProfile.currentStamina = data.currentStamina;
        playerProfile.currentExtraLife = data.currentExtraLife;
        playerProfile.totalGold = data.totalGold;
        playerProfile.currentRestDays = data.currentRestDays;
        playerProfile.maxRestDays = data.maxRestDays;
        playerProfile.hasMassageBuff = data.hasMassageBuff;
        playerProfile.hasPurchasedOpponentInfo = data.hasPurchasedOpponentInfo;
        playerProfile.hasFeastBuff = data.hasFeastBuff;
        playerProfile.merchantRefreshTimes = data.merchantRefreshTimes;
        playerProfile.shopLevel = data.shopLevel > 0 ? data.shopLevel : 1;

        allRolesDict.TryGetValue(data.playerRoleAssetName, out var roleAsset);
        playerProfile.playerRoleAsset = roleAsset;

        allEquipsDict.TryGetValue(data.equippedWeaponName, out var weapon);
        playerProfile.equippedWeapon = weapon;

        allEquipsDict.TryGetValue(data.equippedArmorName, out var armor);
        playerProfile.equippedArmor = armor;

        playerProfile.equippedAccessories.Clear();
        foreach (var accName in data.equippedAccessoriesNames)
        {
            if (string.IsNullOrEmpty(accName)) playerProfile.equippedAccessories.Add(null);
            else
            {
                allEquipsDict.TryGetValue(accName, out var acc);
                playerProfile.equippedAccessories.Add(acc);
            }
        }

        playerProfile.equippedAttackSkills = FromSaveDataList(data.equippedAttackSkills);
        playerProfile.equippedDefendSkills = FromSaveDataList(data.equippedDefendSkills);
        playerProfile.equippedSpecialSkills = FromSaveDataList(data.equippedSpecialSkills);
        playerProfile.equippedItems = FromSaveDataList(data.equippedItems);

        playerProfile.storageEquipments.Clear();
        foreach (var eqName in data.storageEquipmentsNames)
        {
            if (string.IsNullOrEmpty(eqName)) playerProfile.storageEquipments.Add(null);
            else
            {
                allEquipsDict.TryGetValue(eqName, out var eq);
                playerProfile.storageEquipments.Add(eq);
            }
        }
        playerProfile.storageSkillsAndItems = FromSaveDataList(data.storageSkillsAndItems);

        currentGroupA.Clear();
        foreach (var name in data.currentGroupANames)
        {
            if (string.IsNullOrEmpty(name)) currentGroupA.Add(null);
            else
            {
                allRolesDict.TryGetValue(name, out var role);
                currentGroupA.Add(role);
            }
        }

        currentGroupB.Clear();
        foreach (var name in data.currentGroupBNames)
        {
            if (string.IsNullOrEmpty(name)) currentGroupB.Add(null);
            else
            {
                allRolesDict.TryGetValue(name, out var role);
                currentGroupB.Add(role);
            }
        }

        currentGroupAExtraReward = FromSaveData(data.currentGroupAExtraReward);
        currentGroupBExtraReward = FromSaveData(data.currentGroupBExtraReward);
        taskEasyReward = FromSaveData(data.taskEasyReward);
        taskMediumReward = FromSaveData(data.taskMediumReward);
        taskHardReward = FromSaveData(data.taskHardReward);
        taskExtremeReward = FromSaveData(data.taskExtremeReward);
        isEasyTaskCompleted = data.isEasyTaskCompleted;
        isMediumTaskCompleted = data.isMediumTaskCompleted;
        isHardTaskCompleted = data.isHardTaskCompleted;
        isExtremeTaskCompleted = data.isExtremeTaskCompleted;

        // 如果旧存档没有任务奖励，防空自动生成
        if (taskEasyReward == null && taskMediumReward == null && taskHardReward == null && taskExtremeReward == null)
        {
            RollTaskRewards();
            SaveGameWithKey(key);
        }

        currentDojoSkills.Clear();
        foreach (var name in data.currentDojoSkillsNames)
        {
            allSkillsDict.TryGetValue(name, out var sk);
            currentDojoSkills.Add(sk);
        }

        randDojoSkills.Clear();
        foreach (var name in data.randDojoSkillsNames)
        {
            allSkillsDict.TryGetValue(name, out var sk);
            randDojoSkills.Add(sk);
        }

        permWeapons.Clear();
        foreach (var name in data.permWeaponsNames)
        {
            allEquipsDict.TryGetValue(name, out var eq);
            permWeapons.Add(eq);
        }

        randWeapons.Clear();
        foreach (var name in data.randWeaponsNames)
        {
            allEquipsDict.TryGetValue(name, out var eq);
            randWeapons.Add(eq);
        }

        permArmors.Clear();
        foreach (var name in data.permArmorsNames)
        {
            allEquipsDict.TryGetValue(name, out var eq);
            permArmors.Add(eq);
        }

        randArmors.Clear();
        foreach (var name in data.randArmorsNames)
        {
            allEquipsDict.TryGetValue(name, out var eq);
            randArmors.Add(eq);
        }

        permAccessories.Clear();
        foreach (var name in data.permAccessoriesNames)
        {
            allEquipsDict.TryGetValue(name, out var eq);
            permAccessories.Add(eq);
        }

        randAccessories.Clear();
        foreach (var name in data.randAccessoriesNames)
        {
            allEquipsDict.TryGetValue(name, out var eq);
            randAccessories.Add(eq);
        }

        permItems.Clear();
        foreach (var name in data.permItemsNames)
        {
            allSkillsDict.TryGetValue(name, out var sk);
            permItems.Add(sk);
        }

        randItems.Clear();
        foreach (var name in data.randItemsNames)
        {
            allSkillsDict.TryGetValue(name, out var sk);
            randItems.Add(sk);
        }

        battleManager.gameObject.SetActive(false);
        levelUIManager.gameObject.SetActive(false);
        restUIManager.ShowPanel();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.Default);
        }

        Debug.Log($"<color=lime>[GameManager] Game Loaded Successfully from key: {key}!</color>");
    }

    public bool HasSave()
    {
        return PlayerPrefs.HasKey("SwordMasterDuel_SaveData");
    }

    public void ClearSave()
    {
        PlayerPrefs.DeleteKey("SwordMasterDuel_SaveData");
        PlayerPrefs.DeleteKey("FirstTimeBattleTutorialShown");
        PlayerPrefs.DeleteKey("SwordMasterDuel_SpecialSaveData");
        PlayerPrefs.Save();
    }

    public void RefreshMainMenuButtons()
    {
        if (continueGameBtn != null)
        {
            continueGameBtn.gameObject.SetActive(HasSave());
        }
    }

    public void ReturnToMainMenu()
    {
        if (battleManager != null)
        {
            battleManager.gameObject.SetActive(false);
            if (battleManager.gameVictoryPanel != null) battleManager.gameVictoryPanel.SetActive(false);
            if (battleManager.gameDefeatPanel != null) battleManager.gameDefeatPanel.SetActive(false);
        }
        if (levelUIManager != null) levelUIManager.gameObject.SetActive(false);
        if (restUIManager != null) restUIManager.gameObject.SetActive(false);
        if (battleResultUI != null) battleResultUI.gameObject.SetActive(false);
        if (intermediateResultUI != null) intermediateResultUI.SetActive(false);

        if (mainMenuPanel != null)
        {
            mainMenuPanel.SetActive(true);
            RefreshMainMenuButtons();
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SwitchBGM(AudioManager.BgmType.None);
            AudioManager.Instance.StopSFX();
        }
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("SwordMaster/Clear Save Data")]
    public static void ClearSaveDataMenu()
    {
        PlayerPrefs.DeleteKey("SwordMasterDuel_SaveData");
        PlayerPrefs.DeleteKey("FirstTimeBattleTutorialShown");
        PlayerPrefs.DeleteKey("SwordMasterDuel_PlayCount");
        PlayerPrefs.DeleteKey("SwordMasterDuel_SpecialSaveData");
        PlayerPrefs.Save();
        Debug.Log("<color=red>[Editor] Save data cleared successfully!</color>");
    }
#endif

    private List<SkillSlot> DeepCopySkillSlotList(List<SkillSlot> src)
    {
        if (src == null) return new List<SkillSlot>();
        List<SkillSlot> copy = new List<SkillSlot>();
        foreach (var slot in src)
        {
            if (slot == null)
            {
                copy.Add(null);
                continue;
            }
            copy.Add(new SkillSlot
            {
                skillData = slot.skillData,
                level = slot.level,
                quantity = slot.quantity
            });
        }
        return copy;
    }
}

[System.Serializable]
public class SaveData
{
    public int currentMainLevelIndex;
    public int currentNodeIndex;
    public bool isReturnedFromLevelSelect;

    public int level;
    public int currentExp;
    public int unallocatedPoints;
    public int baseMaxLife;
    public int baseMaxStamina;
    public int vitality;
    public int endurance;
    public int baseStrength;
    public int baseMentality;
    public int currentHp;
    public int currentStamina;
    public int currentExtraLife;
    public int totalGold;
    public int currentRestDays;
    public int maxRestDays;
    public bool hasMassageBuff;
    public bool hasPurchasedOpponentInfo;
    public bool hasFeastBuff;
    public int merchantRefreshTimes;
    public int shopLevel;

    public string playerRoleAssetName;
    public string equippedWeaponName;
    public string equippedArmorName;
    public List<string> equippedAccessoriesNames = new List<string>();

    public List<SkillSlotSaveData> equippedAttackSkills = new List<SkillSlotSaveData>();
    public List<SkillSlotSaveData> equippedDefendSkills = new List<SkillSlotSaveData>();
    public List<SkillSlotSaveData> equippedSpecialSkills = new List<SkillSlotSaveData>();
    public List<SkillSlotSaveData> equippedItems = new List<SkillSlotSaveData>();

    public List<string> storageEquipmentsNames = new List<string>();
    public List<SkillSlotSaveData> storageSkillsAndItems = new List<SkillSlotSaveData>();

    public List<string> currentGroupANames = new List<string>();
    public List<string> currentGroupBNames = new List<string>();
    public LevelExtraRewardSaveData currentGroupAExtraReward;
    public LevelExtraRewardSaveData currentGroupBExtraReward;
    public LevelExtraRewardSaveData taskEasyReward;
    public LevelExtraRewardSaveData taskMediumReward;
    public LevelExtraRewardSaveData taskHardReward;
    public LevelExtraRewardSaveData taskExtremeReward;
    public bool isEasyTaskCompleted;
    public bool isMediumTaskCompleted;
    public bool isHardTaskCompleted;
    public bool isExtremeTaskCompleted;

    public List<string> currentDojoSkillsNames = new List<string>();
    public List<string> randDojoSkillsNames = new List<string>();

    public List<string> permWeaponsNames = new List<string>();
    public List<string> randWeaponsNames = new List<string>();
    public List<string> permArmorsNames = new List<string>();
    public List<string> randArmorsNames = new List<string>();
    public List<string> permAccessoriesNames = new List<string>();
    public List<string> randAccessoriesNames = new List<string>();
    public List<string> permItemsNames = new List<string>();
    public List<string> randItemsNames = new List<string>();
}

[System.Serializable]
public class SkillSlotSaveData
{
    public string skillDataName;
    public int level;
    public int quantity;
}

[System.Serializable]
public class LevelExtraRewardSaveData
{
    public int rewardType;
    public string assetName;
    public int quantity;
    public int skillLevel;
}

public class GameManagerHelpers
{
    // 占位类
}
