using UnityEngine;

public class SpumEnemyVisuals : MonoBehaviour
{
    [SerializeField] private Animator spumAnimator;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private string moveBoolParameterName = "1_Move";

    private Vector3 lastPos;
    private float baseScaleX;

    private void Awake()
    {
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
        lastPos = transform.position;
    }

    private void LateUpdate()
    {
        Vector3 delta = transform.position - lastPos;
        lastPos = transform.position;
        if (visualRoot != null && Mathf.Abs(delta.x) > 0.0001f)
        {
            Vector3 scale = visualRoot.localScale;
            scale.x = delta.x < 0f ? -baseScaleX : baseScaleX;
            visualRoot.localScale = scale;
        }

        if (spumAnimator != null && !string.IsNullOrEmpty(moveBoolParameterName))
        {
            bool isMoving = delta.sqrMagnitude > 0.000001f;
            spumAnimator.SetBool(moveBoolParameterName, isMoving);
        }
    }

    private void PlayAttack(string attackTriggerOrState = "2_Attack")
    {
        if (spumAnimator == null) return;
        spumAnimator.SetTrigger(attackTriggerOrState);
    }
}
