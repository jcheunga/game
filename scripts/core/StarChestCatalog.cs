using System.Linq;

/// <summary>
/// Star chests: each zone pays out at 15, 22 and 30 of its 30 stars. Winning every stage gives 10, so every chest asks
/// for goals beyond a plain win. A chest's gold is a number of the zone's average stage rewards, so it buys about as much
/// training anywhere in the campaign.
/// </summary>
public static class StarChestCatalog
{
    public readonly record struct Chest(int Zone, int Stars, int Gold, int Shards)
    {
        public string Id => $"{Zone}:{Stars}";
    }

    public static readonly int[] Thresholds = { 15, 22, 30 };
    private static readonly int[] GoldRewards = { 4, 6, 10 };
    private static readonly int[] ShardRewards = { 0, 2, 5 };

    /// <summary>A zone's chests, lowest first. Zones count from 0, as CampaignPacing.Zone does.</summary>
    public static Chest[] ForZone(int zone)
    {
        var stages = Enumerable.Range(zone * CampaignPacing.StagesPerZone + 1, CampaignPacing.StagesPerZone)
            .Where(n => n <= GameData.MaxStage).Select(GameData.GetStage).ToArray();
        var average = stages.Length == 0 ? 0 : (int)stages.Average(s => s.RewardGold);
        return Thresholds.Select((stars, i) => new Chest(zone, stars, average * GoldRewards[i], ShardRewards[i])).ToArray();
    }
}
