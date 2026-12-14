using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 4.5f;

    private Rigidbody2D rb;
    private Vector2 moveInput;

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

        if (IsControlLocked)
        {
            moveInput = Vector2.zero;
            IsMoving = false;
            UpdateAnimator();
            return;
        }

        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");

        moveInput = moveInput.normalized;

        if (moveInput != Vector2.zero)
        {
            lookDirection = moveInput;
        }

        IsMoving = moveInput.sqrMagnitude > 0.01f;
        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        rb.MovePosition(rb.position + moveInput * moveSpeed * Time.fixedDeltaTime);
    }

    // Заблокувати / розблокувати керування
    public void SetControlLocked(bool locked)
    {
        IsControlLocked = locked;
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
