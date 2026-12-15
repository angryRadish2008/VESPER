using UnityEngine;
using UnityEngine.Rendering.Universal;

// Мерехтіння 2D-світла (свічка, факел, лампа). Вішається на об'єкт з Light 2D.
// Яскравість плавно "гуляє" навколо початкового значення, іноді світло різко блимає.
[RequireComponent(typeof(Light2D))]
public class LightFlicker : MonoBehaviour
{
    [Tooltip("Наскільки змінюється яскравість (частка від початкової)")]
    [Range(0f, 1f)] public float intensityVariation = 0.25f;
    [Tooltip("Швидкість мерехтіння")]
    public float speed = 3f;
    [Tooltip("Також трохи змінювати радіус світла")]
    [Range(0f, 0.5f)] public float radiusVariation = 0.05f;

    [Header("Різкі провали (як у старої лампи)")]
    [Tooltip("Скільки разів на хвилину світло різко блимає. 0 — ніколи")]
    public float blinksPerMinute = 0f;
    [Range(0f, 1f)] public float blinkIntensity = 0.2f;
    public float blinkDuration = 0.08f;

    private Light2D light2D;
    private float baseIntensity;
    private float baseRadius;
    private float seed;
    private float blinkTimer;

    private void Awake()
    {
        light2D = GetComponent<Light2D>();
        baseIntensity = light2D.intensity;
        baseRadius = light2D.pointLightOuterRadius;
        // Різні свічки мерехтять не в такт
        seed = Random.Range(0f, 100f);
    }

    private void Update()
    {
        float noise = Mathf.PerlinNoise(seed, Time.time * speed) * 2f - 1f; // від -1 до 1
        float intensity = baseIntensity * (1f + noise * intensityVariation);

        if (blinksPerMinute > 0f)
        {
            if (blinkTimer > 0f)
            {
                blinkTimer -= Time.deltaTime;
                intensity = baseIntensity * blinkIntensity;
            }
            else if (Random.value < blinksPerMinute / 60f * Time.deltaTime)
            {
                blinkTimer = blinkDuration;
            }
        }

        light2D.intensity = Mathf.Max(0f, intensity);
        if (radiusVariation > 0f && baseRadius > 0f)
        {
            light2D.pointLightOuterRadius = baseRadius * (1f + noise * radiusVariation);
        }
    }
}
