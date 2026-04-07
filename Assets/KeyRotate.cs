using UnityEngine;

public class KeyRotate : MonoBehaviour
{
    public float rotateSpeed = 90f;  // 1秒で90度回転
    public bool enableBob = true;    // 上下浮遊を有効化
    public float bobHeight = 0.05f;  // 上下の幅（小さめ）
    public float bobSpeed = 2.0f;    // 上下の速さ

    Vector3 startLocalPosition;
    GameManager gameManager;
    float nextSearchTime;

    void Start()
    {
        startLocalPosition = transform.localPosition;
        gameManager = FindFirstObjectByType<GameManager>();
    }

    void Update()
    {
        if (SceneFader.IsTransitioning()) return;

        if (gameManager == null && Time.time >= nextSearchTime)
        {
            gameManager = FindFirstObjectByType<GameManager>();
            nextSearchTime = Time.time + 0.5f;
        }
        if (gameManager != null && gameManager.IsGameOver) return;

        transform.Rotate(0, rotateSpeed * Time.deltaTime, 0);

        if (enableBob)
        {
            Vector3 pos = startLocalPosition;
            pos.y += Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            transform.localPosition = pos;
        }
    }
}
