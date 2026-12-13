using System.Linq;
using Godot;

/// <summary>
/// Prepare for battle, on the approved concept: the mission card (leader, battlefield, objective
/// and victory reward), the squad and spells going into battle, and Deploy with its food cost.
/// </summary>
public partial class LoadoutMenu : RoyalScreen
{
    private StageDefinition _stage;
    private RoyalButton _deployButton;
    private bool _deployPending;

    public LoadoutMenu() { PlateName = "preparation"; Veil = Colors.Transparent; }

    private static RoyalSpec Spec => RoyalSpec.For("preparation");

    /// <summary>
    /// The stage's second and third stars under the objective (the first is winning, which the objective states): a
    /// star lit where the stage already holds it, and the goal in short. The tip names all three in full.
    /// </summary>
    private Control GoalRow(Vector2 at, float width)
    {
        var goals = StageGoals.For(_stage.StageNumber);
        var held = GameState.Instance.GetStageGoals(_stage.StageNumber);
        var labels = StageGoals.Labels(goals);
        var row = new HBoxContainer { Name = "StageGoals", Position = at, Size = new Vector2(width, 26), MouseFilter = MouseFilterEnum.Pass,
            TooltipText = $"Stars: {labels[0]} · {labels[1]} · {labels[2]}" };
        row.AddThemeConstantOverride("separation", 5);
        void Goal(int flag, string text)
        {
            if (row.GetChildCount() > 0) row.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0), MouseFilter = MouseFilterEnum.Ignore });
            row.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = RoyalKit.Texture("result-star"), CustomMinimumSize = new Vector2(22, 22), SizeFlagsVertical = SizeFlags.ShrinkCenter,
                SelfModulate = (held & flag) != 0 ? Colors.White : new Color(.25f, .2f, .16f, .55f), MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = TextureFilterEnum.LinearWithMipmaps });
            var label = RoyalText.Paragraph(text, 15, new Color("31261b"));
            label.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            label.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(label);
        }
        Goal(StageGoals.Swift, $"Under {StageGoals.Clock(goals.SwiftSeconds)}");
        Goal(StageGoals.Challenge, StageGoals.ShortLabels(goals)[2]);
        return row;
    }

    public override void _Process(double delta)
    {
        if (_deployButton == null) return;
        var ready = GameState.Instance.CanStartCampaignBattle(_stage.StageNumber, out var reason);
        _deployButton.Disabled = _deployPending || SceneRouter.Instance.IsTransitioning || !ready;
        _deployButton.TooltipText = ready ? $"Deploy · {GameState.Instance.GetStageEntryFoodCost(_stage.StageNumber)} food" : reason;
    }

    protected override void Build()
    {
        _stage = GameData.GetStage(Mathf.Clamp(GameState.Instance.SelectedStage, 1, GameState.Instance.MaxStage));
        var spec = Spec;
        var layer = Layer("Live");
        var state = GameState.Instance;
        layer.AddChild(spec.Label("title", "Prepare for battle", 400));
        layer.AddChild(RoyalButton.Over(spec.Rect("close"), "Close panel", Close, 8));

        // Mission card.
        var ink = new Color("120a06");
        var leader = AdventureMapCatalog.Leader(_stage.StageNumber);
        var route = RouteCatalog.Get(_stage.MapId);
        var boss = state.IsAdventureBoss(_stage.StageNumber);
        var kicker = spec.Label("mission.kicker", boss ? "DEFEAT THE ZONE BOSS" : "CHALLENGE THE LEADER", 300, new Color("32271e"));
        kicker.ShadowOffset = Vector2.Zero; layer.AddChild(kicker);
        // The concept shows the rival standing on the parchment: the stage's toughest enemy.
        var portraitRect = spec.Rect("mission.portrait");
        var champion = _stage.Waves.SelectMany(wave => wave.Entries).Select(entry => GameData.TryGetUnit(entry.UnitId))
            .Where(unit => unit != null).OrderByDescending(unit => unit.MaxHealth).FirstOrDefault();
        if (champion != null)
        {
            var figure = new UnitFigure { Position = portraitRect.Position + new Vector2(portraitRect.Size.X * .42f, 4), Size = new Vector2(portraitRect.Size.X * .56f, portraitRect.Size.Y - 6) };
            figure.SetUnit(champion);
            figure.TooltipText = champion.DisplayName;
            layer.AddChild(figure);
        }
        var name = spec.Label("mission.leader", leader.Title, portraitRect.Position.X + portraitRect.Size.X * .42f - spec.Number("mission.leader", "pen_x", 87), ink);
        // A long name and title keep to the parchment at the phone floor by dropping the title ("Ashen King the Hollow Crown" → "Ashen King").
        var epithet = leader.Title.IndexOf(" the ", System.StringComparison.Ordinal);
        if (epithet > 0 && name.TextWidth(name.FittedSize()) > name.Size.X) name.Text = leader.Title[..epithet];
        name.ShadowOffset = Vector2.Zero; layer.AddChild(name);
        layer.AddChild(RoyalKit.Image("prep-skull-shield", spec.Rect("mission.badge")));
        var picture = spec.Rect("mission.picture");
        layer.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, ClipContents = true,
            Texture = MissionPicture(), Position = picture.Position, Size = picture.Size, MouseFilter = MouseFilterEnum.Ignore });
        layer.AddChild(RoyalButton.Over(picture, "Encounter briefing", () => EncounterBriefing.Show(this, _stage), 6));
        layer.AddChild(RoyalKit.Image("icon-crossed-swords", spec.Rect("mission.objective.icon")));
        var objectiveTitle = spec.Label("mission.objective.title", boss ? $"DEFEAT {leader.Title.ToUpperInvariant()}" : "DESTROY THE GATEHOUSE", 320, new Color("1e1710"));
        // A long leader's name keeps to the panel at the phone floor; the kicker above already names the boss.
        if (objectiveTitle.TextWidth(ReadingText.PhoneCaps) > objectiveTitle.Size.X) objectiveTitle.Text = "DEFEAT THE ZONE BOSS";
        objectiveTitle.ShadowOffset = Vector2.Zero; layer.AddChild(objectiveTitle);
        var line = RoyalText.Paragraph("", 15, new Color("31261b"), 410);
        line.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        line.Position = new Vector2(spec.Number("mission.objective.line.1", "pen_x", 133), spec.Number("mission.objective.line.1", "baseline", 498) - 15);
        line.Size = new Vector2(spec.Rect("panel.mission").End.X - line.Position.X - 14, 44);
        // Where on one line, the briefing hint on the other: long zone and stage names drop the zone (the map shows it).
        var where = $"{route.Title} · Stage {_stage.StageNumber} · {_stage.StageName}";
        if (line.GetThemeFont("font").GetStringSize(where, fontSize: ReadingText.PhoneBody).X > line.Size.X)
            where = $"Stage {_stage.StageNumber} · {_stage.StageName}";
        line.Text = where;
        line.AddThemeConstantOverride("line_spacing", -2);
        RoyalText.FitLines(line, 1);
        layer.AddChild(line);
        layer.AddChild(GoalRow(new Vector2(line.Position.X, line.Position.Y + 24), line.Size.X));
        layer.AddChild(RoyalKit.Image("coin-heap", spec.Rect("mission.reward.coins")));
        layer.AddChild(spec.Label("mission.reward.caption", "VICTORY REWARD", 200));
        var reward = _stage.RewardFood > 0 ? $"{_stage.RewardGold:N0} GOLD · {_stage.RewardFood} FOOD" : $"{_stage.RewardGold:N0} GOLD";
        layer.AddChild(spec.Label("mission.reward.value", reward, 230));

        // Warband.
        layer.AddChild(spec.Label("warband.title", "Your Warband", 240));
        var edit = RoyalButton.Over(spec.Rect("button.edit"), "Edit squad", () => SceneRouter.Instance.GoToShop(0), 6);
        edit.Arrange(spec.Label("button.edit.label", "Edit squad", 120), RoyalKit.Texture("icon-quill"), spec.Rect("button.edit.icon").Size, gap: 10);
        layer.AddChild(edit);
        var units = state.GetActiveDeckUnits().ToArray();
        var spells = state.GetActiveDeckSpells().ToArray();
        string[] tints = { "warm", "cool", "gold", "cool", "warm", "cool" };
        for (var i = 0; i < 6; i++)
        {
            var key = $"card.{i + 1}";
            var rect = spec.Rect(key);
            // Units and spells share the loadout; a card past the units' room is held by a spell.
            if (i >= units.Length) { layer.AddChild(EmptySlot(rect, i >= state.LoadoutSizeLimit - spells.Length)); continue; }
            var unit = units[i];
            // Squad cards are display-only: the squad is edited in the armory.
            var card = new Panel { Position = rect.Position, Size = rect.Size, MouseFilter = MouseFilterEnum.Pass,
                TooltipText = $"{unit.DisplayName} · Level {state.GetUnitLevel(unit.Id)} · {unit.Cost} courage" };
            card.AddThemeStyleboxOverride("panel", RoyalKit.Slice("prep-card-" + tints[i], 10, 10, 10, 54));
            var art = spec.Rect(key + ".art");
            var figure = new UnitFigure { Position = art.Position - rect.Position + new Vector2(2, 4), Size = art.Size - new Vector2(4, 4) };
            figure.SetUnit(unit);
            card.AddChild(figure);
            var icon = spec.Rect(key + ".icon");
            card.AddChild(RoyalKit.Image("prep-class-sword", new Rect2(icon.Position - rect.Position, icon.Size)));
            card.AddChild(RoyalKit.Image(UnitClassIcon.For(unit), new Rect2(icon.Position - rect.Position + new Vector2(7, 7), icon.Size - new Vector2(14, 14))));
            // A name like "Greatswordsman" can't fit the card at a size a phone reads, so the card shows the unit's
            // level as Endless's warband cards do; the figure shows who it is and the name stays in the hint.
            var label = spec.Label(key + ".name", $"Lv {state.GetUnitLevel(unit.Id)}", rect.Size.X - 8);
            label.Position -= rect.Position;
            card.AddChild(label);
            card.AccessibilityName = card.TooltipText;
            layer.AddChild(card);
        }

        // Spells.
        layer.AddChild(RoyalKit.Image("icon-book-small", spec.Rect("spells.icon")));
        layer.AddChild(spec.Label("spells.label", "EQUIPPED SPELLS", 220));
        var first = spec.Rect("spell.1");
        var pitch = spec.Has("spell.2") ? spec.Rect("spell.2").Position.X - first.Position.X : 80;
        for (var i = 0; i < 5; i++)
        {
            var rect = new Rect2(first.Position + new Vector2(i * pitch, 0), first.Size);
            var held = i >= spells.Length && i >= state.LoadoutSizeLimit - units.Length;
            Control slot;
            if (i < spells.Length)
            {
                // Spell slots are display-only like the squad cards: spells are read in the armory.
                var spell = spells[i];
                slot = new Panel { Position = rect.Position, Size = rect.Size, MouseFilter = MouseFilterEnum.Pass,
                    TooltipText = $"{spell.DisplayName} · Level {state.GetSpellLevel(spell.Id)}" };
                slot.AddThemeStyleboxOverride("panel", RoyalKit.Slice("prep-spell-slot", 10));
                slot.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    Texture = ResourceLoader.Exists($"res://assets/ui/royal/items/{spell.Id}.png") ? RoyalArt.Load($"res://assets/ui/royal/items/{spell.Id}.png") : UiArtLoader.TryLoadSpellIcon(spell),
                    Position = new Vector2(6, 6), Size = rect.Size - new Vector2(12, 12), MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
            }
            else
            {
                var empty = RoyalButton.Over(rect, held ? "Used by a unit" : "Empty spell slot", null, 6);
                empty.SetStates(RoyalKit.Slice("prep-spell-slot", 10), 6);
                empty.Disabled = true;
                if (held) empty.AddChild(RoyalKit.Image("tab-warband", new Rect2(rect.Size / 2 - new Vector2(14, 14), new Vector2(28, 28)), new Color(1, 1, 1, .4f)));
                slot = empty;
            }
            var pip = spec.Rect("spell.1.pip");
            slot.AddChild(RoyalKit.Image("prep-spell-pip", new Rect2(pip.Position - first.Position, pip.Size)));
            layer.AddChild(slot);
        }

        // Deploy.
        var deployRect = spec.Rect("button.deploy");
        var deploy = RoyalButton.Over(deployRect, "Deploy", () =>
        {
            if (_deployPending || SceneRouter.Instance.IsTransitioning) return;
            if (!GameState.Instance.TrySpendStageEntryFood(_stage.StageNumber, out _)) return;
            _deployPending = true;
            _deployButton.Disabled = true;
            GameState.Instance.PrepareCampaignBattle();
            SceneRouter.Instance.GoToBattle();
        }, 8);
        deploy.SetGlyph(RoyalKit.Texture("icon-roast"), new Rect2(spec.Rect("button.deploy.icon").Position - deployRect.Position, spec.Rect("button.deploy.icon").Size));
        var deployLabel = spec.Label("button.deploy.label", "Deploy", 140);
        deployLabel.Ink = new Color("1a0e06"); deployLabel.ShadowInk = new Color(1, .95f, .8f, .3f);
        deployLabel.Position -= deployRect.Position;
        deploy.SetCaption(deployLabel, new Rect2(deployLabel.Position, deployLabel.Size));
        deploy.AddChild(RoyalKit.Image("icon-star-small", new Rect2(spec.Rect("button.deploy.cost.icon").Position - deployRect.Position, spec.Rect("button.deploy.cost.icon").Size)));
        var cost = spec.Label("button.deploy.cost", $"{state.GetStageEntryFoodCost(_stage.StageNumber)} FOOD", 120);
        cost.Ink = new Color("1e1107"); cost.ShadowInk = deployLabel.ShadowInk;
        cost.Position -= deployRect.Position;
        deploy.AddChild(cost);
        var canDeploy = state.CanStartCampaignBattle(_stage.StageNumber, out var reason);
        deploy.Disabled = !canDeploy;
        deploy.TooltipText = canDeploy ? $"Deploy · {state.GetStageEntryFoodCost(_stage.StageNumber)} food" : reason;
        _deployButton = deploy;
        layer.AddChild(deploy);
    }

    /// <summary>The battlefield the stage is fought on, from its zone's backdrop; the concept gatehouse otherwise.</summary>
    private Texture2D MissionPicture()
    {
        var path = $"res://assets/ui/royal/missions/{_stage.MapId}.png";
        return ResourceLoader.Exists(path) ? RoyalArt.Load(path) : null;
    }

    /// <summary>An open card, or one held by a spell (units and spells share the loadout).</summary>
    private static Control EmptySlot(Rect2 rect, bool heldBySpell)
    {
        var panel = new Panel { Position = rect.Position, Size = rect.Size, MouseFilter = MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", RoyalKit.Slice("prep-card-cool", 10, 10, 10, 54).Tinted(heldBySpell ? new Color(.3f, .3f, .34f) : new Color(.45f, .45f, .5f)));
        var mark = new Rect2(rect.Size.X / 2 - 17, rect.Size.Y / 2 - 40, 34, 34);
        panel.AddChild(heldBySpell ? RoyalKit.Image("tab-spells", mark, new Color(1, 1, 1, .4f)) : RoyalKit.Image("empty-plus", mark));
        return panel;
    }
}
