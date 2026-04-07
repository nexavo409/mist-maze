using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TitleManager : MonoBehaviour
{
    public GameObject difficultyPanel;
    public GameObject stageSelectPanel;
    public GameObject optionsButton;

    // ステージボタンとテキスト
    public Button stage1Button;
    public Button stage2Button;
    public Button stage3Button;
    public TMP_Text stage1Text;
    public TMP_Text stage2Text;
    public TMP_Text stage3Text;
    public TMP_Text progressInfoText; // 任意：進行状況表示

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioManager.FadeBgmMix(1f, 0.1f);

        if (DifficultyManager.Instance == null)
        {
            GameObject dm = new GameObject("DifficultyManager");
            dm.AddComponent<DifficultyManager>();
        }

        if (difficultyPanel != null) difficultyPanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        UpdateStageButtons();
    }

    void OnEnable()
    {
        UpdateStageButtons();
    }

    public void OnStartButton()
    {
        if (SceneFader.IsTransitioning()) return;
        if (difficultyPanel != null) difficultyPanel.SetActive(true);
        if (optionsButton != null) optionsButton.SetActive(false);
    }

    public void OnBackButton()
    {
        if (SceneFader.IsTransitioning()) return;
        if (difficultyPanel != null) difficultyPanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (optionsButton != null) optionsButton.SetActive(true);
    }

    public void OnBackFromStage()
    {
        if (SceneFader.IsTransitioning()) return;
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (difficultyPanel != null) difficultyPanel.SetActive(true);
        UpdateStageButtons();
    }

    public void OnOptionsButton()
    {
        if (SceneFader.IsTransitioning()) return;
        if (OptionsManager.Instance != null)
            OptionsManager.Instance.ToggleOptions();
    }

    // 難易度選択 → ステージ選択へ
    public void SelectDifficulty(int level)
    {
        DifficultyManager.Instance.SetDifficulty(level);
        if (difficultyPanel != null) difficultyPanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(true);
        UpdateStageButtons();
    }

    void UpdateStageButtons()
    {
        if (DifficultyManager.Instance == null) return;

        var diff = DifficultyManager.Instance.currentDifficulty;
        int cleared = DifficultyManager.GetMaxClearedStage(diff);

        SetStageButton(stage1Button, stage1Text, 1, cleared, "ステージ1");
        SetStageButton(stage2Button, stage2Text, 2, cleared, "ステージ2");
        SetStageButton(stage3Button, stage3Text, 3, cleared, "ステージ3");

        if (progressInfoText != null)
        {
            int unlockedCount = Mathf.Clamp(cleared + 1, 1, 3);
            progressInfoText.text = $"難易度: {GetDifficultyLabel(diff)}  進行: {unlockedCount}/3";
        }
    }

    void SetStageButton(Button btn, TMP_Text txt, int stage, int cleared, string label)
    {
        if (btn == null) return;
        bool unlocked = (stage == 1) || (cleared >= stage - 1);
        btn.gameObject.SetActive(true);
        btn.interactable = unlocked;

        ColorBlock colors = btn.colors;
        colors.normalColor = unlocked ? new Color(1f, 1f, 1f, 1f) : new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.highlightedColor = unlocked ? new Color(1f, 1f, 1f, 1f) : new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.pressedColor = unlocked ? new Color(0.85f, 0.85f, 0.85f, 1f) : new Color(0.72f, 0.72f, 0.72f, 1f);
        colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 1f);
        btn.colors = colors;

        if (txt != null)
        {
            txt.text = label;
            Color c = txt.color;
            c.a = unlocked ? 1f : 0.45f;
            txt.color = c;
        }
    }

    // ステージ選択
    public void SelectStage(int stage)
    {
        if (DifficultyManager.Instance == null) return;

        int cleared = DifficultyManager.GetMaxClearedStage(DifficultyManager.Instance.currentDifficulty);
        bool unlocked = (stage == 1) || (cleared >= stage - 1);
        if (!unlocked) return;
        if (SceneFader.IsTransitioning()) return;

        DifficultyManager.Instance.SetStage(stage);
        SceneFader.TransitionToScene(DifficultyManager.GetSceneName(stage));
    }

    string GetDifficultyLabel(DifficultyManager.Difficulty difficulty)
    {
        switch (difficulty)
        {
            case DifficultyManager.Difficulty.Easy: return "Easy";
            case DifficultyManager.Difficulty.Hard: return "Hard";
            default: return "Normal";
        }
    }
}
