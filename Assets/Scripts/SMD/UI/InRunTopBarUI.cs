using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P2-B 局内全节点常驻清晰资源顶栏（嵌入 UI_InquiryDialogue_V2 与 UI_Campfire_Xilu）。
/// 显示格式与 StageRouteUIManager 统一：血 cur/max / 甲 cur / 炭 N / 水 M / [行囊]。
/// </summary>
public class InRunTopBarUI : MonoBehaviour
{
    public Text hpText;
    public Text armorText;
    public Text coalText;
    public Text waterText;
    public Button openLoadoutBtn;
    public Button openAudioSettingsBtn;

    private static readonly List<InRunTopBarUI> ActiveBars = new List<InRunTopBarUI>();
    private bool listenerBound;

    private void OnEnable()
    {
        if (!ActiveBars.Contains(this)) ActiveBars.Add(this);
        if (!listenerBound)
        {
            listenerBound = true;
            if (openLoadoutBtn != null) openLoadoutBtn.onClick.AddListener(CharacterLoadoutPanelUI.ToggleOrShow);
            if (openAudioSettingsBtn != null) openAudioSettingsBtn.onClick.AddListener(AudioSettingsModalUI.ToggleOrShow);
        }
        Refresh();
    }

    private void OnDisable()
    {
        ActiveBars.Remove(this);
    }

    public void Refresh()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.playerProfile == null) return;
        var profile = gm.playerProfile;

        if (hpText != null) hpText.text = $"血 {profile.currentHp}/{profile.GetFinalMaxLife()}";
        if (armorText != null) armorText.text = $"甲 {profile.currentExtraLife}";
        if (coalText != null) coalText.text = $"炭 {profile.totalGold}";
        if (waterText != null) waterText.text = $"水 {profile.cleanWater}";
    }

    public static void RefreshAllActive()
    {
        for (int i = ActiveBars.Count - 1; i >= 0; i--)
        {
            if (ActiveBars[i] == null)
            {
                ActiveBars.RemoveAt(i);
                continue;
            }
            ActiveBars[i].Refresh();
        }
    }
}
