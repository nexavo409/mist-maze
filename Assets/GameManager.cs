using System.Collections;
using UnityEngine;
using TMPro;

[RequireComponent(typeof(AudioSource))]
public class GameManager : MonoBehaviour
{
    public bool hasKey = false;
    public TextMeshProUGUI messageText;
    public TextMeshProUGUI timerText;  // タイマー表示用テキスト
    public TextMeshProUGUI keyStatusText; // 任意：鍵状態表示
    public AudioClip keySound;
    public GameObject gameOverPanel;
    [Header("判定設定")]
    public string keyTag = "Key";
    public string goalTag = "Goal";
    [Header("UI設定")]
    public Color timerNormalColor = Color.white;
    public Color timerWarningColor = new Color(1f, 0.35f, 0.35f, 1f);
    public float timerWarningThreshold = 30f;
    [Header("メッセージ設定")]
    public float goalHintCooldown = 2f;
    [Header("クリア演出設定")]
    public float clearMessageDuration = 1.2f;
    public float clearFadeOutDuration = 0.7f;
    public float clearFadeInDuration = 0.45f;

    public float timeLimit = 120f;     // 制限時間（秒）
    float timeRemaining;
    float nextGoalHintTime = 0f;
    Coroutine clearRoutine;
    Coroutine hideMessageRoutine;
    public bool isGameOver = false;
    public bool IsGameOver => isGameOver;

    AudioSource audioSource;
    PlayerMove playerMove;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        playerMove = GetComponent<PlayerMove>();
        hasKey = false;
        isGameOver = false;
        if (DifficultyManager.Instance != null)
            timeLimit = DifficultyManager.Instance.timeLimit;
        timeRemaining = timeLimit;
        UpdateTimerText();
        UpdateKeyStatus();
        ShowMessage("霧の中から鍵を探し出せ！");
    }

    void Update()
    {
        if (isGameOver) return;

        timeRemaining -= Time.deltaTime;
        if (timeRemaining < 0f) timeRemaining = 0f;
        UpdateTimerText();

        // 時間切れ
        if (timeRemaining <= 0)
        {
            EnterGameOver();
            playerMove?.GameOver();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (isGameOver || other == null) return;

        if (!hasKey && IsKeyObject(other.gameObject))
        {
            hasKey = true;
            Destroy(other.gameObject);
            AudioManager.PlaySE(audioSource, keySound);
            UpdateKeyStatus();
            ShowMessage("鍵をゲット！出口へ向かえ！");
            return;
        }

        if (IsGoalObject(other.gameObject))
        {
            if (!hasKey)
            {
                if (Time.time >= nextGoalHintTime)
                {
                    ShowMessage("出口を開くには鍵が必要だ。", 2f);
                    nextGoalHintTime = Time.time + goalHintCooldown;
                }
                return;
            }

            EnterGameOver();
            int currentStage = DifficultyManager.Instance != null ? DifficultyManager.Instance.currentStage : 1;
            if (DifficultyManager.Instance != null)
                DifficultyManager.SaveClearedStage(currentStage, DifficultyManager.Instance.currentDifficulty);

            if (clearRoutine != null) StopCoroutine(clearRoutine);
            clearRoutine = StartCoroutine(PlayClearSequence(currentStage));
        }
    }

    // 文字を表示して、3秒後に消す命令を出す関数
    void ShowMessage(string txt, float duration = 3f)
    {
        if (messageText == null) return;
        messageText.text = txt;
        messageText.gameObject.SetActive(true); // 文字を表示
        if (hideMessageRoutine != null)
        {
            StopCoroutine(hideMessageRoutine);
            hideMessageRoutine = null;
        }

        if (duration > 0f)
            hideMessageRoutine = StartCoroutine(HideMessageAfterDelay(duration));
    }

    // 文字を非表示にする関数
    public void HideMessage()
    {
        if (hideMessageRoutine != null)
        {
            StopCoroutine(hideMessageRoutine);
            hideMessageRoutine = null;
        }
        if (messageText != null)
            messageText.gameObject.SetActive(false); // 文字を消す
    }

    IEnumerator HideMessageAfterDelay(float delay)
    {
        float elapsed = 0f;
        while (elapsed < delay)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        HideMessage();
    }

    void EnterGameOver()
    {
        if (isGameOver) return;
        isGameOver = true;
        timeRemaining = 0f;
        if (timerText != null) timerText.text = "0:00";
        if (timerText != null) timerText.color = timerWarningColor;
        HideMessage();
    }

    IEnumerator PlayClearSequence(int currentStage)
    {
        bool isFinalStage = currentStage >= 3;
        if (playerMove != null)
            playerMove.SetInputLock(true);

        ShowMessage(isFinalStage ? "全ステージクリア！" : "ステージクリア！次のステージへ...", clearMessageDuration);

        float waitDuration = Mathf.Max(0f, clearMessageDuration);
        float elapsed = 0f;
        while (elapsed < waitDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Time.timeScale = 1f;
        if (SceneFader.IsTransitioning()) yield break;

        if (isFinalStage)
        {
            SceneFader.TransitionToScene(GameScenes.Clear, clearFadeOutDuration, clearFadeInDuration);
            clearRoutine = null;
            yield break;
        }

        int next = currentStage + 1;
        if (DifficultyManager.Instance != null)
            DifficultyManager.Instance.SetStage(next);

        SceneFader.TransitionToScene(DifficultyManager.GetSceneName(next), clearFadeOutDuration, clearFadeInDuration);
        clearRoutine = null;
    }

    // 既存UnityEvent互換
    public void GoToNextStage()
    {
        if (SceneFader.IsTransitioning()) return;
        int next = (DifficultyManager.Instance != null ? DifficultyManager.Instance.currentStage : 1) + 1;
        if (DifficultyManager.Instance != null) DifficultyManager.Instance.SetStage(next);
        Time.timeScale = 1f;
        SceneFader.TransitionToScene(DifficultyManager.GetSceneName(next), clearFadeOutDuration, clearFadeInDuration);
    }

    // 既存UnityEvent互換
    public void GoToClear()
    {
        if (SceneFader.IsTransitioning()) return;
        Time.timeScale = 1f;
        SceneFader.TransitionToScene(GameScenes.Clear, clearFadeOutDuration, clearFadeInDuration);
    }

    void UpdateTimerText()
    {
        if (timerText == null) return;

        // タイマー表示を更新（例：1:59）
        int minutes = Mathf.FloorToInt(timeRemaining / 60);
        int seconds = Mathf.FloorToInt(timeRemaining % 60);
        timerText.text = string.Format("{0}:{1:00}", minutes, seconds);
        bool warning = timeRemaining <= timerWarningThreshold;
        timerText.color = warning ? timerWarningColor : timerNormalColor;
    }

    void UpdateKeyStatus()
    {
        if (keyStatusText == null) return;
        keyStatusText.text = hasKey ? "鍵: 取得済み" : "鍵: 未取得";
    }

    bool IsKeyObject(GameObject obj)
    {
        if (obj == null) return false;
        bool byTag = !string.IsNullOrEmpty(keyTag) && obj.tag == keyTag;
        bool byName = obj.name.Contains("Key");
        return byTag || byName;
    }

    bool IsGoalObject(GameObject obj)
    {
        if (obj == null) return false;
        bool byTag = !string.IsNullOrEmpty(goalTag) && obj.tag == goalTag;
        bool byName = obj.name.Contains("Goal");
        return byTag || byName;
    }

    public void ContinueGame()
    {
        if (SceneFader.IsTransitioning()) return;
        Time.timeScale = 1f;
        SceneFader.TransitionToScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    public void GoToTitle()
    {
        if (SceneFader.IsTransitioning()) return;
        Time.timeScale = 1f;
        SceneFader.TransitionToScene(GameScenes.Title);
    }
}
