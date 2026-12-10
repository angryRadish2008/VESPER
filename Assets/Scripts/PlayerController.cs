using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 4.5f;

    private Rigidbody2D rb;
    private Vector2 moveInput;

    //Направление взгляда персонажа

    public Vector2 lookDirection { get; private set; } = Vector2.down;

    private Animator animator;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");

        moveInput = moveInput.normalized;

        if (moveInput != Vector2.zero)
        {
            lookDirection = moveInput;
        }

        bool isMoving = moveInput.sqrMagnitude > 0.01f;

        if (animator != null)
        {
            animator.SetBool("isMoving", isMoving);
            animator.SetFloat("moveX", lookDirection.x);
            animator.SetFloat("moveY", lookDirection.y);
        }
    }

    private void FixedUpdate()
    {
        rb.MovePosition(rb.position + moveInput * moveSpeed * Time.fixedDeltaTime);
    }
}
