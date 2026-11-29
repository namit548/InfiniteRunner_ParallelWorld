using UnityEngine;

public static class LevelProgression
{
    public const int LevelCount = 10;
    public const string SaveKey = "TapMove.HighestUnlockedLevel";

    public static int HighestUnlockedLevel =>
        Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 1), 1, LevelCount);

    public static bool IsUnlocked(int levelNumber)
    {
        return levelNumber >= 1 && levelNumber <= HighestUnlockedLevel;
    }

    public static void CompleteLevel(int levelNumber)
    {
        if (!IsUnlocked(levelNumber))
            return;

        int nextLevel = Mathf.Min(levelNumber + 1, LevelCount);
        if (nextLevel <= HighestUnlockedLevel)
            return;

        PlayerPrefs.SetInt(SaveKey, nextLevel);
        PlayerPrefs.Save();
    }

    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }
}
