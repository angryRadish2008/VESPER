using UnityEngine;

public class PlayerStealthCombat : MonoBehaviour
{
    public float walkNoiseRadius = 3.5f;
    public float crouchNoiseRadius = 0.8f;
    public float currentNoiseRadius;
    public float takedownRange = 1.5f;
    public KeyCode takedownKey = KeyCode.E;
    private Rigidbody2D rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        UpdateNoiseRadius();

        if (Input.GetKeyDown(takedownKey))
        {
            TryStealthTakedown();
        }
    }

    public void UpdateNoiseRadius()
    {
        bool isMoving = rb != null && rb.linearVelocity.magnitude > 0.1f;
        bool isCrouching = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);

        if (!isMoving)
        {
            currentNoiseRadius = 0f;
        }
        else
        {
            currentNoiseRadius = isCrouching ? crouchNoiseRadius : walkNoiseRadius;
        }
    }

    private void TryStealthTakedown()
    {
        Collider2D[] hitColliders = Physics2D.OverlapCircleAll(transform.position, takedownRange);
        foreach (var hitCollider in hitColliders)
        {
            if (!hitCollider.CompareTag("Enemy")) continue;

            bool seesPlayer = hitCollider.name.Contains("Alerted");

            Vector2 enemyForward = hitCollider.transform.right;
            Vector2 toPlayer = ((Vector2)transform.position - (Vector2)hitCollider.transform.position).normalized;

            bool isBehindEnemy = Vector2.Dot(enemyForward, toPlayer) < -0.2f;

            if (seesPlayer)
            {
                Debug.Log("Enemy sees the player. Cannot perform takedown.");
                return;
            }

            if (isBehindEnemy)
            {
                Debug.Log("Performing stealth takedown on " + hitCollider.name);
                AlarmAndEndingManager endingManager = FindFirstObjectByType<AlarmAndEndingManager>();
                if (endingManager != null)
                {
                    endingManager.RegisterEnemyKill();
                }
                Destroy(hitCollider.gameObject);
                return;
            }
            else
            {
                Debug.Log("Player is not behind the enemy. Cannot perform takedown.");
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, takedownRange);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, currentNoiseRadius);
    }
}
