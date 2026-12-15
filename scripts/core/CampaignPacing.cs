/// <summary>Campaign-wide stage thresholds. Ten zones of ten stages: zone k holds stages 10k+1..10k+10 and
/// its tenth stage is the boss. Late-campaign systems switch on at zone boundaries.</summary>
public static class CampaignPacing
{
    public const int StagesPerZone = 10;
    // Hollow Basilica onward: a timed district condition presses the caravan.
    // Mire of Saints onward: adaptive wave reads, faster boss pressure and bonus-objective pressure.
    public const int VeteranStage = 61;
    // Gloamwood Verge onward: elite versions of the above.
    public const int EliteStage = 81;
    // Commendations start adding food from Ashen Ward, and more from Gloamwood.

    public static int Zone(int stage) => (System.Math.Max(1, stage) - 1) / StagesPerZone;
    public static int Slot(int stage) => (System.Math.Max(1, stage) - 1) % StagesPerZone + 1;

    /// <summary>
    /// Each campaign stage's extra enemy strength s, on top of the enemies' level: health ×(1 + s), damage ×(1 + s/2).
    /// Written by scripts/analysis/campaign_fit.py from CombatReviewSmoke --campaign-fit, which measures the strongest
    /// enemies a player who just reached the stage beats when their troops, spell and wagon are trained to the caps
    /// their first clears allow (s_cap) and when they are four levels and two wagon ranks behind (s_lag). Stages 1-70 sit
    /// 82% of the way from s_lag to s_cap (since 15 December 2026, when the user asked for the campaign harder; 75%
    /// from 9 November). From stage 71 a grinding player's troops are at or near level 20, so grinding can't lift the
    /// squad further, and those stages take leaders at 34-58%, mid-bosses at 70% and bosses at 80%. Zones 6-9 are then
    /// pushed 15% (zone 7 20%), because the playthrough's squads arrive there stronger than the fit's. A player who
    /// never pays sits at about s_lag, so every stage asks for training they must grind gold for. Leaders stop at 2.25
    /// and at 0.6 above their zone's median leader (a fit far above its neighbours is usually two lucky seeds), and a
    /// stage can be capped where the playthrough finds a cliff. The first zone ramps in from s_lag. Campaign battles use it, and so do tower floors and event stages, which are
    /// built on the campaign stage as tuned and add their own fitted strength on top. See docs/PLAYTHROUGH_SIM.md.
    /// </summary>
    private static readonly float[] Strength =
    {
        0.188f, 0.188f, 0.188f, 0.759f, 1.127f, 1.227f, 1.494f, 1.144f, 1.827f, 0.942f,
        2.250f, 2.250f, 1.508f, 2.250f, 1.082f, 2.250f, 1.919f, 2.199f, 1.974f, 0.521f,
        2.125f, 2.250f, 1.611f, 2.210f, 2.250f, 1.729f, 2.025f, 1.387f, 2.250f, 0.865f,
        1.864f, 2.250f, 1.786f, 1.899f, 0.506f, 1.126f, 1.007f, 0.987f, 1.326f, 0.435f,
        1.234f, 1.344f, 1.550f, 1.288f, 2.031f, 1.431f, 1.688f, 1.723f, 1.325f, 1.293f,
        2.250f, 2.250f, 0.607f, 2.250f, 1.318f, 1.621f, 0.811f, 0.839f, 0.641f, 0.432f,
        0.238f, 1.601f, 0.994f, 1.072f, 1.112f, 1.832f, 1.832f, 1.832f, 0.979f, 0.557f,
        2.006f, 1.264f, 1.917f, 0.930f, 1.127f, 1.549f, 1.947f, 2.250f, 2.156f, 0.826f,
        0.632f, 0.416f, 0.739f, 1.885f, 2.072f, 2.072f, 1.903f, 1.262f, 0.681f, 0.569f,
        0.475f, 0.696f, 0.197f, 0.994f, 0.456f, 1.594f, 1.560f, 1.031f, 0.820f, 0.131f,
    };

    /// <summary>Test hook: when set, replaces the table (the --campaign-fit search and --playthrough-sim tuning use it).</summary>
    internal static System.Func<int, float> StrengthOverride;

    public static float EnemyStrength(int stage) => StrengthOverride?.Invoke(stage) ?? EnemyStrengthFromTable(stage);
    public static float EnemyStrengthFromTable(int stage) => Strength[System.Math.Clamp(stage, 1, Strength.Length) - 1];
    public static float EnemyHealthScale(int stage) => 1f + EnemyStrength(stage);
    public static float EnemyDamageScale(int stage) => 1f + EnemyStrength(stage) / 2f;
}
