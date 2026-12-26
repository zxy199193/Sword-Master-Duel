using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M1 全量资产稳定 ID 注册表（由导表工具自动更新，彻底解决读档资产字典漏注册问题）
/// </summary>
[CreateAssetMenu(fileName = "SMDContentRegistry", menuName = "SwordMaster/M1/Content Registry")]
public class SMDContentRegistry : ScriptableObject
{
    public CombatMathConfig combatMathConfig;
    public StatusDatabase statusDatabase;
    public HubUpgradeTreeData hubUpgradeTree;

    public List<RoleData> roles = new List<RoleData>();
    public List<SkillData> skills = new List<SkillData>();
    public List<EquipmentData> equipments = new List<EquipmentData>();
    public List<StageNodeMapData> stages = new List<StageNodeMapData>();
    public List<EncounterEventData> events = new List<EncounterEventData>();
    public List<DialogueSequenceData> dialogues = new List<DialogueSequenceData>();

    private Dictionary<string, RoleData> roleMap;
    private Dictionary<string, SkillData> skillMap;
    private Dictionary<string, EquipmentData> equipMap;
    private Dictionary<string, StageNodeMapData> stageMap;
    private Dictionary<string, EncounterEventData> eventMap;
    private Dictionary<string, DialogueSequenceData> dialogueMap;

    public void RebuildLookup()
    {
        roleMap = new Dictionary<string, RoleData>(StringComparer.Ordinal);
        skillMap = new Dictionary<string, SkillData>(StringComparer.Ordinal);
        equipMap = new Dictionary<string, EquipmentData>(StringComparer.Ordinal);
        stageMap = new Dictionary<string, StageNodeMapData>(StringComparer.Ordinal);
        eventMap = new Dictionary<string, EncounterEventData>(StringComparer.Ordinal);
        dialogueMap = new Dictionary<string, DialogueSequenceData>(StringComparer.Ordinal);

        if (roles != null)
        {
            foreach (var r in roles)
            {
                if (r == null) continue;
                RegisterKey(roleMap, r.GetStableId(), r);
                RegisterKey(roleMap, r.name, r);
            }
        }
        if (skills != null)
        {
            foreach (var s in skills)
            {
                if (s == null) continue;
                RegisterKey(skillMap, s.GetStableId(), s);
                RegisterKey(skillMap, s.name, s);
            }
        }
        if (equipments != null)
        {
            foreach (var e in equipments)
            {
                if (e == null) continue;
                RegisterKey(equipMap, e.GetStableId(), e);
                RegisterKey(equipMap, e.name, e);
            }
        }
        if (stages != null)
        {
            foreach (var st in stages)
            {
                if (st == null) continue;
                RegisterKey(stageMap, st.stageId, st);
                RegisterKey(stageMap, st.name, st);
            }
        }
        if (events != null)
        {
            foreach (var ev in events)
            {
                if (ev == null) continue;
                RegisterKey(eventMap, ev.id, ev);
                RegisterKey(eventMap, ev.name, ev);
            }
        }
        if (dialogues != null)
        {
            foreach (var d in dialogues)
            {
                if (d == null) continue;
                RegisterKey(dialogueMap, d.id, d);
                RegisterKey(dialogueMap, d.name, d);
            }
        }
    }

    private void EnsureLookup()
    {
        if (roleMap == null) RebuildLookup();
    }

    private static void RegisterKey<T>(Dictionary<string, T> dict, string key, T val)
    {
        if (!string.IsNullOrEmpty(key) && !dict.ContainsKey(key)) dict[key] = val;
    }

    public RoleData GetRole(string idOrName)
    {
        if (string.IsNullOrEmpty(idOrName)) return null;
        EnsureLookup();
        return roleMap.TryGetValue(idOrName, out var r) ? r : null;
    }

    public SkillData GetSkill(string idOrName)
    {
        if (string.IsNullOrEmpty(idOrName)) return null;
        EnsureLookup();
        return skillMap.TryGetValue(idOrName, out var s) ? s : null;
    }

    public EquipmentData GetEquipment(string idOrName)
    {
        if (string.IsNullOrEmpty(idOrName)) return null;
        EnsureLookup();
        return equipMap.TryGetValue(idOrName, out var e) ? e : null;
    }

    public StageNodeMapData GetStage(string stageId)
    {
        if (string.IsNullOrEmpty(stageId)) return null;
        EnsureLookup();
        return stageMap.TryGetValue(stageId, out var st) ? st : null;
    }

    public EncounterEventData GetEvent(string eventId)
    {
        if (string.IsNullOrEmpty(eventId)) return null;
        EnsureLookup();
        return eventMap.TryGetValue(eventId, out var ev) ? ev : null;
    }

    public DialogueSequenceData GetDialogue(string dialogueId)
    {
        if (string.IsNullOrEmpty(dialogueId)) return null;
        EnsureLookup();
        return dialogueMap.TryGetValue(dialogueId, out var d) ? d : null;
    }

    public DialogueSequenceData FindPreBossInquiryDialogue(string bossId)
    {
        if (string.IsNullOrEmpty(bossId) || dialogues == null) return null;
        return dialogues.Find(d => d != null &&
            d.triggerContext == DialogueTriggerContext.PreBossInquiry &&
            d.speakerNpcOrRoleId == bossId);
    }
}
