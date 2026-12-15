using UnityEditor;
using UnityEngine;

// Вікна-повідомлення для меню Vesper.
// Якщо Unity запущено без вікна (batch mode, -executeMethod), вікно не показується:
// текст пишеться в лог, а відповідь — "так" (OK).
public static class VesperDialogs
{
    public static bool Show(string title, string message, string ok)
    {
        if (Application.isBatchMode)
        {
            Debug.Log(title + ": " + message);
            return true;
        }
        return EditorUtility.DisplayDialog(title, message, ok);
    }

    public static bool Show(string title, string message, string ok, string cancel)
    {
        if (Application.isBatchMode)
        {
            Debug.Log(title + ": " + message);
            return true;
        }
        return EditorUtility.DisplayDialog(title, message, ok, cancel);
    }
}
