using UnityEngine;
using System.Collections;

public class EnemyAi : MonoBehaviour
{
    public enum AIState
    {
        Patrolling,
        Suspicious,
        Alert
    }
    public AIState currentState = AIState.Patrolling;

    public Transform[] waypoints;
    public float patrolSpeed = 2f;
    public float chaseSpeed = 3f;
    private int currentWaypointIndex = 0;
    public float killDistance = 0.8f;
    public LayerMask obstacleMask;
    public GameObject GameOverPanel;
    public PlayerController playerController;
    public float detectionTimer = 0f;
    public float requiredDetectionTime = 1.0f;
    public GameObject exclamationMark;
    private Transform playerTransform;

    private Rigidbody2D rb;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        if (exclamationMark != null)
        {
            exclamationMark.SetActive(false);
        }
    }

    void Update()
    {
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
        }
    }

    void Patrol()
    {
        if (waypoints.Length == 0)
            return;
        Transform targetWaypoint = waypoints[currentWaypointIndex];
        
        transform.position = Vector2.MoveTowards(transform.position, targetWaypoint.position, patrolSpeed * Time.deltaTime);

        if (Vector2.Distance(transform.position, targetWaypoint.position) < 0.1f)
        {
            currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
        }
    }

    public void SeePlayer(Transform player)
    {
        playerTransform = player;
        if (currentState == AIState.Patrolling)
        {
            currentState = AIState.Suspicious;
            detectionTimer = 0f;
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
        detectionTimer += Time.deltaTime;
        if (exclamationMark != null && !exclamationMark.activeSelf)
        {
            exclamationMark.SetActive(true);
        }
        if (detectionTimer >= requiredDetectionTime)
        {
            currentState = AIState.Alert;
            Debug.Log("Enemy alert!");
        }
    }

    void ChasePlayer()
    {
        if (playerTransform == null)
        {
            ResetToPatrol();
            return;
        }

        float distanceToPlayer = Vector2.Distance(transform.position, playerTransform.position);

        if (distanceToPlayer > 5.0f || !CanSeePlayer())
        {
            Debug.Log("Player lost by enemy!");
            ResetToPatrol();
            return;
        }

        transform.position = Vector2.MoveTowards(
            transform.position,
            playerTransform.position,
            chaseSpeed * Time.deltaTime
        );

        if (distanceToPlayer <= killDistance)
        {
            Debug.Log("Enemy reached the player!");
            KillPlayer();
        }
    }

    bool CanSeePlayer()
    {
        Vector2 origin = transform.position;
        Vector2 direction = (playerTransform.position - transform.position).normalized;
        Vector2 startPos = origin + direction * 0.4f;
        float distance = Vector2.Distance(startPos, playerTransform.position);

        RaycastHit2D hit = Physics2D.Raycast(startPos, direction, distance, obstacleMask);
        return hit.collider == null;
    }

    void KillPlayer()
    {
        if (GameOverPanel != null)
        {
            GameOverPanel.SetActive(true);
        }
        if (playerController != null)
        {
            playerController.enabled = false;
        }
        else if (playerTransform != null)
        {
            PlayerController pc = playerTransform.GetComponent<PlayerController>();
            if (pc != null) pc.enabled = false;
        }
        Time.timeScale = 0f;
    }

    public void ResetToPatrol()
    {
        currentState = AIState.Patrolling;
        detectionTimer = 0f;
        playerTransform = null;
        if (exclamationMark != null)
        {
            exclamationMark.SetActive(false);
        }
    }

    public bool TryStealthKill()
    {
        if (currentState == AIState.Alert)
        {
            Debug.Log("Stealth kill failed! Enemy is alert.");
            return false;
        }
        else
        {
            Debug.Log("Stealth kill successful!");
            Destroy(gameObject);
            return true;
        }
    }
}
