using System;

/// <summary>
/// A campaign stage's three stars, each its own goal: win; win within the stage's time; and the stage's challenge,
/// either deploying no more than a set number of troops or keeping the war wagon unscathed. A star is kept once earned, so a player
/// can take the goals on different runs. Shown before the battle, tracked during it and ticked off on the result board.
/// </summary>
public static class StageGoals
{
    public const int Win = 1, Swift = 2, Challenge = 4, All = Win | Swift | Challenge;

    public enum ChallengeKind { Deployments, WagonUnscathed }

    public readonly record struct Goals(int Stage, int SwiftSeconds, ChallengeKind Kind, int DeployLimit);

    /// <summary>What one battle did toward the goals.</summary>
    public readonly record struct Run(bool Won, float Seconds, int Deployed, bool WagonHit);

    /// <summary>
    /// Written by scripts/analysis/goal_fit.py from CombatReviewSmoke --goal-fit: the scripted player, trained to the
    /// caps its first clears allow (the campaign fit's "cap" player), plays each stage at its campaign strength. The
    /// time is 90% of its faster win, rounded down to 5 seconds; the challenge keeps the wagon unscathed on the stages
    /// built to rush it (the raider and siege recipes), and otherwise allows 75% of the fewest troops it deployed in a
    /// win. Every goal asks for better play than a trained scripted player's, so the stars and their gold reward skill
    /// rather than coming with training.
    /// </summary>
    private static readonly int[] SwiftTable =
    {
        95, 75, 100, 165, 170, 120, 165, 150, 180, 155,
        165, 195, 245, 175, 135, 185, 175, 215, 175, 200,
        190, 170, 190, 200, 170, 255, 335, 235, 180, 140,
        215, 175, 190, 205, 135, 270, 200, 195, 255, 170,
        165, 145, 195, 195, 165, 180, 205, 195, 205, 135,
        215, 225, 230, 200, 255, 190, 225, 350, 375, 210,
        175, 185, 220, 220, 140, 265, 340, 265, 205, 155,
        170, 195, 280, 185, 130, 165, 340, 290, 320, 115,
        130, 250, 185, 220, 150, 180, 315, 200, 225, 115,
        220, 215, 230, 250, 150, 220, 270, 205, 210, 170,
    };

    /// <summary>The challenge per stage: 0 keeps the wagon unscathed, n > 0 allows n deployments.</summary>
    private static readonly int[] ChallengeTable =
    {
        16, 16, 19, 0, 33, 26, 30, 27, 22, 21,
        0, 24, 29, 21, 17, 20, 0, 21, 18, 20,
        19, 0, 19, 20, 18, 27, 31, 22, 0, 12,
        0, 18, 15, 0, 13, 25, 15, 18, 19, 15,
        18, 0, 19, 19, 17, 21, 21, 0, 21, 13,
        21, 21, 0, 19, 24, 18, 0, 36, 37, 20,
        18, 19, 23, 22, 0, 30, 0, 28, 21, 16,
        23, 23, 32, 23, 0, 19, 33, 32, 0, 12,
        15, 28, 0, 27, 18, 21, 34, 0, 24, 13,
        24, 23, 0, 28, 15, 0, 28, 21, 21, 18,
    };

    public static Goals For(int stage)
    {
        var i = Math.Clamp(stage, 1, SwiftTable.Length) - 1;
        var challenge = ChallengeTable[i];
        return new Goals(stage, SwiftTable[i], challenge <= 0 ? ChallengeKind.WagonUnscathed : ChallengeKind.Deployments, Math.Max(0, challenge));
    }

    /// <summary>The goals one battle met. Time and challenge count only on a win.</summary>
    public static int Evaluate(Goals goals, Run run)
    {
        if (!run.Won) return 0;
        var met = Win;
        if (run.Seconds <= goals.SwiftSeconds) met |= Swift;
        if (ChallengeMet(goals, run)) met |= Challenge;
        return met;
    }

    public static bool ChallengeMet(Goals goals, Run run) => goals.Kind == ChallengeKind.WagonUnscathed
        ? !run.WagonHit
        : run.Deployed <= goals.DeployLimit;

    public static int Count(int mask) => (mask & Win) / Win + (mask & Swift) / Swift + (mask & Challenge) / Challenge;

    public static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    /// <summary>Each goal's label, in star order.</summary>
    public static string[] Labels(Goals goals) => new[]
    {
        "Break the stronghold",
        $"Win within {Clock(goals.SwiftSeconds)}",
        ChallengeLabel(goals)
    };

    public static string ChallengeLabel(Goals goals) => goals.Kind == ChallengeKind.WagonUnscathed
        ? "Keep the wagon unscathed"
        : $"Deploy no more than {goals.DeployLimit} troops";

    /// <summary>The short forms, for a line that holds all three.</summary>
    public static string[] ShortLabels(Goals goals) => new[]
    {
        "Win",
        $"Under {Clock(goals.SwiftSeconds)}",
        goals.Kind == ChallengeKind.WagonUnscathed ? "Wagon unscathed" : $"Max {goals.DeployLimit} troops"
    };

    /// <summary>
    /// Gold a win pays on top of the stage's reward for the goals that battle met (not the stars already held): a
    /// quick, clean win farms faster than a scraped one, so a skilled player needs fewer replays at a wall.
    /// </summary>
    public const float GoldPerExtraGoal = .25f;

    public static float GoldScale(int metThisRun) => 1f + GoldPerExtraGoal * Math.Max(0, Count(metThisRun) - 1);

    /// <summary>The share of the stage's gold a lost battle pays, at most, for the foes it cut down.</summary>
    public const float DefeatGoldShare = .4f;
}
