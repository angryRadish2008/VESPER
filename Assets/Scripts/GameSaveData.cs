using System.Collections.Generic;
using UnityEngine;

public class GameSaveData
{
    public string sceneName;
    public float playerX;
    public float playerY;

    public int killCount;
    public int totalEnemiesCount;
    public float faithLevel;

    public List<string> activatedObjectIDs = new List<string>();
}
