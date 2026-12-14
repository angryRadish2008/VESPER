using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Єдине місце в грі, яке працює з файлом збереження.
// Меню, SaveManager, екран смерті та переходи між сценами звертаються тільки сюди.
public static class SaveSystem
{
    // Одне ім'я файлу на всю гру
    public const string SaveFileName = "vesper_savefile.json";

    // Повний шлях до файлу (на Windows: C:\Users\<ім'я>\AppData\LocalLow\<компанія>\<гра>\)
    public static string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);

    // Дані, які треба застосувати ПІСЛЯ завантаження наступної сцени.
    // Заповнюється перед SceneManager.LoadScene, забирає їх SaveManager.Awake у новій сцені.
    public static GameSaveData Pending;

    // У проєкті вимкнено перезавантаження домену при вході в Play Mode
    // (Project Settings → Editor → Enter Play Mode Settings), тому статичні поля
    // не очищаються самі між запусками. Очищаємо вручну на початку кожного запуску.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Pending = null;
    }

    // Повертає true, якщо файл успішно записано.
    public static bool SaveGame(GameSaveData saveData)
    {
        if (saveData == null)
        {
            Debug.LogWarning("SaveSystem: немає даних для збереження.");
            return false;
        }

        try
        {
            string json = JsonUtility.ToJson(saveData, true);

            // Спочатку пишемо у тимчасовий файл, потім замінюємо основний.
            // Так збереження не зіпсується, якщо гра закриється посеред запису.
            string tempPath = SaveFilePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Copy(tempPath, SaveFilePath, true);
            File.Delete(tempPath);

            Debug.Log("Гру збережено: " + SaveFilePath);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("SaveSystem: не вдалося зберегти гру. " + e.Message);
            return false;
        }
    }

    // Повертає null, якщо файлу немає або він пошкоджений.
    public static GameSaveData LoadGame()
    {
        if (!File.Exists(SaveFilePath))
        {
            Debug.LogWarning("SaveSystem: файл збереження не знайдено: " + SaveFilePath);
            return null;
        }

        try
        {
            string json = File.ReadAllText(SaveFilePath);
            GameSaveData saveData = JsonUtility.FromJson<GameSaveData>(json);

            if (saveData == null || string.IsNullOrEmpty(saveData.sceneName))
            {
                Debug.LogWarning("SaveSystem: файл збереження пошкоджений.");
                return null;
            }

            // Старі збереження можуть не мати нових списків — створюємо порожні
            if (saveData.activatedObjectIDs == null) saveData.activatedObjectIDs = new List<string>();
            if (saveData.knownEnemyIDs == null) saveData.knownEnemyIDs = new List<string>();
            if (saveData.killedEnemyIDs == null) saveData.killedEnemyIDs = new List<string>();

            Debug.Log("Гру завантажено: " + SaveFilePath);
            return saveData;
        }
        catch (Exception e)
        {
            Debug.LogWarning("SaveSystem: не вдалося прочитати збереження. " + e.Message);
            return null;
        }
    }

    public static bool SaveFileExists()
    {
        return File.Exists(SaveFilePath);
    }

    public static void DeleteSave()
    {
        if (File.Exists(SaveFilePath))
        {
            File.Delete(SaveFilePath);
            Debug.Log("Збереження видалено: " + SaveFilePath);
        }
    }

    // "Продовжити": читає файл, кладе дані в Pending і завантажує збережену сцену.
    // Повертає false, якщо збереження немає, воно пошкоджене
    // або збереженої сцени немає в Build Settings.
    public static bool ContinueFromSave()
    {
        GameSaveData saveData = LoadGame();
        if (saveData == null) return false;

        if (!Application.CanStreamedLevelBeLoaded(saveData.sceneName))
        {
            Debug.LogError("SaveSystem: сцени \"" + saveData.sceneName + "\" немає в File → Build Profiles (Scene List).");
            return false;
        }

        LoadSceneWithData(saveData.sceneName, saveData);
        return true;
    }

    // Завантажити сцену і передати в неї дані.
    // data = null — сцена почнеться "з чистого аркуша".
    public static void LoadSceneWithData(string sceneName, GameSaveData data)
    {
        Pending = data;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}
