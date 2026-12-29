using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2B 废土奇遇事件配置资产
/// </summary>
[CreateAssetMenu(fileName = "NewEvent", menuName = "SwordMaster/M1/Encounter Event Data")]
public class EncounterEventData : ScriptableObject
{
    public string id;
    public string eventTitle;
    [TextArea] public string eventDescription;
    public bool isEasterEggNpcEvent = false;
    public int eventWeight = 25;
    public Sprite eventPortrait;
    public List<DialogueChoiceEntry> choices = new List<DialogueChoiceEntry>();
}
