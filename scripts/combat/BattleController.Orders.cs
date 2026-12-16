using System.Linq;
using Godot;

/// <summary>
/// The squad's order and its size. Troops leave the wagon under Hold: they form a line a little in front of it, ranged
/// and support troops just behind, and fight whatever comes to them without chasing it far. The order button on the
/// left of the card dock sounds the charge, sending them at the stronghold, and calls them back to the line again.
/// Only so many troops may stand on the field at once (FieldTroopCapByZone in combat_config.json, raised on a swarm
/// stage, see CombatTuning.GetFieldTroopCap; a crew of two counts once), so a battle is won by choosing which troops
/// to send and when to push, not by flooding the field.
/// </summary>
public partial class BattleController
{
    // The line troops hold, in front of the wagon, and how far behind it ranged and support troops stand.
    private const float HoldLineOffset = 150f, HoldBacklineOffset = 42f;
    // Under Hold a troop fights a foe up to this far past its place, and walks back from further out.
    private const float HoldLeash = 70f;

    private bool _squadCharging;
    private RealmButton _orderButton;
    private BattleActionCard _orderArt;
    private Label _orderLabel, _orderCount;

    private int _fieldTroopCap = -1;
    // Worked out once a battle: it reads the stage's waves.
    private int FieldTroopCap => _fieldTroopCap >= 0 ? _fieldTroopCap : _fieldTroopCap = _combat.GetFieldTroopCap(_stage);

    /// <summary>Troops on the field: one per deployment still standing, so a crew of two counts once.</summary>
    private int FieldTroops => _units.Where(u => u.Team == Team.Player && !u.IsDead && u.CrewGroup > 0 && !u.IsSummoned && !u.IsTacticalObject)
        .Select(u => u.CrewGroup).Distinct().Count();

    private bool FieldFull => FieldTroops >= FieldTroopCap;

    /// <summary>
    /// Whether this troop may join the field now. Archers and casters can't damage a stronghold, so a field full of
    /// them could never end the battle: while no troop on the field can break walls, one that can joins past the cap.
    /// </summary>
    private bool CanFieldTake(UnitDefinition definition) => !FieldFull ||
        (definition.DamagesStructures ?? !definition.UsesProjectile) &&
        !_units.Any(u => u.Team == Team.Player && !u.IsDead && u.CrewGroup > 0 && !u.IsSummoned && !u.IsTacticalObject && u.DamagesStructures);

    private float HoldPlaceX(Unit unit) => PlayerBaseX + HoldLineOffset -
        (unit.UsesProjectile || unit.Definition?.SquadTag == SquadSynergyCatalog.SupportTag ? HoldBacklineOffset : 0f);

    private void ResetSquadOrders() => _squadCharging = false;

    private void ToggleSquadOrder()
    {
        if (_battleEnded || _battlePaused || _endlessCheckpointActive) return;
        _squadCharging = !_squadCharging;
        if (_squadCharging) AudioDirector.Instance?.Play("war_cry");
        SetStatus(_squadCharging ? "Charge! The squad marches on the stronghold." : "Fall back! The squad holds the line before the wagon.");
        UpdateHud();
    }

    /// <summary>
    /// Under Hold, keeps a troop at its place on the line: it fights a foe that comes within reach of the line (or an
    /// archer close enough to shoot at it), walks
    /// back when it is too far out, and otherwise stands. Returns false when the ordinary fight should run.
    /// </summary>
    private bool TryHoldLine(Unit unit, Unit target, float delta)
    {
        if (_squadCharging || unit.Team != Team.Player || unit.IsTacticalObject) return false;
        var place = HoldPlaceX(unit);
        var reach = place + HoldLeash + (target is { UsesProjectile: true } ? target.AttackRange : 0f);
        // A shooter hitting the line from past the leash may be chased all the way to it; without this the troop
        // would turn back each time it stepped past the leash and pace there, short of the shooter.
        var leash = place + HoldLeash;
        if (target is { UsesProjectile: true } && target.Position.X <= reach) leash = Mathf.Max(leash, target.Position.X);
        var falling = unit.Position.X > leash;
        if (!falling && target != null && (unit.CanAttack(target) || target.Position.X <= reach)) return false;
        if (Mathf.Abs(unit.Position.X - place) > 4f)
            unit.MoveToward(new Vector2(place, unit.Position.Y), delta, BattlefieldLeft, BattlefieldRight,
                BattlefieldTop + SpawnVerticalPadding, BattlefieldBottom - SpawnVerticalPadding);
        return true;
    }

    private void BuildOrderButton(Control root, Control dock)
    {
        _orderButton = new RealmButton { Name = "SquadOrder", MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        _orderArt = AttachBattleCardContent(_orderButton, RoyalArt.Item("tactic_war_horn"));
        // No cost badge: the troop count takes its corner.
        _orderArt.CostPlate.Visible = false;
        _orderArt.FullArt = true;
        _orderButton.Pressed += ToggleSquadOrder;
        Label Text(int size, HorizontalAlignment align)
        {
            var label = new Label { HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
            label.AddThemeFontOverride("font", RoyalFonts.Display());
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color("f6e6c3"));
            label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .85f));
            label.AddThemeConstantOverride("outline_size", 6);
            _orderButton.AddChild(label);
            return label;
        }
        _orderLabel = Text(22, HorizontalAlignment.Center);
        _orderCount = Text(22, HorizontalAlignment.Right);
        root.AddChild(_orderButton);
        // In the tree before the dock, like the caravan slot, so the dock's cards stay last.
        root.MoveChild(_orderButton, dock.GetIndex());
    }

    /// <summary>Places the order button to the left of the dock, the size of a card.</summary>
    private void LayoutOrderButton(Control dock, float cardWidth, float cardHeight, float screenLeft)
    {
        if (_orderButton == null) return;
        var size = new Vector2(cardWidth, cardHeight);
        const float gap = 10f;
        var x = Mathf.Max(screenLeft + 8f, dock.Position.X + 9f - gap - size.X);
        if (x + size.X + gap > dock.Position.X + 9f) dock.Position = new Vector2(x + size.X + gap - 9f, dock.Position.Y);
        _orderButton.Position = new Vector2(x, dock.Position.Y + 9f);
        _orderButton.Size = size;
        _orderLabel.Position = new Vector2(0, size.Y - 36); _orderLabel.Size = new Vector2(size.X, 30);
        _orderCount.Position = new Vector2(0, 4); _orderCount.Size = new Vector2(size.X - 10, 30);
    }

    private void UpdateOrderButton()
    {
        if (_orderButton == null) return;
        var troops = FieldTroops;
        var cap = FieldTroopCap;
        _orderArt.SetIcon(RoyalArt.Item(_squadCharging ? "relic_guardian_shield" : "tactic_war_horn"));
        // While the field is clear the charge wears the gold frame of a card waiting to be played.
        var clear = !_squadCharging && troops > 0 && !_units.Any(u => u.Team == Team.Enemy && !u.IsDead && !u.IsUntargetable);
        _orderArt.SetState(0, 1f, 0f, 1f, clear, _battleEnded || _endlessCheckpointActive);
        _orderButton.Disabled = _battleEnded || _endlessCheckpointActive;
        _orderLabel.Text = _squadCharging ? "Fall back" : "Charge";
        _orderCount.Text = $"{troops}/{cap}";
        _orderCount.AddThemeColorOverride("font_color", troops >= cap ? new Color("f2c14e") : new Color("f6e6c3"));
        var order = _squadCharging ? "The squad is charging the stronghold." : "The squad holds the line before the wagon.";
        _orderButton.TooltipText = $"{(_squadCharging ? "Fall back" : "Charge")} [C] · {order} {troops} of {cap} troops on the field.";
        _orderButton.AccessibilityName = _squadCharging ? "Fall back [C]" : "Charge [C]";
        _orderButton.AccessibilityDescription = $"{order} {troops} of {cap} troops on the field.";
    }
}
