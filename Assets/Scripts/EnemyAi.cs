using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

// Штучний інтелект культиста:
// патруль → помітив гравця (йде час реакції) → тривога і погоня → удар.
//
// Гравець може вбити ворога клавішею E (PlayerStealthCombat):
//  • зі спини, поки ворог його не помітив (стан Patrolling);
//  • з будь-якого боку протягом часу реакції після того, як ворог його помітив (стан Suspicious).
// Коли час реакції минув (стан Alert), убити вже не можна — тільки тікати.
public class EnemyAi : MonoBehaviour
{
    public enum AIState
    {
        Patrolling,   // ходить між точками
        Suspicious,   // помітив гравця, йде час реакції
        Alert,        // тривога: переслідує гравця
        Attacking,    // б'є
        Dead          // мертвий (або його саме вбивають)
    }
    public AIState currentState = AIState.Patrolling;

    [Header("Патруль")]
    public Transform[] waypoints;
    public float patrolSpeed = 2f;
    public float chaseSpeed = 3f;
    [Tooltip("Швидкість повороту (градусів за секунду). Конус зору повертається разом із ворогом.")]
    public float turnSpeed = 540f;
    [Tooltip("Скільки секунд ворог стоїть на кожній точці патруля (0 — не зупиняється)")]
    public float waypointWaitTime = 0f;
    [Tooltip("Куди ворог дивиться на старті, наприклад (0, -1) — вниз. (0, 0) — як повернутий конус зору в сцені")]
    public Vector2 startFacing = Vector2.zero;
    private int currentWaypointIndex = 0;
    private float waypointWaitTimer = 0f;

    [Header("Виявлення")]
    [Tooltip("Шари, через які ворог НЕ бачить (стіни)")]
    public LayerMask obstacleMask;
    [Tooltip("Скільки секунд після того, як ворог помітив гравця, той може вбити ворога або втекти")]
    [FormerlySerializedAs("requiredDetectionTime")]
    public float reactionTime = 1.0f;
    [Tooltip("Додаткові секунди реакції при FaithLevel = 100 (шлях культу). 0 — вимкнено")]
    public float extraReactionAtFullFaith = 0.5f;
    [Tooltip("Не помічає гравця і не нападає (глава культу чекає на Каїна)")]
    public bool passive = false;
    [Tooltip("Учасник церемонії (акт III): стоїть на місці, не помічає і не нападає, його не можна вбити, " +
             "і він не рахується у відсотку вбивств. Повертає голову до Каїна, коли той проходить поруч")]
    public bool ceremonial = false;
    [Tooltip("З якої відстані учасник церемонії дивиться на Каїна")]
    public float ceremonialLookDistance = 3.5f;
    public float detectionTimer = 0f;
    [Tooltip("На якій відстані ворог губить гравця під час погоні")]
    public float loseSightDistance = 5f;
    public GameObject exclamationMark;

    [Header("Атака")]
    [Tooltip("З якої відстані ворог починає удар")]
    public float killDistance = 0.8f;
    [Tooltip("Через скільки секунд від початку анімації удару гравець отримує удар")]
    public float attackHitDelay = 0.35f;
    [Tooltip("Наскільки далі за Kill Distance удар ще влучає (гравець може встигнути відскочити)")]
    public float attackReach = 0.5f;
    [Tooltip("Пауза після удару, що не влучив, перед новою погонею")]
    public float attackRecovery = 0.3f;
    [Tooltip("Панель Game Over (передається гравцеві, якщо в PlayerDeath не вказана своя)")]
    public GameObject GameOverPanel;
    public PlayerController playerController;

    [Header("Убивство гравцем")]
    [Tooltip("Ширина сектора за спиною (у градусах), з якого можна вбити непомітно")]
    [Range(30f, 270f)]
    public float backstabArc = 140f;
    [Tooltip("Унікальний ID для збережень. Порожньо — створиться автоматично з назви сцени і шляху в Hierarchy")]
    public string enemyID;
    [Tooltip("Позначте, якщо це глава культу (впливає на кінцівку)")]
    public bool isCultLeader = false;
    [Tooltip("Зніміть, щоб ворога не можна було вбити клавішею E (учасники церемонії, Наставник до бою)")]
    public bool canBeTakenDown = true;

    [Header("Тіло після смерті")]
    [Tooltip("Через скільки секунд після смерті тіло зникає. -1 — тіло лишається лежати")]
    public float corpseDisappearDelay = -1f;
    [Tooltip("Скільки секунд тіло плавно зникає")]
    public float corpseFadeDuration = 1f;

    // Куди дивиться ворог (вектор довжиною 1). Від цього залежать конус зору і "спина".
    public Vector2 FacingDirection { get; private set; } = Vector2.right;
    public bool IsDead => currentState == AIState.Dead;
    public string EnemyID => enemyID;

    // Події для анімації (їх слухає SpumEnemyVisuals)
    public event Action OnAttack;
    public event Action OnDeath;
    public event Action OnHurt;
    public event Action<bool> OnStunChanged;

    private Vector2 desiredFacing = Vector2.right;
    private Transform playerTransform;
    private PlayerDeath playerDeath;
    private FieldOfView fieldOfView;

    // Усі вороги, які зараз є в сцені (знадобиться і для тривоги в майбутньому)
    private static readonly System.Collections.Generic.List<EnemyAi> activeEnemies = new System.Collections.Generic.List<EnemyAi>();

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeEnemies.Clear();
    }

    void OnEnable()
    {
        activeEnemies.Add(this);
    }

    void OnDisable()
    {
        activeEnemies.Remove(this);
    }

    void Awake()
    {
        fieldOfView = GetComponentInChildren<FieldOfView>();
        if (fieldOfView != null)
        {
            // Початковий напрямок — туди, куди дивиться конус у сцені
            FacingDirection = fieldOfView.GetInitialLookDirection();
        }
        if (startFacing.sqrMagnitude > 0.0001f)
        {
            FacingDirection = startFacing.normalized;
        }
        // Пасивний ворог (глава культу) і учасник церемонії нікого не шукають — конус зору не потрібен
        if ((passive || ceremonial) && fieldOfView != null)
        {
            fieldOfView.gameObject.SetActive(false);
        }
        desiredFacing = FacingDirection;

        if (string.IsNullOrEmpty(enemyID))
        {
            enemyID = BuildAutoID();
        }
    }

    void Start()
    {
        if (exclamationMark != null)
        {
            exclamationMark.SetActive(false);
        }

        WarnIfDuplicateID();

        if (ceremonial)
        {
            // Учасник церемонії не рахується у відсотку вбивств
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTransform = player.transform;
            return;
        }

        if (SaveManager.Instance != null)
        {
            // Ворог убитий у збереженій грі — прибираємо його зі сцени
            if (SaveManager.Instance.IsEnemyKilled(enemyID))
            {
                gameObject.SetActive(false);
                return;
            }
            SaveManager.Instance.RegisterEnemy(enemyID);
        }
        else
        {
            Debug.LogWarning("EnemyAi: у сцені немає SaveManager — вбивства не рахуватимуться.");
        }
    }

    void Update()
    {
        if (ceremonial)
        {
            CeremonialLook();
            TurnTowardsDesiredFacing();
            return;
        }

        switch (currentState)
        {
            case AIState.Patrolling:
                Patrol();
                break;
            case AIState.Suspicious:
                DetectionCountdown();
                break;
            case AIState.Alert:
                ChasePlayer();
                break;
            // Attacking і Dead працюють через корутини
        }

        if (!IsDead)
        {
            TurnTowardsDesiredFacing();
        }
    }

    // ───────────── Патруль і рух ─────────────

    void Patrol()
    {
        if (waypoints == null || waypoints.Length == 0) return;

        // Ворог постоїть на точці й піде далі
        if (waypointWaitTimer > 0f)
        {
            waypointWaitTimer -= Time.deltaTime;
            return;
        }

        Transform targetWaypoint = waypoints[currentWaypointIndex];
        if (targetWaypoint == null) return;

        MoveTowards(targetWaypoint.position, patrolSpeed);

        if (Vector2.Distance(transform.position, targetWaypoint.position) < 0.1f)
        {
            currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
            if (waypoints.Length > 1)
            {
                waypointWaitTimer = waypointWaitTime;
            }
        }
    }

    private void MoveTowards(Vector2 target, float speed)
    {
        Vector2 current = transform.position;
        Vector2 next = Vector2.MoveTowards(current, target, speed * Time.deltaTime);
        Vector2 step = next - current;

        if (step.sqrMagnitude > 0.000001f)
        {
            desiredFacing = step.normalized;
        }

        transform.position = new Vector3(next.x, next.y, transform.position.z);
    }

    private void LookAt(Vector2 target)
    {
        Vector2 direction = target - (Vector2)transform.position;
        if (direction.sqrMagnitude > 0.0001f)
        {
            desiredFacing = direction.normalized;
        }
    }

    // Плавний поворот: ворог не розвертається миттєво, тому зі спини можна встигнути підійти
    private void TurnTowardsDesiredFacing()
    {
        float currentAngle = Mathf.Atan2(FacingDirection.y, FacingDirection.x) * Mathf.Rad2Deg;
        float targetAngle = Mathf.Atan2(desiredFacing.y, desiredFacing.x) * Mathf.Rad2Deg;
        float newAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, turnSpeed * Time.deltaTime);
        float radians = newAngle * Mathf.Deg2Rad;
        FacingDirection = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    // Учасник церемонії дивиться на Каїна, коли той поруч, інакше — на прохід
    private void CeremonialLook()
    {
        if (playerTransform != null
            && Vector2.Distance(transform.position, playerTransform.position) <= ceremonialLookDistance)
        {
            LookAt(playerTransform.position);
        }
        else if (startFacing.sqrMagnitude > 0.0001f)
        {
            desiredFacing = startFacing.normalized;
        }
    }

    // Повернутися до точки (для сценок і бою з Наставником)
    public void FaceTowards(Vector2 point)
    {
        LookAt(point);
    }

    // Анімації для бою з Наставником (CultLeaderBoss)
    public void PlayAttackAnimation()
    {
        OnAttack?.Invoke();
    }

    public void PlayHurtAnimation()
    {
        OnHurt?.Invoke();
    }

    // Оглушений / стоїть на колінах
    public void SetStunned(bool stunned)
    {
        OnStunChanged?.Invoke(stunned);
    }

    // ───────────── Виявлення гравця ─────────────

    // Викликає FieldOfView, поки гравець у конусі зору
    public void SeePlayer(Transform player)
    {
        if (passive || ceremonial) return;
        if (currentState != AIState.Patrolling && currentState != AIState.Suspicious) return;
        if (IsPlayerDead(player)) return;

        // Конус проходить крізь стіни, тому додатково перевіряємо пряму видимість
        if (!HasLineOfSight(player.position))
        {
            LosePlayer();
            return;
        }

        playerTransform = player;
        if (currentState == AIState.Patrolling)
        {
            currentState = AIState.Suspicious;
            detectionTimer = 0f;
            AudioManager.Play(GameSound.Spotted);
        }
    }

    public void LosePlayer()
    {
        if (currentState == AIState.Suspicious)
        {
            ResetToPatrol();
        }
    }

    void DetectionCountdown()
    {
        if (playerTransform == null || IsPlayerDead(playerTransform))
        {
            ResetToPatrol();
            return;
        }

        LookAt(playerTransform.position);
        detectionTimer += Time.deltaTime;

        if (exclamationMark != null && !exclamationMark.activeSelf)
        {
            exclamationMark.SetActive(true);
        }

        if (detectionTimer >= GetReactionTime())
        {
            currentState = AIState.Alert;
            AudioManager.Play(GameSound.Alarm);
            Debug.Log("Ворог підняв тривогу!");
        }
    }

    // Час реакції з урахуванням віри (шлях культу може давати більше часу)
    public float GetReactionTime()
    {
        float faith = SaveManager.Instance != null ? Mathf.Clamp(SaveManager.Instance.faithLevel, 0f, 100f) : 0f;
        return reactionTime + extraReactionAtFullFaith * faith / 100f;
    }

    // ───────────── Погоня і удар ─────────────

    void ChasePlayer()
    {
        if (playerTransform == null || IsPlayerDead(playerTransform))
        {
            ResetToPatrol();
            return;
        }

        float distanceToPlayer = Vector2.Distance(transform.position, playerTransform.position);

        if (distanceToPlayer > loseSightDistance || !HasLineOfSight(playerTransform.position))
        {
            Debug.Log("Ворог загубив гравця.");
            ResetToPatrol();
            return;
        }

        if (distanceToPlayer <= killDistance)
        {
            StartCoroutine(AttackRoutine());
            return;
        }

        MoveTowards(playerTransform.position, chaseSpeed);
    }

    private IEnumerator AttackRoutine()
    {
        currentState = AIState.Attacking;
        // Перед ударом ворог миттєво розвертається до гравця
        LookAt(playerTransform.position);
        FacingDirection = desiredFacing;
        OnAttack?.Invoke();
        AudioManager.Play(GameSound.EnemyAttack);

        yield return new WaitForSeconds(attackHitDelay);
        if (IsDead) yield break;

        bool playerStillInReach = playerTransform != null
            && Vector2.Distance(transform.position, playerTransform.position) <= killDistance + attackReach;

        if (playerStillInReach && !IsPlayerDead(playerTransform))
        {
            KillPlayer();
            yield break; // ворог лишається стояти, гра переходить до Game Over
        }

        // Гравець відскочив — коротка пауза і знову погоня
        yield return new WaitForSeconds(attackRecovery);
        if (!IsDead)
        {
            currentState = AIState.Alert;
        }
    }

    void KillPlayer()
    {
        if (playerTransform == null) return;

        PlayerDeath death = playerTransform.GetComponent<PlayerDeath>();
        if (death != null)
        {
            // Анімація смерті → пауза → Game Over (усе робить PlayerDeath)
            death.Die(transform.position, GameOverPanel);
            return;
        }

        // Запасний варіант, якщо на гравці немає PlayerDeath: одразу Game Over
        Debug.LogWarning("EnemyAi: на гравці немає компонента PlayerDeath, показую Game Over без анімації.");
        if (GameOverPanel != null)
        {
            GameOverPanel.SetActive(true);
        }
        PlayerController pc = playerController != null ? playerController : playerTransform.GetComponent<PlayerController>();
        if (pc != null)
        {
            pc.enabled = false;
        }
        Time.timeScale = 0f;
    }

    public void ResetToPatrol()
    {
        if (IsDead) return;

        currentState = AIState.Patrolling;
        detectionTimer = 0f;
        playerTransform = null;
        if (exclamationMark != null)
        {
            exclamationMark.SetActive(false);
        }
    }

    // ───────────── Убивство гравцем ─────────────

    // Чи можна зараз убити цього ворога з позиції attackerPosition
    public bool CanBeTakenDown(Vector2 attackerPosition)
    {
        if (!canBeTakenDown || ceremonial) return false;
        switch (currentState)
        {
            case AIState.Patrolling:
                return IsBehind(attackerPosition);   // не помітив — тільки зі спини
            case AIState.Suspicious:
                return true;                         // помітив, але ще не зреагував — є шанс
            default:
                return false;                        // тривога, удар або вже мертвий
        }
    }

    // Чи стоїть точка position за спиною ворога
    public bool IsBehind(Vector2 position)
    {
        Vector2 toPosition = position - (Vector2)transform.position;
        if (toPosition.sqrMagnitude < 0.0001f) return true;

        float angle = Vector2.Angle(FacingDirection, toPosition);
        return angle >= 180f - backstabArc * 0.5f;
    }

    // Гравець почав удар: ворог одразу завмирає, а через hitDelay секунд помирає
    public void ReceiveTakedown(float hitDelay)
    {
        if (IsDead) return;

        StopAllCoroutines();
        currentState = AIState.Dead;
        playerTransform = null;

        if (exclamationMark != null)
        {
            exclamationMark.SetActive(false);
        }
        // Конус зору зникає одразу, щоб мертвий ворог нікого не помічав
        if (fieldOfView != null)
        {
            fieldOfView.gameObject.SetActive(false);
        }

        StartCoroutine(DeathRoutine(hitDelay));
    }

    private IEnumerator DeathRoutine(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        // Тіло більше не заважає ходити і не ловить тригери
        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
        {
            col.enabled = false;
        }

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.RegisterKill(enemyID, isCultLeader);
        }

        OnDeath?.Invoke();
        AudioManager.Play(GameSound.EnemyDeath);

        if (corpseDisappearDelay < 0f) yield break; // тіло лишається

        yield return new WaitForSeconds(corpseDisappearDelay);
        yield return FadeOutRoutine();
        gameObject.SetActive(false);
    }

    private IEnumerator FadeOutRoutine()
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        Color[] startColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            startColors[i] = renderers[i].color;
        }

        float time = 0f;
        while (time < corpseFadeDuration)
        {
            time += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(time / corpseFadeDuration);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Color c = startColors[i];
                c.a = startColors[i].a * alpha;
                renderers[i].color = c;
            }
            yield return null;
        }
    }

    // ───────────── Допоміжне ─────────────

    private bool HasLineOfSight(Vector2 target)
    {
        Vector2 origin = transform.position;
        Vector2 toTarget = target - origin;
        float distance = toTarget.magnitude;
        if (distance < 0.01f) return true;

        Vector2 direction = toTarget / distance;
        // Починаємо промінь трохи попереду, щоб не влучити у власний колайдер
        Vector2 startPos = origin + direction * 0.4f;
        float rayLength = Mathf.Max(0f, distance - 0.4f);

        RaycastHit2D hit = Physics2D.Raycast(startPos, direction, rayLength, obstacleMask);
        return hit.collider == null;
    }

    private bool IsPlayerDead(Transform player)
    {
        if (player == null) return false;
        if (playerDeath == null || playerDeath.transform != player)
        {
            playerDeath = player.GetComponent<PlayerDeath>();
        }
        return playerDeath != null && playerDeath.IsDead;
    }

    // ID = назва сцени + шлях в Hierarchy, наприклад "Church_Level1/Enemy_Cultist (1)".
    // Тому у ворогів мають бути різні імена (Ctrl+D у Unity сам додає (1), (2)...).
    private string BuildAutoID()
    {
        string path = transform.name;
        Transform parent = transform.parent;
        while (parent != null)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }
        return gameObject.scene.name + "/" + path;
    }

    private void WarnIfDuplicateID()
    {
        foreach (EnemyAi other in activeEnemies)
        {
            if (other != this && other.enemyID == enemyID)
            {
                Debug.LogError("EnemyAi: у двох ворогів однаковий ID \"" + enemyID + "\". Дайте їм різні імена в Hierarchy або заповніть поле Enemy ID.", this);
                return;
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        Vector2 facing = FacingDirection;
        if (!Application.isPlaying)
        {
            // У режимі редагування напрямок береться з поточного повороту конуса зору
            FieldOfView fov = GetComponentInChildren<FieldOfView>();
            if (fov != null) facing = fov.GetCurrentLookDirection();
        }

        // Жовта лінія — куди дивиться ворог
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(position, position + (Vector3)(facing * 1.5f));

        // Зелені лінії — межі сектора "за спиною"
        Gizmos.color = Color.green;
        float halfArc = backstabArc * 0.5f;
        Vector2 back = -facing;
        Gizmos.DrawLine(position, position + Quaternion.Euler(0f, 0f, halfArc) * back * 1.5f);
        Gizmos.DrawLine(position, position + Quaternion.Euler(0f, 0f, -halfArc) * back * 1.5f);

        // Червоне коло — дистанція удару ворога
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(position, killDistance);
    }
}
