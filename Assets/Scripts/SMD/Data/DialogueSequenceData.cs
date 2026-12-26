using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战前问心、据点极简短句与结局抉择序列（对应 events_and_dialogues.json）
/// </summary>
[CreateAssetMenu(fileName = "NewDialogue", menuName = "SwordMaster/M1/Dialogue Sequence Data")]
public class DialogueSequenceData : ScriptableObject
{
    public string id;
    public string speakerNpcOrRoleId;
    public DialogueTriggerContext triggerContext = DialogueTriggerContext.PreBossInquiry;
    public string requiredClueId;
    public Sprite defaultPortrait;
    public List<DialogueLineEntry> lines = new List<DialogueLineEntry>();
    public List<DialogueChoiceEntry> choices = new List<DialogueChoiceEntry>();
}
