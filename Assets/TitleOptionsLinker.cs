using UnityEngine;

public class TitleOptionsLinker : MonoBehaviour
{
    public GameObject optionsPanel;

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

        if (OptionsManager.Instance != null && optionsPanel != null)
        {
            OptionsManager.Instance.optionsPanel = optionsPanel;
            if (optionsPanel.activeSelf)
                optionsPanel.SetActive(false);
        }
    }
}
