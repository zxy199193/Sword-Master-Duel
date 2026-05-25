using UnityEngine;
using UnityEngine.UI;
using System;

public class OpponentItemUI : MonoBehaviour
{
    [Header("UI References")]
    public Image iconImage;
    public Text nameText;
    public Text extraText; // For level (e.g., "Lv.3") or quantity (e.g., "x5")
    public Button clickButton;

    public void Setup(Sprite icon, string name, string extra, Action onClick)
    {
        if (iconImage != null)
        {
            iconImage.gameObject.SetActive(icon != null);
            iconImage.sprite = icon;
        }
        if (nameText != null)
        {
            nameText.text = name;
        }
        if (extraText != null)
        {
            extraText.gameObject.SetActive(!string.IsNullOrEmpty(extra));
            extraText.text = extra;
        }
        if (clickButton != null)
        {
            clickButton.onClick.RemoveAllListeners();
            if (onClick != null)
            {
                clickButton.onClick.AddListener(() => onClick());
            }
        }
    }
}
