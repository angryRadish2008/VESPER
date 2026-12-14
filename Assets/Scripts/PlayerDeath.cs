using System.Collections;
using UnityEngine;

// Смерть гравця: анімація смерті → пауза → панель Game Over → зупинка часу.
// Вішається на об'єкт Player. Викликає EnemyAi, коли удар влучив.
public class PlayerDeath : MonoBehaviour
{
    [Tooltip("Панель Game Over. Якщо порожньо — береться панель, вказана у ворога (EnemyAi → Game Over Panel)")]
    [SerializeField] private GameObject gameOverPanel;

    [Tooltip("Назва тригера смерті в Animator гравця")]
    [SerializeField] private string dieTrigger = "Die";

    [Tooltip("Скільки секунд від початку смерті до появи Game Over (анімація ≈0.6 с + пауза)")]
    [SerializeField] private float delayBeforeGameOver = 1.4f;

    [Tooltip("Зупиняти гру (Time.timeScale = 0), коли з'являється Game Over")]
    [SerializeField] private bool pauseOnGameOver = true;

    public bool IsDead { get; private set; }

    private PlayerController controller;
    private Animator animator;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        animator = GetComponent<Animator>();
    }

    public void Die(Vector2 killerPosition, GameObject fallbackGameOverPanel = null)
    {
        if (IsDead) return;
        IsDead = true;

        if (controller != null)
        {
            controller.SetControlLocked(true);

            // Анімації смерті є тільки для боків — повертаємо гравця ліворуч або праворуч, до ворога
            float side = killerPosition.x < transform.position.x ? -1f : 1f;
            controller.FaceDirection(new Vector2(side, 0f));
        }

        AnimatorParams.SetTrigger(animator, dieTrigger);
        AudioManager.Play(GameSound.PlayerDeath);

        GameObject panel = gameOverPanel != null ? gameOverPanel : fallbackGameOverPanel;
        StartCoroutine(GameOverRoutine(panel));
    }

    private IEnumerator GameOverRoutine(GameObject panel)
    {
        // Час іде як звичайно, тому анімації смерті гравця й удару ворога встигають програтися
        yield return new WaitForSeconds(delayBeforeGameOver);

        if (panel != null)
        {
            panel.SetActive(true);
        }
        else
        {
            Debug.LogWarning("PlayerDeath: не вказана панель Game Over.");
        }

        // Час зупиняється тільки ПІСЛЯ анімацій
        if (pauseOnGameOver)
        {
            Time.timeScale = 0f;
        }
    }
}
