using System;
using System.Collections;
using UnityEngine;

// Здоров'я Каїна в бою з Наставником (акт III).
// Поза боєм вимкнене: звичайні культисти, як і раніше, вбивають з одного удару (EnemyAi → PlayerDeath).
// У бою Каїн витримує maxHits влучань; після кожного — коротка невразливість (персонаж блимає).
public class PlayerHealth : MonoBehaviour
{
    [Tooltip("Скільки влучань Каїн витримує в бою з Наставником")]
    public int maxHits = 5;
    [Tooltip("Скільки секунд після влучання атаки не шкодять")]
    public float invulnerableTime = 1f;
    [Tooltip("Як часто персонаж блимає під час невразливості (разів за секунду)")]
    public float blinkRate = 12f;
    [Tooltip("Колір спалаху при влучанні")]
    public Color hurtColor = new Color(1f, 0.35f, 0.35f, 1f);

    public bool IsActive { get; private set; }
    public int HitsLeft { get; private set; }

    // (залишилось, максимум) — для сердечок на екрані
    public event Action<int, int> OnChanged;

    private PlayerDeath death;
    private PlayerController controller;
    private SpriteRenderer spriteRenderer;
    private Collider2D bodyCollider;
    private float invulnerableTimer;
    private Color normalColor = Color.white;

    // Точка, у яку цілять атаки (центр тіла)
    public Vector2 BodyCenter => bodyCollider != null ? (Vector2)bodyCollider.bounds.center : (Vector2)transform.position;

    public bool IsDead => death != null && death.IsDead;

    private void Awake()
    {
        death = GetComponent<PlayerDeath>();
        controller = GetComponent<PlayerController>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        bodyCollider = GetComponent<Collider2D>();
        if (spriteRenderer != null) normalColor = spriteRenderer.color;
        HitsLeft = maxHits;
    }

    public void BeginFight()
    {
        IsActive = true;
        HitsLeft = maxHits;
        invulnerableTimer = 0f;
        OnChanged?.Invoke(HitsLeft, maxHits);
    }

    public void EndFight()
    {
        IsActive = false;
        invulnerableTimer = 0f;
        RestoreColor();
    }

    // Чи може атака влучити зараз
    public bool CanBeHit => IsActive && !IsDead && invulnerableTimer <= 0f && (controller == null || !controller.IsDashing);

    // Атака Наставника влучила. Повертає true, якщо влучання зараховано
    public bool TakeHit(Vector2 fromPosition)
    {
        if (!CanBeHit) return false;

        HitsLeft = Mathf.Max(0, HitsLeft - 1);
        OnChanged?.Invoke(HitsLeft, maxHits);
        AudioManager.Play(GameSound.EnemyAttack);

        if (HitsLeft <= 0)
        {
            IsActive = false;
            RestoreColor();
            if (death != null) death.Die(fromPosition);
            return true;
        }

        invulnerableTimer = invulnerableTime;
        StopAllCoroutines();
        StartCoroutine(BlinkRoutine());
        return true;
    }

    private void Update()
    {
        if (invulnerableTimer > 0f) invulnerableTimer -= Time.deltaTime;
    }

    private IEnumerator BlinkRoutine()
    {
        if (spriteRenderer == null) yield break;

        spriteRenderer.color = hurtColor;
        yield return new WaitForSeconds(0.12f);

        while (invulnerableTimer > 0f && IsActive)
        {
            bool visible = Mathf.Repeat(Time.time * blinkRate, 1f) > 0.5f;
            Color c = normalColor;
            c.a = visible ? normalColor.a : normalColor.a * 0.3f;
            spriteRenderer.color = c;
            yield return null;
        }
        RestoreColor();
    }

    private void RestoreColor()
    {
        if (spriteRenderer != null) spriteRenderer.color = normalColor;
    }
}
