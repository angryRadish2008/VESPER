using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Наставник у бою (акт III). Вмикає його BossEncounter після розмови.
//
// Як іде бій:
//  1. Наставник робить серію атак, від яких треба ухилятися (Shift / Пробіл — ривок):
//       • кола під ногами — спершу блимає червоне коло, потім удар;
//       • залп куль на всі боки — стати між кулями;
//       • ривок — він спалахує і кидається на Каїна по прямій.
//  2. Між серіями він іде до Каїна — тоді його можна бити (E).
//  3. Після кількох ударів поспіль він відштовхує хвилею і зникає в інше місце зали.
//  Чим менше в нього здоров'я, тим щільніші атаки. Каїну вистачає PlayerHealth.maxHits влучань.
[RequireComponent(typeof(EnemyAi))]
public class CultLeaderBoss : MonoBehaviour
{
    private enum Pattern { Circles, Orbs, Lunge, Combo }

    // Наставник, з яким іде бій зараз (його б'є PlayerStealthCombat)
    public static CultLeaderBoss Active { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active = null;
    }

    [Header("Здоров'я")]
    [Tooltip("Скільки ударів Каїна треба, щоб Наставник упав")]
    public int maxHealth = 15;
    [Tooltip("Після скількох ударів поспіль він відштовхує Каїна хвилею і зникає")]
    public int hitsBeforeBlink = 3;
    [Tooltip("З якої відстані Каїн дістає його ударом")]
    public float hitRange = 1.5f;

    [Header("Рух")]
    public float walkSpeed = 1.7f;
    [Tooltip("Скільки секунд між серіями він іде до Каїна (і його можна бити)")]
    public float openWindow = 2.8f;
    [Tooltip("На якій відстані від Каїна він з'являється після зникнення")]
    public float blinkMinDistance = 4f;
    public float blinkFadeTime = 0.25f;

    [Header("Атака: кола під ногами")]
    public int circleCount = 4;
    public float circleRadius = 1.1f;
    public float circleWarnTime = 0.9f;
    public float circleInterval = 0.45f;

    [Header("Атака: залп куль")]
    public int orbCount = 12;
    public float orbSpeed = 3.6f;
    public float orbRadius = 0.28f;
    public int orbWaves = 2;
    public float orbWaveInterval = 0.65f;
    public float orbLifeTime = 6f;

    [Header("Атака: ривок")]
    public int lungeCount = 2;
    public float lungeWarnTime = 0.65f;
    public float lungeSpeed = 11f;
    public float lungeDistance = 6.5f;
    public float lungeHitRadius = 0.8f;

    [Header("Хвиля-відштовхування")]
    public float pushRadius = 2.4f;
    public float pushWarnTime = 0.55f;

    [Header("Ефекти")]
    public Sprite circleSprite;
    public Sprite orbSprite;
    [Tooltip("Матеріал без освітлення (Sprite-Unlit-Default), щоб атаки світилися в темряві")]
    public Material effectMaterial;
    public Color warnColor = new Color(0.85f, 0.08f, 0.12f, 0.55f);
    public Color strikeColor = new Color(1f, 0.35f, 0.25f, 0.9f);
    public Color orbColor = new Color(0.55f, 0.85f, 1f, 1f);
    public Color markerColor = new Color(1f, 0.85f, 0.4f, 0.45f);
    public Color hitFlashColor = new Color(1f, 0.25f, 0.25f, 1f);
    public int floorEffectOrder = -60;
    public int airEffectOrder = 50;
    [Tooltip("Шари стін: кулі зникають об них")]
    public LayerMask wallMask;

    public int Health { get; private set; }
    public bool IsFighting { get; private set; }
    public bool IsDefeated { get; private set; }

    // (здоров'я, максимум) — для смуги на екрані
    public event Action<int, int> OnHealthChanged;
    public event Action OnDefeated;

    private EnemyAi enemy;
    private PlayerHealth player;
    private Rect arena;
    private float difficulty = 1f;
    private int hitsInRow;
    private bool blinkRequested;
    private bool hidden;
    private readonly List<GameObject> hazards = new List<GameObject>();

    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private float flash;
    private float visibility = 1f;
    private bool tintActive;

    private void Awake()
    {
        enemy = GetComponent<EnemyAi>();
        Health = maxHealth;
    }

    // Почати бій. difficultyScale: 1 — звичайно, менше — легше (наприклад, на шляху культу)
    public void BeginFight(PlayerHealth target, Rect arenaRect, float difficultyScale)
    {
        player = target;
        arena = arenaRect;
        difficulty = Mathf.Clamp(difficultyScale, 0.4f, 2f);
        Health = maxHealth;
        IsDefeated = false;
        IsFighting = true;
        hitsInRow = 0;
        blinkRequested = false;
        hidden = false;
        Active = this;

        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
        tintActive = true;

        enemy.SetStunned(false);
        OnHealthChanged?.Invoke(Health, maxHealth);
        StartCoroutine(FightLoop());
    }

    // Зупинити бій (наприклад, Каїн загинув)
    public void StopFight()
    {
        IsFighting = false;
        if (Active == this) Active = null;
        StopAllCoroutines();
        ClearHazards();
        visibility = 1f;
        flash = 0f;
        RestoreColors();
    }

    public bool CanBeHitFrom(Vector2 attacker, float extraRange = 0f)
    {
        return IsFighting && !IsDefeated && !hidden
            && Vector2.Distance(attacker, transform.position) <= hitRange + extraRange;
    }

    public void TakeHit(Vector2 from)
    {
        if (!IsFighting || IsDefeated || hidden) return;

        Health = Mathf.Max(0, Health - 1);
        hitsInRow++;
        flash = 1f;
        enemy.PlayHurtAnimation();
        OnHealthChanged?.Invoke(Health, maxHealth);

        if (Health <= 0)
        {
            Defeat();
            return;
        }
        if (hitsInRow >= hitsBeforeBlink) blinkRequested = true;
    }

    private void Defeat()
    {
        IsDefeated = true;
        StopFight();
        enemy.FaceTowards(player != null ? player.BodyCenter : (Vector2)transform.position + Vector2.down);
        enemy.SetStunned(true);   // стоїть на колінах
        AudioManager.Play(GameSound.EnemyDeath);
        OnDefeated?.Invoke();
    }

    // ───────────── Хід бою ─────────────

    private IEnumerator FightLoop()
    {
        yield return new WaitForSeconds(0.8f);
        int step = 0;

        while (IsFighting)
        {
            yield return RunPattern(NextPattern(step++));
            if (!IsFighting) yield break;

            yield return OpenWindow();
            if (!IsFighting) yield break;

            if (blinkRequested || hitsInRow > 0)
                yield return PushAndBlink();
        }
    }

    private Pattern NextPattern(int step)
    {
        float part = maxHealth > 0 ? (float)Health / maxHealth : 1f;
        Pattern[] list;
        if (part > 0.66f) list = new[] { Pattern.Circles, Pattern.Orbs };
        else if (part > 0.33f) list = new[] { Pattern.Circles, Pattern.Lunge, Pattern.Orbs };
        else list = new[] { Pattern.Combo, Pattern.Lunge, Pattern.Orbs };
        return list[step % list.Length];
    }

    // Чим менше здоров'я, тим щільніші атаки (1 → 1.35)
    private float Rage => 1f + 0.35f * (1f - (maxHealth > 0 ? (float)Health / maxHealth : 1f));

    private int Scaled(int count) => Mathf.Max(1, Mathf.RoundToInt(count * difficulty * Rage));
    private float Faster(float time) => time / Mathf.Sqrt(difficulty * Rage);

    private IEnumerator RunPattern(Pattern pattern)
    {
        switch (pattern)
        {
            case Pattern.Circles: yield return Circles(); break;
            case Pattern.Orbs: yield return Orbs(orbWaves); break;
            case Pattern.Lunge: yield return Lunges(); break;
            case Pattern.Combo:
                // Кулі й кола одночасно
                Coroutine orbs = StartCoroutine(Orbs(orbWaves + 1));
                yield return Circles();
                yield return orbs;
                break;
        }
        yield return new WaitForSeconds(0.3f);
    }

    private IEnumerator Circles()
    {
        int count = Scaled(circleCount);
        for (int i = 0; i < count && IsFighting; i++)
        {
            if (player == null) yield break;
            Vector2 target = player.BodyCenter;
            if (i > 0) target += UnityEngine.Random.insideUnitCircle * 0.6f;
            enemy.FaceTowards(target);
            enemy.PlayAttackAnimation();
            Track(BossHazard.SpawnCircle(target, circleRadius, Faster(circleWarnTime), 0.15f, circleSprite,
                effectMaterial, warnColor, strikeColor, floorEffectOrder, player, transform.position));
            yield return new WaitForSeconds(Faster(circleInterval));
        }
        yield return new WaitForSeconds(Faster(circleWarnTime));
    }

    private IEnumerator Orbs(int waves)
    {
        int count = Scaled(orbCount);
        float speed = orbSpeed * Mathf.Sqrt(difficulty);
        for (int w = 0; w < waves && IsFighting; w++)
        {
            enemy.PlayAttackAnimation();
            AudioManager.Play(GameSound.EnemyAttack);
            float offset = UnityEngine.Random.Range(0f, 360f / count);
            Vector2 origin = transform.position;
            for (int i = 0; i < count; i++)
            {
                float angle = (offset + 360f * i / count) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Track(BossHazard.SpawnProjectile(origin + dir * 0.5f, dir * speed, orbRadius, orbLifeTime, orbSprite,
                    effectMaterial, orbColor, airEffectOrder, player, wallMask));
            }
            yield return new WaitForSeconds(Faster(orbWaveInterval));
        }
        yield return new WaitForSeconds(0.4f);
    }

    private IEnumerator Lunges()
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(lungeCount * Rage));
        for (int i = 0; i < count && IsFighting; i++)
        {
            if (player == null) yield break;

            // Попередження: спалахує, на підлозі — доріжка, куди він кинеться
            float warn = Faster(lungeWarnTime);
            float time = 0f;
            Vector2 direction = Vector2.down;
            bool marked = false;
            while (time < warn)
            {
                direction = (player.BodyCenter - (Vector2)transform.position);
                if (direction.sqrMagnitude < 0.01f) direction = Vector2.down;
                direction.Normalize();
                enemy.FaceTowards(player.BodyCenter);
                flash = 0.5f + 0.5f * Mathf.Sin(time * 25f);
                if (!marked && time > warn * 0.35f)
                {
                    marked = true;
                    for (int m = 1; m <= 5; m++)
                    {
                        Vector2 p = ClampToArena((Vector2)transform.position + direction * (lungeDistance * m / 5f));
                        Track(BossHazard.SpawnCircle(p, 0.35f, warn - time, 0.1f, circleSprite, effectMaterial,
                            markerColor, markerColor, floorEffectOrder, null, transform.position));
                    }
                }
                time += Time.deltaTime;
                yield return null;
            }

            enemy.PlayAttackAnimation();
            AudioManager.Play(GameSound.EnemyAttack);
            float travelled = 0f;
            while (travelled < lungeDistance && IsFighting)
            {
                float step = lungeSpeed * Time.deltaTime;
                Vector2 next = ClampToArena((Vector2)transform.position + direction * step);
                if ((next - (Vector2)transform.position).sqrMagnitude < step * step * 0.25f) break; // упорся в край зали
                transform.position = new Vector3(next.x, next.y, transform.position.z);
                travelled += step;
                if (player != null && Vector2.Distance(player.BodyCenter, next) <= lungeHitRadius)
                    player.TakeHit(next);
                yield return null;
            }
            yield return new WaitForSeconds(Faster(0.45f));
        }
    }

    // Між серіями: іде до Каїна, його можна бити
    private IEnumerator OpenWindow()
    {
        hitsInRow = 0;
        blinkRequested = false;
        float time = 0f;
        float duration = openWindow / Mathf.Sqrt(difficulty);
        while (time < duration && IsFighting && !blinkRequested)
        {
            if (player != null)
            {
                Vector2 target = player.BodyCenter;
                enemy.FaceTowards(target);
                if (Vector2.Distance(transform.position, target) > 0.9f)
                {
                    Vector2 next = ClampToArena(Vector2.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime));
                    transform.position = new Vector3(next.x, next.y, transform.position.z);
                }
            }
            time += Time.deltaTime;
            yield return null;
        }
    }

    // Хвиля навколо себе (відійди!) і зникнення в інше місце зали
    private IEnumerator PushAndBlink()
    {
        enemy.PlayAttackAnimation();
        Track(BossHazard.SpawnCircle(transform.position, pushRadius, pushWarnTime, 0.15f, circleSprite,
            effectMaterial, warnColor, strikeColor, floorEffectOrder, player, transform.position));
        yield return new WaitForSeconds(pushWarnTime + 0.2f);

        hidden = true;
        yield return FadeVisibility(0f);
        Vector2 destination = PickBlinkPoint();
        transform.position = new Vector3(destination.x, destination.y, transform.position.z);
        if (player != null) enemy.FaceTowards(player.BodyCenter);
        yield return FadeVisibility(1f);
        hidden = false;
        hitsInRow = 0;
        blinkRequested = false;
    }

    private IEnumerator FadeVisibility(float target)
    {
        float start = visibility;
        float time = 0f;
        while (time < blinkFadeTime)
        {
            time += Time.deltaTime;
            visibility = Mathf.Lerp(start, target, time / blinkFadeTime);
            yield return null;
        }
        visibility = target;
    }

    private Vector2 PickBlinkPoint()
    {
        Vector2 playerPos = player != null ? player.BodyCenter : arena.center;
        Vector2 best = arena.center;
        float bestDistance = -1f;
        for (int i = 0; i < 12; i++)
        {
            Vector2 p = new Vector2(UnityEngine.Random.Range(arena.xMin + 1f, arena.xMax - 1f),
                                    UnityEngine.Random.Range(arena.yMin + 1f, arena.yMax - 1f));
            if (wallMask.value != 0 && Physics2D.OverlapCircle(p, 0.5f, wallMask) != null) continue;
            float d = Vector2.Distance(p, playerPos);
            if (d >= blinkMinDistance) return p;
            if (d > bestDistance) { bestDistance = d; best = p; }
        }
        return best;
    }

    private Vector2 ClampToArena(Vector2 p)
    {
        if (arena.width <= 0f || arena.height <= 0f) return p;
        return new Vector2(Mathf.Clamp(p.x, arena.xMin, arena.xMax), Mathf.Clamp(p.y, arena.yMin, arena.yMax));
    }

    // ───────────── Ефекти ─────────────

    private void Track(BossHazard hazard)
    {
        if (hazard == null) return;
        hazards.RemoveAll(h => h == null);
        hazards.Add(hazard.gameObject);
    }

    private void ClearHazards()
    {
        foreach (GameObject h in hazards)
            if (h != null) Destroy(h);
        hazards.Clear();
    }

    private void LateUpdate()
    {
        if (!tintActive || renderers == null) return;
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 5f);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = Color.Lerp(baseColors[i], hitFlashColor, flash * 0.7f);
            c.a = baseColors[i].a * visibility;
            renderers[i].color = c;
        }
    }

    private void RestoreColors()
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].color = baseColors[i];
        tintActive = false;
    }

    private void OnDisable()
    {
        if (Active == this) Active = null;
        ClearHazards();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, hitRange);
        if (arena.width > 0f)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(arena.center, arena.size);
        }
    }
}
