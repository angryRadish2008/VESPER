using UnityEngine;

// Конус зору ворога (дочірній об'єкт ворога з тригер-колайдером).
// Повідомляє EnemyAi, коли гравець потрапляє в конус, і повертається
// разом із напрямком погляду ворога (EnemyAi.FacingDirection).
public class FieldOfView : MonoBehaviour
{
    public EnemyAi enemyAi;

    [Tooltip("Повертати конус туди, куди дивиться ворог")]
    public bool rotateWithEnemy = true;

    [Tooltip("Яка вісь спрайта конуса дивиться \"вперед\" (у його власних координатах). " +
             "Для трикутника вершиною вгору, як зараз, — (0, -1)")]
    public Vector2 coneLocalForward = Vector2.down;

    [Header("Колір конуса за станом ворога")]
    public bool tintByState = true;
    [Tooltip("Спрайт конуса. Порожньо — береться з цього об'єкта")]
    public SpriteRenderer coneRenderer;
    public Color calmColor = new Color(1f, 0.92f, 0.6f, 0.18f);
    [Tooltip("Ворог щось помітив (у гравця є reactionTime, щоб утекти або вбити)")]
    public Color suspiciousColor = new Color(1f, 0.6f, 0.15f, 0.3f);
    [Tooltip("Тривога, погоня, атака")]
    public Color alertColor = new Color(1f, 0.1f, 0.05f, 0.4f);
    [Tooltip("Як швидко змінюється колір")]
    public float colorChangeSpeed = 6f;

    private bool initialized;
    private Vector3 initialLocalPosition;
    private float initialLocalAngle;
    private float initialLookAngle;   // кут погляду в координатах ворога на старті

    private void Awake()
    {
        if (enemyAi == null)
        {
            enemyAi = GetComponentInParent<EnemyAi>();
        }
        if (coneRenderer == null)
        {
            coneRenderer = GetComponent<SpriteRenderer>();
        }
        Init();
    }

    // Запам'ятовуємо, як конус стоїть у сцені, щоб потім повертати його відносно цього положення
    private void Init()
    {
        if (initialized) return;
        initialized = true;

        initialLocalPosition = transform.localPosition;
        initialLocalAngle = transform.localEulerAngles.z;
        Vector2 lookInParent = transform.localRotation * (Vector3)coneLocalForward;
        initialLookAngle = Mathf.Atan2(lookInParent.y, lookInParent.x) * Mathf.Rad2Deg;
    }

    // Куди конус дивився у сцені до початку гри (світові координати)
    public Vector2 GetInitialLookDirection()
    {
        Init();
        Vector3 lookInParent = Quaternion.Euler(0f, 0f, initialLookAngle) * Vector3.right;
        return ParentToWorld(lookInParent);
    }

    // Куди конус дивиться зараз (світові координати). Використовується для Gizmos у редакторі.
    public Vector2 GetCurrentLookDirection()
    {
        Vector3 lookInParent = transform.localRotation * (Vector3)coneLocalForward;
        return ParentToWorld(lookInParent);
    }

    // Спокійний — блідо-жовтий, помітив — помаранчевий, тривога — червоний
    private void UpdateTint()
    {
        if (!tintByState || coneRenderer == null || enemyAi == null) return;

        Color target;
        switch (enemyAi.currentState)
        {
            case EnemyAi.AIState.Suspicious: target = suspiciousColor; break;
            case EnemyAi.AIState.Alert:
            case EnemyAi.AIState.Attacking: target = alertColor; break;
            default: target = calmColor; break;
        }
        coneRenderer.color = Color.Lerp(coneRenderer.color, target, Time.deltaTime * colorChangeSpeed);
    }

    private void LateUpdate()
    {
        UpdateTint();
        if (!rotateWithEnemy || enemyAi == null) return;

        Vector2 facingWorld = enemyAi.FacingDirection;
        Vector2 facingInParent = transform.parent != null
            ? (Vector2)transform.parent.InverseTransformDirection(facingWorld)
            : facingWorld;

        float targetAngle = Mathf.Atan2(facingInParent.y, facingInParent.x) * Mathf.Rad2Deg;
        float delta = targetAngle - initialLookAngle;

        // Повертаємо конус навколо центру ворога
        Quaternion rotation = Quaternion.Euler(0f, 0f, delta);
        transform.localPosition = rotation * initialLocalPosition;
        transform.localRotation = Quaternion.Euler(0f, 0f, initialLocalAngle + delta);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (enemyAi == null || enemyAi.IsDead) return;
        if (!other.CompareTag("Player")) return;

        PlayerStealthState stealthState = other.GetComponent<PlayerStealthState>();
        if (stealthState != null && stealthState.isHidden)
        {
            enemyAi.LosePlayer();
            return;
        }

        enemyAi.SeePlayer(other.transform);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (enemyAi == null || enemyAi.IsDead) return;

        if (other.CompareTag("Player"))
        {
            enemyAi.LosePlayer();
        }
    }

    private Vector2 ParentToWorld(Vector3 directionInParent)
    {
        Vector3 world = transform.parent != null ? transform.parent.TransformDirection(directionInParent) : directionInParent;
        return ((Vector2)world).normalized;
    }
}
