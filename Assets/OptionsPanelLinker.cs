using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class OptionsPanelLinker : MonoBehaviour
{
    void Start()
    {
        if (OptionsManager.Instance == null)
        {
            OptionsManager found = FindFirstObjectByType<OptionsManager>();
            if (found == null)
            {
                GameObject manager = new GameObject("OptionsManager");
                found = manager.AddComponent<OptionsManager>();
            }
            if (OptionsManager.Instance == null)
                OptionsManager.Instance = found;
        }

        if (OptionsManager.Instance == null) return;

        OptionsManager.Instance.optionsPanel = gameObject;

        foreach (Slider s in GetComponentsInChildren<Slider>(true))
        {
            string sliderName = s.gameObject.name.ToLowerInvariant();

            if (sliderName.Contains("sensitivity"))
            {
                OptionsManager.Instance.sensitivitySlider = s;
                s.onValueChanged.RemoveListener(OptionsManager.Instance.OnSensitivityChanged);
                s.onValueChanged.AddListener(OptionsManager.Instance.OnSensitivityChanged);
                continue;
            }

            if (sliderName.Contains("bgm"))
            {
                OptionsManager.Instance.bgmVolumeSlider = s;
                s.onValueChanged.RemoveListener(OptionsManager.Instance.OnBgmVolumeChanged);
                s.onValueChanged.AddListener(OptionsManager.Instance.OnBgmVolumeChanged);
                continue;
            }

            if (sliderName.Contains("sevolume") || sliderName.Contains("sfx") || sliderName == "seslider")
            {
                OptionsManager.Instance.seVolumeSlider = s;
                s.onValueChanged.RemoveListener(OptionsManager.Instance.OnSeVolumeChanged);
                s.onValueChanged.AddListener(OptionsManager.Instance.OnSeVolumeChanged);
                continue;
            }

            if (sliderName == "volumeslider" || sliderName == "volume")
            {
                OptionsManager.Instance.volumeSlider = s;
                s.onValueChanged.RemoveListener(OptionsManager.Instance.OnVolumeChanged);
                s.onValueChanged.AddListener(OptionsManager.Instance.OnVolumeChanged);
            }
        }

        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
        {
            string textName = t.gameObject.name.ToLowerInvariant();
            if (textName == "sensitivityvalue") OptionsManager.Instance.sensitivityValueText = t;
            else if (textName.Contains("bgm") && textName.Contains("value")) OptionsManager.Instance.bgmVolumeValueText = t;
            else if ((textName.Contains("se") || textName.Contains("sfx")) && textName.Contains("value")) OptionsManager.Instance.seVolumeValueText = t;
            else if (textName == "volumevalue") OptionsManager.Instance.volumeValueText = t;
        }

        foreach (Button b in GetComponentsInChildren<Button>(true))
        {
            string buttonName = b.gameObject.name.ToLowerInvariant();

            if (buttonName == "closebutton" || buttonName == "closebutto")
            {
                b.onClick.RemoveListener(OptionsManager.Instance.CloseOptions);
                b.onClick.AddListener(OptionsManager.Instance.CloseOptions);
                continue;
            }

            if (buttonName.Contains("apply"))
            {
                b.onClick.RemoveListener(OptionsManager.Instance.ApplySettings);
                b.onClick.AddListener(OptionsManager.Instance.ApplySettings);
                continue;
            }

            if (buttonName.Contains("cancel"))
            {
                b.onClick.RemoveListener(OptionsManager.Instance.CancelAndCloseOptions);
                b.onClick.AddListener(OptionsManager.Instance.CancelAndCloseOptions);
                continue;
            }

            if (buttonName.Contains("reset") || buttonName.Contains("default"))
            {
                b.onClick.RemoveListener(OptionsManager.Instance.ResetSettingsToDefault);
                b.onClick.AddListener(OptionsManager.Instance.ResetSettingsToDefault);
            }
        }

        // 起動直後の表示を、適用済み設定値に同期
        OptionsManager.Instance.RefreshUiToCurrentValues();
    }
}
