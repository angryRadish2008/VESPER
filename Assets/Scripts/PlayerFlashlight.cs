using UnityEngine;
using UnityEngine.Rendering.Universal;

// Ліхтар гравця: 2D-світло, що повертається туди, куди дивиться гравець.
// Вішається на гравця. У поле Flashlight перетягнути дочірній Spot Light 2D
// (його конус має бути спрямований угору — так Unity створює його за замовчуванням).
public class PlayerFlashlight : MonoBehaviour
{
    public Light2D flashlight;
    [Tooltip("Клавіша, щоб увімкнути / вимкнути ліхтар")]
    public KeyCode toggleKey = KeyCode.F;
    public bool startOn = true;
    [Tooltip("Як швидко ліхтар повертається за поглядом (градусів за секунду)")]
    public float turnSpeed = 720f;
    public AudioClip toggleSound;

    private PlayerController controller;
    private PlayerStealthState stealth;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        stealth = GetComponent<PlayerStealthState>();
        if (flashlight != null) flashlight.enabled = startOn;
        if (flashlight != null && flashlight.transform == transform)
        {
            Debug.LogWarning("PlayerFlashlight: Light 2D має бути на дочірньому об'єкті гравця, а не на самому гравці.");
        }
    }

    private void Update()
    {
        if (flashlight == null) return;

        if (!GameplayInput.Blocked && Input.GetKeyDown(toggleKey))
        {
            flashlight.enabled = !flashlight.enabled;
            AudioManager.PlayClip(toggleSound);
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

        if (controller == null) return;
        Vector2 look = controller.lookDirection;
        if (look.sqrMagnitude < 0.01f) return;

        // Світло Unity "дивиться" вгору (вісь Y), тому віднімаємо 90°
        float targetAngle = Mathf.Atan2(look.y, look.x) * Mathf.Rad2Deg - 90f;
        float angle = Mathf.MoveTowardsAngle(lightTransform.eulerAngles.z, targetAngle, turnSpeed * Time.deltaTime);
        lightTransform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
}
