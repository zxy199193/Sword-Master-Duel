using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;

public class OpponentInfoPanelUI : MonoBehaviour
{
    [Header("Basic Info")]
    public Text roleNameText;
    public Text hpText;
    public Text staminaText;
    
    // Individual attribute texts
    public Text vitalityText;
    public Text enduranceText;
    public Text strengthText;
    public Text mentalityText;

    [Header("Equipment List Configuration")]
    public Transform equipListContent;
    public GameObject equipItemPrefab;

    [Header("Item List Configuration")]
    public Transform itemListContent;
    public GameObject itemItemPrefab;

    [Header("Skills Scroll View")]
    public Transform skillListContent;
    public GameObject skillBtnPrefab;

    [Header("Close Button")]
    public Button closeButton;

    [Header("Tooltip Configuration")]
    public GameObject tooltipBlocker;
    public Transform tooltipRoot;
    public GameObject shopEquipPrefab;
    public GameObject shopSkillPrefab;

    private RoleData currentRole;
    private bool canHideTooltipThisFrame = false;

    private void Start()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(Hide);
        }
        
        if (tooltipBlocker != null)
        {
            Button blockerBtn = tooltipBlocker.GetComponent<Button>();
            if (blockerBtn == null) blockerBtn = tooltipBlocker.AddComponent<Button>();
            blockerBtn.onClick.RemoveAllListeners();
            blockerBtn.onClick.AddListener(HideTooltip);
        }
    }

    private void Update()
    {
        bool isTooltipActive = (tooltipRoot != null && tooltipRoot.childCount > 0);
        if (isTooltipActive && canHideTooltipThisFrame)
        {
            if (Input.GetMouseButtonDown(0))
            {
                if (!IsPointerOverTooltip())
                {
                    HideTooltip();
                }
            }
        }
    }

    public void Show(RoleData role)
    {
        currentRole = role;
        gameObject.SetActive(true);
        HideTooltip();
        
        if (role == null) return;
        
        if (roleNameText != null) roleNameText.text = role.roleName;
        if (hpText != null) hpText.text = GetFinalMaxLife(role).ToString();
        if (staminaText != null) staminaText.text = GetFinalMaxStamina(role).ToString();
        
        if (vitalityText != null) vitalityText.text = GetFinalVitality(role).ToString();
        if (enduranceText != null) enduranceText.text = GetFinalEndurance(role).ToString();
        if (strengthText != null) strengthText.text = GetFinalStrength(role).ToString();
        if (mentalityText != null) mentalityText.text = GetFinalMentality(role).ToString();
        
        PopulateEquipment(role);
        PopulateItems(role);
        PopulateSkills(role.npcSkills);
    }
    
    private void PopulateEquipment(RoleData role)
    {
        if (equipListContent == null) return;

        foreach (Transform child in equipListContent)
        {
            Destroy(child.gameObject);
        }

        if (role == null || equipItemPrefab == null) return;

        List<EquipmentData> equips = new List<EquipmentData>();
        if (role.equippedWeapon != null) equips.Add(role.equippedWeapon);
        if (role.equippedArmor != null) equips.Add(role.equippedArmor);
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories)
            {
                if (acc != null) equips.Add(acc);
            }
        }

        foreach (var equip in equips)
        {
            GameObject equipGo = Instantiate(equipItemPrefab, equipListContent);
            equipGo.name = $"Equip_{equip.equipName}";
            RectTransform btnRect = equipGo.GetComponent<RectTransform>();

            // 1. Try dedicated lightweight UI script
            OpponentItemUI oppUI = equipGo.GetComponent<OpponentItemUI>();
            if (oppUI != null)
            {
                oppUI.Setup(equip.icon, equip.equipName, "", () => ShowEquipmentTooltip(equip, btnRect));
            }
            // 2. Try the game's full EquipItemUI script
            else if (equipGo.GetComponent<EquipItemUI>() is EquipItemUI equipUI)
            {
                equipUI.Setup(equip, false, false, null, null);
                if (equipUI.selectBtn != null) equipUI.selectBtn.gameObject.SetActive(false);
                if (equipUI.unequipBtn != null) equipUI.unequipBtn.gameObject.SetActive(false);
                if (equipUI.buyBtn != null) equipUI.buyBtn.gameObject.SetActive(false);
                if (equipUI.ownedBadge != null) equipUI.ownedBadge.SetActive(false);

                Button btn = equipGo.GetComponent<Button>();
                if (btn == null) btn = equipGo.AddComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => ShowEquipmentTooltip(equip, btnRect));
            }
            else
            {
                // Fallback: search children for raw components
                Image[] images = equipGo.GetComponentsInChildren<Image>(true);
                if (images != null && images.Length > 0)
                {
                    Image iconImg = null;
                    foreach (var im in images)
                    {
                        if (im.gameObject != equipGo)
                        {
                            iconImg = im;
                            break;
                        }
                    }
                    if (iconImg == null) iconImg = images[0];
                    iconImg.gameObject.SetActive(true);
                    iconImg.sprite = equip.icon;
                }

                Text txt = equipGo.GetComponentInChildren<Text>(true);
                if (txt != null)
                {
                    txt.text = equip.equipName;
                }

                Button btn = equipGo.GetComponent<Button>();
                if (btn == null) btn = equipGo.AddComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => ShowEquipmentTooltip(equip, btnRect));
            }
        }
    }
    
    private void PopulateItems(RoleData role)
    {
        if (itemListContent == null) return;

        foreach (Transform child in itemListContent)
        {
            Destroy(child.gameObject);
        }

        if (role == null || itemItemPrefab == null) return;

        List<SkillSlot> items = new List<SkillSlot>();
        if (role.npcSkills != null)
        {
            foreach (var cfg in role.npcSkills)
            {
                if (cfg != null && cfg.skillSlot != null && cfg.skillSlot.skillData != null && cfg.skillSlot.skillData.skillType == SkillType.Item)
                {
                    items.Add(cfg.skillSlot);
                }
            }
        }

        foreach (var slot in items)
        {
            GameObject itemGo = Instantiate(itemItemPrefab, itemListContent);
            itemGo.name = $"Item_{slot.skillData.skillName}";
            RectTransform btnRect = itemGo.GetComponent<RectTransform>();

            // 1. Try dedicated lightweight UI script
            OpponentItemUI oppUI = itemGo.GetComponent<OpponentItemUI>();
            if (oppUI != null)
            {
                oppUI.Setup(slot.skillData.skillIcon, slot.skillData.skillName, slot.quantity.ToString(), () => ShowSkillOrItemTooltip(slot, btnRect));
            }
            // 2. Try the game's full RoleSkillItemUI script
            else if (itemGo.GetComponent<RoleSkillItemUI>() is RoleSkillItemUI skillUI)
            {
                skillUI.Setup(slot, false, false, null, null, currentRole);
                if (skillUI.selectBtn != null) skillUI.selectBtn.gameObject.SetActive(false);
                if (skillUI.unequipBtn != null) skillUI.unequipBtn.gameObject.SetActive(false);
                if (skillUI.buyBtn != null) skillUI.buyBtn.gameObject.SetActive(false);
                if (skillUI.ownedBadge != null) skillUI.ownedBadge.SetActive(false);

                Button btn = itemGo.GetComponent<Button>();
                if (btn == null) btn = itemGo.AddComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => ShowSkillOrItemTooltip(slot, btnRect));
            }
            else
            {
                // Fallback: search for components
                Image[] images = itemGo.GetComponentsInChildren<Image>(true);
                if (images != null && images.Length > 0)
                {
                    Image iconImg = null;
                    foreach (var im in images)
                    {
                        if (im.gameObject != itemGo)
                        {
                            iconImg = im;
                            break;
                        }
                    }
                    if (iconImg == null) iconImg = images[0];
                    iconImg.gameObject.SetActive(true);
                    iconImg.sprite = slot.skillData.skillIcon;
                }

                Text[] texts = itemGo.GetComponentsInChildren<Text>(true);
                if (texts != null && texts.Length >= 2)
                {
                    texts[0].text = slot.skillData.skillName;
                    texts[1].text = slot.quantity.ToString();
                }
                else if (texts != null && texts.Length == 1)
                {
                    texts[0].text = $"{slot.skillData.skillName} x{slot.quantity}";
                }

                Button btn = itemGo.GetComponent<Button>();
                if (btn == null) btn = itemGo.AddComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => ShowSkillOrItemTooltip(slot, btnRect));
            }
        }
    }
    
    private void PopulateSkills(List<NPCActionConfig> npcSkills)
    {
        if (skillListContent == null) return;

        foreach (Transform child in skillListContent)
        {
            Destroy(child.gameObject);
        }
        
        if (npcSkills == null) return;
        
        foreach (var cfg in npcSkills)
        {
            if (cfg == null || cfg.skillSlot == null || cfg.skillSlot.skillData == null) continue;
            if (cfg.skillSlot.skillData.skillType == SkillType.Item) continue;
            
            SkillSlot slot = cfg.skillSlot;
            
            GameObject skillGo;
            if (skillBtnPrefab != null)
            {
                skillGo = Instantiate(skillBtnPrefab, skillListContent);
            }
            else
            {
                skillGo = new GameObject("SkillBtn", typeof(RectTransform));
                skillGo.transform.SetParent(skillListContent, false);
                Image img = skillGo.AddComponent<Image>();
                img.color = new Color(0.15f, 0.25f, 0.35f, 0.8f);
            }
            
            skillGo.name = $"Skill_{slot.skillData.skillName}";
            RectTransform btnRect = skillGo.GetComponent<RectTransform>();
            
            // 1. Try dedicated lightweight UI script
            OpponentItemUI oppUI = skillGo.GetComponent<OpponentItemUI>();
            if (oppUI != null)
            {
                oppUI.Setup(slot.skillData.skillIcon, slot.skillData.skillName, $"Lv.{slot.level}", () => OnSkillClicked(slot, btnRect));
            }
            // 2. Try the game's full RoleSkillItemUI component
            else if (skillGo.GetComponent<RoleSkillItemUI>() is RoleSkillItemUI skillUI)
            {
                skillUI.Setup(slot, false, false, null, null, currentRole);
                if (skillUI.selectBtn != null) skillUI.selectBtn.gameObject.SetActive(false);
                if (skillUI.unequipBtn != null) skillUI.unequipBtn.gameObject.SetActive(false);
                if (skillUI.buyBtn != null) skillUI.buyBtn.gameObject.SetActive(false);
                if (skillUI.ownedBadge != null) skillUI.ownedBadge.SetActive(false);
                
                Button btn = skillGo.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => OnSkillClicked(slot, btnRect));
                }
            }
            else
            {
                Button btn = skillGo.GetComponent<Button>();
                if (btn == null) btn = skillGo.AddComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => OnSkillClicked(slot, btnRect));
                
                Text[] texts = skillGo.GetComponentsInChildren<Text>(true);
                if (texts != null && texts.Length >= 2)
                {
                    texts[0].text = slot.skillData.skillName;
                    texts[1].text = $"Lv.{slot.level}";
                }
                else if (texts != null && texts.Length == 1)
                {
                    texts[0].text = $"{slot.skillData.skillName}  Lv.{slot.level}";
                }
                else
                {
                    GameObject tGo = new GameObject("Text", typeof(RectTransform));
                    tGo.transform.SetParent(skillGo.transform, false);
                    Text btnText = tGo.AddComponent<Text>();
                    RectTransform tRect = tGo.GetComponent<RectTransform>();
                    tRect.anchorMin = Vector2.zero;
                    tRect.anchorMax = Vector2.one;
                    tRect.sizeDelta = Vector2.zero;
                    
                    if (roleNameText != null) btnText.font = roleNameText.font;
                    btnText.fontSize = 13;
                    btnText.color = Color.white;
                    btnText.alignment = TextAnchor.MiddleCenter;
                    btnText.text = $"{slot.skillData.skillName}  Lv.{slot.level}";
                }
            }
        }
    }

    private void OnSkillClicked(SkillSlot slot, RectTransform clickedBtn)
    {
        if (slot == null) return;
        ShowSkillOrItemTooltip(slot, clickedBtn);
    }
    
    private void ShowEquipmentTooltip(EquipmentData equip, RectTransform clickedButton)
    {
        if (shopEquipPrefab == null || tooltipRoot == null || tooltipBlocker == null) return;
        
        tooltipBlocker.SetActive(true);
        canHideTooltipThisFrame = false;
        StartCoroutine(EnableHideTooltipNextFrame());

        foreach (Transform child in tooltipRoot)
        {
            Destroy(child.gameObject);
        }
        
        GameObject go = Instantiate(shopEquipPrefab, tooltipRoot);
        PositionTooltip(go, clickedButton);

        EquipItemUI equipUI = go.GetComponent<EquipItemUI>();
        if (equipUI != null)
        {
            equipUI.Setup(equip, false, false, null, null);
            if (equipUI.selectBtn != null) equipUI.selectBtn.gameObject.SetActive(false);
            if (equipUI.unequipBtn != null) equipUI.unequipBtn.gameObject.SetActive(false);
            if (equipUI.buyBtn != null) equipUI.buyBtn.gameObject.SetActive(false);
            if (equipUI.ownedBadge != null) equipUI.ownedBadge.SetActive(false);
        }
    }
    
    private void ShowSkillOrItemTooltip(SkillSlot slot, RectTransform clickedButton)
    {
        if (shopSkillPrefab == null || tooltipRoot == null || tooltipBlocker == null) return;
        
        tooltipBlocker.SetActive(true);
        canHideTooltipThisFrame = false;
        StartCoroutine(EnableHideTooltipNextFrame());

        foreach (Transform child in tooltipRoot)
        {
            Destroy(child.gameObject);
        }
        
        GameObject go = Instantiate(shopSkillPrefab, tooltipRoot);
        PositionTooltip(go, clickedButton);

        RoleSkillItemUI skillUI = go.GetComponent<RoleSkillItemUI>();
        if (skillUI != null)
        {
            skillUI.Setup(slot, false, false, null, null, currentRole);
            if (skillUI.selectBtn != null) skillUI.selectBtn.gameObject.SetActive(false);
            if (skillUI.unequipBtn != null) skillUI.unequipBtn.gameObject.SetActive(false);
            if (skillUI.buyBtn != null) skillUI.buyBtn.gameObject.SetActive(false);
            if (skillUI.ownedBadge != null) skillUI.ownedBadge.SetActive(false);
        }
    }
    
    private void PositionTooltip(GameObject tooltipGo, RectTransform clickedButton)
    {
        if (tooltipGo == null) return;
        
        if (clickedButton != null)
        {
            // Align world positions in UI screen space
            tooltipGo.transform.position = clickedButton.position;
            // Add relative local offset (e.g. 150 units above clicked button)
            tooltipGo.transform.localPosition += new Vector3(0f, 150f, 0f);
        }
        else
        {
            tooltipGo.transform.localPosition = Vector3.zero;
        }
    }

    private bool IsPointerOverTooltip()
    {
        if (tooltipRoot == null || tooltipRoot.childCount == 0) return false;
        
        Transform tooltipContent = tooltipRoot.GetChild(0);
        if (tooltipContent == null) return false;

        return IsPointerOverObject(tooltipContent.gameObject);
    }

    private bool IsPointerOverObject(GameObject target)
    {
        if (target == null) return false;

        UnityEngine.EventSystems.PointerEventData eventData = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
        {
            position = Input.mousePosition
        };
        List<UnityEngine.EventSystems.RaycastResult> results = new List<UnityEngine.EventSystems.RaycastResult>();
        UnityEngine.EventSystems.EventSystem.current.RaycastAll(eventData, results);

        foreach (var result in results)
        {
            Transform t = result.gameObject.transform;
            if (t == target.transform || t.IsChildOf(target.transform))
                return true;
        }
        return false;
    }

    private IEnumerator EnableHideTooltipNextFrame()
    {
        yield return null;
        canHideTooltipThisFrame = true;
    }

    private void HideTooltip()
    {
        if (tooltipBlocker != null) tooltipBlocker.SetActive(false);
        if (tooltipRoot != null)
        {
            foreach (Transform child in tooltipRoot)
            {
                Destroy(child.gameObject);
            }
        }
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private int GetFinalVitality(RoleData role)
    {
        int finalVit = role.vitality;
        if (role.equippedWeapon != null) finalVit += role.equippedWeapon.bonusVitality;
        if (role.equippedArmor != null) finalVit += role.equippedArmor.bonusVitality;
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories) if (acc != null) finalVit += acc.bonusVitality;
        }
        return finalVit;
    }

    private int GetFinalEndurance(RoleData role)
    {
        int finalEnd = role.endurance;
        if (role.equippedWeapon != null) finalEnd += role.equippedWeapon.bonusEndurance;
        if (role.equippedArmor != null) finalEnd += role.equippedArmor.bonusEndurance;
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories) if (acc != null) finalEnd += acc.bonusEndurance;
        }
        return finalEnd;
    }

    private int GetFinalStrength(RoleData role)
    {
        int finalStr = role.strength;
        if (role.equippedWeapon != null) finalStr += role.equippedWeapon.bonusStrength;
        if (role.equippedArmor != null) finalStr += role.equippedArmor.bonusStrength;
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories) if (acc != null) finalStr += acc.bonusStrength;
        }
        return finalStr;
    }

    private int GetFinalMentality(RoleData role)
    {
        int finalMen = role.mentality;
        if (role.equippedWeapon != null) finalMen += role.equippedWeapon.bonusMentality;
        if (role.equippedArmor != null) finalMen += role.equippedArmor.bonusMentality;
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories) if (acc != null) finalMen += acc.bonusMentality;
        }
        return finalMen;
    }

    private int GetFinalMaxLife(RoleData role)
    {
        int total = role.maxBasicLife + GetFinalVitality(role) * 6;
        if (role.equippedWeapon != null) total += role.equippedWeapon.bonusLife;
        if (role.equippedArmor != null) total += role.equippedArmor.bonusLife;
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories) if (acc != null) total += acc.bonusLife;
        }
        return total;
    }

    private int GetFinalMaxStamina(RoleData role)
    {
        int baseMax = role.maxStamina + Mathf.FloorToInt(GetFinalEndurance(role) / 4f);
        if (role.equippedWeapon != null) baseMax += role.equippedWeapon.bonusStamina;
        if (role.equippedArmor != null) baseMax += role.equippedArmor.bonusStamina;
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories) if (acc != null) baseMax += acc.bonusStamina;
        }
        if (role.equippedAccessories != null)
        {
            foreach (var acc in role.equippedAccessories) if (acc != null) baseMax += acc.bonusStamina;
        }
        return Mathf.Max(1, baseMax);
    }
}
