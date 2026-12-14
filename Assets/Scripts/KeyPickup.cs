using UnityEngine;

// Ключі гравця. Зберігаються разом з грою (через SaveManager), тому не губляться
// при переході між сценами і після "Продовжити".
public static class PlayerKeys
{
    private const string Prefix = "key:";

    public static bool Has(string keyID)
    {
        return !string.IsNullOrEmpty(keyID)
            && SaveManager.Instance != null
            && SaveManager.Instance.IsObjectActivated(Prefix + keyID);
    }

    public static void Add(string keyID)
    {
        if (string.IsNullOrEmpty(keyID) || SaveManager.Instance == null) return;
        SaveManager.Instance.RegisterActivatedObject(Prefix + keyID);
    }
}

// Ключ, який можна підібрати. Двері (LockedDoor) з тим самим keyID відчиняються.
public class KeyPickup : Interactable
{
    [Tooltip("Назва ключа для дверей (наприклад, hall_key). Має збігатися з Required Key ID у дверях")]
    public string keyID = "key";
    public string pickupMessage = "Знайдено: ключ";
    public AudioClip pickupSound;

    protected override void Reset()
    {
        base.Reset();
        promptText = "Підібрати ключ";
        saveGameOnUse = true;
    }

    protected override void Interact()
    {
        PlayerKeys.Add(keyID);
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
        // Ключ уже підібрано раніше
        gameObject.SetActive(false);
    }
}
