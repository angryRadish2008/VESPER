using UnityEngine;

public class PlayerStealthState : MonoBehaviour
{
    public bool isHidden = false;

    // Кадр, у якому гравець сховався або вийшов зі схованки.
    // У цьому ж кадрі клавіша E вже не спрацює як удар (PlayerStealthCombat).
    public int LastToggleFrame { get; private set; } = -1;

    private SpriteRenderer spriteRenderer;
    private Collider2D playerCollider;
    private Rigidbody2D playerRigidbody;
    private MonoBehaviour movementScript;

    void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        playerCollider = GetComponent<Collider2D>();
        playerRigidbody = GetComponent<Rigidbody2D>();
        movementScript = GetComponent<PlayerController>();
    }

    public void EnterHidingSpot(Vector3 hidePosition)
    {
        isHidden = true;
        LastToggleFrame = Time.frameCount;
        transform.position = hidePosition;

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
        }
        if (playerCollider != null)
        {
            playerCollider.enabled = false;
        }
        if (playerRigidbody != null)
        {
            playerRigidbody.linearVelocity = Vector2.zero;
        }
        if (movementScript != null)
        {
            movementScript.enabled = false;
        }

        Debug.Log("Player is now hidden.");
    }

    public void ExitHidingSpot(Vector3 exitPosition)
    {
        isHidden = false;
        LastToggleFrame = Time.frameCount;
        transform.position = exitPosition;

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
        }
        if (playerCollider != null)
        {
            playerCollider.enabled = true;
        }
        if (movementScript != null)
        {
            movementScript.enabled = true;
        }
        Debug.Log("Player has exited hiding spot.");
    }
}
