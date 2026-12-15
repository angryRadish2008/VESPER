using UnityEngine;

// Звуки кроків гравця: звичайна хода і тихіші кроки при підкраданні (Ctrl / C).
// Вішається на гравця поруч із PlayerController.
public class Footsteps : MonoBehaviour
{
    public AudioClip[] walkClips;
    [Tooltip("Кроки при підкраданні. Порожньо — ті самі, що й звичайні, але тихіше")]
    public AudioClip[] crouchClips;

    [Tooltip("Секунд між кроками під час ходьби")]
    public float walkInterval = 0.4f;
    public float crouchInterval = 0.65f;
    [Range(0f, 1f)] public float walkVolume = 0.6f;
    [Range(0f, 1f)] public float crouchVolume = 0.25f;
    [Tooltip("Випадкова зміна висоти звуку, щоб кроки не звучали однаково")]
    [Range(0f, 0.3f)] public float pitchVariation = 0.1f;

    private PlayerController controller;
    private PlayerStealthCombat combat;
    private AudioSource source;
    private float timer;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        combat = GetComponent<PlayerStealthCombat>();

        // Окреме джерело звуку для кроків (щоб змінювати висоту, не чіпаючи інші звуки)
        GameObject child = new GameObject("Footsteps Audio");
        child.transform.SetParent(transform, false);
        source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
    }

    private void Update()
    {
        if (controller == null || !controller.IsMoving || controller.IsControlLocked)
        {
            // Перший крок — одразу, щойно гравець рушив
            timer = 0f;
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        bool crouching = combat != null && combat.IsCrouching;
        timer = crouching ? crouchInterval : walkInterval;
        PlayStep(crouching);
    }

    private void PlayStep(bool crouching)
    {
        AudioClip[] clips = crouching && crouchClips != null && crouchClips.Length > 0 ? crouchClips : walkClips;
        if (clips == null || clips.Length == 0) return;

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        float volume = crouching ? crouchVolume : walkVolume;
        source.PlayOneShot(clip, volume * GameSettings.SfxVolume);
    }
}
