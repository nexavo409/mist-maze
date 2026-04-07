using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class OptionsManager : MonoBehaviour
{
    public static OptionsManager Instance;

    [Header("UI")]
    public GameObject optionsPanel;
    public Slider sensitivitySlider;
    public Slider bgmVolumeSlider;
    public Slider seVolumeSlider;
    public Slider volumeSlider; // 旧互換（1本スライダー）
    public TMP_Text sensitivityValueText;
    public TMP_Text bgmVolumeValueText;
    public TMP_Text seVolumeValueText;
    public TMP_Text volumeValueText;

    [Header("Defaults")]
    public float defaultSensitivity = 2f;
    public float defaultBgmVolume = 0.8f;
    public float defaultSeVolume = 1f;

    float sensitivity = 2f; // 実際にゲームプレイで使う適用済み値
    bool isPaused = false;

    float editSensitivity;
    float editBgmVolume;
    float editSeVolume;

    float sessionSensitivity;
    float sessionBgmVolume;
    float sessionSeVolume;
    bool hasEditSession = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        Time.timeScale = 1f;
        isPaused = false;
        sensitivity = PlayerPrefs.GetFloat("Sensitivity", defaultSensitivity);
        AudioListener.volume = 1f; // 全体音量は使わず、BGM/SEで管理

        float currentBgm = AudioManager.GetBgmVolume();
        float currentSe = AudioManager.GetSeVolume();
        editSensitivity = sensitivity;
        editBgmVolume = currentBgm;
        editSeVolume = currentSe;

        if (optionsPanel != null) optionsPanel.SetActive(false);
    }

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (!GameScenes.IsGameplayScene(SceneManager.GetActiveScene().name)) return;

        if (optionsPanel != null && optionsPanel.activeSelf)
            CancelAndCloseOptions();
        else
            OpenOptions();
    }

    public void ToggleOptions()
    {
        if (optionsPanel == null) return;

        if (optionsPanel.activeSelf)
            CancelAndCloseOptions();
        else
            OpenOptions();
    }

    public void OpenOptions()
    {
        if (optionsPanel == null) return;
        BeginEditSession();
        SetOptionsVisible(true);
    }

    void SetOptionsVisible(bool visible)
    {
        string sceneName = SceneManager.GetActiveScene().name;
        bool inGameplay = GameScenes.IsGameplayScene(sceneName);

        if (optionsPanel == null)
        {
            isPaused = false;
            Time.timeScale = 1f;
            if (inGameplay)
                AudioManager.FadeBgmMix(1f, 0.1f);
            return;
        }

        isPaused = visible;
        optionsPanel.SetActive(visible);

        if (visible)
        {
            SyncUiWithEditValues();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
            if (inGameplay)
                AudioManager.FadeBgmMix(0.45f, 0.12f);
        }
        else
        {
            if (inGameplay)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                AudioManager.FadeBgmMix(1f, 0.12f);
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            Time.timeScale = 1f;
        }
    }

    void BeginEditSession()
    {
        sessionSensitivity = sensitivity;
        sessionBgmVolume = AudioManager.GetBgmVolume();
        sessionSeVolume = AudioManager.GetSeVolume();

        editSensitivity = sessionSensitivity;
        editBgmVolume = sessionBgmVolume;
        editSeVolume = sessionSeVolume;

        hasEditSession = true;
        ApplyPreviewAudio();
    }

    void CaptureSessionIfNeeded()
    {
        if (hasEditSession) return;
        sessionSensitivity = sensitivity;
        sessionBgmVolume = AudioManager.GetBgmVolume();
        sessionSeVolume = AudioManager.GetSeVolume();
        hasEditSession = true;
    }

    public void OnSensitivityChanged(float value)
    {
        CaptureSessionIfNeeded();
        editSensitivity = Mathf.Clamp(value, 0.1f, 10f);
        UpdateSensitivityText(editSensitivity);
    }

    public void OnBgmVolumeChanged(float value)
    {
        CaptureSessionIfNeeded();
        editBgmVolume = Mathf.Clamp01(value);
        UpdateBgmVolumeText(editBgmVolume);
        ApplyPreviewAudio();
    }

    public void OnSeVolumeChanged(float value)
    {
        CaptureSessionIfNeeded();
        editSeVolume = Mathf.Clamp01(value);
        UpdateSeVolumeText(editSeVolume);
        if (volumeSlider != null && seVolumeSlider == null)
            UpdateLegacyVolumeText(editSeVolume);
        ApplyPreviewAudio();
    }

    public void OnVolumeChanged(float value)
    {
        // 旧UI（VolumeSlider 1本）の互換。
        float clamped = Mathf.Clamp01(value);
        CaptureSessionIfNeeded();
        editBgmVolume = clamped;
        editSeVolume = clamped;
        UpdateBgmVolumeText(clamped);
        UpdateSeVolumeText(clamped);
        UpdateLegacyVolumeText(clamped);
        ApplyPreviewAudio();
    }

    void ApplyPreviewAudio()
    {
        AudioManager.PreviewBgmVolume(editBgmVolume);
        AudioManager.PreviewSeVolume(editSeVolume);
    }

    void ApplyEditsToPersistentSettings()
    {
        sensitivity = editSensitivity;
        PlayerPrefs.SetFloat("Sensitivity", sensitivity);
        DelayedPlayerPrefs.MarkDirty();

        AudioManager.SetBgmVolume(editBgmVolume);
        AudioManager.SetSeVolume(editSeVolume);
    }

    public void ApplySettings()
    {
        if (!hasEditSession) return;
        ApplyEditsToPersistentSettings();
        hasEditSession = false;
    }

    public void ResetSettingsToDefault()
    {
        CaptureSessionIfNeeded();
        editSensitivity = defaultSensitivity;
        editBgmVolume = Mathf.Clamp01(defaultBgmVolume);
        editSeVolume = Mathf.Clamp01(defaultSeVolume);
        SyncUiWithEditValues();
        ApplyPreviewAudio();
    }

    public void CancelChanges()
    {
        if (!hasEditSession) return;

        editSensitivity = sessionSensitivity;
        editBgmVolume = sessionBgmVolume;
        editSeVolume = sessionSeVolume;

        sensitivity = sessionSensitivity;
        AudioManager.PreviewBgmVolume(sessionBgmVolume);
        AudioManager.PreviewSeVolume(sessionSeVolume);

        SyncUiWithEditValues();
        hasEditSession = false;
    }

    public void CloseOptions()
    {
        if (optionsPanel == null || !optionsPanel.activeSelf) return;
        ApplySettings();
        SetOptionsVisible(false);
    }

    public void CancelAndCloseOptions()
    {
        if (optionsPanel == null || !optionsPanel.activeSelf) return;
        CancelChanges();
        SetOptionsVisible(false);
    }

    public void RefreshUiToCurrentValues()
    {
        if (hasEditSession) return;
        editSensitivity = sensitivity;
        editBgmVolume = AudioManager.GetBgmVolume();
        editSeVolume = AudioManager.GetSeVolume();
        SyncUiWithEditValues();
    }

    void SyncUiWithEditValues()
    {
        if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(editSensitivity);
        if (bgmVolumeSlider != null) bgmVolumeSlider.SetValueWithoutNotify(editBgmVolume);
        if (seVolumeSlider != null) seVolumeSlider.SetValueWithoutNotify(editSeVolume);
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(editSeVolume);

        UpdateSensitivityText(editSensitivity);
        UpdateBgmVolumeText(editBgmVolume);
        UpdateSeVolumeText(editSeVolume);
        UpdateLegacyVolumeText(editSeVolume);
    }

    void UpdateSensitivityText(float value)
    {
        if (sensitivityValueText != null)
            sensitivityValueText.text = value.ToString("F1");
    }

    void UpdateBgmVolumeText(float value)
    {
        if (bgmVolumeValueText != null)
            bgmVolumeValueText.text = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
    }

    void UpdateSeVolumeText(float value)
    {
        if (seVolumeValueText != null)
            seVolumeValueText.text = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
    }

    void UpdateLegacyVolumeText(float value)
    {
        if (volumeValueText != null)
            volumeValueText.text = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
    }

    public float GetSensitivity() { return sensitivity; }
    public bool IsPaused() { return isPaused; }

    public void GoToTitle()
    {
        if (SceneFader.IsTransitioning()) return;
        if (optionsPanel != null && optionsPanel.activeSelf)
            CloseOptions();

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioManager.FadeBgmMix(1f, 0.1f);
        SceneFader.TransitionToScene(GameScenes.Title);
    }
}

public class AudioManager : MonoBehaviour
{
    static AudioManager instance;

    const string BgmVolumeKey = "BgmVolume";
    const string SeVolumeKey = "SeVolume";
    const string LegacyVolumeKey = "Volume"; // 旧互換

    [SerializeField] float bgmVolume = 0.8f;
    [SerializeField] float seVolume = 1f;
    [SerializeField] float bgmMix = 1f;

    readonly Dictionary<AudioSource, float> bgmSources = new Dictionary<AudioSource, float>();
    Coroutine bgmFadeRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        EnsureInstance();
    }

    static AudioManager EnsureInstance()
    {
        if (instance != null) return instance;

        GameObject obj = new GameObject("AudioManager");
        instance = obj.AddComponent<AudioManager>();
        return instance;
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        LoadVolumes();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshBgmSources();
    }

    void LoadVolumes()
    {
        float legacy = PlayerPrefs.GetFloat(LegacyVolumeKey, 1f);
        bgmVolume = PlayerPrefs.GetFloat(BgmVolumeKey, legacy);
        seVolume = PlayerPrefs.GetFloat(SeVolumeKey, legacy);
        bgmVolume = Mathf.Clamp01(bgmVolume);
        seVolume = Mathf.Clamp01(seVolume);
    }

    public static float GetBgmVolume()
    {
        return EnsureInstance().bgmVolume;
    }

    public static float GetSeVolume()
    {
        return EnsureInstance().seVolume;
    }

    public static float GetBgmMix()
    {
        return EnsureInstance().bgmMix;
    }

    public static int GetRegisteredBgmSourceCount()
    {
        return EnsureInstance().bgmSources.Count;
    }

    public static void SetBgmVolume(float value)
    {
        SetBgmVolume(value, true);
    }

    public static void SetSeVolume(float value)
    {
        SetSeVolume(value, true);
    }

    public static void SetBgmVolume(float value, bool persist)
    {
        AudioManager manager = EnsureInstance();
        manager.bgmVolume = Mathf.Clamp01(value);
        if (persist)
        {
            PlayerPrefs.SetFloat(BgmVolumeKey, manager.bgmVolume);
            DelayedPlayerPrefs.MarkDirty();
        }
        manager.ApplyBgmVolumes();
    }

    public static void SetSeVolume(float value, bool persist)
    {
        AudioManager manager = EnsureInstance();
        manager.seVolume = Mathf.Clamp01(value);
        if (persist)
        {
            PlayerPrefs.SetFloat(SeVolumeKey, manager.seVolume);
            PlayerPrefs.SetFloat(LegacyVolumeKey, manager.seVolume);
            DelayedPlayerPrefs.MarkDirty();
        }
    }

    public static void PreviewBgmVolume(float value)
    {
        SetBgmVolume(value, false);
    }

    public static void PreviewSeVolume(float value)
    {
        SetSeVolume(value, false);
    }

    public static void SetBgmMix(float value)
    {
        AudioManager manager = EnsureInstance();
        manager.bgmMix = Mathf.Clamp01(value);
        manager.ApplyBgmVolumes();
    }

    public static void FadeBgmMix(float target, float duration)
    {
        AudioManager manager = EnsureInstance();
        manager.StartBgmMixFade(Mathf.Clamp01(target), duration);
    }

    public static void PlaySE(AudioSource source, AudioClip clip, float volumeScale = 1f)
    {
        if (source == null || clip == null) return;
        float scaledVolume = Mathf.Clamp01(volumeScale) * GetSeVolume();
        source.PlayOneShot(clip, scaledVolume);
    }

    public static void RegisterBgmSource(AudioSource source, float baseVolume = -1f)
    {
        if (source == null) return;

        AudioManager manager = EnsureInstance();
        float safeBaseVolume = baseVolume >= 0f ? baseVolume : source.volume;
        manager.bgmSources[source] = safeBaseVolume;
        manager.ApplyBgmVolumes();
    }

    public static void UnregisterBgmSource(AudioSource source)
    {
        if (source == null || instance == null) return;
        instance.bgmSources.Remove(source);
    }

    public static void RefreshBgmSources()
    {
        AudioManager manager = EnsureInstance();
        List<AudioSource> dead = new List<AudioSource>();
        foreach (KeyValuePair<AudioSource, float> pair in manager.bgmSources)
        {
            if (pair.Key == null)
                dead.Add(pair.Key);
        }
        for (int i = 0; i < dead.Count; i++)
            manager.bgmSources.Remove(dead[i]);

        manager.ApplyBgmVolumes();
    }

    void StartBgmMixFade(float target, float duration)
    {
        if (bgmFadeRoutine != null)
            StopCoroutine(bgmFadeRoutine);

        if (duration <= 0f)
        {
            bgmMix = target;
            ApplyBgmVolumes();
            return;
        }

        bgmFadeRoutine = StartCoroutine(FadeBgmMixRoutine(target, duration));
    }

    IEnumerator FadeBgmMixRoutine(float target, float duration)
    {
        float start = bgmMix;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float ratio = Mathf.Clamp01(t / duration);
            bgmMix = Mathf.Lerp(start, target, ratio);
            ApplyBgmVolumes();
            yield return null;
        }

        bgmMix = target;
        ApplyBgmVolumes();
        bgmFadeRoutine = null;
    }

    void ApplyBgmVolumes()
    {
        List<AudioSource> deadSources = new List<AudioSource>();
        foreach (KeyValuePair<AudioSource, float> pair in bgmSources)
        {
            AudioSource source = pair.Key;
            if (source == null)
            {
                deadSources.Add(source);
                continue;
            }

            source.volume = pair.Value * bgmVolume * bgmMix;
        }

        for (int i = 0; i < deadSources.Count; i++)
            bgmSources.Remove(deadSources[i]);
    }
}

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public class BgmSourceBinder : MonoBehaviour
{
    public bool registerOnEnable = true;
    [Tooltip("0以下なら AudioSource.volume を基準値として使う")]
    public float baseVolume = -1f;

    AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    void OnEnable()
    {
        if (!registerOnEnable) return;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) return;

        float registerVolume = baseVolume > 0f ? baseVolume : audioSource.volume;
        AudioManager.RegisterBgmSource(audioSource, registerVolume);
    }

    void OnDisable()
    {
        if (audioSource != null)
            AudioManager.UnregisterBgmSource(audioSource);
    }

    void OnValidate()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }
}
