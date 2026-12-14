using UnityEngine;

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
    // Поки Каїн зустрів менше ворогів, шлях ще не визначився (на початку гри — нейтральний)
    public const int MinEnemiesMet = 3;

    public static StoryPathType Current
    {
        get
        {
            SaveManager save = SaveManager.Instance;
            return save != null ? Evaluate(save.killedEnemies, save.totalEnemies) : StoryPathType.Neutral;
        }
    }

    public static StoryPathType Evaluate(int killed, int total)
    {
        if (total < MinEnemiesMet) return StoryPathType.Neutral;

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

            float killPercent = save.KillPercent;
            switch (Evaluate(save.killedEnemies, save.totalEnemies))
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
