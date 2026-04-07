using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneFader : MonoBehaviour
{
    static SceneFader instance;

    [SerializeField] float defaultFadeOutDuration = 0.25f;
    [SerializeField] float defaultFadeInDuration = 0.25f;

    Canvas fadeCanvas;
    Image fadeImage;
    bool isTransitioning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        EnsureInstance();
    }

    static SceneFader EnsureInstance()
    {
        if (instance != null) return instance;

        GameObject obj = new GameObject("SceneFader");
        instance = obj.AddComponent<SceneFader>();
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
        BuildOverlay();
        SetOverlayAlpha(0f);
    }

    public static bool IsTransitioning()
    {
        return EnsureInstance().isTransitioning;
    }

    public static void TransitionToScene(string sceneName, float fadeOutDuration = -1f, float fadeInDuration = -1f)
    {
        SceneFader fader = EnsureInstance();
        fader.StartCoroutine(fader.TransitionRoutine(sceneName, fadeOutDuration, fadeInDuration));
    }

    IEnumerator TransitionRoutine(string sceneName, float fadeOutDuration, float fadeInDuration)
    {
        if (isTransitioning) yield break;
        isTransitioning = true;

        float outDur = fadeOutDuration >= 0f ? fadeOutDuration : defaultFadeOutDuration;
        float inDur = fadeInDuration >= 0f ? fadeInDuration : defaultFadeInDuration;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[SceneFader] Scene '{sceneName}' is not in Build Settings.");
            isTransitioning = false;
            yield break;
        }

        AudioManager.FadeBgmMix(0f, Mathf.Max(0f, outDur));
        yield return FadeToAlpha(1f, outDur);

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
        yield return null; // 新しいシーンの描画を1フレーム待つ

        AudioManager.RefreshBgmSources();
        AudioManager.FadeBgmMix(1f, Mathf.Max(0f, inDur));
        yield return FadeToAlpha(0f, inDur);
        isTransitioning = false;
    }

    IEnumerator FadeToAlpha(float targetAlpha, float duration)
    {
        if (fadeImage == null) yield break;

        float startAlpha = fadeImage.color.a;
        if (duration <= 0f)
        {
            SetOverlayAlpha(targetAlpha);
            yield break;
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float ratio = Mathf.Clamp01(t / duration);
            float alpha = Mathf.Lerp(startAlpha, targetAlpha, ratio);
            SetOverlayAlpha(alpha);
            yield return null;
        }

        SetOverlayAlpha(targetAlpha);
    }

    void BuildOverlay()
    {
        if (fadeCanvas != null && fadeImage != null) return;

        fadeCanvas = GetComponentInChildren<Canvas>(true);
        if (fadeCanvas == null)
        {
            GameObject canvasObj = new GameObject("FadeCanvas");
            canvasObj.transform.SetParent(transform, false);
            fadeCanvas = canvasObj.AddComponent<Canvas>();
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = short.MaxValue;

        fadeImage = fadeCanvas.GetComponentInChildren<Image>(true);
        if (fadeImage == null)
        {
            GameObject imageObj = new GameObject("FadeImage");
            imageObj.transform.SetParent(fadeCanvas.transform, false);
            fadeImage = imageObj.AddComponent<Image>();
        }

        RectTransform rect = fadeImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        fadeImage.color = Color.black;
        fadeImage.raycastTarget = false;
    }

    void SetOverlayAlpha(float alpha)
    {
        if (fadeImage == null) return;
        Color c = fadeImage.color;
        c.a = Mathf.Clamp01(alpha);
        fadeImage.color = c;
        fadeImage.raycastTarget = c.a > 0.001f;
    }
}
