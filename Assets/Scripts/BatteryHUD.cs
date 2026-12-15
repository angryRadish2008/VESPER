using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Заряд ліхтаря в куті екрана: "Ліхтар: 75%" і (необов'язково) смужка.
// Створює Vesper → UI → 3. Setup level scene.
public class BatteryHUD : MonoBehaviour
{
    [Tooltip("Ліхтар гравця. Порожньо — знайдеться на об'єкті з тегом Player")]
    public PlayerFlashlight flashlight;
    public TMP_Text chargeText;
    [Tooltip("{0} — заряд у відсотках")]
    public string textFormat = "Ліхтар: {0}%";
    [Tooltip("Image з Image Type = Filled (необов'язково)")]
    public Image fillImage;
    public Color normalColor = new Color(0.85f, 0.8f, 0.65f, 1f);
    public Color lowColor = new Color(0.9f, 0.25f, 0.2f, 1f);

    private int shownPercent = -1;
    private float nextSearchTime;

    private void Update()
    {
        if (flashlight == null)
        {
            // Шукаємо ліхтар не частіше разу на секунду; поки його немає — текст схований
            if (Time.unscaledTime < nextSearchTime) return;
            nextSearchTime = Time.unscaledTime + 1f;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) flashlight = player.GetComponent<PlayerFlashlight>();

            bool found = flashlight != null && flashlight.useBattery;
            if (chargeText != null) chargeText.enabled = found;
            if (fillImage != null) fillImage.enabled = found;
            if (flashlight == null) return;
        }

        int percent = Mathf.CeilToInt(flashlight.ChargePercent);
        if (percent == shownPercent) return;
        shownPercent = percent;

        Color color = percent <= flashlight.lowChargeLevel ? lowColor : normalColor;
        if (chargeText != null)
        {
            chargeText.text = string.Format(textFormat, percent);
            chargeText.color = color;
        }
        if (fillImage != null)
        {
            fillImage.fillAmount = percent / 100f;
            fillImage.color = color;
        }
    }
}
