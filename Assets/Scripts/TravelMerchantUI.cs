using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class TravelMerchantUI : MonoBehaviour
{
    [Header("UI References")]
    public Text titleText;
    public Text playerGoldText;
    public Button closeBtn;

    [Header("Category Roots")]
    public Transform skillContentRoot;
    public Transform weaponContentRoot;
    public Transform armorContentRoot;
    public Transform accessoryContentRoot;
    public Transform itemContentRoot;

    [Header("Prefabs")]
    public GameObject shopEquipPrefab;
    public GameObject shopSkillPrefab;

    [Header("Shop Auto Equip Confirmation UI")]
    public GameObject autoEquipConfirmPanel;
    public Button autoEquipConfirmBtn;
    public Button autoEquipCancelBtn;

    [Header("Shop Auto Equip Full UI")]
    public GameObject autoEquipFullPanel;
    public Button autoEquipFullConfirmBtn;
    public Button autoEquipFullCancelBtn;

    private RestUIManager restUIManager;

    // ==========================================
    // Unity Lifecycle
    // ==========================================

    private void Awake()
    {
        if (closeBtn) closeBtn.onClick.AddListener(CloseList);
        if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(false);
        if (autoEquipFullPanel) autoEquipFullPanel.SetActive(false);
    }

    // ==========================================
    // Public Methods - Initialization & Control
    // ==========================================

    public void Init(RestUIManager manager)
    {
        restUIManager = manager;
        if (titleText) titleText.text = "旅行商人";
    }

    public void CloseList()
    {
        if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(false);
        if (autoEquipFullPanel) autoEquipFullPanel.SetActive(false);
        gameObject.SetActive(false);
    }

    public void OpenMerchant()
    {
        gameObject.SetActive(true);
        RefreshGoldText();
        ClearList();

        if (GameManager.Instance == null || GameManager.Instance.playerProfile == null) return;
        var profile = GameManager.Instance.playerProfile;

        // 1. 技能 (Skills)
        if (skillContentRoot && GameManager.Instance.randDojoSkills != null)
        {
            foreach (var skill in GameManager.Instance.randDojoSkills)
            {
                if (skill == null) continue;
                CreateSkillItemUI(skill, profile, skillContentRoot, false);
            }
        }

        // 2. 武器 (Weapons)
        if (weaponContentRoot && GameManager.Instance.randWeapons != null)
        {
            foreach (var equip in GameManager.Instance.randWeapons)
            {
                if (equip == null) continue;
                CreateEquipItemUI(equip, profile, weaponContentRoot);
            }
        }

        // 3. 防具 (Armors)
        if (armorContentRoot && GameManager.Instance.randArmors != null)
        {
            foreach (var equip in GameManager.Instance.randArmors)
            {
                if (equip == null) continue;
                CreateEquipItemUI(equip, profile, armorContentRoot);
            }
        }

        // 4. 饰品 (Accessories)
        if (accessoryContentRoot && GameManager.Instance.randAccessories != null)
        {
            foreach (var equip in GameManager.Instance.randAccessories)
            {
                if (equip == null) continue;
                CreateEquipItemUI(equip, profile, accessoryContentRoot);
            }
        }

        // 5. 道具 (Items)
        if (itemContentRoot && GameManager.Instance.randItems != null)
        {
            foreach (var item in GameManager.Instance.randItems)
            {
                if (item == null) continue;
                CreateSkillItemUI(item, profile, itemContentRoot, true);
            }
        }

        ForceRefreshLayout();
    }

    // ==========================================
    // Private Methods - UI Generation Helper
    // ==========================================

    private void ClearList()
    {
        if (skillContentRoot) { foreach (Transform child in skillContentRoot) Destroy(child.gameObject); }
        if (weaponContentRoot) { foreach (Transform child in weaponContentRoot) Destroy(child.gameObject); }
        if (armorContentRoot) { foreach (Transform child in armorContentRoot) Destroy(child.gameObject); }
        if (accessoryContentRoot) { foreach (Transform child in accessoryContentRoot) Destroy(child.gameObject); }
        if (itemContentRoot) { foreach (Transform child in itemContentRoot) Destroy(child.gameObject); }
    }

    private void RefreshGoldText()
    {
        if (playerGoldText != null && GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            playerGoldText.text = GameManager.Instance.playerProfile.totalGold.ToString();
        }
    }

    private void CreateSkillItemUI(SkillData skill, PlayerProfile profile, Transform targetRoot, bool isItem)
    {
        if (shopSkillPrefab == null || targetRoot == null) return;
        var go = Instantiate(shopSkillPrefab, targetRoot);
        var ui = go.GetComponent<RoleSkillItemUI>();
        if (ui == null) return;

        bool isOwned = !isItem && HasSkill(skill, profile);
        int currentCount = isItem ? GetItemTotalQuantity(skill, profile) : 0;
        int maxCapacity = profile.GetMaxItemCapacity();

        bool hasEnoughDays = isItem || profile.currentRestDays >= 1;
        bool canAfford = profile.totalGold >= skill.price && hasEnoughDays && (!isItem ? !isOwned : currentCount < maxCapacity);
        string btnText = isItem ? ((currentCount >= maxCapacity) ? "已满" : "购买") : "学习";

        SkillSlot tempSlot = new SkillSlot { skillData = skill, level = 1, quantity = isItem ? currentCount : 1 };

        ui.SetupForShop(tempSlot, skill.price, canAfford, isOwned, btnText, (slot) =>
        {
            if (!isItem && profile.currentRestDays < 1)
            {
                Debug.LogWarning("天数不足！");
                return;
            }

            if (profile.ConsumeGold(skill.price))
            {
                if (!isItem)
                {
                    string desc = $"掌握了新招式: {skill.skillName}";
                    if (restUIManager != null && restUIManager.transitionUI != null)
                    {
                        restUIManager.transitionUI.ShowTransition(desc, () =>
                        {
                            profile.currentRestDays -= 1;
                            TryAutoEquipSkill(skill, profile, () => {
                                if (restUIManager) restUIManager.RefreshPlayerStatusUI();
                            });
                            OpenMerchant();
                            if (restUIManager) restUIManager.RefreshPlayerStatusUI();
                        });
                    }
                    else
                    {
                        profile.currentRestDays -= 1;
                        TryAutoEquipSkill(skill, profile, () => {
                            if (restUIManager) restUIManager.RefreshPlayerStatusUI();
                        });
                        OpenMerchant();
                        if (restUIManager) restUIManager.RefreshPlayerStatusUI();
                    }
                }
                else
                {
                    TryAutoEquipSkill(skill, profile, () => {
                        if (restUIManager) restUIManager.RefreshPlayerStatusUI();
                    });
                    OpenMerchant();
                    if (restUIManager) restUIManager.RefreshPlayerStatusUI();
                }
            }
        }, isItem ? 0 : 1);
    }

    private void CreateEquipItemUI(EquipmentData equip, PlayerProfile profile, Transform targetRoot)
    {
        if (shopEquipPrefab == null || targetRoot == null) return;
        var go = Instantiate(shopEquipPrefab, targetRoot);
        var ui = go.GetComponent<EquipItemUI>();
        if (ui == null) return;

        bool isOwned = HasEquipment(equip, profile);
        bool canAfford = !isOwned && profile.totalGold >= equip.price;

        ui.SetupForShop(equip, equip.price, canAfford, isOwned, (eq) =>
        {
            if (profile.ConsumeGold(equip.price))
            {
                TryAutoEquipEquipment(equip, profile, () => {
                    if (restUIManager) restUIManager.RefreshPlayerStatusUI();
                });
                OpenMerchant();
                if (restUIManager) restUIManager.RefreshPlayerStatusUI();
            }
        });
    }

    // ==========================================
    // Private Methods - Data Checks & Auto Equip
    // ==========================================

    private bool HasSkill(SkillData skillData, PlayerProfile profile)
    {
        var allSlots = GetAllSkillSlots(profile);
        return allSlots.Any(s => s.skillData != null && s.skillData == skillData);
    }

    private bool HasEquipment(EquipmentData equipData, PlayerProfile profile)
    {
        if (profile.equippedWeapon == equipData || profile.equippedArmor == equipData) return true;
        if (profile.equippedAccessories.Contains(equipData)) return true;
        if (profile.storageEquipments.Contains(equipData)) return true;
        return false;
    }

    private int GetItemTotalQuantity(SkillData itemData, PlayerProfile profile)
    {
        int count = 0;
        foreach (var s in profile.equippedItems) { if (s != null && s.skillData == itemData) count += s.quantity; }
        foreach (var s in profile.storageSkillsAndItems) { if (s != null && s.skillData == itemData) count += s.quantity; }
        return count;
    }

    private List<SkillSlot> GetAllSkillSlots(PlayerProfile profile)
    {
        var list = new List<SkillSlot>();
        if (profile.equippedAttackSkills != null) list.AddRange(profile.equippedAttackSkills.Where(s => s != null));
        if (profile.equippedDefendSkills != null) list.AddRange(profile.equippedDefendSkills.Where(s => s != null));
        if (profile.equippedSpecialSkills != null) list.AddRange(profile.equippedSpecialSkills.Where(s => s != null));
        if (profile.storageSkillsAndItems != null) list.AddRange(profile.storageSkillsAndItems.Where(s => s != null));
        return list;
    }

    private void TryAutoEquipEquipment(EquipmentData equip, PlayerProfile profile, Action onEquipSuccess = null)
    {
        profile.storageEquipments.Add(equip);

        if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(true);

        if (autoEquipConfirmBtn != null) {
            autoEquipConfirmBtn.onClick.RemoveAllListeners();
            autoEquipConfirmBtn.onClick.AddListener(() => {
                if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(false);

                bool canEquip = false;
                int accIndex = -1;
                
                if (equip.equipType == EquipmentType.Weapon && profile.equippedWeapon == null) canEquip = true;
                else if (equip.equipType == EquipmentType.Armor && profile.equippedArmor == null) canEquip = true;
                else if (equip.equipType == EquipmentType.Accessory) 
                {
                    for(int i = 0; i < 2; i++) {
                        if (i >= profile.equippedAccessories.Count || profile.equippedAccessories[i] == null) {
                            accIndex = i;
                            break;
                        }
                    }
                    if (accIndex != -1) canEquip = true;
                }

                if (canEquip) {
                    profile.storageEquipments.Remove(equip);
                    if (equip.equipType == EquipmentType.Weapon) profile.equippedWeapon = equip;
                    else if (equip.equipType == EquipmentType.Armor) { profile.equippedArmor = equip; profile.currentExtraLife = equip.durability; }
                    else if (equip.equipType == EquipmentType.Accessory) {
                        while (profile.equippedAccessories.Count <= accIndex) profile.equippedAccessories.Add(null);
                        profile.equippedAccessories[accIndex] = equip;
                    }
                    onEquipSuccess?.Invoke();
                    Debug.Log($"已自动装备: {equip.equipName}");
                } else {
                    if (autoEquipFullPanel) autoEquipFullPanel.SetActive(true);
                }
            });
        }

        if (autoEquipCancelBtn != null) {
            autoEquipCancelBtn.onClick.RemoveAllListeners();
            autoEquipCancelBtn.onClick.AddListener(() => {
                if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(false);
                Debug.Log($"已放入仓库: {equip.equipName}");
            });
        }
        
        if (autoEquipFullConfirmBtn != null) {
            autoEquipFullConfirmBtn.onClick.RemoveAllListeners();
            autoEquipFullConfirmBtn.onClick.AddListener(() => {
                if (autoEquipFullPanel) autoEquipFullPanel.SetActive(false);
                CloseList();
                if (restUIManager) restUIManager.OnOpenRolePanelClicked();
            });
        }
        
        if (autoEquipFullCancelBtn != null) {
            autoEquipFullCancelBtn.onClick.RemoveAllListeners();
            autoEquipFullCancelBtn.onClick.AddListener(() => {
                if (autoEquipFullPanel) autoEquipFullPanel.SetActive(false);
                Debug.Log($"槽位已满，已放入仓库: {equip.equipName}");
            });
        }
    }

    private void TryAutoEquipSkill(SkillData skill, PlayerProfile profile, Action onEquipSuccess = null)
    {
        if (skill.skillType == SkillType.Item)
        {
            bool isAlreadyEquipped = false;
            foreach (var s in profile.equippedItems)
            {
                if (s != null && s.skillData == skill) 
                { 
                    isAlreadyEquipped = true;
                    break; 
                }
            }

            if (isAlreadyEquipped)
            {
                AddOrStackItem(skill, profile);
                onEquipSuccess?.Invoke();
                return;
            }
        }

        AddOrStackItem(skill, profile);

        if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(true);

        if (autoEquipConfirmBtn != null) {
            autoEquipConfirmBtn.onClick.RemoveAllListeners();
            autoEquipConfirmBtn.onClick.AddListener(() => {
                if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(false);
                
                bool canEquip = false;
                List<SkillSlot> targetList = null;
                int limit = 0;
                
                if (skill.skillType == SkillType.Item) {
                    targetList = profile.equippedItems; limit = 4;
                } else {
                    if (skill.skillType == SkillType.Attack) { targetList = profile.equippedAttackSkills; limit = 4; }
                    else if (skill.skillType == SkillType.Defend || skill.skillType == SkillType.Dodge) { targetList = profile.equippedDefendSkills; limit = 4; }
                    else if (skill.skillType == SkillType.Special) { targetList = profile.equippedSpecialSkills; limit = 4; }
                }

                int emptyIndex = -1;
                if (targetList != null) {
                    for(int i = 0; i < limit; i++) {
                        if (i >= targetList.Count || targetList[i] == null || targetList[i].skillData == null) {
                            emptyIndex = i;
                            break;
                        }
                    }
                    if (emptyIndex != -1) canEquip = true;
                }

                if (canEquip) {
                    SkillSlot foundInStorage = profile.storageSkillsAndItems.Find(s => s != null && s.skillData == skill);
                    if (foundInStorage != null) {
                        if (foundInStorage.quantity > 1) {
                            int maxCap = profile.GetMaxItemCapacity();
                            int moveQty = Mathf.Min(foundInStorage.quantity, maxCap);
                            foundInStorage.quantity -= moveQty;
                            
                            SkillSlot newSlot = new SkillSlot { skillData = skill, level = foundInStorage.level, quantity = moveQty };
                            while(targetList.Count <= emptyIndex) targetList.Add(null);
                            targetList[emptyIndex] = newSlot;

                            if (foundInStorage.quantity <= 0) profile.storageSkillsAndItems.Remove(foundInStorage);
                        } else {
                            profile.storageSkillsAndItems.Remove(foundInStorage);
                            while(targetList.Count <= emptyIndex) targetList.Add(null);
                            targetList[emptyIndex] = foundInStorage;
                        }
                    }
                    onEquipSuccess?.Invoke();
                    Debug.Log($"已自动装备: {skill.skillName}");
                } else {
                    if (autoEquipFullPanel) autoEquipFullPanel.SetActive(true);
                }
            });
        }

        if (autoEquipCancelBtn != null) {
            autoEquipCancelBtn.onClick.RemoveAllListeners();
            autoEquipCancelBtn.onClick.AddListener(() => {
                if (autoEquipConfirmPanel) autoEquipConfirmPanel.SetActive(false);
                Debug.Log($"已放入仓库: {skill.skillName}");
            });
        }

        if (autoEquipFullConfirmBtn != null) {
            autoEquipFullConfirmBtn.onClick.RemoveAllListeners();
            autoEquipFullConfirmBtn.onClick.AddListener(() => {
                if (autoEquipFullPanel) autoEquipFullPanel.SetActive(false);
                CloseList();
                if (restUIManager) restUIManager.OnOpenRolePanelClicked();
            });
        }

        if (autoEquipFullCancelBtn != null) {
            autoEquipFullCancelBtn.onClick.RemoveAllListeners();
            autoEquipFullCancelBtn.onClick.AddListener(() => {
                if (autoEquipFullPanel) autoEquipFullPanel.SetActive(false);
                Debug.Log($"槽位已满，已放入仓库: {skill.skillName}");
            });
        }
    }

    private void AddOrStackItem(SkillData itemData, PlayerProfile profile)
    {
        int maxCap = profile.GetMaxItemCapacity();

        foreach (var slot in profile.equippedItems)
        {
            if (slot != null && slot.skillData == itemData) 
            { 
                if (slot.quantity < maxCap) slot.quantity++; 
                return; 
            }
        }
            
        foreach (var slot in profile.storageSkillsAndItems)
        {
            if (slot != null && slot.skillData == itemData) 
            { 
                if (slot.quantity < maxCap) slot.quantity++; 
                return; 
            }
        }
            
        profile.storageSkillsAndItems.Add(new SkillSlot { skillData = itemData, level = 1, quantity = 1 });
    }

    // ==========================================
    // Private Methods - Layout
    // ==========================================

    private void ForceRefreshLayout()
    {
        if (!gameObject.activeInHierarchy) return;
        StartCoroutine(RefreshLayoutRoutine());
    }

    private IEnumerator RefreshLayoutRoutine()
    {
        Canvas.ForceUpdateCanvases();
        yield return null;

        RectTransform rect = GetComponent<RectTransform>();
        if (rect != null)
        {
            LayoutGroup[] layouts = GetComponentsInChildren<LayoutGroup>(true);
            for (int i = layouts.Length - 1; i >= 0; i--)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(layouts[i].GetComponent<RectTransform>());
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
    }
}
