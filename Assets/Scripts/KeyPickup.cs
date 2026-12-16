using System.Collections.Generic;
using UnityEngine;

// Ключі гравця. Зберігаються разом з грою (через SaveManager), тому не губляться
// при переході між сценами і після "Продовжити".
public static class PlayerKeys
{
    private const string Prefix = "key:";
    private const string NamePrefix = "keyname:";   // "keyname:hall_key=Ключ від великої зали"
    private const string DefaultName = "Ключ";

    public static bool Has(string keyID)
    {
        return !string.IsNullOrEmpty(keyID)
            && SaveManager.Instance != null
            && SaveManager.Instance.IsObjectActivated(Prefix + keyID);
    }

    public static void Add(string keyID, string displayName = "")
    {
        if (string.IsNullOrEmpty(keyID) || SaveManager.Instance == null) return;
        SaveManager.Instance.RegisterActivatedObject(Prefix + keyID);
        if (!string.IsNullOrEmpty(displayName))
        {
            SaveManager.Instance.RegisterActivatedObject(NamePrefix + keyID + "=" + displayName);
        }
    }

    // Назви всіх знайдених ключів (для інвентаря)
    public static List<string> GetNames()
    {
        List<string> names = new List<string>();
        if (SaveManager.Instance == null) return names;

        Dictionary<string, string> nameByID = new Dictionary<string, string>();
        foreach (string entry in SaveManager.Instance.activatedIDs)
        {
            if (!entry.StartsWith(NamePrefix)) continue;
            int split = entry.IndexOf('=');
            if (split > NamePrefix.Length) nameByID[entry.Substring(NamePrefix.Length, split - NamePrefix.Length)] = entry.Substring(split + 1);
        }
        foreach (string entry in SaveManager.Instance.activatedIDs)
        {
            if (!entry.StartsWith(Prefix)) continue;
            string id = entry.Substring(Prefix.Length);
            names.Add(nameByID.TryGetValue(id, out string name) ? name : DefaultName);
        }
        names.Sort();
        return names;
    }
}

// Ключ, який можна підібрати. Двері (LockedDoor) з тим самим keyID відчиняються.
public class KeyPickup : Interactable
{
    [Tooltip("Назва ключа для дверей (наприклад, hall_key). Має збігатися з Required Key ID у дверях")]
    public string keyID = "key";
    [Tooltip("Як ключ називається в інвентарі")]
    public string displayName = "Ключ";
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
        PlayerKeys.Add(keyID, displayName);
        MarkUsed();

        if (pickupSound != null)
        {
            AudioManager.PlayClip(pickupSound); // 2D-звук з урахуванням гучності "Звуки"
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
