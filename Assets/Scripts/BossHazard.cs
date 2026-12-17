using UnityEngine;

// Одна атака Наставника на підлозі або в повітрі. Створюється кодом (CultLeaderBoss), окремо налаштовувати не треба.
//  • Circle — коло-попередження (блимає), потім удар у цьому колі;
//  • Projectile — темна куля, що летить по прямій і зникає об стіну.
// Шкода рахується за відстанню до гравця, тому фізика й шари не потрібні.
public class BossHazard : MonoBehaviour
{
    public enum Shape { Circle, Projectile }

    private Shape shape;
    private PlayerHealth target;
    private SpriteRenderer spriteRenderer;
    private Color warnColor;
    private Color strikeColor;
    private float radius;
    private float warnTime;
    private float strikeTime;
    private Vector2 velocity;
    private float lifeTime;
    private LayerMask wallMask;
    private Vector2 source;

    private float timer;
    private bool struck;

    // Коло: попередження warnTime секунд, потім удар триває strikeTime секунд
    public static BossHazard SpawnCircle(Vector2 position, float radius, float warnTime, float strikeTime,
                                         Sprite sprite, Material material, Color warnColor, Color strikeColor,
                                         int sortingOrder, PlayerHealth target, Vector2 source)
    {
        BossHazard h = Create("Hazard_Circle", position, sprite, material, sortingOrder, radius);
        h.shape = Shape.Circle;
        h.radius = radius;
        h.warnTime = warnTime;
        h.strikeTime = strikeTime;
        h.warnColor = warnColor;
        h.strikeColor = strikeColor;
        h.target = target;
        h.source = source;
        h.spriteRenderer.color = new Color(warnColor.r, warnColor.g, warnColor.b, 0f);
        return h;
    }

    // Куля: летить зі швидкістю velocity, зникає через lifeTime секунд або об стіну
    public static BossHazard SpawnProjectile(Vector2 position, Vector2 velocity, float radius, float lifeTime,
                                             Sprite sprite, Material material, Color color, int sortingOrder,
                                             PlayerHealth target, LayerMask wallMask)
    {
        BossHazard h = Create("Hazard_Orb", position, sprite, material, sortingOrder, radius);
        h.shape = Shape.Projectile;
        h.radius = radius;
        h.velocity = velocity;
        h.lifeTime = lifeTime;
        h.strikeColor = color;
        h.target = target;
        h.wallMask = wallMask;
        h.spriteRenderer.color = color;
        return h;
    }

    private static BossHazard Create(string name, Vector2 position, Sprite sprite, Material material,
                                     int sortingOrder, float radius)
    {
        GameObject go = new GameObject(name);
        go.transform.position = new Vector3(position.x, position.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.sharedMaterial = material;
        sr.sortingOrder = sortingOrder;
        if (sprite != null)
        {
            float size = Mathf.Max(0.01f, sprite.bounds.size.x);
            go.transform.localScale = Vector3.one * (radius * 2f / size);
        }
        BossHazard h = go.AddComponent<BossHazard>();
        h.spriteRenderer = sr;
        return h;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (shape == Shape.Circle) UpdateCircle();
        else UpdateProjectile();
    }

    private void UpdateCircle()
    {
        if (timer < warnTime)
        {
            // Попередження: коло проявляється і блимає
            float t = timer / Mathf.Max(0.01f, warnTime);
            float pulse = 0.5f + 0.5f * Mathf.Sin(timer * 18f);
            Color c = warnColor;
            c.a = warnColor.a * Mathf.Lerp(0.35f, 1f, t) * Mathf.Lerp(0.6f, 1f, pulse);
            spriteRenderer.color = c;
            return;
        }

        if (!struck)
        {
            struck = true;
            spriteRenderer.color = strikeColor;
            AudioManager.Play(GameSound.EnemyAttack);
        }

        float strikeT = (timer - warnTime) / Mathf.Max(0.01f, strikeTime);
        if (strikeT <= 1f)
        {
            if (target != null && Vector2.Distance(target.BodyCenter, transform.position) <= radius)
                target.TakeHit(source);
            return;
        }

        // Удар минув — коло згасає
        float fade = 1f - Mathf.Clamp01((strikeT - 1f) * 3f);
        Color f = strikeColor;
        f.a *= fade;
        spriteRenderer.color = f;
        if (fade <= 0f) Destroy(gameObject);
    }

    private void UpdateProjectile()
    {
        Vector2 position = (Vector2)transform.position + velocity * Time.deltaTime;
        transform.position = new Vector3(position.x, position.y, transform.position.z);
        transform.Rotate(0f, 0f, 360f * Time.deltaTime);

        if (target != null && Vector2.Distance(target.BodyCenter, position) <= radius + 0.25f)
        {
            if (target.TakeHit(position))
            {
                Destroy(gameObject);
                return;
            }
        }

        bool hitWall = wallMask.value != 0 && Physics2D.OverlapPoint(position, wallMask) != null;
        if (hitWall || timer >= lifeTime) Destroy(gameObject);
    }
}
