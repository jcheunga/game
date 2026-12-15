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
        60, 55, 70, 130, 130, 105, 165, 145, 150, 160,
        115, 180, 165, 125, 140, 115, 125, 205, 150, 190,
        190, 115, 175, 155, 160, 235, 300, 215, 120, 125,
        180, 130, 185, 190, 140, 205, 210, 195, 195, 125,
        140, 140, 160, 190, 130, 110, 195, 190, 160, 140,
        205, 285, 180, 250, 220, 270, 315, 320, 365, 170,
        165, 200, 235, 186, 135, 245, 300, 225, 185, 160,
        175, 195, 285, 190, 125, 170, 370, 310, 320, 105,
        140, 205, 185, 225, 145, 180, 280, 200, 230, 115,
        195, 180, 215, 220, 150, 215, 270, 195, 210, 170,
    };

    /// <summary>The challenge per stage: 0 keeps the wagon unscathed, n > 0 allows n deployments.</summary>
    private static readonly int[] ChallengeTable =
    {
        4, 4, 5, 0, 12, 9, 15, 12, 9, 11,
        0, 10, 9, 6, 6, 5, 0, 10, 8, 9,
        9, 0, 9, 7, 8, 12, 15, 9, 0, 6,
        0, 6, 7, 0, 6, 9, 8, 9, 6, 4,
        6, 0, 8, 9, 6, 6, 10, 0, 7, 7,
        10, 12, 0, 12, 11, 12, 0, 18, 18, 8,
        9, 10, 12, 12, 0, 14, 0, 12, 9, 9,
        12, 11, 15, 12, 0, 9, 17, 15, 0, 6,
        8, 12, 0, 14, 8, 9, 15, 0, 12, 6,
        11, 10, 0, 12, 7, 0, 15, 12, 12, 9,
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
