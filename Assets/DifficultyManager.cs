using UnityEngine;

[DefaultExecutionOrder(-200)]
public class DifficultyManager : MonoBehaviour
{
    public static DifficultyManager Instance;

    public enum Difficulty { Easy, Normal, Hard }

    [System.Serializable]
    public struct DifficultySettings
    {
        public float patrolSpeed;
        public float chaseSpeed;
        public float patrolDistance;
        public float chaseDistance;
        public float timeLimit;
        public float chaseLingerTime;
    }

    const string CurrentDifficultyKey = "CurrentDifficulty";
    const string CurrentStageKey = "CurrentStage";

    [Header("現在状態")]
    public Difficulty currentDifficulty = Difficulty.Normal;
    public int currentStage = 1;

    [Header("難易度設定")]
    public DifficultySettings easySettings = new DifficultySettings
    {
        patrolSpeed = 1.5f,
        chaseSpeed = 3f,
        patrolDistance = 5f,
        chaseDistance = 10f,
        timeLimit = 180f,
        chaseLingerTime = 3f
    };

    public DifficultySettings normalSettings = new DifficultySettings
    {
        patrolSpeed = 2f,
        chaseSpeed = 5f,
        patrolDistance = 7f,
        chaseDistance = 15f,
        timeLimit = 120f,
        chaseLingerTime = 6f
    };

    public DifficultySettings hardSettings = new DifficultySettings
    {
        patrolSpeed = 3f,
        chaseSpeed = 9f,
        patrolDistance = 12f,
        chaseDistance = 25f,
        timeLimit = 90f,
        chaseLingerTime = 10f
    };

    public float patrolSpeed => GetSettings(currentDifficulty).patrolSpeed;
    public float chaseSpeed => GetSettings(currentDifficulty).chaseSpeed;
    public float patrolDistance => GetSettings(currentDifficulty).patrolDistance;
    public float chaseDistance => GetSettings(currentDifficulty).chaseDistance;
    public float timeLimit => GetSettings(currentDifficulty).timeLimit;
    public float chaseLingerTime => GetSettings(currentDifficulty).chaseLingerTime;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadRuntimeState();
    }

    void OnApplicationQuit()
    {
        SaveRuntimeState();
        DelayedPlayerPrefs.SaveNow();
    }

    void OnDisable()
    {
        if (Instance == this)
            SaveRuntimeState();
    }

    public void SetDifficulty(int level)
    {
        int max = System.Enum.GetValues(typeof(Difficulty)).Length - 1;
        level = Mathf.Clamp(level, 0, max);
        currentDifficulty = (Difficulty)level;
        SaveRuntimeState();
    }

    public void SetStage(int stage)
    {
        currentStage = Mathf.Clamp(stage, 1, 3);
        SaveRuntimeState();
    }

    DifficultySettings GetSettings(Difficulty difficulty)
    {
        switch (difficulty)
        {
            case Difficulty.Easy: return easySettings;
            case Difficulty.Hard: return hardSettings;
            default: return normalSettings;
        }
    }

    void LoadRuntimeState()
    {
        int maxDifficulty = System.Enum.GetValues(typeof(Difficulty)).Length - 1;
        int loadedDifficulty = PlayerPrefs.GetInt(CurrentDifficultyKey, (int)Difficulty.Normal);
        currentDifficulty = (Difficulty)Mathf.Clamp(loadedDifficulty, 0, maxDifficulty);
        currentStage = Mathf.Clamp(PlayerPrefs.GetInt(CurrentStageKey, 1), 1, 3);
    }

    void SaveRuntimeState()
    {
        PlayerPrefs.SetInt(CurrentDifficultyKey, (int)currentDifficulty);
        PlayerPrefs.SetInt(CurrentStageKey, currentStage);
        DelayedPlayerPrefs.MarkDirty();
    }

    // 難易度ごとのクリア状況（PlayerPrefs）
    public static int GetMaxClearedStage(Difficulty diff)
    {
        return PlayerPrefs.GetInt("MaxCleared_" + diff, 0);
    }

    public static void SaveClearedStage(int stage, Difficulty diff)
    {
        string key = "MaxCleared_" + diff;
        if (stage > PlayerPrefs.GetInt(key, 0))
        {
            PlayerPrefs.SetInt(key, stage);
            DelayedPlayerPrefs.MarkDirty();
        }
    }

    public static void ResetProgress()
    {
        for (int i = 0; i < System.Enum.GetValues(typeof(Difficulty)).Length; i++)
        {
            string key = "MaxCleared_" + ((Difficulty)i);
            PlayerPrefs.DeleteKey(key);
        }
        PlayerPrefs.DeleteKey(CurrentStageKey);
        DelayedPlayerPrefs.MarkDirty();
    }

    // 次のステージのシーン名
    public static string GetSceneName(int stage)
    {
        switch (stage)
        {
            case 1: return GameScenes.Stage1;
            case 2: return GameScenes.Stage2;
            case 3: return GameScenes.Stage3;
            default: return GameScenes.Clear;
        }
    }
}
