using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Text))]
public class TitleAnimator : MonoBehaviour
{
    [Header("透明度アニメ")]
    public float alphaSpeed = 1.5f;
    public float alphaMin = 0.35f;
    public float alphaMax = 1f;

    [Header("拡大縮小アニメ")]
    public bool enableScalePulse = true;
    public float scalePulseSpeed = 1.2f;
    public float scalePulseAmount = 0.04f;

    TMP_Text titleText;
    RectTransform rectTransform;
    Vector3 baseScale;
    float timer = 0f;

    void Awake()
    {
        titleText = GetComponent<TMP_Text>();
        rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null)
            baseScale = rectTransform.localScale;
    }

    void Update()
    {
        if (titleText == null) return;

        timer += Time.unscaledDeltaTime;
        AnimateAlpha();
        AnimateScale();
    }

    void AnimateAlpha()
    {
        float wave = (Mathf.Sin(timer * Mathf.Max(0.01f, alphaSpeed)) + 1f) * 0.5f;
        float alpha = Mathf.Lerp(Mathf.Clamp01(alphaMin), Mathf.Clamp01(alphaMax), wave);

        Color c = titleText.color;
        c.a = alpha;
        titleText.color = c;
    }

    void AnimateScale()
    {
        if (!enableScalePulse || rectTransform == null) return;

        float amount = Mathf.Max(0f, scalePulseAmount);
        float scaleWave = Mathf.Sin(timer * Mathf.Max(0.01f, scalePulseSpeed)) * amount;
        rectTransform.localScale = baseScale * (1f + scaleWave);
    }
}
