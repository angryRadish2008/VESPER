using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 4.5f;

    [Header("Ривок (лише в бою з Наставником)")]
    [Tooltip("Клавіша ривка, щоб ухилятися від атак")]
    [SerializeField] private KeyCode dashKey = KeyCode.LeftShift;
    [SerializeField] private KeyCode dashKeyAlt = KeyCode.Space;
    [SerializeField] private float dashSpeed = 13f;
    [SerializeField] private float dashDuration = 0.16f;
    [SerializeField] private float dashCooldown = 0.7f;

    private Rigidbody2D rb;
    private Vector2 moveInput;
    private Vector2 scriptedMove;
    private bool dashEnabled;
    private float dashTimer;
    private float dashCooldownTimer;
    private Vector2 dashDirection;

    // Іде ривок: під час нього атаки не влучають (PlayerHealth)
    public bool IsDashing => dashTimer > 0f;

    // Напрямок погляду персонажа
    public Vector2 lookDirection { get; private set; } = Vector2.down;

    // Чи рухається гравець зараз (для шуму кроків тощо)
    public bool IsMoving { get; private set; }

    // Керування заблоковане (удар, смерть, катсцена). Гравець стоїть, анімація не перемикається на ходьбу.
    public bool IsControlLocked { get; private set; }

    private Animator animator;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        // На паузі, у записці, під час затемнення не читаємо клавіші
        if (GameplayInput.Blocked)
        {
            moveInput = Vector2.zero;
            IsMoving = false;
            return;
        }

        if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;
        if (dashTimer > 0f) dashTimer -= Time.deltaTime;

        if (IsControlLocked)
        {
            // Сценка: персонаж іде сам (наприклад, до вівтаря)
            dashTimer = 0f;
            moveInput = scriptedMove;
            IsMoving = scriptedMove.sqrMagnitude > 0.01f;
            if (IsMoving) lookDirection = scriptedMove;
            UpdateAnimator();
            return;
        }

        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");

        moveInput = moveInput.normalized;

        if (dashEnabled && dashCooldownTimer <= 0f && (Input.GetKeyDown(dashKey) || Input.GetKeyDown(dashKeyAlt)))
        {
            dashDirection = moveInput != Vector2.zero ? moveInput : lookDirection.normalized;
            dashTimer = dashDuration;
            dashCooldownTimer = dashCooldown;
        }

        if (moveInput != Vector2.zero)
        {
            lookDirection = moveInput;
        }

        IsMoving = moveInput.sqrMagnitude > 0.01f;
        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        if (IsDashing)
        {
            rb.MovePosition(rb.position + dashDirection * dashSpeed * Time.fixedDeltaTime);
            return;
        }
        rb.MovePosition(rb.position + moveInput * moveSpeed * Time.fixedDeltaTime);
    }

    // Дозволити ривок (BossEncounter вмикає його на час бою)
    public void SetDashEnabled(bool enabled)
    {
        dashEnabled = enabled;
        if (!enabled) dashTimer = 0f;
    }

    // Персонаж іде сам у напрямку direction, поки керування заблоковане. Vector2.zero — зупинитися
    public void SetScriptedMove(Vector2 direction)
    {
        scriptedMove = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.zero;
    }

    // Заблокувати / розблокувати керування
    public void SetControlLocked(bool locked)
    {
        IsControlLocked = locked;
        scriptedMove = Vector2.zero;
        if (locked)
        {
            moveInput = Vector2.zero;
            IsMoving = false;
            rb.linearVelocity = Vector2.zero;
            UpdateAnimator();
        }
    }

    // Повернути персонажа в бік direction (наприклад, до ворога перед ударом)
    public void FaceDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        lookDirection = direction.normalized;
        UpdateAnimator();
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        animator.SetBool("isMoving", IsMoving);
        animator.SetFloat("moveX", lookDirection.x);
        animator.SetFloat("moveY", lookDirection.y);
    }
}
