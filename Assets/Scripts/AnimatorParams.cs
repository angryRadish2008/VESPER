using UnityEngine;

// Безпечна робота з параметрами Animator: якщо параметра з такою назвою немає
// (наприклад, аніматор ще не налаштований), нічого не відбувається і Console не засмічується.
public static class AnimatorParams
{
    public static bool Has(Animator animator, string name, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrEmpty(name)) return false;
        if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type == type && parameter.name == name) return true;
        }
        return false;
    }

    public static void SetTrigger(Animator animator, string name)
    {
        if (Has(animator, name, AnimatorControllerParameterType.Trigger))
        {
            animator.SetTrigger(name);
        }
    }

    public static void SetBool(Animator animator, string name, bool value)
    {
        if (Has(animator, name, AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(name, value);
        }
    }
}
