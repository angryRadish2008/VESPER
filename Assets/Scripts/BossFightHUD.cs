using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Інтерфейс бою з Наставником: смуга його здоров'я вгорі і сердечка Каїна внизу ліворуч.
// Показується лише під час бою (BossEncounter).
public class BossFightHUD : MonoBehaviour
{
    [Tooltip("Усе, що ховається поза боєм")]
    public GameObject root;
    public TMP_Text bossNameText;
    [Tooltip("Заливка смуги здоров'я (Image з типом Filled)")]
    public Image bossHealthFill;
    [Tooltip("Сердечка Каїна, зліва направо")]
    public Image[] hearts = new Image[0];
    public Color heartFull = new Color(0.8f, 0.1f, 0.15f, 1f);
    public Color heartEmpty = new Color(0.2f, 0.2f, 0.2f, 0.6f);
    [Tooltip("Як швидко смуга здоров'я доїжджає до нового значення")]
    public float fillSpeed = 2f;

    private CultLeaderBoss boss;
    private PlayerHealth player;
    private float targetFill = 1f;

    private void Awake()
    {
        if (root != null) root.SetActive(false);
    }

    public void Show(CultLeaderBoss leader, PlayerHealth kain, string bossName)
    {
        Unsubscribe();
        boss = leader;
        player = kain;
        if (boss != null) boss.OnHealthChanged += UpdateBoss;
        if (player != null) player.OnChanged += UpdateHearts;

        if (bossNameText != null) bossNameText.text = bossName;
        if (root != null) root.SetActive(true);

        if (boss != null) UpdateBoss(boss.Health, boss.maxHealth);
        if (bossHealthFill != null) bossHealthFill.fillAmount = targetFill;
        if (player != null) UpdateHearts(player.HitsLeft, player.maxHits);
    }

    public void Hide()
    {
        Unsubscribe();
        if (root != null) root.SetActive(false);
    }

    private void Update()
    {
        if (bossHealthFill != null && !Mathf.Approximately(bossHealthFill.fillAmount, targetFill))
            bossHealthFill.fillAmount = Mathf.MoveTowards(bossHealthFill.fillAmount, targetFill, fillSpeed * Time.deltaTime);
    }

    private void UpdateBoss(int health, int max)
    {
        targetFill = max > 0 ? Mathf.Clamp01((float)health / max) : 0f;
    }

    private void UpdateHearts(int left, int max)
    {
        for (int i = 0; i < hearts.Length; i++)
        {
            if (hearts[i] == null) continue;
            hearts[i].gameObject.SetActive(i < max);
            hearts[i].color = i < left ? heartFull : heartEmpty;
        }
    }

    private void Unsubscribe()
    {
        if (boss != null) boss.OnHealthChanged -= UpdateBoss;
        if (player != null) player.OnChanged -= UpdateHearts;
        boss = null;
        player = null;
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }
}
