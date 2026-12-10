using UnityEngine;

public class RoomInitializer : MonoBehaviour
{
    public Transform entrySpawnPoint;
    public GameObject backBlockerObject;
    public bool autoSaveOnStart = true;

    private void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player != null && entrySpawnPoint != null)
        {
            player.transform.position = new Vector3(entrySpawnPoint.position.x, entrySpawnPoint.position.y, player.transform.position.z);
        }

        if (backBlockerObject != null)
        {
            backBlockerObject.SetActive(true);
        }

        if (autoSaveOnStart && SaveManager.Instance != null)
        {
            SaveManager.Instance.SaveGame();
        }
    }
}
