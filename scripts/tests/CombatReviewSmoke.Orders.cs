using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

// The squad's orders (Hold and Charge), the field troop cap, and the role counters (BattleController.Orders.cs,
// UnitBalance, BattleController.Content.cs).
public partial class CombatReviewSmoke
{
    private async Task CheckSquadOrders()
    {
        var battle = await OpenBattle(1, charging: false);
        Check(!Read<bool>(battle, "_squadCharging"), "A battle opens with the squad holding the line");
        var units = Read<List<Unit>>(battle, "_units");
        var deck = Read<BattleDeckState>(battle, "_deck");
        var tuning = GameData.Combat;
        var cap = tuning.GetFieldTroopCap(1);
        Check(cap == 5 && tuning.GetFieldTroopCap(35) == 6 && tuning.GetFieldTroopCap(100) == 7, "The field holds 5 troops early, 6 from zone 4 and 7 from zone 8");
        // Stage 84 sends 47 foes where its zone's other stages send about 30, none of them bigger than usual; stage 90
        // is zone 9's boss.
        var swarm = tuning.GetFieldTroopCap(84);
        Check(swarm > tuning.GetZoneTroopCap(84) && swarm <= 2 * tuning.GetZoneTroopCap(84) && tuning.GetFieldTroopCap(90) == tuning.GetZoneTroopCap(90),
            $"A swarm stage lets more troops on the field ({swarm} on stage 84), a boss stage keeps the zone's");
        deck.Initialize(new[] { "player_peasant", "player_shooter", "player_militia" }.Select(GameData.GetUnit));
        var line = tuning.PlayerBaseX + 150f;
        void Run(float seconds) { for (var t = 0f; t < seconds; t += 1f / 60) Invoke(battle, "SimulateUnits", 1f / 60f); }
        Unit Deploy(string id)
        {
            Write(battle, "_courage", 100f);
            deck.ReduceCooldowns(1000);
            var before = units.Count;
            Invoke(battle, "DeployPlayerUnit", GameData.GetUnit(id));
            return units.Count > before ? units[^1] : null;
        }

        // Held, a soldier walks to the line and stands there; an archer stands a step behind.
        var soldier = Deploy("player_peasant");
        var archer = Deploy("player_shooter");
        Run(25);
        Check(Mathf.Abs(soldier.Position.X - line) < 8 && Mathf.Abs(archer.Position.X - (line - 42)) < 8,
            $"Held troops stand on the line, ranged a step behind (soldier {soldier.Position.X:0}, archer {archer.Position.X:0}, line {line:0})");
        var far = (Unit)Invoke(battle, "SpawnUnit", Team.Enemy, new UnitStats(GameData.GetUnit("enemy_walker"), healthScale: 50), new Vector2(560, soldier.Position.Y));
        far.Root(999);
        Run(4);
        Check(soldier.Position.X < line + 70 + 1, "A held soldier does not chase a foe far up the field");
        far.Position = new Vector2(line + 40, soldier.Position.Y);
        Run(4);
        Check(far.Health < far.MaxHealth, "A held soldier fights a foe that comes to the line");
        far.Despawn();

        // Charge sends the squad on; Fall back brings it home.
        battle._UnhandledInput(new InputEventKey { Keycode = Key.C, Pressed = true });
        Check(Read<bool>(battle, "_squadCharging"), "C sounds the charge");
        Run(6);
        Check(soldier.Position.X > line + 70, "Charging troops march past the line");
        Invoke(battle, "ToggleSquadOrder");
        Run(12);
        Check(!Read<bool>(battle, "_squadCharging") && soldier.Position.X <= line + 70 + 1, "Fall back brings the squad back to the line");
        Invoke(battle, "UpdateHud");
        Check(Read<Label>(battle, "_orderLabel").Text == "Charge" && Read<Label>(battle, "_orderCount").Text == $"2/{cap}",
            "The order button names the next order and counts the troops on the field");

        // The cap: a crew of two counts once, and a full field refuses another troop without spending courage.
        var crew = Deploy("player_militia");
        Check(units.Count(u => u.CrewGroup == crew.CrewGroup) == 2 && (int)Invoke(battle, "get_FieldTroops") == 3, "A crew of two counts as one troop");
        Deploy("player_peasant"); Deploy("player_peasant");
        var deployed = Read<int>(battle, "_playerDeployments");
        Write(battle, "_courage", 100f); deck.ReduceCooldowns(1000);
        Invoke(battle, "DeployPlayerUnit", GameData.GetUnit("player_peasant"));
        Invoke(battle, "UpdateHud");
        var slotEntry = Read<System.Collections.IList>(battle, "_deploySlots")[0];
        var slot = (Button)slotEntry.GetType().GetProperty("Button")!.GetValue(slotEntry)!;
        Check((int)Invoke(battle, "get_FieldTroops") == cap && Read<int>(battle, "_playerDeployments") == deployed && Read<float>(battle, "_courage") == 100f && slot.Disabled,
            "A full field refuses another troop, spends nothing and greys the cards");
        soldier.TakeDamage(soldier.MaxHealth * 2, damageType: CombatDamageType.True);
        Invoke(battle, "UpdateHud");
        Check(!slot.Disabled, "A fallen troop frees its place");
        battle.QueueFree();

        // Archers and casters can't break walls, so while none of the field can, a troop that can joins past the cap.
        battle = await OpenBattle(1, charging: false);
        units = Read<List<Unit>>(battle, "_units");
        deck = Read<BattleDeckState>(battle, "_deck");
        deck.Initialize(new[] { "player_shooter", "player_peasant" }.Select(GameData.GetUnit));
        for (var i = 0; i <= cap; i++) Deploy("player_shooter");
        var shooters = (int)Invoke(battle, "get_FieldTroops");
        Deploy("player_peasant");
        var withPeasant = (int)Invoke(battle, "get_FieldTroops");
        Deploy("player_peasant");
        Check(shooters == cap && withPeasant == cap + 1 && (int)Invoke(battle, "get_FieldTroops") == cap + 1,
            "A field of archers takes one wall-breaker past the cap, and no more");
        // A held line answers an archer shooting at it from beyond its reach.
        Run(20);
        var holder = units.First(u => u.DefinitionId == "player_peasant");
        var sniper = (Unit)Invoke(battle, "SpawnUnit", Team.Enemy, new UnitStats(GameData.GetUnit("enemy_spitter"), healthScale: 50), new Vector2(line + 70 + 40, holder.Position.Y));
        sniper.Root(999);
        Check(sniper.AttackRange > 40 && Invoke(battle, "TryHoldLine", holder, sniper, 1f / 60f) is false, "A held soldier goes after an archer shooting at the line");
        // ...all the way to it, past the leash, rather than turning back there.
        Run(8);
        Check(holder.Position.X > line + 70 + 4 && sniper.Health < sniper.MaxHealth,
            $"The soldier reaches the archer past the leash and hits it (x {holder.Position.X - line:0} past the line)");
        battle.QueueFree();

        // Counters, through the battle's own hit resolution.
        battle = await OpenBattle(1);
        Unit Spawn(Team team, string id, float x) => (Unit)Invoke(battle, "SpawnUnit", team, new UnitStats(GameData.GetUnit(id), healthScale: 50), new Vector2(x, 340));
        float Hit(Unit source, Unit target)
        {
            var before = target.Health;
            Invoke(battle, "ContentDamage", source, target, 100f, false, false, null, false);
            return before - target.Health;
        }
        var armored = Spawn(Team.Enemy, "enemy_rustguard", 400);
        var plain = Spawn(Team.Player, "player_brawler", 380);
        var breach = Spawn(Team.Player, "player_breacher", 380);
        var plainHit = Hit(plain, armored);
        var breachHit = Hit(breach, armored);
        Check(UnitBalance.PhysicalResistance(40) == 50 && breachHit > plainHit * 1.4f,
            $"Armor stops half a hit at 40, and Breach troops pierce most of it ({plainHit:0} against {breachHit:0})");
        var spitter = Spawn(Team.Enemy, "enemy_spitter", 420);
        var recon = Spawn(Team.Player, "player_rogue", 380);
        var walker = Spawn(Team.Enemy, "enemy_walker", 420);
        Check(Mathf.IsEqualApprox(Hit(recon, spitter) / Hit(recon, walker) * (1 - walker.PhysicalResistance / 100) / (1 - spitter.PhysicalResistance / 100), 1.5f, .02f),
            "Recon troops hit archers and casters half again as hard");
        var foe = Spawn(Team.Enemy, "enemy_walker", 300);
        var shooter = Spawn(Team.Player, "player_shooter", 290);
        var guard = Spawn(Team.Player, "player_spear", 270);
        Check(Invoke(battle, "FindClosestEnemy", foe) == guard, "A foe in reach of a Frontline troop goes for it before a nearer archer");
        battle.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
