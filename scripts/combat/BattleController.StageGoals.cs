using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A campaign battle's stage goals (StageGoals): the enemies that hit the wagon, the tracker under
/// the mana meter (the time left for the second star and the challenge for the third, each star dimming once missed),
/// and what a loss pays and says.
/// </summary>
public partial class BattleController
{
    private StageGoals.Goals _stageGoals;
    private int _goalsMetAtEnd = -1;
    // Wagon damage by enemy kind this battle, so a loss can name what broke the wagon.
    private readonly Dictionary<string, float> _wagonDamageBy = new();

    private PanelContainer _goalTracker;
    private TextureRect _swiftStar, _challengeStar;
    private Label _swiftText, _challengeText;

    private static readonly Color GoalInk = new("f6e6c3"), GoalMissedInk = new("a39a8c");
    private static readonly Color GoalLit = Colors.White, GoalDim = new(.3f, .28f, .27f, .9f);

    private void ResetGoalTracking()
    {
        _stageGoals = StageGoals.For(_stage);
        _goalsMetAtEnd = -1;
        _wagonDamageBy.Clear();
    }

    private void RecordWagonDamage(string enemyId, float amount)
    {
        if (string.IsNullOrEmpty(enemyId) || amount <= 0f) return;
        _wagonDamageBy[enemyId] = _wagonDamageBy.GetValueOrDefault(enemyId) + amount;
    }

    private StageGoals.Run GoalRun(bool won) => new(won, _elapsed, _playerDeployments, _playerHullTookDamage);

    /// <summary>The plaque under the mana meter: a star and the time left, a star and the challenge.</summary>
    private void BuildGoalTracker(Control meters)
    {
        _goalTracker = new PanelContainer { Name = "GoalTracker", Position = new Vector2(118, 134), MouseFilter = Control.MouseFilterEnum.Pass, Visible = false };
        var plaque = RoyalKit.Slice("hud-gold", 20, 8, 30, 8);
        plaque.ContentMarginLeft = 18; plaque.ContentMarginRight = 22; plaque.ContentMarginTop = 4; plaque.ContentMarginBottom = 4;
        _goalTracker.AddThemeStyleboxOverride("panel", plaque);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        _goalTracker.AddChild(row);
        (TextureRect, Label) Goal()
        {
            var star = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = RoyalKit.Texture("result-star"), CustomMinimumSize = new Vector2(30, 30), MouseFilter = Control.MouseFilterEnum.Ignore,
                TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            var text = new Label { VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            text.AddThemeFontOverride("font", RoyalFonts.Body(500));
            text.AddThemeFontSizeOverride("font_size", 22);
            text.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .6f));
            text.AddThemeConstantOverride("shadow_offset_y", 1);
            row.AddChild(star); row.AddChild(text);
            return (star, text);
        }
        (_swiftStar, _swiftText) = Goal();
        row.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
        (_challengeStar, _challengeText) = Goal();
        meters.AddChild(_goalTracker);
    }

    private void UpdateGoalTracker()
    {
        if (_goalTracker == null) return;
        _goalTracker.Visible = IsCampaignMode && !_battleEnded;
        if (!_goalTracker.Visible) return;
        var goals = _stageGoals;
        var left = Mathf.Max(0, Mathf.CeilToInt(goals.SwiftSeconds - _elapsed));
        var swift = _elapsed <= goals.SwiftSeconds;
        var challenge = StageGoals.ChallengeMet(goals, GoalRun(true));
        Show(_swiftStar, _swiftText, swift, StageGoals.Clock(left));
        Show(_challengeStar, _challengeText, challenge, goals.Kind == StageGoals.ChallengeKind.WagonUnscathed
            ? challenge ? "Wagon unscathed" : "Wagon hit"
            : $"{_playerDeployments}/{goals.DeployLimit} deployed");
        var labels = StageGoals.Labels(goals);
        _goalTracker.TooltipText = $"Stars this battle: {labels[1]} · {labels[2]}";

        static void Show(TextureRect star, Label text, bool alive, string value)
        {
            star.SelfModulate = alive ? GoalLit : GoalDim;
            text.Text = value;
            text.AddThemeColorOverride("font_color", alive ? GoalInk : GoalMissedInk);
        }
    }

    /// <summary>A lost campaign battle pays up to DefeatGoldShare of the stage's gold, by the share of its foes cut down.</summary>
    private int DefeatGold()
    {
        if (!IsCampaignMode || _stageData == null) return 0;
        var foes = _stageData.Waves.Sum(wave => wave.Entries.Sum(entry => entry.Count));
        var share = foes > 0 ? Mathf.Clamp(_enemyDefeats / (float)foes, 0f, 1f) : 0f;
        return Mathf.RoundToInt(_stageData.RewardGold * StageGoals.DefeatGoldShare * share);
    }

    /// <summary>Which enemy did most of the wagon's damage, and how to counter it; empty when nothing hit the wagon.</summary>
    private string DefeatAdvice()
    {
        var total = _wagonDamageBy.Values.Sum();
        if (total <= 0f) return "";
        var (id, damage) = _wagonDamageBy.OrderByDescending(pair => pair.Value).First();
        var enemy = GameData.TryGetUnit(id);
        if (enemy == null) return "";
        var share = Mathf.RoundToInt(damage / total * 100f);
        var counter = string.IsNullOrWhiteSpace(enemy.Weakness) ? "" : $" {enemy.Weakness.TrimEnd('.')}.";
        return share >= 99 ? $"{enemy.DisplayName} broke the wagon.{counter}" : $"{enemy.DisplayName} did {share}% of the wagon's damage.{counter}";
    }

    /// <summary>The run's goals for the result board: each label, whether this battle met it, and whether the stage holds it.</summary>
    private RoyalResult.Goal[] ResultGoals()
    {
        if (!IsCampaignMode || _goalsMetAtEnd < 0) return null;
        var labels = StageGoals.ShortLabels(_stageGoals);
        var held = GameState.Instance.GetStageGoals(_stage);
        int[] flags = { StageGoals.Win, StageGoals.Swift, StageGoals.Challenge };
        return flags.Select((flag, i) => new RoyalResult.Goal(labels[i], (_goalsMetAtEnd & flag) != 0, (held & flag) != 0)).ToArray();
    }
}
