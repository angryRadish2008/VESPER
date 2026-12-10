using System.IO;
using UnityEngine;

public static class SaveSystem
{
    private static string saveFilePath = Path.Combine(Application.persistentDataPath, "vesper_savefile.json");

    public static void SaveGame(GameSaveData saveData)
    {
        string json = JsonUtility.ToJson(saveData);
        File.WriteAllText(saveFilePath, json);
        Debug.Log("Game saved to: " + saveFilePath);
    }

    public static GameSaveData LoadGame()
    {
        if (File.Exists(saveFilePath))
        {
            string json = File.ReadAllText(saveFilePath);
            GameSaveData saveData = JsonUtility.FromJson<GameSaveData>(json);
            Debug.Log("Game loaded from: " + saveFilePath);
            return saveData;
        }
        else
        {
            Debug.LogWarning("No save file found at: " + saveFilePath);
            return null;
        }
    }

    public static bool SaveFileExists()
    {
        return File.Exists(saveFilePath);
    }

    public static void DeleteSave()
    {
        if (File.Exists(saveFilePath))
        {
            File.Delete(saveFilePath);
            Debug.Log("Save file deleted: " + saveFilePath);
        }
        else
        {
            Debug.LogWarning("No save file to delete at: " + saveFilePath);
        }
    }
}
