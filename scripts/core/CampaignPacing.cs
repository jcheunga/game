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
    /// 75% of the way from s_lag to s_cap (since 9 November 2026; a harder 82% with zones 6-9 pushed was tried on 15
    /// December and dropped at the user's word). From stage 71 a grinding player's troops are at or near level 20, so
    /// grinding can't lift the squad further, and those stages take leaders at 28-52%, mid-bosses at 65% and bosses at
    /// 75%. Swarm stages let more troops on the field (CombatTuning.GetFieldTroopCap), and the fit plays them so. A player who
    /// never pays sits at about s_lag, so every stage asks for training they must grind gold for. Leaders stop at 2.25
    /// and at 0.6 above their zone's median leader (a fit far above its neighbours is usually two lucky seeds), and a
    /// stage can be capped where the playthrough finds a cliff. The first zone ramps in from s_lag. Campaign battles use it, and so do tower floors and event stages, which are
    /// built on the campaign stage as tuned and add their own fitted strength on top. See docs/PLAYTHROUGH_SIM.md.
    /// </summary>
    private static readonly float[] Strength =
    {
        0.188f, 0.188f, 0.188f, 0.753f, 1.119f, 1.680f, 1.465f, 1.116f, 2.038f, 0.910f,
        2.250f, 2.250f, 1.459f, 2.250f, 1.011f, 2.250f, 1.832f, 2.062f, 1.886f, 0.469f,
        2.042f, 2.250f, 1.540f, 2.109f, 2.250f, 1.672f, 1.797f, 1.656f, 2.250f, 0.812f,
        1.820f, 2.250f, 1.726f, 1.859f, 0.484f, 1.078f, 0.961f, 0.946f, 1.258f, 0.398f,
        1.193f, 1.294f, 1.487f, 1.242f, 1.968f, 1.368f, 1.640f, 1.664f, 1.281f, 1.250f,
        1.975f, 1.962f, 0.513f, 1.975f, 1.117f, 1.375f, 0.664f, 0.789f, 0.492f, 0.352f,
        0.171f, 1.281f, 0.787f, 0.852f, 0.898f, 1.498f, 1.492f, 1.498f, 0.781f, 0.437f,
        1.624f, 1.002f, 1.505f, 0.968f, 0.913f, 1.264f, 1.614f, 2.105f, 1.781f, 0.695f,
        0.442f, 0.339f, 0.556f, 1.769f, 1.769f, 1.769f, 1.607f, 1.169f, 0.540f, 0.555f,
        0.426f, 0.706f, 0.178f, 0.927f, 0.428f, 1.506f, 1.527f, 0.963f, 0.760f, 0.110f,
    };

    /// <summary>Test hook: when set, replaces the table (the --campaign-fit search and --playthrough-sim tuning use it).</summary>
    internal static System.Func<int, float> StrengthOverride;

    public static float EnemyStrength(int stage) => StrengthOverride?.Invoke(stage) ?? EnemyStrengthFromTable(stage);
    public static float EnemyStrengthFromTable(int stage) => Strength[System.Math.Clamp(stage, 1, Strength.Length) - 1];
    public static float EnemyHealthScale(int stage) => 1f + EnemyStrength(stage);
    public static float EnemyDamageScale(int stage) => 1f + EnemyStrength(stage) / 2f;
}
