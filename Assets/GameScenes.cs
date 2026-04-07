using System;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameScenes
{
    public const string Title = "TitleScene";
    public const string Clear = "ClearScene";
    public const string Stage1 = "SampleScene";
    public const string Stage2 = "Stage2";
    public const string Stage3 = "Stage3";

    public static bool IsGameplayScene(string sceneName)
    {
        return sceneName == Stage1 || sceneName == Stage2 || sceneName == Stage3;
    }

    public static bool IsMenuScene(string sceneName)
    {
        return sceneName == Title || sceneName == Clear;
    }
}

public static class SaveDataVersioning
{
    const string SaveVersionKey = "SaveDataVersion";
    const int CurrentVersion = 2;

    public static void EnsureCurrentVersion()
    {
        int version = PlayerPrefs.GetInt(SaveVersionKey, 0);
        if (version >= CurrentVersion) return;

        if (version < 1)
            MigrateToV1();
        if (version < 2)
            MigrateToV2();

        PlayerPrefs.SetInt(SaveVersionKey, CurrentVersion);
        PlayerPrefs.Save();
        Debug.Log($"[SaveDataVersioning] Save schema migrated to v{CurrentVersion}.");
    }

    static void MigrateToV1()
    {
        // 旧VolumeキーしかないプロジェクトをBGM/SE分離に移行
        if (!PlayerPrefs.HasKey("BgmVolume") && PlayerPrefs.HasKey("Volume"))
            PlayerPrefs.SetFloat("BgmVolume", PlayerPrefs.GetFloat("Volume", 1f));
        if (!PlayerPrefs.HasKey("SeVolume") && PlayerPrefs.HasKey("Volume"))
            PlayerPrefs.SetFloat("SeVolume", PlayerPrefs.GetFloat("Volume", 1f));
    }

    static void MigrateToV2()
    {
        // 難易度/ステージを範囲内に丸める
        int difficulty = Mathf.Clamp(PlayerPrefs.GetInt("CurrentDifficulty", 1), 0, 2);
        int stage = Mathf.Clamp(PlayerPrefs.GetInt("CurrentStage", 1), 1, 3);
        PlayerPrefs.SetInt("CurrentDifficulty", difficulty);
        PlayerPrefs.SetInt("CurrentStage", stage);
    }
}

public static class DelayedPlayerPrefs
{
    const float DefaultDelaySeconds = 0.7f;

    static bool initialized;
    static bool dirty;
    static float saveAtRealtime;

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        GameObject obj = new GameObject("DelayedPlayerPrefsRunner");
        UnityEngine.Object.DontDestroyOnLoad(obj);
        obj.AddComponent<DelayedPlayerPrefsRunner>();
    }

    public static void MarkDirty(float delaySeconds = DefaultDelaySeconds)
    {
        Initialize();
        dirty = true;
        saveAtRealtime = Time.realtimeSinceStartup + Mathf.Max(0.05f, delaySeconds);
    }

    public static void SaveNow()
    {
        if (!dirty) return;
        try
        {
            PlayerPrefs.Save();
            dirty = false;
        }
        catch (Exception e)
        {
            Debug.LogError($"[DelayedPlayerPrefs] Save failed: {e.Message}");
        }
    }

    internal static void Tick()
    {
        if (!dirty) return;
        if (Time.realtimeSinceStartup < saveAtRealtime) return;
        SaveNow();
    }
}

public static class QAChecklist
{
    static readonly string[] steps =
    {
        "タイトル表示",
        "ゲーム開始",
        "鍵取得",
        "ステージクリア",
        "次ステージ遷移",
        "全ステージクリア",
        "タイトルへ戻る"
    };

    static bool loggedOnce;

    public static void LogOnce()
    {
        if (loggedOnce) return;
        loggedOnce = true;
        LogChecklistToConsole();
    }

    public static void LogChecklistToConsole()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("[QA Checklist]");
        for (int i = 0; i < steps.Length; i++)
            sb.AppendLine($"{i + 1}. {steps[i]}");
        sb.AppendLine("Tip: F8 でチェックリスト再表示 / F9 でシーン診断再実行");
        Debug.Log(sb.ToString());
    }
}

public static class RuntimeExceptionLogger
{
    static bool initialized;
    static readonly object fileLock = new object();
    static string logFilePath;

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        string logDir = Path.Combine(Application.persistentDataPath, "Logs");
        Directory.CreateDirectory(logDir);
        string fileName = $"runtime-{DateTime.Now:yyyyMMdd}.log";
        logFilePath = Path.Combine(logDir, fileName);

        Application.logMessageReceivedThreaded += OnLogMessageReceived;
        AppendLine($"===== Session Start {DateTime.Now:yyyy-MM-dd HH:mm:ss} =====");
    }

    static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert)
            return;

        AppendLine($"{DateTime.Now:HH:mm:ss.fff} [{type}] {condition}");
        if (!string.IsNullOrEmpty(stackTrace))
            AppendLine(stackTrace);
    }

    static void AppendLine(string text)
    {
        if (string.IsNullOrEmpty(logFilePath)) return;
        lock (fileLock)
        {
            try
            {
                File.AppendAllText(logFilePath, text + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // ログ出力失敗時はゲーム挙動を止めない
            }
        }
    }
}

[Serializable]
public class RuntimeSessionMetricsRecord
{
    public string sessionId;
    public string timestampUtc;
    public string flushReason;
    public string currentScene;
    public float sessionSeconds;
    public int sceneLoadCount;
    public int totalLogs;
    public int warningCount;
    public int errorCount;
    public int exceptionCount;
    public int assertCount;
    public float logsPerMinute;
    public float errorRatePerMinute;
    public float exceptionRatePerMinute;
    public int totalSessionCount;
    public int suspectedCrashCount;
    public float suspectedCrashRate;
    public bool previousSessionLikelyCrashed;
    public string appVersion;
    public string unityVersion;
    public string platform;
}

public static class RuntimeReliabilityMetrics
{
    const string SessionCountKey = "Metrics_SessionCount";
    const string SessionOpenKey = "Metrics_SessionOpen";
    const string SuspectedCrashCountKey = "Metrics_SuspectedCrashCount";
    const float HeartbeatSeconds = 30f;

    static bool initialized;
    static bool finalized;
    static readonly object fileLock = new object();
    static string outputFilePath;
    static string sessionId;
    static DateTime sessionStartUtc;
    static float sessionStartRealtime;
    static float nextHeartbeatRealtime;
    static string lastSceneName;
    static int totalSessionCount;
    static int suspectedCrashCount;
    static bool previousSessionLikelyCrashed;

    static int totalLogs;
    static int warningCount;
    static int errorCount;
    static int exceptionCount;
    static int assertCount;
    static int sceneLoadCount;

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        sessionId = Guid.NewGuid().ToString("N");
        sessionStartUtc = DateTime.UtcNow;
        sessionStartRealtime = Time.realtimeSinceStartup;
        lastSceneName = SceneManager.GetActiveScene().name;
        nextHeartbeatRealtime = Time.realtimeSinceStartup + HeartbeatSeconds;

        PrepareLifecycleCounters();
        PrepareOutputFile();

        Application.logMessageReceivedThreaded += OnLogMessageReceived;
        SceneManager.sceneLoaded += OnSceneLoaded;

        WriteSnapshot("session_start");
    }

    static void PrepareLifecycleCounters()
    {
        totalSessionCount = Mathf.Max(1, PlayerPrefs.GetInt(SessionCountKey, 0) + 1);
        suspectedCrashCount = Mathf.Max(0, PlayerPrefs.GetInt(SuspectedCrashCountKey, 0));
        previousSessionLikelyCrashed = PlayerPrefs.GetInt(SessionOpenKey, 0) == 1;

        if (previousSessionLikelyCrashed)
            suspectedCrashCount++;

        PlayerPrefs.SetInt(SessionCountKey, totalSessionCount);
        PlayerPrefs.SetInt(SuspectedCrashCountKey, suspectedCrashCount);
        PlayerPrefs.SetInt(SessionOpenKey, 1);

        // セッション開始マーカーはクラッシュ判定に使うため即時保存
        PlayerPrefs.Save();
    }

    static void PrepareOutputFile()
    {
        string dir = Path.Combine(Application.persistentDataPath, "Metrics");
        Directory.CreateDirectory(dir);
        string fileName = $"reliability-{DateTime.Now:yyyyMMdd}.jsonl";
        outputFilePath = Path.Combine(dir, fileName);
    }

    static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    {
        Interlocked.Increment(ref totalLogs);

        switch (type)
        {
            case LogType.Warning:
                Interlocked.Increment(ref warningCount);
                break;
            case LogType.Error:
                Interlocked.Increment(ref errorCount);
                break;
            case LogType.Exception:
                Interlocked.Increment(ref exceptionCount);
                break;
            case LogType.Assert:
                Interlocked.Increment(ref assertCount);
                break;
        }
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        lastSceneName = scene.name;
        Interlocked.Increment(ref sceneLoadCount);
    }

    public static void Tick()
    {
        if (!initialized || finalized) return;
        if (Time.realtimeSinceStartup < nextHeartbeatRealtime) return;

        nextHeartbeatRealtime = Time.realtimeSinceStartup + HeartbeatSeconds;
        WriteSnapshot("heartbeat");
    }

    public static void FlushSnapshot(string reason)
    {
        if (!initialized || finalized) return;
        WriteSnapshot(string.IsNullOrEmpty(reason) ? "manual_flush" : reason);
    }

    public static void FinalizeSession(string reason)
    {
        if (!initialized || finalized) return;
        finalized = true;

        WriteSnapshot(string.IsNullOrEmpty(reason) ? "session_end" : reason);

        Application.logMessageReceivedThreaded -= OnLogMessageReceived;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        PlayerPrefs.SetInt(SessionOpenKey, 0);
        PlayerPrefs.Save();
    }

    static void WriteSnapshot(string reason)
    {
        if (string.IsNullOrEmpty(outputFilePath)) return;

        float sessionSeconds = Mathf.Max(0.01f, Time.realtimeSinceStartup - sessionStartRealtime);
        float minutes = Mathf.Max(0.0167f, sessionSeconds / 60f);

        int logs = Interlocked.CompareExchange(ref totalLogs, 0, 0);
        int warnings = Interlocked.CompareExchange(ref warningCount, 0, 0);
        int errors = Interlocked.CompareExchange(ref errorCount, 0, 0);
        int exceptions = Interlocked.CompareExchange(ref exceptionCount, 0, 0);
        int asserts = Interlocked.CompareExchange(ref assertCount, 0, 0);
        int loadedScenes = Interlocked.CompareExchange(ref sceneLoadCount, 0, 0);

        RuntimeSessionMetricsRecord record = new RuntimeSessionMetricsRecord
        {
            sessionId = sessionId,
            timestampUtc = DateTime.UtcNow.ToString("o"),
            flushReason = reason,
            currentScene = string.IsNullOrEmpty(lastSceneName) ? SceneManager.GetActiveScene().name : lastSceneName,
            sessionSeconds = sessionSeconds,
            sceneLoadCount = loadedScenes,
            totalLogs = logs,
            warningCount = warnings,
            errorCount = errors,
            exceptionCount = exceptions,
            assertCount = asserts,
            logsPerMinute = logs / minutes,
            errorRatePerMinute = (errors + asserts) / minutes,
            exceptionRatePerMinute = exceptions / minutes,
            totalSessionCount = totalSessionCount,
            suspectedCrashCount = suspectedCrashCount,
            suspectedCrashRate = totalSessionCount > 0 ? (float)suspectedCrashCount / totalSessionCount : 0f,
            previousSessionLikelyCrashed = previousSessionLikelyCrashed,
            appVersion = Application.version,
            unityVersion = Application.unityVersion,
            platform = Application.platform.ToString()
        };

        string json = JsonUtility.ToJson(record);
        lock (fileLock)
        {
            try
            {
                File.AppendAllText(outputFilePath, json + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // 指標出力失敗はゲーム継続を優先
            }
        }
    }
}

public static class RuntimeDiagnostics
{
    static bool initialized;

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        SceneManager.sceneLoaded += OnSceneLoaded;

        GameObject obj = new GameObject("RuntimeDiagnosticsRunner");
        UnityEngine.Object.DontDestroyOnLoad(obj);
        obj.AddComponent<RuntimeDiagnosticsRunner>();

        RunBuildSettingsChecks();
    }

    public static void RunCurrentSceneChecks()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;
        RunSceneChecks(scene);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RunSceneChecks(scene);
    }

    static void RunBuildSettingsChecks()
    {
        string[] requiredScenes =
        {
            GameScenes.Title,
            GameScenes.Stage1,
            GameScenes.Stage2,
            GameScenes.Stage3,
            GameScenes.Clear
        };

        for (int i = 0; i < requiredScenes.Length; i++)
        {
            string sceneName = requiredScenes[i];
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
                Debug.LogError($"[RuntimeDiagnostics] Scene '{sceneName}' is missing from Build Settings.");
        }
    }

    static void RunSceneChecks(Scene scene)
    {
        if (!scene.isLoaded) return;
        string sceneName = scene.name;

        if (GameScenes.IsGameplayScene(sceneName))
        {
            ValidateGameplayScene(sceneName);
            return;
        }

        if (sceneName == GameScenes.Title)
        {
            if (UnityEngine.Object.FindFirstObjectByType<TitleManager>() == null)
                Debug.LogWarning("[RuntimeDiagnostics] TitleManager not found in TitleScene.");
            return;
        }

        if (sceneName == GameScenes.Clear)
        {
            if (UnityEngine.Object.FindFirstObjectByType<ClearSceneManager>() == null)
                Debug.LogWarning("[RuntimeDiagnostics] ClearSceneManager not found in ClearScene.");
        }
    }

    static void ValidateGameplayScene(string sceneName)
    {
        PlayerMove player = UnityEngine.Object.FindFirstObjectByType<PlayerMove>();
        GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>();
        EnemyAI[] enemies = UnityEngine.Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        KeySpawner keySpawner = UnityEngine.Object.FindFirstObjectByType<KeySpawner>();

        if (player == null) Debug.LogError($"[RuntimeDiagnostics] {sceneName}: PlayerMove not found.");
        if (gameManager == null) Debug.LogError($"[RuntimeDiagnostics] {sceneName}: GameManager not found.");
        if (enemies == null || enemies.Length == 0) Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: EnemyAI not found.");
        if (keySpawner == null) Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: KeySpawner not found.");

        if (player != null)
        {
            if (player.cameraTransform == null)
                Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: PlayerMove.cameraTransform is null.");
            if (player.gameOverPanel == null)
                Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: PlayerMove.gameOverPanel is null.");
        }

        if (gameManager != null)
        {
            if (gameManager.timerText == null)
                Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: GameManager.timerText is null.");
            if (gameManager.messageText == null)
                Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: GameManager.messageText is null.");
        }

        if (enemies != null)
        {
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyAI enemy = enemies[i];
                if (enemy == null) continue;
                if (enemy.waypoints == null || enemy.waypoints.Length == 0)
                    Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: Enemy '{enemy.name}' has no waypoints.");
            }
        }

        AudioSource[] allSources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        bool hasLoop2DSource = false;
        for (int i = 0; i < allSources.Length; i++)
        {
            AudioSource source = allSources[i];
            if (source == null || source.clip == null) continue;
            if (source.loop && source.spatialBlend <= 0.01f)
            {
                hasLoop2DSource = true;
                break;
            }
        }
        if (hasLoop2DSource && AudioManager.GetRegisteredBgmSourceCount() == 0)
            Debug.LogWarning($"[RuntimeDiagnostics] {sceneName}: Looping 2D AudioSource exists, but no BgmSourceBinder is registered.");
    }
}

public static class ProductBootstrap
{
    static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        RuntimeExceptionLogger.Initialize();
        RuntimeReliabilityMetrics.Initialize();
        SaveDataVersioning.EnsureCurrentVersion();
        DelayedPlayerPrefs.Initialize();
        RuntimeDiagnostics.Initialize();
        QAChecklist.LogOnce();
    }
}

public class DelayedPlayerPrefsRunner : MonoBehaviour
{
    void Update()
    {
        DelayedPlayerPrefs.Tick();
        RuntimeReliabilityMetrics.Tick();
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            RuntimeReliabilityMetrics.FlushSnapshot("application_pause");
            DelayedPlayerPrefs.SaveNow();
        }
    }

    void OnApplicationQuit()
    {
        RuntimeReliabilityMetrics.FinalizeSession("application_quit");
        DelayedPlayerPrefs.SaveNow();
    }
}

public class RuntimeDiagnosticsRunner : MonoBehaviour
{
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8))
            QAChecklist.LogChecklistToConsole();

        if (Input.GetKeyDown(KeyCode.F9))
        {
            RuntimeDiagnostics.RunCurrentSceneChecks();
            Debug.Log("[RuntimeDiagnostics] Manual scene validation completed.");
        }
    }
}
