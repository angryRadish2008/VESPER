using UnityEngine;

// Чи можна зараз реагувати на ігрові клавіші (рух, E, Esc для паузи).
// Не можна, якщо: пауза, відкрита записка, екран темніє при переході,
// або в цьому ж кадрі закрили записку (щоб та сама клавіша E/Esc не спрацювала двічі).
public static class GameplayInput
{
    private static int closedFrame = -1;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        closedFrame = -1;
    }

    public static bool Blocked =>
        PauseMenu.IsPaused
        || NoteUI.IsOpen
        || ScreenFader.IsFading
        || Time.frameCount == closedFrame;

    // Викликається, коли закрилось вікно (записка), — до кінця кадру клавіші ігноруються
    public static void MarkClosedThisFrame()
    {
        closedFrame = Time.frameCount;
    }
}
