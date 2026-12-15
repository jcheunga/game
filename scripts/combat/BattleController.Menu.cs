using Godot;
using System;
using System.Linq;

public partial class BattleController
{
    private HBoxContainer _goldReadout;
    private PanelContainer _goldFrame;
    private Label _goldAmount;
    private Button _hudSettingsButton;
    private RoyalButton _restartButton, _resumeButton;
    private RealmModal _battleSettingsModal;
    private CanvasLayer _battleSettingsLayer;
    private Control _battleHudRoot;
    private Action _hudLayout;
    private bool _restartPending;

    private TextureRect _hudBanner;

    // The clean-steel concept HUD: banner and the courage and mana plates at the top left, the gold plaque and pause
    // button at the top right, and the card dock at the bottom centre.
    private void BuildCompactHud(Control root)
    {
        _battleHudRoot = root;
        var spec = RoyalSpec.For("battle");
        _topHudPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _topHudPanel.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        root.AddChild(_topHudPanel);
        var meters = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(480, 160) };
        _topHudPanel.AddChild(meters);
        RoyalMeter Meter(string key, string plate, string fill, string name, string icon)
        {
            var rect = spec.Rect(key);
            var iconRect = spec.Rect(key + ".icon");
            var track = spec.Rect(key + ".track");
            var meter = new RoyalMeter { Plate = plate, FillKit = fill, Position = rect.Position, Size = rect.Size, TooltipText = name, AccessibilityName = name,
                Track = new Rect2(track.Position - rect.Position + new Vector2(4, 4), track.Size - new Vector2(8, 8)),
                ValueRight = spec.Number(key + ".value", "x", rect.End.X - 30) - rect.Position.X, ValueBaseline = spec.Number(key + ".value", "baseline", 30) - rect.Position.Y,
                ValueSize = (int)spec.Number(key + ".value", "size", 20), MouseFilter = Control.MouseFilterEnum.Pass,
                IconKit = icon, IconRect = new Rect2(iconRect.Position - rect.Position - new Vector2(2, 2), iconRect.Size + new Vector2(4, 4)) };
            meter.Setup(Colors.White, Colors.White, "");
            meters.AddChild(meter);
            return meter;
        }
        // Courage (troops) takes the concept's long top plate and mana (magic) the one below it; the war
        // wagon's health is drawn on the wagon itself. Mana is blue, so courage fills amber like its flame.
        _courageBar = Meter("courage", "hud-hull", "hud-fill-courage-ember", "Courage", "hud-flame");
        _manaBar = Meter("mana", "hud-courage", "hud-fill-mana", "Mana", "hud-mana");
        _hudBanner = RoyalKit.Image("hud-banner", spec.Rect("banner"));
        meters.AddChild(_hudBanner);
        BuildGoalTracker(meters);

        _goldReadout = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _goldReadout.AddThemeConstantOverride("separation", 14);
        var coin = spec.Rect("gold.icon");
        _goldReadout.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = RoyalKit.Texture("hud-coin"), CustomMinimumSize = coin.Size + new Vector2(6, 6), MouseFilter = Control.MouseFilterEnum.Ignore });
        _goldAmount = new Label { VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _goldAmount.AddThemeFontOverride("font", RoyalFonts.Body(500));
        _goldAmount.AddThemeFontSizeOverride("font_size", (int)spec.Number("gold.value", "size", 27));
        _goldAmount.AddThemeColorOverride("font_color", new Color("f6e6c3"));
        _goldAmount.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .6f));
        _goldAmount.AddThemeConstantOverride("shadow_offset_y", 1);
        _goldReadout.AddChild(_goldAmount);
        _goldFrame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var plaque = RoyalKit.Slice("hud-gold", 20, 8, 30, 8);
        plaque.ContentMarginLeft = coin.Position.X - spec.Rect("gold").Position.X - 3; plaque.ContentMarginRight = 26;
        plaque.ContentMarginTop = plaque.ContentMarginBottom = 0;
        _goldFrame.AddThemeStyleboxOverride("panel", plaque);
        root.AddChild(_goldFrame); _goldFrame.AddChild(_goldReadout);
        var pause = new RoyalButton { AccessibilityName = "Battle menu [Escape]", TooltipText = "Battle menu [Escape]", MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        pause.SetStates(RoyalKit.Slice("hud-pause", 14), 8);
        pause.Pressed += TogglePause;
        var icon = spec.Rect("button.pause.icon");
        pause.SetGlyph(RoyalKit.Texture("hud-pause-icon"), new Rect2(icon.Position - spec.Rect("button.pause").Position - new Vector2(2, 2), icon.Size + new Vector2(4, 4)));
        _hudSettingsButton = pause; root.AddChild(pause);

        _statusLabel = new Label { Visible = false };
        root.AddChild(_statusLabel);
        _fpsLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _fpsLabel.AddThemeFontSizeOverride("font_size", 14); root.AddChild(_fpsLabel);
    }

    private PanelContainer _cardDock;

    private void ConfigureCompactHudLayout(PanelContainer cards, HBoxContainer row)
    {
        _cardDock = cards;
        var spec = RoyalSpec.For("battle");
        // No tray or outer border: the cards stand on the field by themselves, each with its own rim and glass face.
        var dock = new StyleBoxEmpty();
        dock.ContentMarginLeft = dock.ContentMarginRight = 9; dock.ContentMarginTop = 9; dock.ContentMarginBottom = 11;
        cards.AddThemeStyleboxOverride("panel", dock);
        row.AddThemeConstantOverride("separation", 13);
        _hudLayout = () =>
        {
            if (!IsInstanceValid(_battleHudRoot)) return;
            var scale = _battleHudRoot.Scale.X;
            var size = GetViewportRect().Size / scale;
            var left = (SafeAreaService.Instance?.MarginLeft ?? 0) / scale;
            var right = (SafeAreaService.Instance?.MarginRight ?? 0) / scale;
            var top = (SafeAreaService.Instance?.MarginTop ?? 0) / scale;
            var bottom = (SafeAreaService.Instance?.MarginBottom ?? 0) / scale;
            _topHudPanel.Position = new Vector2(left, top); _topHudPanel.Size = new Vector2(480, 160);
            var gold = spec.Rect("gold");
            _goldFrame.Size = new Vector2(Mathf.Max(gold.Size.X, _goldReadout.GetCombinedMinimumSize().X + 60), gold.Size.Y);
            _goldFrame.Position = new Vector2(size.X - right - (1280 - gold.End.X) - _goldFrame.Size.X, top + gold.Position.Y);
            var pause = spec.Rect("button.pause");
            _hudSettingsButton.Position = new Vector2(size.X - right - (1280 - pause.Position.X), top + pause.Position.Y); _hudSettingsButton.Size = pause.Size;
            _fpsLabel.Position = new Vector2(size.X - right - 100, top + 64); _fpsLabel.Size = new Vector2(100, 20);
            var veil = _pauseOverlay.GetChildren().OfType<ColorRect>().FirstOrDefault();
            if (veil != null) veil.CustomMinimumSize = size;
            // Cards keep the concept's 119 x 131 size and 132 px pitch while they fit, then share the width.
            var count = row.GetChildCount();
            var available = size.X - left - right - 40;
            var pitch = Mathf.Min(132, (available - 18) / Mathf.Max(1, count));
            var cardWidth = pitch - 13;
            var cardHeight = Mathf.Round(cardWidth * 131 / 119f);
            foreach (var child in row.GetChildren().OfType<Control>()) child.CustomMinimumSize = new Vector2(cardWidth, cardHeight);
            // The cards already shrink to fit, so the row never scrolls; the dock wraps the row's real size so
            // no card edge is clipped.
            if (row.GetParent() is ScrollContainer scroller)
            {
                // The theme's scrollers keep a right gutter for a scrollbar; this one never scrolls, so drop it.
                scroller.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
                scroller.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
                scroller.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
                scroller.CustomMinimumSize = Vector2.Zero;
            }
            var rowSize = row.GetCombinedMinimumSize();
            var width = rowSize.X + 18;
            var height = rowSize.Y + 20;
            // The cards stand as far off the bottom edge as the courage plate stands off the top one. The dock
            // has no tray now, so the gap is measured to the cards themselves, not to the dock's own margin.
            var edge = spec.Rect("courage").Position.Y;
            cards.Position = new Vector2((size.X - width) / 2, size.Y - bottom - (edge - dock.ContentMarginBottom) - height);
            cards.Size = new Vector2(width, height);
            LayoutCaravanSpellButton(cards, cardWidth, cardHeight, size.X - right);
            LayoutOrderButton(cards, cardWidth, cardHeight, left);
            // Settings open on their own layer at the canvas's own scale, not the HUD's.
            _battleSettingsModal?.FitToArea(GetViewportRect().Size);
        };
        GetViewport().SizeChanged += _hudLayout;
        _hudLayout();
        _mobileResize?.Invoke();
    }

    private void BuildBattleMenu(Control root)
    {
        _pauseOverlay = new CenterContainer { Visible = false, ZIndex = 100 };
        root.AddChild(_pauseOverlay); _pauseOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var veil = new ColorRect { Color = new Color("081018ac"), MouseFilter = Control.MouseFilterEnum.Stop };
        _pauseOverlay.AddChild(veil); veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var card = new PanelContainer { CustomMinimumSize = new Vector2(460, 0) };
        card.AddThemeStyleboxOverride("panel", new ModalSurface(ModalMaterial.Wood, 18)); _pauseOverlay.AddChild(card);
        var stack = new VBoxContainer(); stack.AddThemeConstantOverride("separation", 10); card.AddChild(stack);
        // The result board's engraved gold title, its cap band centred in the header.
        var title = RoyalText.Title("Battle paused", 32);
        title.AllCaps = true; title.Align = HorizontalAlignment.Center; title.CustomMinimumSize = new Vector2(0, 54);
        stack.AddChild(title);
        // The result board's pair, stacked: gold to go on, steel for everything else.
        _resumeButton = PauseAction(stack, "Resume", "icon-swords-dark", TogglePause, gold: true);
        _restartButton = PauseAction(stack, "Restart", "icon-restart", TryRestartBattle);
        StyleRestartButton(_restartButton);
        PauseAction(stack, "Game settings", "icon-tools", OpenBattleSettings);
        PauseAction(stack, "Battle guide", "icon-open-book", OpenCombatGuide);
        PauseAction(stack, "Quit battle", "icon-quit", RetreatToMap);
        BuildDeveloperBattleTools(stack);
    }

    private static SliceStyle _pauseGold, _pauseSteel;

    /// <summary>A button of the result board, cut from its plate: the gold one or the steel one.</summary>
    private static SliceStyle ResultSurface(bool gold)
    {
        SliceStyle Cut(string key)
        {
            var plate = RoyalArt.Plate("victory");
            return new SliceStyle(plate, RoyalSpec.For("victory").Rect(key), RoyalArt.Density(plate), 24, 24, 24, 24, 0, 0);
        }
        return gold ? _pauseGold ??= Cut("button.back") : _pauseSteel ??= Cut("button.restart");
    }

    /// <summary>
    /// A pause-menu action in the result board's style: its painted surface, with the icon and engraved capitals
    /// centred together on it. 60 HUD units tall is a full fingertip (72 px) once the HUD's scale is applied.
    /// </summary>
    private RoyalButton PauseAction(Container parent, string text, string glyph, Action action, bool gold = false, float height = 60, int size = 22)
    {
        var button = new RoyalButton { CustomMinimumSize = new Vector2(0, height), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AccessibilityName = text, TooltipText = text, FocusMode = Control.FocusModeEnum.All, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        button.SetStates(ResultSurface(gold), 8);
        button.SetMeta("pause_gold", gold); button.SetMeta("pause_glyph", glyph ?? ""); button.SetMeta("pause_size", size);
        button.Pressed += action;
        SetPauseCaption(button, text);
        // The container sizes the button, so its row is laid out again whenever that size changes.
        button.Resized += () => SetPauseCaption(button, button.Text, button.GetMeta("pause_price", "").AsString());
        parent.AddChild(button);
        return button;
    }

    private static void SetPauseCaption(RoyalButton button, string text, string price = "")
    {
        button.Text = text; button.SetMeta("pause_price", price);
        if (button.Size.X <= 0) return;
        var gold = button.GetMeta("pause_gold").AsBool();
        var glyph = button.GetMeta("pause_glyph").AsString();
        var label = RoyalText.Caps(text, button.GetMeta("pause_size").AsInt32(), gold ? new Color("1e0f04") : new Color("fff1d0"), 700);
        var side = Mathf.Round(button.Size.Y * .47f);
        button.Arrange(label, glyph.Length > 0 ? RoyalKit.Texture(glyph) : null, new Vector2(side, side),
            price.Length > 0 ? RoyalText.Caps(price, 18, new Color("f3d48a"), 700) : null, price.Length > 0 ? RoyalKit.Texture("icon-wheat") : null, new Vector2(38, 32));
        // Dark lettering pressed into gold keeps a faint light edge below it instead of a dark drop shadow.
        if (gold) { label.ShadowOffset = new Vector2(0, 1); label.ShadowInk = new Color(1f, .92f, .7f, .35f); }
    }

    /// <summary>What a restart charges: a campaign stage's entry (a replay's once it is won), the authored entry in the
    /// tower and events, nothing in boss rush. TryRestartBattle charges through the same GameState methods.</summary>
    private int RestartFoodCost => IsBossRushMode ? 0
        : IsCampaignMode ? GameState.Instance.GetStageEntryFoodCost(_stage)
        : GameState.Instance.GetBattleRestartFoodCost(_stage);

    private void StyleRestartButton(RoyalButton button)
    {
        var cost = RestartFoodCost;
        var shared = IsLanRaceMode || IsOnlineRoomMode;
        SetPauseCaption(button, shared ? "Restart unavailable" : "Restart", shared || cost <= 0 ? "" : $"{cost} food");
        button.TooltipText = shared ? "Shared matches cannot be restarted individually." : $"Restart this battle · {cost} rations";
        button.AccessibilityName = $"Restart battle, {cost} rations";
        button.Disabled = _restartPending || shared || GameState.Instance.Food < cost;
    }

    /// <summary>The same price on the legacy end panel's plain button.</summary>
    private void StyleRestartButton(Button button)
    {
        var cost = RestartFoodCost;
        button.Text = $"Restart  ·  {cost}";
        button.SetMeta("painted_resource_icon", true); button.Icon = HomeMapArt.Icon("food");
        button.IconAlignment = HorizontalAlignment.Right; button.AddThemeConstantOverride("icon_max_width", 28);
        button.TooltipText = $"Restart this battle · {cost} rations";
        button.AccessibilityName = $"Restart battle, {cost} rations";
        button.Disabled = _restartPending || IsLanRaceMode || IsOnlineRoomMode || GameState.Instance.Food < cost;
    }

    private void RefreshRestartAvailability()
    {
        if (_restartButton != null)
            _restartButton.Disabled = _restartPending || IsLanRaceMode || IsOnlineRoomMode || GameState.Instance.Food < RestartFoodCost;
        if (IsInstanceValid(_royalResult) && !IsLanRaceMode && !IsOnlineRoomMode)
            _royalResult.RetryButton.Disabled = _restartPending || GameState.Instance.Food < RestartFoodCost;
    }

    private void TryRestartBattle()
    {
        if (_restartPending || SceneRouter.Instance.IsTransitioning || IsLanRaceMode || IsOnlineRoomMode || _endlessCheckpointActive) return;
        var state = GameState.Instance;
        string message;
        var paid = IsBossRushMode?state.PrepareBossRush(out message):IsCampaignMode ? state.TrySpendStageEntryFood(_stage, out message) : state.TrySpendBattleRestartFood(_stage, out message);
        if (!paid)
        {
            RefreshRestartAvailability();
            return;
        }
        _restartPending = true; _restartButton.Disabled = true; _endPrimaryButton.Disabled = true; if (IsInstanceValid(_royalResult)) _royalResult.RetryButton.Disabled = true;
        CancelCardDrag(); _battlePaused = true; GetTree().Paused = false; ResetBattleSpeed();
        // Freeze the departing simulation while the scene transition runs.
        SceneRouter.Instance.RetryBattle();
    }

    private void OpenBattleSettings()
    {
        if (_battleSettingsModal != null || !_battlePaused) return;
        _pauseOverlay.Hide();
        _battleSettingsLayer = new CanvasLayer { Layer = 100, Name = "BattleSettingsLayer", ProcessMode = ProcessModeEnum.Always };
        AddChild(_battleSettingsLayer);
        _battleSettingsModal = new RealmModal { ProcessMode = ProcessModeEnum.Always };
        _battleSettingsLayer.AddChild(_battleSettingsModal);
        _battleSettingsModal.Closed = CloseBattleSettings; _battleSettingsModal.Back = CloseBattleSettings;
        var settings = GD.Load<PackedScene>(SceneRouter.SettingsScene).Instantiate<SettingsMenu>();
        settings.SetMeta("home_modal", true); settings.SetMeta("battle_modal", true);
        _battleSettingsModal.PresentRoyal(SceneRouter.SettingsScene, settings);
    }

    public void CloseBattleSettings()
    {
        if (_battleSettingsModal == null) return;
        _battleSettingsLayer.QueueFree(); _battleSettingsLayer = null; _battleSettingsModal = null;
        _pauseOverlay.Show(); ApplyDevUiSettings();
        _resumeButton.GrabFocus();
    }

    private bool HandleBattleMenuInput(InputEvent input)
    {
        if (!_battlePaused || _battleSettingsModal != null || input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab } key) return false;
        var buttons = _pauseOverlay.FindChildren("*", "Button", true, false).OfType<Button>()
            .Where(button => button.IsVisibleInTree() && !button.Disabled).ToArray();
        if (buttons.Length == 0) return false;
        var index = Array.IndexOf(buttons, GetViewport().GuiGetFocusOwner());
        buttons[(index + (key.ShiftPressed ? -1 : 1) + buttons.Length) % buttons.Length].GrabFocus();
        GetViewport().SetInputAsHandled(); return true;
    }
}
