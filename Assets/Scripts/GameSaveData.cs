using System;
using System.Collections.Generic;

// Дані одного збереження. SaveSystem записує їх у JSON-файл.
// [Serializable] потрібен, щоб JsonUtility міг записати та прочитати цей клас.
[Serializable]
public class GameSaveData
{
    // Сцена, в якій зроблено збереження
    public string sceneName;

    // Чи збережена позиція гравця.
    // false — гравець з'явиться в точці входу кімнати (RoomInitializer.entrySpawnPoint),
    // так буває при переході між сценами.
    public bool hasPlayerPosition;
    public float playerX;
    public float playerY;

    // Прогрес проходження
    public int killCount;
    public int totalEnemiesCount;
    public float faithLevel = 100f; // 100 − відсоток убитих (для довідки, рахується з ID ворогів)

    // ID усіх ворогів, яких гравець уже зустрів (це "всього ворогів" для відсотка вбивств)
    public List<string> knownEnemyIDs = new List<string>();
    // ID убитих ворогів: після завантаження вони не з'являться знову
    public List<string> killedEnemyIDs = new List<string>();
    // Чи вбито главу культу (потрібно для вибору кінцівки)
    public bool cultLeaderKilled;

    // ID активованих об'єктів (перемикачі, ключі, записки тощо)
    public List<string> activatedObjectIDs = new List<string>();

    // Заряд батарейки ліхтаря (0–100). -1 — ще не зберігався (ліхтар почне з повним зарядом)
    public float flashlightCharge = -1f;

    // Кінцівку вже обрано у фіналі (розмова з Наставником): номер EndingType.
    // -1 — кінцівку рахує SlideshowEndingController за відсотком убивств.
    public int forcedEnding = -1;
}
