using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Which of each campaign stage's three goals (StageGoals) the player has met, on any run, and the zones' star chests
/// (StarChestCatalog). A stage's stars are the goals it holds. Stars saved before the goals existed count as the
/// first goals in order, so an old three-star stage keeps all three.
/// </summary>
public partial class GameState
{
    private readonly Dictionary<int, int> _stageGoals = new();
    private readonly HashSet<string> _openedStarChests = new(StringComparer.Ordinal);
    private readonly List<StarChestCatalog.Chest> _lastOpenedStarChests = new();

    /// <summary>The chests the last campaign win opened, for the result board's chest tile.</summary>
    public IReadOnlyList<StarChestCatalog.Chest> LastOpenedStarChests => _lastOpenedStarChests;

    /// <summary>The goals this stage holds, as StageGoals flags.</summary>
    public int GetStageGoals(int stage)
    {
        if (_stageGoals.TryGetValue(stage, out var mask) && mask != 0) return mask;
        // Stars from before the goals: the first n goals.
        return (1 << Math.Clamp(GetStageStars(stage), 0, 3)) - 1;
    }

    /// <summary>Adds what a win met to the stage's goals and its stars; returns the stars it now holds.</summary>
    private int RecordStageGoals(int stage, int met)
    {
        var mask = GetStageGoals(stage) | (met & StageGoals.All);
        _stageGoals[stage] = mask;
        return RecordStageStars(stage, StageGoals.Count(mask));
    }

    /// <summary>Stars held across a zone's stages (zones count from 0).</summary>
    public int ZoneStars(int zone)
    {
        var first = zone * CampaignPacing.StagesPerZone + 1;
        return Enumerable.Range(first, CampaignPacing.StagesPerZone).Where(n => n <= MaxStage).Sum(GetStageStars);
    }

    public bool IsStarChestOpened(StarChestCatalog.Chest chest) => _openedStarChests.Contains(chest.Id);

    /// <summary>The zone's next unopened chest, or null when all three are open.</summary>
    public StarChestCatalog.Chest? NextStarChest(int zone)
    {
        foreach (var chest in StarChestCatalog.ForZone(zone))
            if (!IsStarChestOpened(chest)) return chest;
        return null;
    }

    /// <summary>Opens every chest the zone's stars have reached and pays it out; returns a line for each.</summary>
    private string OpenStarChests(int stage)
    {
        var zone = CampaignPacing.Zone(stage);
        var stars = ZoneStars(zone);
        var opened = new List<string>();
        _lastOpenedStarChests.Clear();
        foreach (var chest in StarChestCatalog.ForZone(zone))
        {
            if (stars < chest.Stars || !_openedStarChests.Add(chest.Id)) continue;
            Gold += chest.Gold;
            RelicShards += chest.Shards;
            _lastOpenedStarChests.Add(chest);
            opened.Add($"Star chest ({chest.Stars} stars): +{chest.Gold:N0} gold" + (chest.Shards > 0 ? $", +{chest.Shards} relic shards." : "."));
        }
        return string.Join(" ", opened);
    }

    private void ResetStageGoals()
    {
        _stageGoals.Clear();
        _openedStarChests.Clear();
    }

    private void LoadStageGoals(GameSaveData saved)
    {
        ResetStageGoals();
        var masks = saved.StageGoals ?? Array.Empty<int>();
        for (var i = 0; i < masks.Length; i++)
            if ((masks[i] & StageGoals.All) != 0) _stageGoals[i + 1] = masks[i] & StageGoals.All;
        foreach (var id in saved.OpenedStarChests ?? Array.Empty<string>())
            if (!string.IsNullOrWhiteSpace(id)) _openedStarChests.Add(id);
    }

    private int[] SaveStageGoals() =>
        Enumerable.Range(1, Math.Max(MaxStage, _stageGoals.Keys.DefaultIfEmpty(0).Max()))
            .Select(stage => _stageGoals.TryGetValue(stage, out var mask) ? mask : 0).ToArray();
}
