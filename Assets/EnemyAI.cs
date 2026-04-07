using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(NavMeshAgent), typeof(AudioSource))]
public class EnemyAI : MonoBehaviour
{
    public Transform target;
    public Transform[] waypoints;

    [Header("サウンド")]
    public AudioClip detectSound;
    public float detectSoundCooldown = 1.2f;
    [Header("移動設定")]
    public float destinationSampleRadius = 1.25f;
    [Header("検知設定")]
    public float nearDetectionBaseRange = 1.5f;
    public float sprintDetectionBonus = 1.5f;
    public float flashlightDetectionBonus = 2f;
    public float loseSightGraceTime = 0.2f;
    public LayerMask lineOfSightMask = Physics.DefaultRaycastLayers;
    [Header("捜索設定")]
    public int additionalSearchPoints = 2;
    public float searchRadius = 2.5f;
    public float searchWaitPerPoint = 1.2f;
    public float searchArriveDistance = 0.55f;
    public bool useHorizontalDistance = true;
    [Header("デバッグ")]
    public bool enableDebugOverlay = true;
    public KeyCode debugOverlayToggleKey = KeyCode.F3;

    static readonly float[] raycastHeights = { 0.5f, 1.0f, 1.5f };
    static readonly List<EnemyAI> activeEnemies = new List<EnemyAI>();
    static bool showDebugOverlay;
    static int overlayToggleFrame = -1;
    static GUIStyle overlayStyle;

    public static IReadOnlyList<EnemyAI> ActiveEnemies => activeEnemies;
    public bool IsAlerting => isChasing || isSearching;
    public Transform CurrentTarget => target;

    NavMeshAgent agent;
    AudioSource audioSource;
    PlayerMove playerMove;
    bool isChasing = false;
    bool isSearching = false;
    float nextDetectSoundTime = 0f;
    int waypointIndex = 0;
    float lostSightTimer = 0f;
    float chaseLingerTime = 5f;
    Vector3 lastPosition;
    Vector3 lastSeenPosition;
    float posCheckTimer = 0f;
    float searchElapsedTime = 0f;
    readonly List<Vector3> searchPoints = new List<Vector3>();
    int searchPointIndex = 0;

    float patrolSpeed;
    float chaseSpeed;
    float patrolDistance;
    float chaseDistance;

    void OnEnable()
    {
        if (!activeEnemies.Contains(this))
            activeEnemies.Add(this);
    }

    void OnDisable()
    {
        activeEnemies.Remove(this);
    }

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        audioSource = GetComponent<AudioSource>();
        ResolveTarget();

        // 難易度設定を反映
        if (DifficultyManager.Instance != null)
        {
            patrolSpeed      = DifficultyManager.Instance.patrolSpeed;
            chaseSpeed       = DifficultyManager.Instance.chaseSpeed;
            patrolDistance   = DifficultyManager.Instance.patrolDistance;
            chaseDistance    = DifficultyManager.Instance.chaseDistance;
            chaseLingerTime  = DifficultyManager.Instance.chaseLingerTime;
        }
        else
        {
            patrolSpeed     = 2f;
            chaseSpeed      = 5f;
            patrolDistance  = 7f;
            chaseDistance   = 15f;
            chaseLingerTime = 5f;
        }

        agent.speed = patrolSpeed;
        agent.stoppingDistance = 0f;
        lastPosition = transform.position;

        // 起動時にウェイポイントの順番をシャッフル
        for (int i = waypoints.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Transform tmp = waypoints[i];
            waypoints[i] = waypoints[j];
            waypoints[j] = tmp;
        }

        if (waypoints.Length > 0)
            TrySetDestination(waypoints[0].position);
    }

    void Update()
    {
        HandleDebugOverlayToggle();

        if (target == null)
        {
            ResolveTarget();
            if (target == null)
            {
                agent.isStopped = true;
                return;
            }
        }

        if (!agent.isOnNavMesh)
        {
            agent.isStopped = true;
            return;
        }

        bool isDead = playerMove != null && playerMove.isDead;
        if (isDead)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            return;
        }
        agent.isStopped = false;

        if (isChasing)
            Chase();
        else if (isSearching)
            Search();
        else
            Patrol();

        // 固まり防止：2秒ごとに位置をチェックして動いていなければ次へ
        posCheckTimer += Time.deltaTime;
        if (posCheckTimer >= 2f)
        {
            posCheckTimer = 0f;
            float moved = Vector3.Distance(transform.position, lastPosition);
            if (moved < 0.3f) // 2秒で0.3m未満しか動いていない
            {
                if (isChasing && target != null)
                {
                    TrySetDestination(target.position);
                }
                else if (isSearching)
                {
                    if (searchPointIndex < searchPoints.Count)
                        TrySetDestination(searchPoints[searchPointIndex]);
                    else
                        TrySetDestination(lastSeenPosition);
                }
                else if (waypoints.Length > 0)
                {
                    waypointIndex = (waypointIndex + 1) % waypoints.Length;
                    TrySetDestination(waypoints[waypointIndex].position);
                }
            }
            lastPosition = transform.position;
        }
    }

    void Patrol()
    {
        if (CanSeePlayer(patrolDistance))
        {
            BeginChase(true);
            return;
        }

        if (waypoints.Length == 0) return;

        // パスが無効・到着・スタックしたら次のウェイポイントへ
        bool pathInvalid = agent.pathStatus == NavMeshPathStatus.PathInvalid
                        || agent.pathStatus == NavMeshPathStatus.PathPartial;
        bool arrived = !agent.pathPending && agent.remainingDistance < 0.5f;

        if (pathInvalid || arrived)
        {
            waypointIndex = (waypointIndex + 1) % waypoints.Length;
            TrySetDestination(waypoints[waypointIndex].position);
        }
    }

    void Chase()
    {
        if (target == null)
        {
            isChasing = false;
            isSearching = false;
            return;
        }

        TrySetDestination(target.position);

        float dist = MeasureDistanceToTarget(target.position);

        if (dist <= chaseDistance)
        {
            lostSightTimer = 0f;
            lastSeenPosition = target.position; // 見えている間は常に更新
        }
        else
        {
            lostSightTimer += Time.deltaTime;
            if (lostSightTimer >= loseSightGraceTime) // 見失ったら捜索へ移行
            {
                BeginSearch();
            }
        }
    }

    void Search()
    {
        // 近くにいる間はプレイヤーを再検知できるか確認
        if (CanSeePlayer(chaseDistance))
        {
            BeginChase(true);
            return;
        }

        if (searchPoints.Count == 0)
        {
            EndSearchToPatrol();
            return;
        }

        searchElapsedTime += Time.deltaTime;
        if (searchElapsedTime >= Mathf.Max(1f, chaseLingerTime))
        {
            EndSearchToPatrol();
            return;
        }

        bool pathBlocked = !agent.pathPending
                        && (agent.pathStatus == NavMeshPathStatus.PathPartial || agent.pathStatus == NavMeshPathStatus.PathInvalid);
        bool arrived = !agent.pathPending && agent.remainingDistance <= searchArriveDistance;

        if (!arrived && !pathBlocked)
        {
            // まだ到着していない → 向かい続ける
            TrySetDestination(searchPoints[searchPointIndex]);
        }
        else
        {
            // 到着した → その場でしばらく待機してからパトロール復帰
            lostSightTimer += Time.deltaTime;
            float wait = Mathf.Max(0.1f, searchWaitPerPoint);
            if (lostSightTimer < wait) return;

            lostSightTimer = 0f;
            searchPointIndex++;
            if (searchPointIndex >= searchPoints.Count)
            {
                EndSearchToPatrol();
                return;
            }

            TrySetDestination(searchPoints[searchPointIndex]);
        }
    }

    void BeginChase(bool playDetectSound)
    {
        isSearching = false;
        isChasing = true;
        lostSightTimer = 0f;
        agent.speed = chaseSpeed;
        if (target != null)
        {
            lastSeenPosition = target.position;
            TrySetDestination(target.position);
        }

        searchPoints.Clear();
        searchPointIndex = 0;
        searchElapsedTime = 0f;

        if (playDetectSound)
            TryPlayDetectSound();
    }

    void BeginSearch()
    {
        isChasing = false;
        isSearching = true;
        lostSightTimer = 0f;
        searchElapsedTime = 0f;
        agent.speed = patrolSpeed;
        BuildSearchPoints();

        if (searchPoints.Count > 0)
            TrySetDestination(searchPoints[searchPointIndex]);
        else
            EndSearchToPatrol();
    }

    void BuildSearchPoints()
    {
        searchPoints.Clear();
        searchPointIndex = 0;
        searchPoints.Add(lastSeenPosition);

        int extraCount = Mathf.Max(0, additionalSearchPoints);
        float radius = Mathf.Max(0.5f, searchRadius);
        int attempts = extraCount * 4;

        for (int i = 0; i < attempts && searchPoints.Count < extraCount + 1; i++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Vector3 candidate = lastSeenPosition + new Vector3(r.x, 0f, r.y);

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, radius, NavMesh.AllAreas))
                continue;
            if (Vector3.Distance(hit.position, lastSeenPosition) < 0.4f)
                continue;

            bool duplicate = false;
            for (int j = 0; j < searchPoints.Count; j++)
            {
                if (Vector3.Distance(searchPoints[j], hit.position) < 0.35f)
                {
                    duplicate = true;
                    break;
                }
            }
            if (!duplicate)
                searchPoints.Add(hit.position);
        }
    }

    void EndSearchToPatrol()
    {
        isSearching = false;
        lostSightTimer = 0f;
        searchElapsedTime = 0f;
        searchPoints.Clear();
        searchPointIndex = 0;
        if (waypoints.Length > 0)
            TrySetDestination(waypoints[waypointIndex].position);
    }

    void TryPlayDetectSound()
    {
        if (detectSound == null || audioSource == null) return;
        if (Time.time < nextDetectSoundTime) return;

        AudioManager.PlaySE(audioSource, detectSound);
        nextDetectSoundTime = Time.time + detectSoundCooldown;
    }

    // 360度視野（壁チェックあり）＋近距離感知
    bool CanSeePlayer(float distance)
    {
        if (target == null) return false;

        if (playerMove == null)
            playerMove = target.GetComponent<PlayerMove>();

        float distToPlayer = MeasureDistanceToTarget(target.position);

        // 近距離感知：壁越しでも気づく（懐中電灯オンと走りで範囲が広がる）
        bool isSprinting = playerMove != null && playerMove.IsSprinting;
        bool flashlightOn = playerMove != null && playerMove.IsFlashlightOn;
        float nearRange = nearDetectionBaseRange;
        if (isSprinting) nearRange += sprintDetectionBonus;
        if (flashlightOn) nearRange += flashlightDetectionBonus;
        if (distToPlayer <= nearRange) return true;

        // 遠距離：距離オーバーなら無視
        if (distToPlayer > distance) return false;

        // 複数の高さからRaycastを飛ばす（スロープなど地形に遮られにくくする）
        foreach (float h in raycastHeights)
        {
            Vector3 origin = transform.position + Vector3.up * h;
            Vector3 targetPos = target.position + Vector3.up * h;
            Vector3 dir = (targetPos - origin).normalized;
            float castDistance = Vector3.Distance(origin, targetPos);

            if (Physics.Raycast(origin, dir, out RaycastHit hit, castDistance, lineOfSightMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform == target || hit.transform.IsChildOf(target))
                    return true;
            }
        }

        return false;
    }

    float MeasureDistanceToTarget(Vector3 targetPosition)
    {
        if (!useHorizontalDistance)
            return Vector3.Distance(transform.position, targetPosition);

        Vector3 a = transform.position;
        Vector3 b = targetPosition;
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void ResolveTarget()
    {
        if (target == null)
        {
            PlayerMove found = FindFirstObjectByType<PlayerMove>();
            if (found != null) target = found.transform;
        }

        if (target != null)
            playerMove = target.GetComponent<PlayerMove>();
    }

    bool TrySetDestination(Vector3 desiredPosition)
    {
        if (!agent.isOnNavMesh) return false;

        if (NavMesh.SamplePosition(desiredPosition, out NavMeshHit hit, destinationSampleRadius, NavMesh.AllAreas))
            return agent.SetDestination(hit.position);

        return agent.SetDestination(desiredPosition);
    }

    void OnDrawGizmosSelected()
    {
        // 巡回時の感知距離
        Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, nearDetectionBaseRange);

        // 追跡時の有効距離（難易度マネージャがあればその値を優先）
        float chaseRange = chaseDistance > 0f ? chaseDistance : 15f;
        if (DifficultyManager.Instance != null) chaseRange = DifficultyManager.Instance.chaseDistance;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, chaseRange);

        // 捜索地点
        if (isSearching)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(lastSeenPosition, 0.2f);
            Gizmos.DrawLine(transform.position, lastSeenPosition);
            Gizmos.DrawWireSphere(lastSeenPosition, Mathf.Max(0.5f, searchRadius));

            Gizmos.color = new Color(1f, 1f, 0.2f, 0.7f);
            for (int i = 0; i < searchPoints.Count; i++)
                Gizmos.DrawSphere(searchPoints[i], 0.12f);
        }
    }

    void HandleDebugOverlayToggle()
    {
        if (!enableDebugOverlay) return;
        if (!Input.GetKeyDown(debugOverlayToggleKey)) return;
        if (overlayToggleFrame == Time.frameCount) return;

        overlayToggleFrame = Time.frameCount;
        showDebugOverlay = !showDebugOverlay;
    }

    string GetDebugStateLabel()
    {
        if (isChasing) return "CHASE";
        if (isSearching) return "SEARCH";
        return "PATROL";
    }

    void OnGUI()
    {
        if (!enableDebugOverlay || !showDebugOverlay) return;
        if (activeEnemies.Count == 0 || activeEnemies[0] != this) return;
        if (!GameScenes.IsGameplayScene(SceneManager.GetActiveScene().name)) return;

        if (overlayStyle == null)
        {
            overlayStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = Color.white }
            };
        }

        GUILayout.BeginArea(new Rect(12f, 12f, 520f, 400f), GUI.skin.box);
        GUILayout.Label("[AI DEBUG]  F3: show/hide", overlayStyle);

        Transform player = null;
        PlayerMove p = FindFirstObjectByType<PlayerMove>();
        if (p != null) player = p.transform;

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EnemyAI enemy = activeEnemies[i];
            if (enemy == null) continue;

            string state = enemy.GetDebugStateLabel();
            string pathStatus = enemy.agent != null ? enemy.agent.pathStatus.ToString() : "-";
            float velocity = enemy.agent != null ? enemy.agent.velocity.magnitude : 0f;
            float dist = player != null ? Vector3.Distance(player.position, enemy.transform.position) : -1f;
            string distText = dist >= 0f ? dist.ToString("F1") : "-";

            GUILayout.Label(
                $"{i + 1}. {enemy.name}  state={state}  dist={distText}  path={pathStatus}  vel={velocity:F2}",
                overlayStyle
            );
        }
        GUILayout.EndArea();
    }
}
