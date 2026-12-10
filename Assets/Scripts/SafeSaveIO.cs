using System;
using System.IO;
using UnityEngine;

public class VesperSaveData
{
    public string sceneName;
    public Vector3 checkpointPos;
    public int killedEnemies;
    public int totalEnemies;
}

public static class SafeSaceIO
{
    public static string GetPath() => Path.Combine(Application.persistentDataPath, "vesper_save.json");

    public static void SaveGame(VesperSaveData saveData)
    {
        string json = JsonUtility.ToJson(saveData, true);
        File.WriteAllText(GetPath(), json);
        Debug.Log("Game saved successfully.");
    }

    public static VesperSaveData LoadGame()
    {
        if (!File.Exists(GetPath()))
        {
            Debug.Log("No save file found.");
            return new VesperSaveData { sceneName = "Church_Level1" };
        }

        try
        {
            string json = File.ReadAllText(GetPath());
            if (string.IsNullOrEmpty(json))
                throw new Exception("Save file is empty.");

            VesperSaveData saveData = JsonUtility.FromJson<VesperSaveData>(json);
            if (saveData == null || string.IsNullOrEmpty(saveData.sceneName))
                throw new Exception("Failed to deserialize save data.");
            Debug.Log("Game loaded successfully.");
            return saveData;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Failed to load save file: {e.Message}");
            return new VesperSaveData { sceneName = "Church_Level1" };
        }
    }
}