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
    public float faithLevel = 50f;

    // ID активованих об'єктів (перемикачі, ключі, записки тощо)
    public List<string> activatedObjectIDs = new List<string>();
}
