using UnityEngine;
using UnityEngine.Rendering.Universal;

// Ліхтар гравця: 2D-світло, що повертається туди, куди дивиться гравець.
// Вішається на гравця. У поле Flashlight перетягнути дочірній Spot Light 2D
// (його конус має бути спрямований угору — так Unity створює його за замовчуванням).
//
// Батарейка — обмежений ресурс: поки ліхтар світить, заряд падає.
// Новий заряд дають батарейки (BatteryPickup). Заряд зберігається разом із грою.
public class PlayerFlashlight : MonoBehaviour
{
    public Light2D flashlight;
    [Tooltip("Клавіша, щоб увімкнути / вимкнути ліхтар")]
    public KeyCode toggleKey = KeyCode.F;
    public bool startOn = true;
    [Tooltip("Як швидко ліхтар повертається за поглядом (градусів за секунду)")]
    public float turnSpeed = 720f;
    public AudioClip toggleSound;

    [Header("Батарейка")]
    [Tooltip("Вимкніть, щоб ліхтар світив вічно")]
    public bool useBattery = true;
    public float maxCharge = 100f;
    [Tooltip("Скільки заряду витрачається за секунду світла (100 / 1 = 100 секунд світла)")]
    public float drainPerSecond = 1f;
    [Tooltip("Нижче цього заряду ліхтар починає блимати")]
    public float lowChargeLevel = 20f;
    [TextArea] public string lowChargeMessage = "Ліхтар блимає... Батарейка сідає.";
    [TextArea] public string emptyMessage = "Батарейка сіла. Треба знайти нову.";

    private PlayerController controller;
    private PlayerStealthState stealth;
    private float charge = -1f;          // -1 — ще не задано (SaveManager може задати заряд раніше за Awake)
    private float baseIntensity = 1f;
    private bool lowWarningShown;

    public float Charge
    {
        get => charge < 0f ? maxCharge : charge;
        set => charge = Mathf.Clamp(value, 0f, maxCharge);
    }

    // Заряд у відсотках (0–100), для HUD
    public float ChargePercent => maxCharge > 0f ? 100f * Charge / maxCharge : 0f;
    public bool IsOn => flashlight != null && flashlight.enabled;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        stealth = GetComponent<PlayerStealthState>();
        if (charge < 0f) charge = maxCharge;

        if (flashlight != null)
        {
            baseIntensity = flashlight.intensity;
            flashlight.enabled = startOn && (!useBattery || charge > 0f);
            if (flashlight.transform == transform)
            {
                Debug.LogWarning("PlayerFlashlight: Light 2D має бути на дочірньому об'єкті гравця, а не на самому гравці.");
            }
        }
    }

    // Батарейка (BatteryPickup) додає заряд
    public void AddCharge(float amount)
    {
        Charge = Charge + amount;
        if (ChargePercent > lowChargeLevel) lowWarningShown = false;
    }

    private void Update()
    {
        if (flashlight == null) return;

        if (!GameplayInput.Blocked && Input.GetKeyDown(toggleKey))
        {
            Toggle();
        }

        // Світло має бути на окремому дочірньому об'єкті, інакше повертався б сам гравець
        Transform lightTransform = flashlight.transform;
        if (lightTransform == transform) return;

        // Схований гравець не світить
        bool hidden = stealth != null && stealth.isHidden;
        if (lightTransform.gameObject.activeSelf == hidden)
        {
            lightTransform.gameObject.SetActive(!hidden);
        }

        UpdateBattery(hidden);

        if (controller == null) return;
        Vector2 look = controller.lookDirection;
        if (look.sqrMagnitude < 0.01f) return;

        // Світло Unity "дивиться" вгору (вісь Y), тому віднімаємо 90°
        float targetAngle = Mathf.Atan2(look.y, look.x) * Mathf.Rad2Deg - 90f;
        float angle = Mathf.MoveTowardsAngle(lightTransform.eulerAngles.z, targetAngle, turnSpeed * Time.deltaTime);
        lightTransform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Toggle()
    {
        if (!flashlight.enabled && useBattery && Charge <= 0f)
        {
            InteractionPromptUI.ShowMessage(emptyMessage);
            return;
        }

        flashlight.enabled = !flashlight.enabled;
        AudioManager.PlayClip(toggleSound);
    }

    private void UpdateBattery(bool hidden)
    {
        if (!useBattery)
        {
            flashlight.intensity = baseIntensity;
            return;
        }

        // Батарейка сідає, тільки коли ліхтар справді світить
        if (flashlight.enabled && !hidden && Time.timeScale > 0f)
        {
            Charge = Charge - drainPerSecond * Time.deltaTime;

            if (Charge <= 0f)
            {
                flashlight.enabled = false;
                InteractionPromptUI.ShowMessage(emptyMessage);
                return;
            }

            if (!lowWarningShown && ChargePercent <= lowChargeLevel)
            {
                lowWarningShown = true;
                InteractionPromptUI.ShowMessage(lowChargeMessage);
            }
        }

        // Мало заряду — ліхтар блимає: що менше заряду, то частіше
        float factor = 1f;
        if (ChargePercent <= lowChargeLevel && lowChargeLevel > 0f)
        {
            float depletion = 1f - ChargePercent / lowChargeLevel;     // 0 → 1
            float threshold = Mathf.Lerp(0.15f, 0.45f, depletion);
            float noise = Mathf.PerlinNoise(Time.time * 7f, 0.37f);
            if (noise < threshold)
            {
                factor = Mathf.Lerp(0.1f, 1f, noise / threshold);
            }
        }
        flashlight.intensity = baseIntensity * factor;
    }
}
