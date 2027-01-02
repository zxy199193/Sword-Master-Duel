using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class HubUpgradeLevelEntry
{
    public string upgradeId;
    public int level;
}

/// <summary>
/// 局外永久存档（MetaSave）：跨轮回永不因战死清除，严格承载 K1+S1 / E2 零穿帮状态机。
/// </summary>
[Serializable]
public class MetaSaveData
{
    public int saveVersion = 1;

    [Header("主角与局外双通货 (4A)")]
    public bool selectedGenderFemale = false; // false=MC-01M_v2, true=MC-01F_v2
    public int metaBlackCoal = 0;
    public int metaCleanWater = 2; // 初始少量净水供开荒体验

    [Header("周目统计")]
    public int totalRunsStarted = 0;
    public int totalRunsCleared = 0;

    [Header("P1-Batch3 歇炭栈铁匠到访计数与防连走 (#20)")]
    public int totalHubVisits = 0;
    public bool lastHubBlacksmithWasAway = false;

    [Header("K1 + S1 终局解锁标志位（一经 S1 置 true 永不回退）")]
    public bool hasNormalCleared = false;
    public bool swordGatePermanentlyUnlocked = false;
    public bool blacksmithPermanentDeparted = false;

    [Header("E2 结局记录（永不锁档）")]
    public bool endingAReached = false;
    public bool endingBReached = false;

    [Header("跨轮回线索、图鉴与局外升级")]
    public List<string> cluesUnlocked = new List<string>();
    public List<string> encounteredEnemyIds = new List<string>();
    public List<string> unlockedBlueprintIds = new List<string>();
    public List<HubUpgradeLevelEntry> hubUpgradeLevels = new List<HubUpgradeLevelEntry>();

    public int GetUpgradeLevel(string upgradeId)
    {
        if (string.IsNullOrEmpty(upgradeId) || hubUpgradeLevels == null) return 0;
        var entry = hubUpgradeLevels.Find(e => e != null && e.upgradeId == upgradeId);
        return entry != null ? entry.level : 0;
    }

    public void SetUpgradeLevel(string upgradeId, int newLevel)
    {
        if (string.IsNullOrEmpty(upgradeId)) return;
        if (hubUpgradeLevels == null) hubUpgradeLevels = new List<HubUpgradeLevelEntry>();
        var entry = hubUpgradeLevels.Find(e => e != null && e.upgradeId == upgradeId);
        if (entry != null) entry.level = newLevel;
        else hubUpgradeLevels.Add(new HubUpgradeLevelEntry { upgradeId = upgradeId, level = newLevel });
    }

    public bool HasClue(string clueId)
    {
        if (string.IsNullOrEmpty(clueId)) return true;
        return cluesUnlocked != null && cluesUnlocked.Contains(clueId);
    }

    public void UnlockClue(string clueId)
    {
        if (string.IsNullOrEmpty(clueId)) return;
        if (cluesUnlocked == null) cluesUnlocked = new List<string>();
        if (!cluesUnlocked.Contains(clueId)) cluesUnlocked.Add(clueId);
    }

    public void RecordEnemyEncounter(string enemyId)
    {
        if (string.IsNullOrEmpty(enemyId)) return;
        if (encounteredEnemyIds == null) encounteredEnemyIds = new List<string>();
        if (!encounteredEnemyIds.Contains(enemyId)) encounteredEnemyIds.Add(enemyId);
    }
}

/// <summary>
/// 单局进度存档（RunSave）：全部资产按稳定 ID 序列化，战死/通关结算后清除。
/// </summary>
[Serializable]
public class RunSaveData
{
    public int saveVersion = 1;
    public bool hasActiveRun = false;

    [Header("3+1 关与 6 步节点进度")]
    public int currentStageIndex = 0; // 0=STG-01, 1=STG-02, 2=STG-03, 3=STG-04
    public int currentStepIndex = 0;  // 0..5
    public string activeStageBossId = SMDL1Registry.BS_01A;
    public bool currentBossInquirySucceeded = false;

    [Header("K1 单局余烬种 (3 关各 1 枚，战死重置)")]
    public bool[] emberSeedsLit = new bool[3] { false, false, false };

    [Header("M6-v1.19 本局已遇跨关乱入「哈得三友」记录")]
    public List<string> encounteredGuestBossIdsThisRun = new List<string>();

    [Header("P1-Batch3 防强退 SL 节点锁结果 (#5-F9)")]
    public int lockedStepIndex = -1;
    public string lockedEventId = "";
    public int lockedMerchantSeed = 0;

    [Header("单局角色状态与双通货")]
    public string playerRoleId = SMDL1Registry.MC_MALE;
    public int level = 1;
    public int currentExp = 0;
    public int unallocatedPoints = 0;
    public int baseMaxLife = 40;
    public int baseMaxStamina = 5;
    public int vitality = 2;
    public int endurance = 2;
    public int baseStrength = 2;
    public int baseMentality = 2;
    public int runBonusMentality = 0;

    public int currentHp = 40;
    public int currentStamina = 5;
    public int currentExtraLife = 0;
    public int maxHpSacrificePenalty = 0;
    public int runBlackCoal = 0;
    public int runCleanWater = 1;
    public int runInitialWaterCarried = 1; // M-06: 出发时从局外携带的净水基数
    public int runCleanWaterEarned = 0;    // M-06: 本局新赚取的净水累计（防 Mathf.Max 吞收益）
    public bool hasCampfireFocusBuff = false;

    [Header("单局构筑（全稳定 ID）")]
    public string equippedWeaponId;
    public string equippedArmorId;
    public string equippedValveId;
    public List<string> equippedAccessoryIds = new List<string>();

    public List<SkillSlotSaveData> flatDeckSkills = new List<SkillSlotSaveData>();
    public List<SkillSlotSaveData> equippedAttackSkills = new List<SkillSlotSaveData>();
    public List<SkillSlotSaveData> equippedDefendSkills = new List<SkillSlotSaveData>();
    public List<SkillSlotSaveData> equippedSpecialSkills = new List<SkillSlotSaveData>();
    public List<SkillSlotSaveData> equippedItems = new List<SkillSlotSaveData>();

    public List<string> storageEquipmentIds = new List<string>();
    public List<SkillSlotSaveData> storageSkillsAndItems = new List<SkillSlotSaveData>();

    [Header("P2-C-Polish2 单局结算统计 (3A)")]
    public int enemiesDefeatedThisRun = 0;
    public int totalTurnsThisRun = 0;
    public int totalDamageDealtThisRun = 0;
    public string lastOpponentName = "";

    public bool AreAllThreeEmberSeedsLit()
    {
        return emberSeedsLit != null && emberSeedsLit.Length >= 3 &&
               emberSeedsLit[0] && emberSeedsLit[1] && emberSeedsLit[2];
    }
}

/// <summary>
/// 双层持久化读写服务（文件存储为主 + PlayerPrefs 兜底，纯 Unity JsonUtility 零第三方依赖）
/// </summary>
public static class SaveSystem
{
    private const string MetaPrefsKey = "SMD_M1_MetaSave";
    private const string RunPrefsKey = "SMD_M1_RunSave";

    private static string MetaFilePath => Path.Combine(Application.persistentDataPath, "smd_meta_save.json");
    private static string RunFilePath => Path.Combine(Application.persistentDataPath, "smd_run_save.json");

    public static MetaSaveData LoadMeta()
    {
        string json = ReadJson(MetaFilePath, MetaPrefsKey);
        if (string.IsNullOrEmpty(json)) return new MetaSaveData();
        try
        {
            var data = JsonUtility.FromJson<MetaSaveData>(json);
            return data ?? new MetaSaveData();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSystem] 解析 MetaSave 失败，回退默认新档: {ex.Message}");
            return new MetaSaveData();
        }
    }

    public static void SaveMeta(MetaSaveData meta)
    {
        if (meta == null) return;
        string json = JsonUtility.ToJson(meta, prettyPrint: true);
        WriteJson(MetaFilePath, MetaPrefsKey, json);
        Debug.Log("<color=#F2C14E>[SaveSystem] MetaSave（永久局外档）已保存。</color>");
    }

    public static RunSaveData LoadRun()
    {
        string json = ReadJson(RunFilePath, RunPrefsKey);
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var data = JsonUtility.FromJson<RunSaveData>(json);
            if (data == null || !data.hasActiveRun) return null;
            if (data.emberSeedsLit == null || data.emberSeedsLit.Length != 3)
                data.emberSeedsLit = new bool[3];
            return data;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSystem] 解析 RunSave 失败: {ex.Message}");
            return null;
        }
    }

    public static void SaveRun(RunSaveData run)
    {
        if (run == null) return;
        string json = JsonUtility.ToJson(run, prettyPrint: true);
        WriteJson(RunFilePath, RunPrefsKey, json);
        Debug.Log($"<color=#F2C14E>[SaveSystem] RunSave（单局进度 STG-0{run.currentStageIndex + 1} 步 {run.currentStepIndex + 1}）已保存。</color>");
    }

    public static bool HasActiveRun()
    {
        var run = LoadRun();
        return run != null && run.hasActiveRun;
    }

    public static void ClearRunSave()
    {
        try
        {
            if (File.Exists(RunFilePath)) File.Delete(RunFilePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSystem] 删除 RunSave 文件异常: {ex.Message}");
        }
        PlayerPrefs.DeleteKey(RunPrefsKey);
        PlayerPrefs.Save();
    }

    public static void ClearAllSaves()
    {
        ClearRunSave();
        try
        {
            if (File.Exists(MetaFilePath)) File.Delete(MetaFilePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSystem] 删除 MetaSave 文件异常: {ex.Message}");
        }
        PlayerPrefs.DeleteKey(MetaPrefsKey);
        PlayerPrefs.Save();
    }

    private static string ReadJson(string filePath, string prefsKey)
    {
        try
        {
            if (File.Exists(filePath)) return File.ReadAllText(filePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSystem] 读取文件失败 {filePath}: {ex.Message}");
        }
        return PlayerPrefs.HasKey(prefsKey) ? PlayerPrefs.GetString(prefsKey) : "";
    }

    private static void WriteJson(string filePath, string prefsKey, string json)
    {
        try
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(filePath, json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSystem] 写入文件失败 {filePath}，降级使用 PlayerPrefs: {ex.Message}");
        }
        PlayerPrefs.SetString(prefsKey, json);
        PlayerPrefs.Save();
    }
}
