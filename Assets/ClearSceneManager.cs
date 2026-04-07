using UnityEngine;

public class ClearSceneManager : MonoBehaviour
{
    void Awake()
    {
        EnsureClearSceneInputState();
    }

    void OnEnable()
    {
        EnsureClearSceneInputState();
    }

    void EnsureClearSceneInputState()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioManager.FadeBgmMix(1f, 0.1f);
    }

    public void GoToTitle()
    {
        if (SceneFader.IsTransitioning()) return;
        EnsureClearSceneInputState();
        SceneFader.TransitionToScene(GameScenes.Title);
    }

    public void PlayAgainFromStage1()
    {
        if (SceneFader.IsTransitioning()) return;

        if (DifficultyManager.Instance != null)
            DifficultyManager.Instance.SetStage(1);

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SceneFader.TransitionToScene(GameScenes.Stage1);
    }
}
