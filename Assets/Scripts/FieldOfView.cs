using UnityEngine;

public class FieldOfView : MonoBehaviour
{
    public EnemyAi enemyAi;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            PlayerStealthState stealthState = other.GetComponent<PlayerStealthState>();
            if (stealthState != null && stealthState.isHidden)
            {
                if (enemyAi != null)
                {
                    enemyAi.LosePlayer();
                }
                return;
            }
            if (enemyAi != null)
            {
                enemyAi.SeePlayer(other.transform);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (enemyAi != null)
            {
                enemyAi.LosePlayer();
            }
        }
    }
}

