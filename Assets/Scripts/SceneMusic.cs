using UnityEngine;

// Музика і фоновий звук цієї сцени (кладеться в кожну сцену).
// Під час завантаження сцени просить AudioManager плавно змінити музику і фон.
// Порожнє поле — тиша (музика / фон стихають).
public class SceneMusic : MonoBehaviour
{
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.7f;

    [Tooltip("Фоновий звук: дощ, вітер, хор молитви...")]
    public AudioClip ambient;
    [Range(0f, 1f)] public float ambientVolume = 0.6f;

    private void Start()
    {
        if (AudioManager.Instance == null)
        {
            Debug.LogWarning("SceneMusic: у сцені немає AudioManager — музика не гратиме. "
                + "Додайте його: Vesper → Audio → Add Audio Manager to scene.");
            return;
        }
        AudioManager.PlayMusic(music, musicVolume);
        AudioManager.PlayAmbient(ambient, ambientVolume);
    }
}
