using UnityEngine;

// Предмет "над головою" (колони в коридорі, арки): малюється поверх персонажів і не має колізії.
// Коли гравець проходить під ним, предмет стає напівпрозорим, щоб Каїна було видно.
[RequireComponent(typeof(SpriteRenderer))]
public class OverheadFade : MonoBehaviour
{
    [Tooltip("Прозорість, коли гравець під предметом (0 — зовсім не видно, 1 — без змін)")]
    [Range(0f, 1f)] public float fadedAlpha = 0.45f;
    [Tooltip("Швидкість зміни прозорості")]
    public float fadeSpeed = 6f;
    [Tooltip("Запас навколо спрайта, у світових одиницях")]
    public float padding = 0.1f;

    private SpriteRenderer spriteRenderer;
    private Transform player;
    private Renderer playerRenderer;
    private float normalAlpha;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        normalAlpha = spriteRenderer.color.a;
    }

    private void Start()
    {
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        if (go == null) return;
        player = go.transform;
        playerRenderer = go.GetComponentInChildren<SpriteRenderer>();
    }

    private void Update()
    {
        if (player == null) return;

        Bounds area = spriteRenderer.bounds;
        area.Expand(padding * 2f);
        bool under;
        if (playerRenderer != null)
        {
            Bounds pb = playerRenderer.bounds;
            under = area.Intersects(pb);
        }
        else
        {
            Vector3 p = player.position;
            p.z = area.center.z;
            under = area.Contains(p);
        }

        float target = under ? fadedAlpha * normalAlpha : normalAlpha;
        Color c = spriteRenderer.color;
        c.a = Mathf.MoveTowards(c.a, target, fadeSpeed * Time.deltaTime);
        spriteRenderer.color = c;
    }
}
