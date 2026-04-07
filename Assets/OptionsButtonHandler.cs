using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class OptionsButtonHandler : MonoBehaviour
{
    Button button;

    void Awake()
    {
        button = GetComponent<Button>();
    }

    void OnEnable()
    {
        if (button != null)
            button.onClick.AddListener(OnClickOptions);
    }

    void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(OnClickOptions);
    }

    void OnClickOptions()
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

        if (OptionsManager.Instance != null)
            OptionsManager.Instance.ToggleOptions();
    }
}
