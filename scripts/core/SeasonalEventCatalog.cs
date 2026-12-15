using System;
using System.Collections.Generic;
using System.Linq;

public sealed class SeasonalEventReward
{
    public string Type { get; }
    public string ItemId { get; }
    public int Amount { get; }

    public SeasonalEventReward(string type, string itemId = "", int amount = 0)
    {
        Type = type;
        ItemId = itemId;
        Amount = amount;
    }
}

public sealed class SeasonalEventStage
{
    public int BaseStageNumber { get; }
    public float EnemyHealthScale { get; }
    public float EnemyDamageScale { get; }
    public string[] ForcedModifierIds { get; }
    /// <summary>The stage's modifiers at their authored strengths, added to its campaign stage's in battle.</summary>
    public StageModifierDefinition[] Modifiers { get; }
    public SeasonalEventReward CompletionReward { get; }

    public SeasonalEventStage(int baseStageNumber, float enemyHealthScale, float enemyDamageScale,
        string[] forcedModifierIds, SeasonalEventReward completionReward)
    {
        BaseStageNumber = baseStageNumber;
        EnemyHealthScale = enemyHealthScale;
        EnemyDamageScale = enemyDamageScale;
        ForcedModifierIds = forcedModifierIds ?? Array.Empty<string>();
        Modifiers = StageModifiers.Authored(ForcedModifierIds);
        CompletionReward = completionReward;
    }
}

public sealed class SeasonalEventDefinition
{
    public string Id { get; }
    public string Title { get; }
    public string Description { get; }
    public string BannerColorHex { get; }
    /// <summary>"MM-DD": the event opens on this day every year and runs to the end day, which may fall in the next year.</summary>
    public string StartMonthDay { get; }
    public string EndMonthDay { get; }
    public SeasonalEventStage[] Stages { get; }
    public SeasonalEventMilestone[] Milestones { get; }

    public SeasonalEventDefinition(string id, string title, string description,
        string bannerColorHex, string startMonthDay, string endMonthDay,
        SeasonalEventStage[] stages, SeasonalEventMilestone[] milestones)
    {
        Id = id;
        Title = title;
        Description = description;
        BannerColorHex = bannerColorHex;
        StartMonthDay = startMonthDay;
        EndMonthDay = endMonthDay;
        Stages = stages;
        Milestones = milestones;
    }

    /// <summary>The year's run that opened most recently on or before this day: its first and last days.</summary>
    public (DateTime Start, DateTime End) Edition(DateTime utcNow)
    {
        var today = utcNow.Date;
        var start = Day(today.Year, StartMonthDay);
        if (start > today) start = Day(today.Year - 1, StartMonthDay);
        var end = Day(start.Year, EndMonthDay);
        if (end < start) end = Day(start.Year + 1, EndMonthDay);
        return (start, end);
    }

    public bool IsActive(DateTime utcNow) => utcNow.Date <= Edition(utcNow).End;

    /// <summary>The first day of the next run to open after this day.</summary>
    public DateTime NextStart(DateTime utcNow)
    {
        var start = Day(utcNow.Year, StartMonthDay);
        return start > utcNow.Date ? start : Day(utcNow.Year + 1, StartMonthDay);
    }

    /// <summary>The key a year's run keeps its clears and claims under, such as midwinter_siege@2026.</summary>
    public string EditionKey(DateTime utcNow) => $"{Id}@{Edition(utcNow).Start.Year}";

    private static DateTime Day(int year, string monthDay)
    {
        var parts = monthDay.Split('-');
        var month = int.Parse(parts[0]);
        return new DateTime(year, month, Math.Min(int.Parse(parts[1]), DateTime.DaysInMonth(year, month)));
    }
}

public sealed class SeasonalEventMilestone
{
    public int StagesRequired { get; }
    public SeasonalEventReward Reward { get; }
    public string Label { get; }

    public SeasonalEventMilestone(int stagesRequired, SeasonalEventReward reward, string label)
    {
        StagesRequired = stagesRequired;
        Reward = reward;
        Label = label;
    }
}

public static class SeasonalEventCatalog
{
    private static readonly SeasonalEventDefinition[] Definitions =
    {
        new("midwinter_siege", "Midwinter Siege", "The Rotbound Host launches a desperate winter assault. Hold the line through 5 brutal encounters.",
            "4488cc", "12-15", "01-05",
            new SeasonalEventStage[]
            {
                new(34, 0.73f, 0.84f, new[] { "elite_vanguard" }, new SeasonalEventReward("gold", amount: 300)), // 15 Dec: the harder campaign table; --event-fit 0.75/0.85, eased with a margin from 0.77/0.86; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.69/0.81, now that seeded battles repeat; 12 Nov: 0.74/0.84 lost on the new stage 34 waves; was 1.15/1.10; refit Nov 2026 on the tuned campaign stage, with a margin, and again on 9 Nov when stage 34 got harder
                new(51, 1.03f, 1.05f, new[] { "rapid_assault" }, new SeasonalEventReward("gold", amount: 400)), // 15 Dec: the harder campaign table; --event-fit 1.05/1.06, eased with a margin from 1.06/1.06; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.92/0.97, now that seeded battles repeat; was 1.20/1.15; refit Nov 2026 on the tuned campaign stage, with a margin, and again on 9 Nov when stage 51 got harder
                new(66, 0.62f, 0.77f, new[] { "cursed_ground" }, new SeasonalEventReward("food", amount: 8)), // 15 Dec: the harder campaign table; --event-fit --up 0.71/0.83, but --events lost a seed at 0.69/0.82, so 0.62/0.77 (on a harder trial table the same day, with zone 7 pushed 45%, it fitted 0.56/0.73); was 0.77/0.87; 14 Dec: squad orders and the troop cap; --event-fit 0.79/0.88, eased with a margin from 0.85/0.92; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.60/0.75, now that seeded battles repeat; was 1.25/1.20; refit Nov 2026 on the tuned campaign stage, with a margin
                new(82, 0.74f, 0.85f, new[] { "elite_vanguard", "fortified_deploy" }, new SeasonalEventReward("sigils", amount: 2)), // 15 Dec: the harder campaign table; --event-fit 0.79/0.88, but --events lost one seed at 0.77/0.87 (a win isn't monotonic in strength), so eased further from 0.80/0.89; on a harder trial table the same day --event-fit 0.82/0.90, eased with a margin from 0.84/0.91; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.66/0.79, now that seeded battles repeat; was 1.35/1.25; refit Nov 2026 on the tuned campaign stage, with a margin
                new(97, 0.80f, 0.89f, new[] { "cursed_ground", "rapid_assault" }, new SeasonalEventReward("relic", "relic_frostbound_crown")), // 15 Dec: the harder campaign table; --event-fit 0.86/0.93 at k 0.984, but --events lost at 0.84/0.92, so eased further from 0.86/0.93; on a harder trial table the same day --event-fit 0.88/0.94, eased with a margin from 0.89/0.95; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.66/0.79, now that seeded battles repeat; 16 Nov: --event-fit put 0.70/0.82 past the reference player on stage 97's new waves (fit 0.68/0.81), eased with a margin; was 1.50/1.35; refit Nov 2026 on the tuned campaign stage, with a margin
            },
            new SeasonalEventMilestone[]
            {
                new(2, new SeasonalEventReward("gold", amount: 500), "Hold the outer wall"),
                new(4, new SeasonalEventReward("sigils", amount: 3), "Breach the inner keep"),
                new(5, new SeasonalEventReward("relic", "relic_frostbound_crown"), "Survive the siege"),
            }),

        new("harvest_moon", "Harvest Moon Hunt", "Under the blood-red harvest moon, ancient beasts stir in the wilds. Track and defeat them before dawn.",
            "cc6622", "09-20", "10-10",
            new SeasonalEventStage[]
            {
                new(22, 1.19f, 1.14f, new[] { "rapid_assault" }, new SeasonalEventReward("gold", amount: 250)), // 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.98/1.02, now that seeded battles repeat; was 1.10/1.10; refit Nov 2026 on the tuned campaign stage, with a margin, and again on 9 Nov when stage 22 got harder
                new(42, 1.01f, 1.03f, new[] { "mirror_pressure" }, new SeasonalEventReward("food", amount: 6)), // 15 Dec: the harder campaign table; --event-fit 1.03/1.04, eased with a margin from 1.06/1.06; 14 Dec: squad orders and the troop cap; --event-fit 1.08/1.07, eased with a margin from 1.09/1.08; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.86/0.92, now that seeded battles repeat; 12 Nov: 1.00/1.00 lost on the new stage 42 waves; was 1.18/1.15; eased Nov 2026 on the tuned campaign stage
                new(57, 0.64f, 0.78f, new[] { "lich_graveyard" }, new SeasonalEventReward("gold", amount: 500)), // 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.55/0.72, now that seeded battles repeat; was 1.25/1.20; refit Nov 2026 on the tuned campaign stage, with a margin; 9 Nov below the fit's floor (0.60/0.75) when stage 57 got harder and one --events run in six lost it
                new(76, 0.84f, 0.92f, new[] { "tunnel_invasion" }, new SeasonalEventReward("sigils", amount: 2)), // 15 Dec: the harder campaign table; --event-fit 0.86/0.93, eased with a margin from 0.88/0.94; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.88/0.95, now that seeded battles repeat; 17 Nov: stage 76 was refitted harder once the simulated player was fixed (--event-fit 0.92/0.98), eased with a margin from 1.08/1.10; was 1.30/1.25; refit Nov 2026 on the tuned campaign stage, with a margin
                new(91, 0.91f, 0.97f, new[] { "mirror_pressure", "lich_graveyard" }, new SeasonalEventReward("relic", "relic_moonfire_talisman")), // 15 Dec: the harder campaign table; --event-fit 0.93/0.98, eased with a margin from 0.94/0.98; 19 Nov: raised to the upward fit (--event-fit --up) less a margin, from 0.76/0.87, now that seeded battles repeat; was 1.40/1.30; refit Nov 2026 on the tuned campaign stage, with a margin
            },
            new SeasonalEventMilestone[]
            {
                new(2, new SeasonalEventReward("gold", amount: 400), "Track the first beast"),
                new(4, new SeasonalEventReward("sigils", amount: 2), "Corner the pack alpha"),
                new(5, new SeasonalEventReward("relic", "relic_moonfire_talisman"), "Finish the moon hunt"),
            }),
    };

    private static readonly Dictionary<string, SeasonalEventDefinition> ById;

    static SeasonalEventCatalog()
    {
        ById = new Dictionary<string, SeasonalEventDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in Definitions)
        {
            ById[def.Id] = def;
        }
    }

    public static IReadOnlyList<SeasonalEventDefinition> GetAll() => Definitions;

    public static SeasonalEventDefinition GetById(string id)
    {
        return ById.TryGetValue(id, out var def) ? def : null;
    }

    /// <summary>The event that opens next after this day, and the day it opens.</summary>
    public static (SeasonalEventDefinition Event, DateTime Start) GetNextEvent(DateTime utcNow) =>
        Definitions.Select(def => (def, def.NextStart(utcNow))).OrderBy(next => next.Item2).First();

    public static SeasonalEventDefinition GetActiveEvent(DateTime utcNow)
    {
        foreach (var def in Definitions)
        {
            if (def.IsActive(utcNow))
            {
                return def;
            }
        }

        return null;
    }
}
