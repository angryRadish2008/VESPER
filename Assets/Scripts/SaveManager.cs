using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Зберігає прогрес у поточній ігровій сцені (вбивства, віра, активовані об'єкти)
// і застосовує збереження після завантаження сцени.
// Має бути в КОЖНІЙ ігровій сцені (у головному меню не потрібен).
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance;

    [Tooltip("Гравець. Якщо порожньо — буде знайдений за тегом Player.")]
    public Transform playerTransform;
    public HashSet<string> activatedIDs = new HashSet<string>();

    // Лічильники вбивств. Рахуються автоматично з ID ворогів (див. RegisterEnemy / RegisterKill),
    // у Inspector вони лише для перегляду.
    public int killedEnemies = 0;
    public int totalEnemies = 0;
    [Tooltip("Віра = 100 − відсоток убитих ворогів. Рахується автоматично")]
    public float faithLevel = 100f;
    public bool cultLeaderKilled = false;

    public HashSet<string> knownEnemyIDs = new HashSet<string>();
    public HashSet<string> killedEnemyIDs = new HashSet<string>();

    // Відсоток убитих ворогів від усіх зустрінутих (0–100)
    public float KillPercent => totalEnemies > 0 ? 100f * killedEnemies / totalEnemies : 0f;

    [Header("Швидке збереження (зручно для перевірки)")]
    public bool enableQuickSave = true;
    public KeyCode quickSaveKey = KeyCode.F5;

    // true — сцену відкрито із збереження, і гравця вже поставлено на збережену позицію.
    // RoomInitializer перевіряє цей прапорець, щоб не переносити гравця в точку входу
    // і не перезаписувати збереження.
    public bool RestoredFromSave { get; private set; }

    // Подія "ворога вбито" (true — це глава культу). Її слухає StoryDirector (думки Каїна)
    public static event System.Action<bool> OnEnemyKilled;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnEnemyKilled = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        FindPlayerIfNeeded();
        ApplyPendingData();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        // На паузі / після смерті (timeScale = 0) швидке збереження не працює
        if (enableQuickSave && Time.timeScale > 0f && Input.GetKeyDown(quickSaveKey))
        {
            SaveGame();
        }
    }

    // Знімок поточного стану гри. Використовується для збереження у файл
    // і для передачі прогресу в наступну сцену (RoomTransitionTrigger).
    public GameSaveData CreateSnapshot()
    {
        FindPlayerIfNeeded();

        GameSaveData saveData = new GameSaveData
        {
            sceneName = SceneManager.GetActiveScene().name,
            hasPlayerPosition = playerTransform != null,
            playerX = playerTransform != null ? playerTransform.position.x : 0f,
            playerY = playerTransform != null ? playerTransform.position.y : 0f,
            killCount = killedEnemies,
            totalEnemiesCount = totalEnemies,
            faithLevel = faithLevel,
            activatedObjectIDs = new List<string>(activatedIDs),
            knownEnemyIDs = new List<string>(knownEnemyIDs),
            killedEnemyIDs = new List<string>(killedEnemyIDs),
            cultLeaderKilled = cultLeaderKilled,
            flashlightCharge = GetFlashlightCharge()
        };
        return saveData;
    }

    // Ворог повідомляє, що він є у сцені (викликає EnemyAi.Start).
    public void RegisterEnemy(string enemyID)
    {
        if (string.IsNullOrEmpty(enemyID)) return;

        knownEnemyIDs.Add(enemyID);
        totalEnemies = knownEnemyIDs.Count;
        UpdateFaith();
    }

    // Ворога вбито (викликає EnemyAi у момент удару гравця).
    public void RegisterKill(string enemyID, bool isCultLeader)
    {
        if (string.IsNullOrEmpty(enemyID)) return;

        RegisterEnemy(enemyID);
        killedEnemyIDs.Add(enemyID);
        killedEnemies = killedEnemyIDs.Count;
        UpdateFaith();

        if (isCultLeader)
        {
            cultLeaderKilled = true;
        }

        OnEnemyKilled?.Invoke(isCultLeader);

        Debug.Log("Вбито ворога " + enemyID + ". Усього вбито: " + killedEnemies + " з " + totalEnemies + " (" + KillPercent.ToString("0") + "%).");
    }

    // Віра (FaithLevel) залежить тільки від частки вбитих: 100 − відсоток убитих
    private void UpdateFaith()
    {
        faithLevel = SlideshowEndingController.FaithLevel(killedEnemies, totalEnemies);
    }

    public bool IsEnemyKilled(string enemyID)
    {
        return !string.IsNullOrEmpty(enemyID) && killedEnemyIDs.Contains(enemyID);
    }

    // Для кнопок і подій в Inspector (UnityEvent не показує методи, що повертають значення)
    public void SaveGame()
    {
        TrySaveGame();
    }

    // Те саме, але повертає true/false — потрібно меню паузи, щоб показати "Гру збережено"
    public bool TrySaveGame()
    {
        if (playerTransform == null)
        {
            Debug.LogWarning("SaveManager: гравця не знайдено, позицію не буде збережено.");
        }
        return SaveSystem.SaveGame(CreateSnapshot());
    }

    // Перезавантажити останнє збереження (сцена завантажиться заново).
    public void LoadGame()
    {
        if (!SaveSystem.ContinueFromSave())
        {
            Debug.LogWarning("SaveManager: немає збереження для завантаження.");
        }
    }

    public void RegisterActivatedObject(string objectID)
    {
        if (!string.IsNullOrEmpty(objectID))
        {
            activatedIDs.Add(objectID);
        }
    }

    public bool IsObjectActivated(string objectID)
    {
        return activatedIDs.Contains(objectID);
    }

    // Заряд ліхтаря гравця (-1, якщо ліхтаря немає)
    private float GetFlashlightCharge()
    {
        if (playerTransform == null) return -1f;
        PlayerFlashlight flashlight = playerTransform.GetComponent<PlayerFlashlight>();
        return flashlight != null ? flashlight.Charge : -1f;
    }

    private void FindPlayerIfNeeded()
    {
        if (playerTransform != null) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerTransform = player.transform;
        }
    }

    // Забираємо дані, які SaveSystem підготував перед завантаженням цієї сцени.
    private void ApplyPendingData()
    {
        GameSaveData saveData = SaveSystem.Pending;
        if (saveData == null) return;

        // Дані використовуються один раз
        SaveSystem.Pending = null;

        if (saveData.sceneName != gameObject.scene.name)
        {
            Debug.LogWarning("SaveManager: дані призначені для сцени \"" + saveData.sceneName + "\", а це \"" + gameObject.scene.name + "\". Пропускаю.");
            return;
        }

        cultLeaderKilled = saveData.cultLeaderKilled;
        activatedIDs = new HashSet<string>(saveData.activatedObjectIDs ?? new List<string>());
        knownEnemyIDs = new HashSet<string>(saveData.knownEnemyIDs ?? new List<string>());
        killedEnemyIDs = new HashSet<string>(saveData.killedEnemyIDs ?? new List<string>());
        killedEnemies = killedEnemyIDs.Count;
        totalEnemies = knownEnemyIDs.Count;
        UpdateFaith();

        if (saveData.flashlightCharge >= 0f && playerTransform != null)
        {
            PlayerFlashlight flashlight = playerTransform.GetComponent<PlayerFlashlight>();
            if (flashlight != null) flashlight.Charge = saveData.flashlightCharge;
        }

        if (saveData.hasPlayerPosition && playerTransform != null)
        {
            Vector2 savedPosition = new Vector2(saveData.playerX, saveData.playerY);
            playerTransform.position = new Vector3(savedPosition.x, savedPosition.y, playerTransform.position.z);

            Rigidbody2D playerRb = playerTransform.GetComponent<Rigidbody2D>();
            if (playerRb != null)
            {
                playerRb.position = savedPosition;
            }

            RestoredFromSave = true;
        }

        Debug.Log("SaveManager: прогрес застосовано (вбито " + killedEnemies + " з " + totalEnemies + ").");
    }
}
