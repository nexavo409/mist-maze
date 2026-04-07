using UnityEngine;
using UnityEngine.SceneManagement; // リトライ機能に必要
using System.Collections;
using UnityEngine.UI;

[RequireComponent(typeof(CharacterController), typeof(AudioSource))]
public class PlayerMove : MonoBehaviour
{
    public float speed = 5.0f;
    public float slowSpeed = 2.0f;
    
    [Header("感度設定")]
    public float sensitivityX = 2.0f; 
    public float sensitivityY = 2.0f; 

    [Header("紐付けが必要なオブジェクト")]
    public GameObject flashLight;    
    public Transform cameraTransform; 
    public GameObject gameOverPanel; // ここにCanvas内のGameOverPanelを入れる
    public AudioClip gameOverSound;  // ゲームオーバー音
    public float gameOverFadeDuration = 0.35f; // 暗転時間（秒）
    [Header("足音（任意）")]
    public AudioClip[] footstepClips;
    public float footstepIntervalRun = 0.45f;
    public float footstepIntervalSneak = 0.7f;
    public float footstepVolume = 0.35f;
    public float footstepPitchMin = 0.95f;
    public float footstepPitchMax = 1.08f;
    public float fogDensityWithFlashlight = 0.05f;
    public float fogDensityWithoutFlashlight = 0.07f;
    [Header("脅威演出（任意）")]
    public bool enableThreatOverlay = true;
    public Color threatOverlayColor = new Color(0.55f, 0f, 0f, 1f);
    public float threatOverlayMaxAlpha = 0.12f;
    public float threatOverlayFadeSpeed = 2.6f;
    public float threatOverlayMaxDistance = 12f;
    [Header("脅威ビネット詳細")]
    [Range(0.2f, 0.95f)] public float threatVignetteInnerRadius = 0.8f;
    [Range(0.4f, 1.4f)] public float threatVignetteOuterRadius = 1.2f;
    [Range(64, 512)] public int threatVignetteTextureSize = 256;
    [Range(1f, 5f)] public float threatVignetteEdgePower = 2.6f;
    public float threatOverlayPulseSpeed = 2.1f;
    [Range(0f, 0.5f)] public float threatOverlayPulseAmount = 0.08f;

    float xRotation = 0f;
    public bool isDead = false;
    public bool IsSprinting { get; private set; }
    public bool IsFlashlightOn => flashLight != null && flashLight.activeSelf;
    float verticalVelocity = 0f;        // 重力による落下速度
    const float gravity = -9.81f;       // 重力加速度
    CharacterController controller;
    AudioSource audioSource;
    GameManager gameManager;
    CanvasGroup gameOverCanvasGroup;
    float footstepTimer = 0f;
    bool inputLocked = false;
    Canvas threatCanvas;
    Image threatOverlayImage;
    float currentThreatAlpha = 0f;
    float threatCheckTimer = 0f;
    const float threatCheckInterval = 0.08f;
    float cachedThreatTargetAlpha = 0f;

    void Start() {
        controller = GetComponent<CharacterController>();
        audioSource = GetComponent<AudioSource>();
        gameManager = GetComponent<GameManager>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        xRotation = -15f; // 最初は少し斜め上を向く
        Cursor.lockState = CursorLockMode.Locked; // マウスを固定
        if (gameOverPanel != null)
        {
            gameOverCanvasGroup = gameOverPanel.GetComponent<CanvasGroup>();
            if (gameOverCanvasGroup == null)
                gameOverCanvasGroup = gameOverPanel.AddComponent<CanvasGroup>();

            gameOverCanvasGroup.alpha = 0f;
            gameOverCanvasGroup.interactable = false;
            gameOverCanvasGroup.blocksRaycasts = false;
            gameOverPanel.SetActive(false); // 最初は隠す
        }

        BuildThreatOverlayIfNeeded();
    }

    void Update() {
        if (isDead) {
            // ゲームオーバー中にRキーでリトライ
            if (Input.GetKeyDown(KeyCode.R)) {
                if (SceneFader.IsTransitioning()) return;
                Time.timeScale = 1f;
                SceneFader.TransitionToScene(SceneManager.GetActiveScene().name);
            }
            return; 
        }
        UpdateThreatOverlay();
        if (inputLocked) return;
        if (OptionsManager.Instance != null && OptionsManager.Instance.IsPaused()) return;
        if (SceneFader.IsTransitioning()) return;

        // --- 重力 ---
        if (controller.isGrounded)
            verticalVelocity = -1f;     // 地面にいるときは小さい値で押しつける
        else
            verticalVelocity += gravity * Time.deltaTime;


        // --- 移動 ---
        bool isSneaking = Input.GetKey(KeyCode.LeftShift);
        float currentSpeed = isSneaking ? slowSpeed : speed;
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        bool isMoving = Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f;
        IsSprinting = !isSneaking && isMoving;
        Vector3 move = transform.forward * v + transform.right * h;
        move = move * currentSpeed;
        move.y = verticalVelocity;      // 重力を移動に加える
        controller.Move(move * Time.deltaTime);
        UpdateFootsteps(isMoving, isSneaking);

        // --- 視点移動 ---
        float sens = OptionsManager.Instance != null ? OptionsManager.Instance.GetSensitivity() : sensitivityX;
        float mouseX = Input.GetAxis("Mouse X") * sens;
        float mouseY = Input.GetAxis("Mouse Y") * sens;
        transform.Rotate(Vector3.up * mouseX);

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f); 
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // --- 懐中電灯 ---
        if (Input.GetKeyDown(KeyCode.F) && flashLight != null) {
            flashLight.SetActive(!flashLight.activeSelf);
            // 懐中電灯オンで霧が薄くなる
            RenderSettings.fogDensity = flashLight.activeSelf ? fogDensityWithFlashlight : fogDensityWithoutFlashlight;
        }
    }

    // 敵に触れた時の判定
    void OnTriggerEnter(Collider other) {
        if (other.CompareTag("Enemy")) {
            GameOver();
        }
    }

    public void GameOver() {
        if (isDead) return;
        isDead = true;
        IsSprinting = false;
        footstepTimer = 0f;
        inputLocked = true;
        if (gameManager != null) {
            gameManager.isGameOver = true;
            gameManager.HideMessage(); // メッセージが出ていたら即座に消す
        }
        if (OptionsManager.Instance != null && OptionsManager.Instance.IsPaused())
            OptionsManager.Instance.CloseOptions();

        Time.timeScale = 1f;
        AudioManager.FadeBgmMix(0.25f, 0.2f);
        AudioManager.PlaySE(audioSource, gameOverSound);
        if (gameOverPanel != null)
            StartCoroutine(ShowGameOverPanelWithFade());
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ForceHideThreatOverlayImmediate();
    }

    IEnumerator ShowGameOverPanelWithFade()
    {
        gameOverPanel.SetActive(true);

        if (gameOverCanvasGroup == null)
        {
            gameOverCanvasGroup = gameOverPanel.GetComponent<CanvasGroup>();
            if (gameOverCanvasGroup == null)
                gameOverCanvasGroup = gameOverPanel.AddComponent<CanvasGroup>();
        }

        gameOverCanvasGroup.alpha = 0f;
        gameOverCanvasGroup.interactable = false;
        gameOverCanvasGroup.blocksRaycasts = false;

        if (gameOverFadeDuration <= 0f)
        {
            gameOverCanvasGroup.alpha = 1f;
        }
        else
        {
            float t = 0f;
            while (t < gameOverFadeDuration)
            {
                t += Time.unscaledDeltaTime;
                gameOverCanvasGroup.alpha = Mathf.Clamp01(t / gameOverFadeDuration);
                yield return null;
            }
        }

        gameOverCanvasGroup.alpha = 1f;
        gameOverCanvasGroup.interactable = true;
        gameOverCanvasGroup.blocksRaycasts = true;
    }

    void UpdateFootsteps(bool isMoving, bool isSneaking)
    {
        if (footstepClips == null || footstepClips.Length == 0) return;
        if (!controller.isGrounded || !isMoving)
        {
            footstepTimer = 0f;
            return;
        }

        float interval = isSneaking ? footstepIntervalSneak : footstepIntervalRun;
        if (interval <= 0.01f) interval = 0.01f;

        footstepTimer += Time.deltaTime;
        if (footstepTimer < interval) return;
        footstepTimer = 0f;

        int randomIndex = Random.Range(0, footstepClips.Length);
        AudioClip clip = footstepClips[randomIndex];
        if (clip != null && audioSource != null)
        {
            float minPitch = Mathf.Min(footstepPitchMin, footstepPitchMax);
            float maxPitch = Mathf.Max(footstepPitchMin, footstepPitchMax);
            float originalPitch = audioSource.pitch;
            audioSource.pitch = Random.Range(minPitch, maxPitch);
            AudioManager.PlaySE(audioSource, clip, Mathf.Clamp01(footstepVolume));
            audioSource.pitch = originalPitch;
        }
    }

    public void SetInputLock(bool locked)
    {
        inputLocked = locked;
        if (locked)
        {
            IsSprinting = false;
            footstepTimer = 0f;
            ForceHideThreatOverlayImmediate();
        }
    }

    void BuildThreatOverlayIfNeeded()
    {
        if (!enableThreatOverlay) return;

        if (sharedThreatOverlayImage != null)
        {
            threatCanvas = sharedThreatCanvas;
            threatOverlayImage = sharedThreatOverlayImage;
            EnsureThreatVignetteSprite();
            ApplyThreatOverlayVisualSettings();
            return;
        }

        GameObject canvasObj = new GameObject("ThreatOverlayCanvas");
        threatCanvas = canvasObj.AddComponent<Canvas>();
        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();
        threatCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        threatCanvas.sortingOrder = short.MaxValue - 2;
        DontDestroyOnLoad(canvasObj);

        GameObject imageObj = new GameObject("ThreatOverlay");
        imageObj.transform.SetParent(canvasObj.transform, false);
        threatOverlayImage = imageObj.AddComponent<Image>();
        RectTransform rect = threatOverlayImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        EnsureThreatVignetteSprite();
        ApplyThreatOverlayVisualSettings();
        threatOverlayImage.raycastTarget = false;

        sharedThreatCanvas = threatCanvas;
        sharedThreatOverlayImage = threatOverlayImage;
    }

    void UpdateThreatOverlay()
    {
        if (!enableThreatOverlay || threatOverlayImage == null)
            return;

        if (!GameScenes.IsGameplayScene(SceneManager.GetActiveScene().name))
        {
            cachedThreatTargetAlpha = 0f;
        }
        else if (OptionsManager.Instance != null && OptionsManager.Instance.IsPaused())
        {
            cachedThreatTargetAlpha = 0f;
        }
        else if (inputLocked)
        {
            cachedThreatTargetAlpha = 0f;
        }
        else
        {
            threatCheckTimer += Time.unscaledDeltaTime;
            if (threatCheckTimer >= threatCheckInterval)
            {
                threatCheckTimer = 0f;
                cachedThreatTargetAlpha = CalculateThreatAlpha();
            }
        }

        currentThreatAlpha = Mathf.MoveTowards(currentThreatAlpha, cachedThreatTargetAlpha, threatOverlayFadeSpeed * Time.unscaledDeltaTime);
        float pulse = 1f;
        if (currentThreatAlpha > 0.001f)
        {
            float pulseWave = Mathf.Sin(Time.unscaledTime * Mathf.Max(0.01f, threatOverlayPulseSpeed));
            pulse = 1f + pulseWave * Mathf.Clamp01(threatOverlayPulseAmount);
        }

        Color color = threatOverlayColor;
        color.a = Mathf.Clamp01(currentThreatAlpha * pulse) * Mathf.Clamp01(threatOverlayMaxAlpha);
        threatOverlayImage.color = color;
    }

    float CalculateThreatAlpha()
    {
        var enemies = EnemyAI.ActiveEnemies;
        if (enemies == null || enemies.Count == 0) return 0f;

        float maxDistance = Mathf.Max(1f, threatOverlayMaxDistance);
        float strongest = 0f;

        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyAI enemy = enemies[i];
            if (enemy == null) continue;
            if (!enemy.IsAlerting) continue;

            float d = Vector3.Distance(transform.position, enemy.transform.position);
            float t = 1f - Mathf.Clamp01(d / maxDistance);
            // 強度カーブを穏やかにして、近距離でも画面が見えなくなるのを防ぐ
            float eased = t * t;
            strongest = Mathf.Max(strongest, eased);
        }

        return strongest;
    }

    void OnDisable()
    {
        ForceHideThreatOverlayImmediate();
    }

    void OnDestroy()
    {
        ForceHideThreatOverlayImmediate();
    }

    void ForceHideThreatOverlayImmediate()
    {
        cachedThreatTargetAlpha = 0f;
        currentThreatAlpha = 0f;

        if (sharedThreatOverlayImage != null)
        {
            Color c = sharedThreatOverlayImage.color;
            c.a = 0f;
            sharedThreatOverlayImage.color = c;
        }
    }

    void ApplyThreatOverlayVisualSettings()
    {
        if (threatOverlayImage == null) return;
        threatOverlayImage.sprite = sharedThreatVignetteSprite;
        threatOverlayImage.type = Image.Type.Simple;
        threatOverlayImage.preserveAspect = false;
        threatOverlayImage.material = null;

        Color c = threatOverlayColor;
        c.a = 0f;
        threatOverlayImage.color = c;
    }

    void EnsureThreatVignetteSprite()
    {
        int size = Mathf.Clamp(threatVignetteTextureSize, 64, 512);
        float inner = Mathf.Clamp01(threatVignetteInnerRadius);
        float outer = Mathf.Max(inner + 0.01f, threatVignetteOuterRadius);
        float edgePower = Mathf.Max(1f, threatVignetteEdgePower);

        bool needsRebuild = sharedThreatVignetteSprite == null
                         || sharedThreatVignetteSize != size
                         || Mathf.Abs(sharedThreatVignetteInnerRadius - inner) > 0.001f
                         || Mathf.Abs(sharedThreatVignetteOuterRadius - outer) > 0.001f
                         || Mathf.Abs(sharedThreatVignetteEdgePower - edgePower) > 0.001f;

        if (!needsRebuild) return;

        if (sharedThreatVignetteSprite != null)
            Destroy(sharedThreatVignetteSprite);
        if (sharedThreatVignetteTexture != null)
            Destroy(sharedThreatVignetteTexture);

        sharedThreatVignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        sharedThreatVignetteTexture.name = "ThreatVignetteTexture";
        sharedThreatVignetteTexture.wrapMode = TextureWrapMode.Clamp;
        sharedThreatVignetteTexture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float inv = 1f / size;
        for (int y = 0; y < size; y++)
        {
            float fy = ((y + 0.5f) * inv) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float fx = ((x + 0.5f) * inv) * 2f - 1f;
                float r = Mathf.Sqrt(fx * fx + fy * fy);
                float a = Mathf.InverseLerp(inner, outer, r);
                a = Mathf.Pow(a, edgePower);
                byte alphaByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alphaByte);
            }
        }

        sharedThreatVignetteTexture.SetPixels32(pixels);
        sharedThreatVignetteTexture.Apply(false, false);

        sharedThreatVignetteSprite = Sprite.Create(
            sharedThreatVignetteTexture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
        sharedThreatVignetteSprite.name = "ThreatVignetteSprite";

        sharedThreatVignetteSize = size;
        sharedThreatVignetteInnerRadius = inner;
        sharedThreatVignetteOuterRadius = outer;
        sharedThreatVignetteEdgePower = edgePower;
    }

    static Canvas sharedThreatCanvas;
    static Image sharedThreatOverlayImage;
    static Sprite sharedThreatVignetteSprite;
    static Texture2D sharedThreatVignetteTexture;
    static int sharedThreatVignetteSize;
    static float sharedThreatVignetteInnerRadius;
    static float sharedThreatVignetteOuterRadius;
    static float sharedThreatVignetteEdgePower;
}
