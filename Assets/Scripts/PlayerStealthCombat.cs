using System.Collections;
using UnityEngine;

// Скритне вбивство ворога (клавіша E) і шум кроків гравця.
// Убити можна:
//  • зі спини, поки ворог не помітив гравця;
//  • з будь-якого боку протягом часу реакції після того, як ворог помітив (EnemyAi.reactionTime).
// Послідовність: гравець повертається до ворога → анімація удару → ворог падає → лічильник убивств.
public class PlayerStealthCombat : MonoBehaviour
{
    [Header("Шум кроків")]
    public float walkNoiseRadius = 3.5f;
    public float crouchNoiseRadius = 0.8f;
    public float currentNoiseRadius;

    [Header("Убивство")]
    [Tooltip("Максимальна відстань від центру гравця до центру ворога")]
    public float takedownRange = 1.8f;
    public KeyCode takedownKey = KeyCode.E;
    [Tooltip("Шари стін: крізь стіну вдарити не можна")]
    public LayerMask obstacleMask;
    [Tooltip("Через скільки секунд від початку удару ворог падає")]
    public float punchHitDelay = 0.2f;
    [Tooltip("Скільки секунд гравець стоїть на місці під час удару")]
    public float punchDuration = 0.4f;
    [Tooltip("Назва тригера удару в Animator гравця")]
    public string punchTrigger = "Punch";
    [Tooltip("Писати в Console, чому не вдалося вбити (зручно для перевірки)")]
    public bool logReasons = true;

    [Header("Бій з Наставником")]
    [Tooltip("Скільки секунд гравець стоїть на місці після удару по Наставнику")]
    public float bossPunchDuration = 0.25f;
    [Tooltip("Пауза між ударами по Наставнику")]
    public float bossPunchCooldown = 0.35f;

    private float bossPunchReadyTime;

    // Іде удар (гравець зайнятий)
    public bool IsBusy { get; private set; }

    // Гравець підкрадається (Ctrl або C) — тихіші кроки (Footsteps)
    public bool IsCrouching { get; private set; }

    private PlayerController controller;
    private PlayerStealthState stealthState;
    private PlayerDeath playerDeath;
    private Animator animator;

    // Викликається, коли компонент додають в Inspector: стіни за замовчуванням на шарі Obstacles
    private void Reset()
    {
        obstacleMask = LayerMask.GetMask("Obstacles");
    }

    void Awake()
    {
        controller = GetComponent<PlayerController>();
        stealthState = GetComponent<PlayerStealthState>();
        playerDeath = GetComponent<PlayerDeath>();
        animator = GetComponent<Animator>();
    }

    void Update()
    {
        if (GameplayInput.Blocked) return;

        UpdateNoiseRadius();

        if (Input.GetKeyDown(takedownKey))
        {
            // У бою з Наставником E — це удар по ньому
            if (TryHitBoss()) return;
            TryStealthTakedown();
        }
    }

    // Удар по Наставнику під час бою (CultLeaderBoss)
    public bool TryHitBoss()
    {
        CultLeaderBoss boss = CultLeaderBoss.Active;
        if (boss == null || IsBusy || Time.time < bossPunchReadyTime) return false;
        if (playerDeath != null && playerDeath.IsDead) return false;
        if (controller != null && controller.IsControlLocked) return false;
        if (!boss.CanBeHitFrom(transform.position)) return false;

        StartCoroutine(BossPunchRoutine(boss));
        return true;
    }

    private IEnumerator BossPunchRoutine(CultLeaderBoss boss)
    {
        IsBusy = true;
        bossPunchReadyTime = Time.time + bossPunchCooldown;

        Vector2 toBoss = boss.transform.position - transform.position;
        if (controller != null)
        {
            controller.SetControlLocked(true);
            controller.FaceDirection(SnapToFourDirections(toBoss));
        }
        AnimatorParams.SetTrigger(animator, punchTrigger);
        AudioManager.Play(GameSound.PlayerPunch);

        yield return new WaitForSeconds(Mathf.Min(punchHitDelay, bossPunchDuration));
        // Наставник міг відскочити, поки Каїн замахувався
        if (boss != null && boss.CanBeHitFrom(transform.position, 0.4f)) boss.TakeHit(transform.position);

        float rest = bossPunchDuration - punchHitDelay;
        if (rest > 0f) yield return new WaitForSeconds(rest);

        bool playerDead = playerDeath != null && playerDeath.IsDead;
        if (controller != null && !playerDead && CultLeaderBoss.Active == boss)
        {
            controller.SetControlLocked(false);
        }
        IsBusy = false;
    }

    // Добити переможеного Наставника (вибір у розмові). Керування лишається заблокованим
    public void PerformExecution(EnemyAi enemy)
    {
        if (enemy == null || enemy.IsDead) return;
        StopAllCoroutines();
        StartCoroutine(TakedownRoutine(enemy, true));
    }

    public void UpdateNoiseRadius()
    {
        bool isMoving = controller != null && controller.IsMoving;
        bool isCrouching = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        IsCrouching = isCrouching;

        if (!isMoving)
        {
            currentNoiseRadius = 0f;
        }
        else
        {
            currentNoiseRadius = isCrouching ? crouchNoiseRadius : walkNoiseRadius;
        }
    }

    // Чи є зараз поруч ворог, якого можна вбити.
    // HidingSpot перевіряє це, щоб E вдаряло ворога, а не ховало гравця.
    public bool HasTakedownTarget()
    {
        return FindTakedownTarget(false) != null;
    }

    public bool TryStealthTakedown()
    {
        EnemyAi target = FindTakedownTarget(logReasons);
        if (target == null) return false;

        StartCoroutine(TakedownRoutine(target, false));
        return true;
    }

    private EnemyAi FindTakedownTarget(bool log)
    {
        if (IsBusy) return null;
        if (playerDeath != null && playerDeath.IsDead) return null;
        if (controller != null && controller.IsControlLocked) return null;
        if (stealthState != null && (stealthState.isHidden || stealthState.LastToggleFrame == Time.frameCount)) return null;

        Vector2 myPosition = transform.position;
        EnemyAi bestTarget = null;
        float bestDistance = float.MaxValue;
        string reason = null;

        foreach (Collider2D hit in Physics2D.OverlapCircleAll(myPosition, takedownRange))
        {
            EnemyAi enemy = hit.GetComponentInParent<EnemyAi>();
            if (enemy == null || enemy.IsDead) continue;

            float distance = Vector2.Distance(myPosition, enemy.transform.position);
            if (distance > takedownRange || distance >= bestDistance) continue;

            if (!enemy.CanBeTakenDown(myPosition))
            {
                if (!enemy.canBeTakenDown || enemy.ceremonial) reason = "цього ворога не можна вбити";
                else reason = enemy.currentState == EnemyAi.AIState.Patrolling
                    ? "треба підійти зі спини"
                    : "ворог уже підняв тривогу";
                continue;
            }

            if (Physics2D.Linecast(myPosition, enemy.transform.position, obstacleMask).collider != null)
            {
                reason = "заважає стіна";
                continue;
            }

            bestTarget = enemy;
            bestDistance = distance;
        }

        if (bestTarget == null && log && reason != null)
        {
            Debug.Log("Убити не вдалося: " + reason + ".");
        }
        return bestTarget;
    }

    private IEnumerator TakedownRoutine(EnemyAi enemy, bool keepLocked)
    {
        IsBusy = true;

        Vector2 toEnemy = enemy.transform.position - transform.position;
        if (controller != null)
        {
            controller.SetControlLocked(true);
            controller.FaceDirection(SnapToFourDirections(toEnemy));
        }

        AnimatorParams.SetTrigger(animator, punchTrigger);
        AudioManager.Play(GameSound.PlayerPunch);

        // Ворог завмирає одразу, а падає в момент удару
        enemy.ReceiveTakedown(punchHitDelay);

        yield return new WaitForSeconds(punchDuration);

        bool playerDead = playerDeath != null && playerDeath.IsDead;
        if (controller != null && !playerDead && !keepLocked)
        {
            controller.SetControlLocked(false);
        }
        IsBusy = false;
    }

    // Анімації удару є для 4 напрямків — вибираємо найближчий
    private static Vector2 SnapToFourDirections(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
        {
            return new Vector2(Mathf.Sign(direction.x), 0f);
        }
        return new Vector2(0f, Mathf.Sign(direction.y));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, takedownRange);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, currentNoiseRadius);
    }
}
