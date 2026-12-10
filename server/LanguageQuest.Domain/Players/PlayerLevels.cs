namespace LanguageQuest.Domain.Players;

/// <summary>
/// Player level from total EXP. Level 2 needs 100 EXP and each further level needs 50 EXP more than the
/// previous one: L2 = 100, L3 = 250, L4 = 450, L5 = 700, ... (see <see cref="ExpRequiredFor"/>).
/// </summary>
public static class PlayerLevels
{
    public const int MaxLevel = 50;
    public const int FirstStepExp = 100;
    public const int StepIncrease = 50;

    /// <summary>Total EXP needed to reach <paramref name="level"/> (level 1 = 0).</summary>
    public static long ExpRequiredFor(int level)
    {
        if (level <= 1)
        {
            return 0;
        }

        level = Math.Min(level, MaxLevel);
        long total = 0;
        for (int from = 1; from < level; from++)
        {
            total += FirstStepExp + (long)StepIncrease * (from - 1);
        }

        return total;
    }

    /// <summary>Level reached with <paramref name="totalExp"/> EXP (1..<see cref="MaxLevel"/>).</summary>
    public static int LevelFor(long totalExp)
    {
        int level = 1;
        while (level < MaxLevel && totalExp >= ExpRequiredFor(level + 1))
        {
            level++;
        }

        return level;
    }
}
