using UnityEngine;

public class KeySpawner : MonoBehaviour
{
    public GameObject keyPrefab; // 鍵の本体（プレハブ）
    public Transform[] spawnPoints; // 候補地のリスト
    public bool spawnOnStart = true;
    public bool destroyExistingKeysBeforeSpawn = true;
    public string keyTag = "Key";

    GameObject spawnedKey;

    void Start()
    {
        if (!spawnOnStart) return;
        SpawnKey();
    }

    public void SpawnKey()
    {
        if (keyPrefab == null)
        {
            Debug.LogWarning("[KeySpawner] keyPrefab が未設定です。", this);
            return;
        }

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[KeySpawner] spawnPoints が未設定です。", this);
            return;
        }

        // null でない候補地だけを数える
        int validCount = 0;
        for (int i = 0; i < spawnPoints.Length; i++)
        {
            if (spawnPoints[i] != null) validCount++;
        }

        if (validCount == 0)
        {
            Debug.LogWarning("[KeySpawner] 有効な spawnPoint がありません。", this);
            return;
        }

        int selectedValidIndex = Random.Range(0, validCount);
        Transform selectedPoint = null;
        for (int i = 0; i < spawnPoints.Length; i++)
        {
            if (spawnPoints[i] == null) continue;
            if (selectedValidIndex == 0)
            {
                selectedPoint = spawnPoints[i];
                break;
            }
            selectedValidIndex--;
        }

        if (selectedPoint == null)
        {
            Debug.LogWarning("[KeySpawner] スポーン地点の選択に失敗しました。", this);
            return;
        }

        if (spawnedKey != null)
            Destroy(spawnedKey);

        if (destroyExistingKeysBeforeSpawn)
            RemoveExistingKeysInScene();

        // 選ばれた場所に鍵を出す！
        spawnedKey = Instantiate(keyPrefab, selectedPoint.position, selectedPoint.rotation);
    }

    void RemoveExistingKeysInScene()
    {
        if (string.IsNullOrEmpty(keyTag)) return;

        try
        {
            GameObject[] existing = GameObject.FindGameObjectsWithTag(keyTag);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null)
                    Destroy(existing[i]);
            }
        }
        catch (UnityException)
        {
            // Tag未作成時は安全に無視
        }
    }
}
