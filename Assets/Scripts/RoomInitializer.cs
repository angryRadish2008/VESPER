using UnityEngine;

// Початок кімнати/сцени: ставить гравця в точку входу, вмикає блокувальник
// шляху назад і робить автозбереження.
// Якщо сцену відкрито зі збереження ("Продовжити" / відродження) — гравця не переносить
// і файл не перезаписує: він уже стоїть там, де зберігся.
public class RoomInitializer : MonoBehaviour
{
    public Transform entrySpawnPoint;
    public GameObject backBlockerObject;
    public bool autoSaveOnStart = true;

    private void Start()
    {
        // SaveManager застосовує збереження в Awake, а Awake завжди виконується раніше за Start
        bool restoredFromSave = SaveManager.Instance != null && SaveManager.Instance.RestoredFromSave;

        if (!restoredFromSave)
        {
            MovePlayerToEntry();
        }

        if (backBlockerObject != null)
        {
            backBlockerObject.SetActive(true);
        }

        if (autoSaveOnStart && !restoredFromSave && SaveManager.Instance != null)
        {
            SaveManager.Instance.SaveGame();
        }
    }

    private void MovePlayerToEntry()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null || entrySpawnPoint == null) return;

        Vector2 entryPosition = entrySpawnPoint.position;
        player.transform.position = new Vector3(entryPosition.x, entryPosition.y, player.transform.position.z);

        Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();
        if (playerRb != null)
        {
            playerRb.position = entryPosition;
        }
    }
}
