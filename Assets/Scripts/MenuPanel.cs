using UnityEngine;
using UnityEngine.Events;

// Панель меню (налаштування, керування...), яку закривають кнопкою "Назад" або клавішею Esc.
// Той, хто відкрив панель (головне меню чи пауза), підписується на onClosed,
// щоб знову показати свої кнопки.
public class MenuPanel : MonoBehaviour
{
    public UnityEvent onClosed = new UnityEvent();

    public bool IsOpen => gameObject.activeSelf;

    public void Open()
    {
        gameObject.SetActive(true);
    }

    // Кнопка "Назад"
    public void Close()
    {
        gameObject.SetActive(false);
        onClosed.Invoke();
    }
}
