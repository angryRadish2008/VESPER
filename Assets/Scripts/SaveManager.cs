using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance;
    public Transform playerTransform;
    public HashSet<string> activatedIDs = new HashSet<string>();

    public int killedEnemies = 0;
    public int totalEnemies = 0;
    public float faithLevel = 50f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void SaveGame()
    {
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerTransform = player.transform;
            }
            else
            {
                Debug.LogError("Player not found in the scene.");
                return;
            }
        }

        GameSaveData saveData = new GameSaveData
        {
            sceneName = SceneManager.GetActiveScene().name,
            playerX = playerTransform != null ? playerTransform.position.x : 0f,
            playerY = playerTransform != null ? playerTransform.position.y : 0f,
            killCount = killedEnemies,
            totalEnemiesCount = totalEnemies,
            faithLevel = faithLevel,
            activatedObjectIDs = new List<string>(activatedIDs)
        };
        SaveSystem.SaveGame(saveData);
    }

    public void LoadGame()
    {
        GameSaveData saveData = SaveSystem.LoadGame();
        if (saveData == null)
        {
            Debug.LogWarning("No save data found.");
            return;
        }

        killedEnemies = saveData.killCount;
        totalEnemies = saveData.totalEnemiesCount;
        faithLevel = saveData.faithLevel;
        activatedIDs = new HashSet<string>(saveData.activatedObjectIDs);

        if (playerTransform != null)
        {
            playerTransform.position = new Vector3(saveData.playerX, saveData.playerY, playerTransform.position.z);
        }
        
        Debug.Log("Game loaded successfully.");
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
}
