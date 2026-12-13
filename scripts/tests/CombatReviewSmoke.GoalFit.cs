using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

// --goal-fit: what each campaign stage's second and third stars (StageGoals) should ask, measured on the scripted player.
public partial class CombatReviewSmoke
{
    /// <summary>
    /// --goal-fit [--stages=1,2,3] [--profiles=cap,lag]: plays each stage at its campaign strength, on two seeds, with
    /// the campaign fit's players ("cap": trained to the caps its first clears allow; "lag": four levels and two wagon
    /// ranks behind), and prints a GOAL_FIT line per battle: won, seconds, troops deployed and whether the wagon was hit.
    /// scripts/analysis/goal_fit.py turns the "cap" lines into the StageGoals tables.
    /// </summary>
    private async Task FitStageGoals()
    {
        var stages = SimArg("stages", string.Join(",", Enumerable.Range(1, GameData.MaxStage))).Split(',').Select(int.Parse).ToArray();
        var profiles = SimArg("profiles", "cap,lag").Split(',');
        foreach (var number in stages)
            foreach (var profile in profiles)
                for (var seed = 0; seed < 2; seed++)
                {
                    SeedCampaignPlayer(number, profile);
                    var state = GameState.Instance;
                    await LiveUiReview.StopAudio(this);
                    state.SetSelectedStage(number);
                    state.PrepareCampaignBattle();
                    var battle = GD.Load<PackedScene>("res://scenes/Battle.tscn").Instantiate<BattleController>();
                    AddChild(battle);
                    battle.SetPhysicsProcess(false);
                    var dice = (ulong)(8000 + number * 10 + seed);
                    Read<RandomNumberGenerator>(battle, "_rng").Seed = dice;
                    Invoke(battle, "InitializeContent", dice);
                    Invoke(battle, "InitializeCourageDrops", dice);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await SimDrive(battle, 480f);
                    var won = Read<bool>(battle, "_battleEnded") && Read<float>(battle, "_enemyBaseHealth") <= 0f;
                    var row = new
                    {
                        stage = number, profile, seed, won,
                        seconds = Math.Round(Read<float>(battle, "_elapsed"), 1),
                        wagonHit = Read<bool>(battle, "_playerHullTookDamage"),
                        deployed = Read<int>(battle, "_playerDeployments"),
                    };
                    await CloseBattle(battle);
                    GD.Print($"GOAL_FIT: {JsonSerializer.Serialize(row)}");
                }
    }
}
