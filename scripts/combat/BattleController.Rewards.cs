using System.Linq;
using Godot;

public partial class BattleController
{
    private GameSaveData _battleRewardStart;
    private ScrollContainer _endReportScroll;
    private VBoxContainer _endContent;
    private MarginContainer _endPadding;

    private static readonly Color VictoryInk = new("ffe3a1"), DefeatInk = new("e2a597");

    // Every outcome shares one card: a title, this run's stars, what was actually earned,
    // and the two actions side by side. The detailed report stays out of the way.
    private RoyalResult _royalResult;

    private void PresentResult(bool won, string title, string detail = "", string advice = "")
    {
        var rewards = BattleRewardUi.Earned(_battleRewardStart, GameState.Instance.BuildSaveData());
        if (!IsLanRaceMode && !IsOnlineRoomMode)
        {
            PresentRoyalResult(won, title, detail, rewards, advice);
            return;
        }
        if (won)
            BattleSummaryData.Current = new BattleSummaryData {
                Won = true, StarsEarned = _endStarRating.Stars, Stage = _stage, BattleMode = _battleMode.ToString(),
                Rewards = rewards, GoldEarned = rewards.Where(reward => reward.Kind == "gold").Sum(reward => reward.Amount),
                FoodEarned = rewards.Where(reward => reward.Kind == "food").Sum(reward => reward.Amount),
                SeasonXPEarned = rewards.Where(reward => reward.Kind == "season_xp").Sum(reward => reward.Amount),
                MasteryXPPerUnit = rewards.Where(reward => reward.Kind == "mastery").ToDictionary(reward => reward.ItemId, reward => reward.Amount)
            };
        _endLabel.Text = "";
        _endReportScroll.Hide();
        // The report sits in the battle HUD, at its scale (MobilePresentation.BattleHudScale).
        var height = rewards.Count > 0 ? BattleRewardUi.PanelHeight(rewards.Count, false) : 330;
        if (detail.Length > 0) height += 30;
        // Within the HUD root's own (scaled-down) size, so the report never runs off a phone screen.
        var room = _battleHudRoot.Size - new Vector2(40, 40);
        _endPanel.CustomMinimumSize = new Vector2(Mathf.Min(880, room.X), Mathf.Min(Mathf.Min(680, room.Y), height));
        _endPanel.AddThemeStyleboxOverride("panel", new ModalSurface(ModalMaterial.Wood, 12));
        _endContent.AddThemeConstantOverride("separation", 14);
        var inset = 24;
        foreach (var side in new[] { "left", "right" }) _endPadding.AddThemeConstantOverride("margin_" + side, inset - ModalSurface.MinimumSideInset);
        foreach (var side in new[] { "top", "bottom" }) _endPadding.AddThemeConstantOverride("margin_" + side, inset - ModalSurface.MinimumEndInset);
        _endStarRating.CustomMinimumSize = new Vector2(132, 48);

        var heading = RealmUi.Heading(title.ToUpperInvariant(), 48);
        heading.Name = "ResultTitle"; heading.HorizontalAlignment = HorizontalAlignment.Center;
        heading.AddThemeColorOverride("font_color", won ? VictoryInk : DefeatInk);
        _endContent.AddChild(heading); _endContent.MoveChild(heading, 0);
        var next = _endStarRating.GetIndex() + 1;
        if (detail.Length > 0)
        {
            var line = RealmUi.Label(detail, 18, true);
            line.Name = "ResultDetail"; line.HorizontalAlignment = HorizontalAlignment.Center;
            _endContent.AddChild(line); _endContent.MoveChild(line, next++);
        }
        Control body;
        if (rewards.Count > 0)
        {
            var scroll = new ScrollContainer { Name = "VictoryRewards", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 160) };
            scroll.AddChild(BattleRewardUi.Cards(rewards, false));
            body = scroll;
        }
        else
        {
            var none = RealmUi.Label("No rewards this time.", 18, true);
            none.Name = "NoRewards"; none.HorizontalAlignment = HorizontalAlignment.Center;
            none.VerticalAlignment = VerticalAlignment.Center; none.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            body = none;
        }
        _endContent.AddChild(body); _endContent.MoveChild(body, next);

        // Leave on the left, try again on the right; the likelier next step carries the gold finish.
        var actions = new HBoxContainer(); actions.AddThemeConstantOverride("separation", 12); _endContent.AddChild(actions);
        _endSecondaryButton.Reparent(actions);
        _endPrimaryButton.Reparent(actions);
        _endSecondaryButton.SizeFlagsHorizontal = _endPrimaryButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        ModalUi.StyleButton(_endSecondaryButton, material: won ? ModalMaterial.Gold : ModalMaterial.Steel);
        ModalUi.StyleButton(_endPrimaryButton, material: won ? ModalMaterial.Steel : ModalMaterial.Gold);
    }

    /// <summary>The approved victory board, used for every result except LAN and online rooms.</summary>
    private void PresentRoyalResult(bool won, string title, string detail, System.Collections.Generic.List<BattleReward> rewards, string advice = "")
    {
        if (won)
            BattleSummaryData.Current = new BattleSummaryData {
                Won = true, StarsEarned = _endStarRating.Stars, Stage = _stage, BattleMode = _battleMode.ToString(),
                Rewards = rewards, GoldEarned = rewards.Where(reward => reward.Kind == "gold").Sum(reward => reward.Amount),
                FoodEarned = rewards.Where(reward => reward.Kind == "food").Sum(reward => reward.Amount),
                SeasonXPEarned = rewards.Where(reward => reward.Kind == "season_xp").Sum(reward => reward.Amount),
                MasteryXPPerUnit = rewards.Where(reward => reward.Kind == "mastery").ToDictionary(reward => reward.ItemId, reward => reward.Amount)
            };
        // A star chest the win opened gets a tile of its own, so its gold doesn't hide inside the stage's.
        var chestGold = won && IsCampaignMode ? GameState.Instance.LastOpenedStarChests.Sum(chest => chest.Gold) : 0;
        var goldReward = rewards.FindIndex(reward => reward.Kind == "gold");
        if (chestGold > 0 && goldReward >= 0)
        {
            rewards = new System.Collections.Generic.List<BattleReward>(rewards);
            var stageGold = rewards[goldReward].Amount - chestGold;
            if (stageGold > 0) rewards[goldReward] = rewards[goldReward] with { Amount = stageGold }; else rewards.RemoveAt(goldReward);
            rewards.Insert(System.Math.Max(0, goldReward + (stageGold > 0 ? 1 : 0)), new BattleReward("chest", "", chestGold));
        }
        _royalResult?.QueueFree();
        _royalResult = new RoyalResult
        {
            Won = won, Title = title, Detail = detail, Advice = advice, Stars = won ? _endStarRating.Stars : 0, Goals = won ? ResultGoals() : null, Rewards = rewards,
            LeaveText = _endSecondaryButton.Text, RetryText = IsCampaignMode ? "Restart" : _endPrimaryButton.Text,
            RetryFoodCost = IsCampaignMode ? GameState.Instance.GetStageEntryFoodCost(_stage) : 0,
            Leave = HandleEndPanelSecondaryAction, Retry = HandleEndPanelPrimaryAction
        };
        // After a campaign win the right-hand button marches on: it opens the map on the next stage of the zone (the
        // map still does the travelling and collects the tile). A zone's last stage and replays of the newest stage
        // keep Restart.
        var next = won ? NextCampaignStage() : 0;
        if (next > 0 && GameState.Instance.CanVisitAdventureSite(AdventureMapCatalog.Leader(next).Id))
        {
            _royalResult.RetryText = "March on";
            _royalResult.RetryIcon = "icon-arrow-right";
            _royalResult.RetryFoodCost = 0;
            _royalResult.Retry = () => { if (!_battleEnded) return; GameState.Instance.SetSelectedStage(next); SceneRouter.Instance.GoToMap(); };
        }
        var gold = rewards.Where(reward => reward.Kind == "gold").Sum(reward => reward.Amount);
        if (won && IsCampaignMode && gold > 0 && RewardedAds.Ready && GameState.Instance.AdRewardsLeftToday(GameState.AdDoubleGold) > 0)
            _royalResult.DoubleGold = async () => await RewardedAds.ShowAsync() && GameState.Instance.TryClaimAdReward(GameState.AdDoubleGold, gold, out _);
        // The board is drawn on the full canvas, so it stands outside the HUD's larger scale.
        _royalResult.Theme = _battleHudRoot.Theme;
        _battleHudRoot.GetParent().AddChild(_royalResult);
        // While a destroyed stronghold falls the board stays down; ShowEndPanelAnimated brings it up afterwards.
        _royalResult.Visible = !(StrongholdFallen && !ReducedMotion);
        _endPanel.Visible = false;
        // The result board stands alone over the battlefield, as in the concept.
        foreach (var hud in new Control[] { _topHudPanel, _goldFrame, _hudSettingsButton, _cardDock })
            if (IsInstanceValid(hud)) hud.Visible = false;
    }
}
