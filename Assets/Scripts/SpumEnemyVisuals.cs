using UnityEngine;

// Анімація ворога: поворот ліворуч/праворуч, ходьба, удар, смерть.
// Назви параметрів за замовчуванням — як у контролері SPUM (SPUMController).
// Для іншого Animator (наприклад, на спрайтах зомбі) достатньо змінити назви параметрів в Inspector.
public class SpumEnemyVisuals : MonoBehaviour
{
    [SerializeField] private Animator spumAnimator;
    [Tooltip("Об'єкт, який віддзеркалюється по X. Якщо порожньо — об'єкт аніматора")]
    [SerializeField] private Transform visualRoot;
    [Tooltip("Ворог, якого показуємо. Якщо порожньо — шукається серед батьків аніматора")]
    [SerializeField] private EnemyAi enemy;

    [Header("Напрямок")]
    [Tooltip("SPUM-персонажі за замовчуванням дивляться ВЛІВО. Зніміть галочку, якщо ваш спрайт дивиться вправо")]
    [SerializeField] private bool spriteFacesLeft = true;

    [Header("Параметри Animator")]
    [SerializeField] private string moveBoolParameterName = "1_Move";
    [SerializeField] private string attackTriggerName = "2_Attack";
    [SerializeField] private string deathTriggerName = "4_Death";
    [Tooltip("Bool, який тримає ворога в стані смерті (у SPUM — isDeath). Можна лишити порожнім")]
    [SerializeField] private string deathBoolName = "isDeath";
    [Tooltip("Тригер реакції на удар (у SPUM — 3_Damaged)")]
    [SerializeField] private string hurtTriggerName = "3_Damaged";
    [Tooltip("Bool оглушення / \"на колінах\" (у SPUM — 5_Debuff)")]
    [SerializeField] private string stunBoolName = "5_Debuff";

    private Vector3 lastPos;
    private float baseScaleX = 1f;

    private void Awake()
    {
        // Аніматор не вказано (наприклад, компонент на префабі ворога) — шукаємо його всередині ворога
        if (spumAnimator == null)
        {
            EnemyAi owner = enemy != null ? enemy : GetComponentInParent<EnemyAi>();
            if (owner != null) spumAnimator = owner.GetComponentInChildren<Animator>(true);
        }

        if (visualRoot == null && spumAnimator != null)
        {
            visualRoot = spumAnimator.transform;
        }
        if (visualRoot != null)
        {
            baseScaleX = Mathf.Abs(visualRoot.localScale.x);
            if (baseScaleX < 0.0001f)
            {
                baseScaleX = 1f;
            }
        }

        if (enemy == null && spumAnimator != null)
        {
            enemy = spumAnimator.GetComponentInParent<EnemyAi>();
        }
        if (enemy == null)
        {
            enemy = GetComponentInParent<EnemyAi>();
        }
        if (enemy == null)
        {
            Debug.LogWarning("SpumEnemyVisuals: не знайдено EnemyAi. Вкажіть поле Enemy в Inspector.", this);
        }

        // Рух рахуємо за позицією ворога (раніше бралася позиція цього об'єкта, а він не рухається)
        lastPos = enemy != null ? enemy.transform.position : transform.position;
    }

    private void OnEnable()
    {
        if (enemy != null)
        {
            enemy.OnAttack += PlayAttack;
            enemy.OnDeath += PlayDeath;
            enemy.OnHurt += PlayHurt;
            enemy.OnStunChanged += SetStunned;
        }
    }

    private void OnDisable()
    {
        if (enemy != null)
        {
            enemy.OnAttack -= PlayAttack;
            enemy.OnDeath -= PlayDeath;
            enemy.OnHurt -= PlayHurt;
            enemy.OnStunChanged -= SetStunned;
        }
    }

    private void LateUpdate()
    {
        if (enemy == null || spumAnimator == null || !spumAnimator.isActiveAndEnabled) return;

        Vector3 currentPos = enemy.transform.position;
        Vector3 delta = currentPos - lastPos;
        lastPos = currentPos;

        if (enemy.IsDead)
        {
            AnimatorParams.SetBool(spumAnimator, moveBoolParameterName, false);
            return;
        }

        UpdateFacing(enemy.FacingDirection);

        bool isMoving = delta.sqrMagnitude > 0.000001f;
        AnimatorParams.SetBool(spumAnimator, moveBoolParameterName, isMoving);
    }

    private void UpdateFacing(Vector2 facing)
    {
        // Коли ворог дивиться майже вгору чи вниз — лишаємо попередній поворот
        if (visualRoot == null || Mathf.Abs(facing.x) < 0.1f) return;

        bool lookRight = facing.x > 0f;
        // Якщо спрайт за замовчуванням дивиться вліво, то щоб дивитися вправо, його треба віддзеркалити
        float sign = (lookRight == spriteFacesLeft) ? -1f : 1f;

        Vector3 scale = visualRoot.localScale;
        scale.x = sign * baseScaleX;
        visualRoot.localScale = scale;
    }

    private void PlayAttack()
    {
        if (enemy != null) UpdateFacing(enemy.FacingDirection);
        AnimatorParams.SetTrigger(spumAnimator, attackTriggerName);
    }

    private void PlayHurt()
    {
        AnimatorParams.SetTrigger(spumAnimator, hurtTriggerName);
    }

    private void SetStunned(bool stunned)
    {
        AnimatorParams.SetBool(spumAnimator, stunBoolName, stunned);
    }

    private void PlayDeath()
    {
        AnimatorParams.SetBool(spumAnimator, stunBoolName, false);
        AnimatorParams.SetBool(spumAnimator, moveBoolParameterName, false);
        AnimatorParams.SetBool(spumAnimator, deathBoolName, true);
        AnimatorParams.SetTrigger(spumAnimator, deathTriggerName);
    }
}
