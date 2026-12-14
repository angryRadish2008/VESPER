using UnityEngine;
using UnityEngine.SceneManagement;

// Шлях Каїна за документом: залежить від частки вбитих ворогів (як і кінцівки).
public enum StoryPathType
{
    Neutral,   // убито від 20 до 80 %
    Cult,      // убито менше 20 % (віра > 80): Каїн піддається культу
    Madness    // убито більше 80 % (віра < 20): Каїн усе відкидає і зненавидів культ
}

public static class StoryPath
{
    // Ті самі межі, що й у кінцівок (SlideshowEndingController: Low/High Kill Percent)
    public const float CultBelowKillPercent = 20f;
    public const float MadnessAboveKillPercent = 80f;
    // Поки Каїн ухвалив менше рішень, шлях ще не визначився (на початку гри — нейтральний)
    public const int MinDecisions = 3;

    // Шлях рахується за «рішеннями»: убитий ворог — рішення одразу,
    // а живий ворог — лише коли Каїн пішов з його рівня (пощадив).
    // Живі вороги поточної сцени ще не враховуються, інакше на початку гри
    // (0 убитих) Каїн одразу опинявся б на шляху культу.
    public static StoryPathType Current
    {
        get
        {
            SaveManager save = SaveManager.Instance;
            if (save == null) return StoryPathType.Neutral;
            CountDecisions(save, out int killed, out int decided);
            return Evaluate(killed, decided);
        }
    }

    public static void CountDecisions(SaveManager save, out int killed, out int decided)
    {
        killed = save.killedEnemies;
        string sceneName = SceneManager.GetActiveScene().name;

        int undecided = 0;
        foreach (string id in save.knownEnemyIDs)
        {
            if (id.StartsWith(sceneName) && !save.killedEnemyIDs.Contains(id)) undecided++;
        }
        decided = Mathf.Max(killed, save.totalEnemies - undecided);
    }

    public static StoryPathType Evaluate(int killed, int total)
    {
        if (total < MinDecisions) return StoryPathType.Neutral;

        float killPercent = SlideshowEndingController.KillPercent(killed, total);
        if (killPercent < CultBelowKillPercent) return StoryPathType.Cult;
        if (killPercent > MadnessAboveKillPercent) return StoryPathType.Madness;
        return StoryPathType.Neutral;
    }

    // Наскільки глибоко Каїн на своєму шляху: 0 — нейтральний, 0.5 — щойно ступив, 1 — до кінця
    public static float Depth
    {
        get
        {
            SaveManager save = SaveManager.Instance;
            if (save == null) return 0f;

            CountDecisions(save, out int killed, out int decided);
            float killPercent = SlideshowEndingController.KillPercent(killed, decided);
            switch (Evaluate(killed, decided))
            {
                case StoryPathType.Cult:
                    return 0.5f + 0.5f * Mathf.Clamp01((CultBelowKillPercent - killPercent) / CultBelowKillPercent);
                case StoryPathType.Madness:
                    return 0.5f + 0.5f * Mathf.Clamp01((killPercent - MadnessAboveKillPercent) / (100f - MadnessAboveKillPercent));
                default:
                    return 0f;
            }
        }
    }
}
