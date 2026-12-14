using UnityEngine;

// Батарейка для ліхтаря — обмежений ресурс. Підібрати можна один раз (зберігається).
public class BatteryPickup : Interactable
{
    [Tooltip("Скільки заряду додає (ліхтар має 100)")]
    public float chargeAmount = 50f;
    public string pickupMessage = "Знайдено: батарейка для ліхтаря";
    [Tooltip("Повідомлення, якщо ліхтар і так повний (батарейка лишається лежати)")]
    public string fullMessage = "Ліхтар і так заряджений.";
    public AudioClip pickupSound;

    protected override void Reset()
    {
        base.Reset();
        promptText = "Підібрати батарейку";
    }

    protected override void Interact()
    {
        PlayerFlashlight flashlight = FindPlayerFlashlight();
        if (flashlight == null)
        {
            Debug.LogWarning("BatteryPickup: у гравця немає компонента PlayerFlashlight.", this);
            return;
        }

        if (flashlight.ChargePercent >= 99f)
        {
            InteractionPromptUI.ShowMessage(fullMessage);
            return;
        }

        flashlight.AddCharge(chargeAmount);
        MarkUsed();

        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, GameSettings.SfxVolume);
        }
        InteractionPromptUI.ShowMessage(pickupMessage);
        gameObject.SetActive(false);
    }

    protected override void RestoreState()
    {
        // Батарейку вже підібрали раніше
        gameObject.SetActive(false);
    }

    private PlayerFlashlight FindPlayerFlashlight()
    {
        if (player != null)
        {
            PlayerFlashlight onPlayer = player.GetComponentInParent<PlayerFlashlight>();
            if (onPlayer != null) return onPlayer;
        }
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        return playerObject != null ? playerObject.GetComponent<PlayerFlashlight>() : null;
    }
}
