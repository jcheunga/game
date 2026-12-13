using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The approved victory board: crowned banner, stars earned, up to four reward tiles, the mastery and
/// player level cards and the two actions. Defeats and finished runs use the same board with their own title.
/// </summary>
public partial class RoyalResult : Control
{
    public bool Won;
    public string Title = "Victory";
    public string Detail = "";
    /// <summary>A defeat's second line: what broke the wagon and how to counter it. Replaces the empty stars.</summary>
    public string Advice = "";
    public int Stars;
    /// <summary>A campaign stage's goals (StageGoals), in star order: each star lights for a goal this battle met.</summary>
    public Goal[] Goals;
    public readonly record struct Goal(string Label, bool Met, bool Held);
    public IReadOnlyList<BattleReward> Rewards = Array.Empty<BattleReward>();
    public string LeaveText = MapNavigation.Caption, RetryText = "Restart";
    public string RetryIcon = "icon-restart";
    public int RetryFoodCost;
    public Action Leave, Retry;
    /// <summary>When set, the gold tile offers to pay the win's gold again for a rewarded ad; returns whether it did.</summary>
    public Func<System.Threading.Tasks.Task<bool>> DoubleGold;
    public RoyalButton RetryButton { get; private set; }
    public RoyalButton LeaveButton { get; private set; }

    private static RoyalSpec Spec => RoyalSpec.For("victory");

    public RoyalResult() { MouseFilter = MouseFilterEnum.Stop; Name = "RoyalResult"; }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var veil = new ColorRect { Color = new Color(.03f, .04f, .05f, .38f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(veil); veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var canvas = new Control { Position = Vector2.Zero, Size = RoyalArt.Canvas, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(canvas);
        var board = Spec.Rect("panel.banner");
        canvas.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            Texture = RoyalArt.Cut("victory", board), Position = board.Position, Size = board.Size, MouseFilter = MouseFilterEnum.Ignore });
        Build(canvas);
    }

    private static (string Icon, string Caption) TileArt(BattleReward reward) => reward.Kind switch
    {
        "gold" => ("reward-gold", "GOLD"),
        "chest" => ("", "STAR CHEST"),
        "food" => ("reward-rations", "RATIONS"),
        "shards" => ("reward-shards", "SHARDS"),
        "season_xp" => ("reward-season", "SEASON"),
        "sigils" => ("relicicon-crown", "SIGILS"),
        "essence" => ("reward-shards", "ESSENCE"),
        "relic" => ("", "RELIC"),
        "unit" => ("", "RECRUIT"),
        "spell" => ("", "SPELL"),
        "training" => ("", "TRAINING"),
        _ => ("reward-gold", reward.Kind.ToUpperInvariant())
    };

    private static Texture2D TileTexture(BattleReward reward)
    {
        var (icon, _) = TileArt(reward);
        if (icon.Length > 0) return RoyalKit.Texture(icon);
        return reward.Kind switch
        {
            "relic" => ShopMenu.RelicArt(GameData.GetEquipment(reward.ItemId)),
            "spell" => GameData.TryGetSpell(reward.ItemId) is { } spell ? UiArtLoader.TryLoadSpellIcon(spell) : null,
            "chest" => RoyalArt.Load("res://assets/ui/royal/items/store_gold_chest.png"),
            _ => GameData.TryGetUnit(reward.ItemId) is { } unit ? UnitFigure.For(unit) : null
        };
    }

    private void Build(Control canvas)
    {
        var spec = Spec;
        var title = spec.Label("title", Title, 600);
        if (!Won) { title.Gold = false; title.Ink = new Color("e2a597"); }
        canvas.AddChild(title);
        var advice = !Won && Advice.Length > 0;
        var starLeft = spec.Rect("star.1"); var starPitch = spec.Rect("star.2").Position.X - starLeft.Position.X;
        if (!advice)
        {
            for (var i = 0; i < 3; i++)
                canvas.AddChild(RoyalKit.Image("result-star", new Rect2(starLeft.Position + new Vector2(i * starPitch, 0), starLeft.Size),
                    (Goals != null ? i < Goals.Length && Goals[i].Met : i < Stars) ? Colors.White : StarDim));
            canvas.AddChild(RoyalKit.Image("result-diamond", spec.Rect("stars.diamond.left")));
            canvas.AddChild(RoyalKit.Image("result-diamond", spec.Rect("stars.diamond.right")));
        }
        if (Goals != null) BuildGoalLine(canvas);

        var tiles = Rewards.Where(r => r.Amount > 0 && r.Kind is not ("mastery" or "player_xp")).Take(4).ToList();
        var mastery = Rewards.Where(r => r.Kind == "mastery" && GameData.PlayerRosterIds.Contains(r.ItemId)).ToList();
        var experience = Rewards.FirstOrDefault(r => r.Kind == "player_xp" && r.Amount > 0);
        var tileRects = Enumerable.Range(1, 4).Select(i => spec.Rect($"reward.{i}")).ToArray();
        var pitch = tileRects[1].Position.X - tileRects[0].Position.X;
        var rowWidth = tiles.Count * pitch - (pitch - tileRects[0].Size.X);
        var left = 641 - rowWidth / 2;
        for (var i = 0; i < tiles.Count; i++)
        {
            var origin = tileRects[0].Position;
            var rect = new Rect2(left + i * pitch, origin.Y, tileRects[0].Size.X, tileRects[0].Size.Y);
            var tile = new Panel { Position = rect.Position, Size = rect.Size, MouseFilter = MouseFilterEnum.Pass, TooltipText = $"{tiles[i].Amount:N0} {TileArt(tiles[i]).Caption.ToLowerInvariant()}" };
            tile.AddThemeStyleboxOverride("panel", RoyalKit.Slice("result-tile", 12));
            var icon = spec.Rect("reward.1.icon");
            tile.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = TileTexture(tiles[i]), Position = new Vector2(rect.Size.X / 2 - icon.Size.X / 2 - 4, icon.Position.Y - origin.Y - 8), Size = icon.Size + new Vector2(8, 8),
                MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
            var suffix = tiles[i].Kind == "season_xp" ? " XP" : "";
            var amount = spec.Label("reward.1.amount", tiles[i].Kind == "training" ? $"Lv {tiles[i].Amount}" : $"+{tiles[i].Amount:N0}{suffix}", rect.Size.X - 8);
            // The tile's painted rim is deeper than the concept's, so the text sits higher with air above the rim.
            amount.Position = new Vector2(4, amount.Position.Y - origin.Y - 7); amount.Size = new Vector2(rect.Size.X - 8, amount.Size.Y);
            tile.AddChild(amount);
            var caption = spec.Label("reward.1.caption", TileArt(tiles[i]).Caption, rect.Size.X - 8);
            caption.FontSize = ReadingText.PhoneCaps;
            caption.Position = new Vector2(4, caption.Position.Y - origin.Y - 10); caption.Size = new Vector2(rect.Size.X - 8, caption.Size.Y);
            tile.AddChild(caption);
            canvas.AddChild(tile);
            if (tiles[i].Kind == "gold" && DoubleGold != null) OfferDoubleGold(canvas, rect, tiles[i].Amount, amount, caption);
        }
        var cards = mastery.Count > 0 || experience != null;
        if (tiles.Count == 0 && (Detail.Length > 0 || !cards))
        {
            var none = RoyalText.Serif(Detail.Length > 0 ? Detail : "No rewards this time.", 24, new Color("e6d9be"), 500);
            none.Align = HorizontalAlignment.Center;
            RoyalText.Place(canvas, none, 340, cards ? 286 : 320, 600, 40);
        }
        else if (advice)
        {
            // A defeat has no stars to show: its tally and the advice take their place under the title.
            var line = RoyalText.Serif(Detail, 20, new Color("e6d9be"), 500);
            line.Align = HorizontalAlignment.Center;
            RoyalText.Place(canvas, line, 340, 172, 600, 26);
            var tip = RoyalText.Paragraph(Advice, 20, new Color("f3d48a"), 500, HorizontalAlignment.Center);
            tip.Name = "DefeatAdvice";
            RoyalText.Place(canvas, tip, 330, 200, 620, 52);
            RoyalText.FitLines(tip, 2);
        }
        else if (Detail.Length > 0 && Goals == null)
        {
            var line = RoyalText.Serif(Detail, 18, new Color("e6d9be"), 500);
            line.Align = HorizontalAlignment.Center;
            RoyalText.Place(canvas, line, 340, 232, 600, 24);
        }
        // Mastery and the player's level share the row under the tiles: one card sits centred, two span the tile row.
        var slot = spec.Rect("mastery");
        if (tiles.Count == 0) slot.Position = new Vector2(slot.Position.X, 349);
        var paired = mastery.Count > 0 && experience != null;
        var row = new Rect2(tileRects[0].Position.X, slot.Position.Y, tileRects[3].End.X - tileRects[0].Position.X, slot.Size.Y);
        var masteryRect = paired ? new Rect2(row.Position, new Vector2(row.Size.X / 2 - 7, row.Size.Y)) : slot;
        var levelRect = paired ? new Rect2(row.Position.X + row.Size.X / 2 + 7, row.Position.Y, row.Size.X / 2 - 7, row.Size.Y) : slot;
        if (mastery.Count > 0)
        {
            var rect = masteryRect;
            var shift = rect.Position - spec.Rect("mastery").Position;
            canvas.AddChild(new Panel { Position = rect.Position, Size = rect.Size, MouseFilter = MouseFilterEnum.Ignore }.With(p => p.AddThemeStyleboxOverride("panel", RoyalKit.Slice("result-mastery", 12))));
            var portrait = spec.Rect("mastery.portrait");
            portrait.Position += shift;
            var top = mastery.OrderByDescending(m => m.Amount).First();
            var figure = new UnitFigure { Position = portrait.Position + new Vector2(10, -6), Size = portrait.Size - new Vector2(20, 0) };
            figure.SetUnit(GameData.TryGetUnit(top.ItemId));
            canvas.AddChild(figure);
            // The text centres between the portrait and the card's right edge, wherever the card sits.
            var textShift = (portrait.End.X + rect.End.X) / 2 - (spec.Rect("mastery.portrait").End.X + spec.Rect("mastery").End.X) / 2;
            var value = spec.Label("mastery.value", $"+{mastery.Sum(m => m.Amount):N0} XP", 200);
            value.Position += new Vector2(textShift, shift.Y - 4);
            canvas.AddChild(value);
            var masteryCaption = spec.Label("mastery.caption", "MASTERY", 200);
            masteryCaption.FontSize = ReadingText.PhoneCaps;
            masteryCaption.Position += new Vector2(textShift, shift.Y - 7);
            canvas.AddChild(masteryCaption);
        }
        if (experience != null) BuildLevelCard(canvas, levelRect, experience.Amount);

        // The pair sits on the plate's painted buttons, gold to leave and steel to try again, and reads as a pair:
        // one capitals size on one line, each button's icon and words centred together.
        LeaveButton = MapNavigation.Fixed(spec.Rect("button.back"), () => Leave?.Invoke(), LeaveText, gold: true, size: ActionSize);
        canvas.AddChild(LeaveButton);
        RetryButton = RoyalButton.Over(spec.Rect("button.restart"), RetryText, () => Retry?.Invoke(), 8);
        var retry = RoyalText.Caps(RetryText, ActionSize, new Color("fff1d0"), 700);
        var cost = RetryFoodCost > 0 ? RoyalText.Caps($"{RetryFoodCost} food", 18, new Color("f3d48a"), 700) : null;
        RetryButton.Arrange(retry, RoyalKit.Texture(RetryIcon), new Vector2(28, 28), cost, RoyalKit.Texture("icon-wheat"), new Vector2(38, 32));
        canvas.AddChild(RetryButton);
    }

    private const int ActionSize = 22;
    private static readonly Color StarDim = new(.22f, .2f, .2f, .85f);

    /// <summary>
    /// The goals under the stars, one small star and a short label each: gold for a goal met this battle, faint for
    /// one the stage already held from an earlier run, dark for one still to earn.
    /// </summary>
    private void BuildGoalLine(Control canvas)
    {
        var row = new HBoxContainer { Name = "ResultGoals", MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 6);
        for (var i = 0; i < Goals.Length; i++)
        {
            var goal = Goals[i];
            if (i > 0) row.AddChild(new Control { CustomMinimumSize = new Vector2(18, 0), MouseFilter = MouseFilterEnum.Ignore });
            var tint = goal.Met ? Colors.White : goal.Held ? new Color(1, 1, 1, .55f) : StarDim;
            row.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = RoyalKit.Texture("result-star"), CustomMinimumSize = new Vector2(22, 22), SelfModulate = tint,
                SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
            var label = new Label { Text = goal.Label, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeFontOverride("font", RoyalFonts.Body(500));
            label.AddThemeFontSizeOverride("font_size", ReadingText.PhoneBody);
            label.AddThemeColorOverride("font_color", goal.Met ? new Color("f6e6c3") : new Color("a39a8c"));
            label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .55f));
            label.AddThemeConstantOverride("shadow_offset_y", 1);
            row.AddChild(label);
        }
        RoyalText.Place(canvas, row, 290, 229, 702, 26);
    }

    /// <summary>The whole gold tile is the button (a fingertip's size): its caption offers ×2 for an ad, then says it's done.</summary>
    private void OfferDoubleGold(Control canvas, Rect2 rect, int gold, RoyalLabel amount, RoyalLabel caption)
    {
        caption.Text = "×2 WITH AD";
        caption.Ink = new Color("f3d48a");
        RoyalButton button = null;
        button = RoyalButton.Over(rect, "Watch an ad to double the gold", async () =>
        {
            button.Disabled = true;
            caption.Text = "AD PLAYING";
            if (await DoubleGold())
            {
                amount.Text = $"+{gold * 2:N0}";
                caption.Text = "DOUBLED";
                return;
            }
            caption.Text = "×2 WITH AD";
            button.Disabled = false;
        }, 12);
        button.Name = "DoubleGold";
        canvas.AddChild(button);
    }

    /// <summary>The player's level: its medallion, the XP this battle paid and the bar toward the next level.</summary>
    private void BuildLevelCard(Control canvas, Rect2 rect, int gained)
    {
        var state = GameState.Instance;
        var level = state.PlayerLevel;
        var levelledUp = PlayerLevelCatalog.LevelForXP(state.PlayerXP - gained) < level;
        var progress = state.IsMaxPlayerLevel ? 1f : state.PlayerXPIntoLevel / (float)Mathf.Max(1, state.PlayerXPForNextLevel);
        var unlocks = string.Join(" · ", PlayerLevelCatalog.Unlocks(level).Select(u => u.Label.ToLowerInvariant()));
        var card = new Panel { Name = "LevelCard", Position = rect.Position, Size = rect.Size, MouseFilter = MouseFilterEnum.Pass,
            TooltipText = levelledUp ? $"Level {level} reached · reward ready on the level track{(unlocks.Length > 0 ? $" · {unlocks}" : "")}"
                : state.IsMaxPlayerLevel ? $"Level {level} · highest level" : $"Level {level} · {state.PlayerXPIntoLevel:N0} / {state.PlayerXPForNextLevel:N0} XP" };
        card.AddThemeStyleboxOverride("panel", RoyalKit.Slice("result-mastery", 12));
        canvas.AddChild(card);
        var medallion = new LevelMedallion { Level = level, Progress = progress, Lit = levelledUp, Position = new Vector2(18, 11), Size = new Vector2(87, 87) };
        card.AddChild(medallion);
        var left = 118f; var width = rect.Size.X - left - 18;
        var value = RoyalText.Serif($"+{gained:N0} XP", 34, new Color("f9ecce"));
        value.Align = HorizontalAlignment.Center;
        RoyalText.Place(card, value, left, 12, width, 40);
        card.AddChild(new Panel { Position = new Vector2(left + 8, 58), Size = new Vector2(width - 16, 12), MouseFilter = MouseFilterEnum.Ignore }
            .With(p => p.AddThemeStyleboxOverride("panel", RoyalKit.Slice("ach-track", 7, 5, 7, 5))));
        if (progress > 0)
            card.AddChild(new Panel { Position = new Vector2(left + 10, 60), Size = new Vector2(Mathf.Max(10, (width - 20) * progress), 8), MouseFilter = MouseFilterEnum.Ignore }
                .With(p => p.AddThemeStyleboxOverride("panel", RoyalKit.Slice("ach-fill-gold", 5, 3, 5, 3))));
        var caption = RoyalText.Caps(levelledUp ? $"LEVEL UP · {level}" : $"LEVEL {level}", levelledUp ? 16 : 14,
            levelledUp ? new Color("f6d98f") : new Color("c8bca7"), levelledUp ? 700 : 550);
        caption.Align = HorizontalAlignment.Center;
        RoyalText.Place(card, caption, left, 74, width, 24);
        if (!levelledUp || (GameState.Instance?.ReducedMotion ?? false)) return;
        medallion.PivotOffset = medallion.Size / 2;
        var pulse = medallion.CreateTween().SetLoops(2);
        pulse.TweenProperty(medallion, "scale", new Vector2(1.12f, 1.12f), .28f).SetDelay(.45f).SetTrans(Tween.TransitionType.Sine);
        pulse.TweenProperty(medallion, "scale", Vector2.One, .32f).SetTrans(Tween.TransitionType.Sine);
    }

    public void Appear()
    {
        if (GameState.Instance?.ReducedMotion ?? false) return;
        Modulate = new Color(1, 1, 1, 0);
        var board = GetChild<Control>(1);
        board.PivotOffset = new Vector2(641, 360);
        board.Scale = new Vector2(.94f, .94f);
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(this, "modulate:a", 1f, .35f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(board, "scale", Vector2.One, .4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }
}
