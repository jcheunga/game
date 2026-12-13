using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class CombatReviewSmoke
{
    private async Task CheckStageStars()
    {
        var state = GameState.Instance;
        var checkpoint = (GameSaveData)Invoke(state, "BuildSaveData");
        state.ResetProgress();
        state.SetAnalyticsConsent(false);
        state.SetShowHints(false);
        state.PrepareCampaignBattle();
        foreach (var stage in GameData.Stages)
        {
            foreach (var (health, damaged, won, expected) in new[] {
                (100f, false, true, 3), (100f, true, true, 2),
                (99.99f, true, true, 2), (70f, true, true, 2),
                (69.99f, true, true, 1), (1f, true, true, 1),
                (100f, false, false, 0), (0f, true, false, 0) })
            {
                var result = new StageBattleResult {
                    PlayerBaseHealth = health, PlayerBaseMaxHealth = 100f,
                    PlayerBaseTookDamage = damaged, Elapsed = 99999,
                    PlayerDeployments = 999, FailedMissionEvents = 99
                };
                Check(StageObjectives.EvaluateBattle(stage, result, won).StarsEarned == expected,
                    $"Stage {stage.StageNumber}: health {health}%, damaged {damaged}, victory {won} awards {expected} stars regardless of battle objectives");
            }
        }

        // Campaign stars are the stage's goals (StageGoals): win, win in time, and the challenge.
        var goals = StageGoals.For(1);
        var deployments = goals.Kind == StageGoals.ChallengeKind.Deployments;
        Check(StageGoals.Evaluate(goals, new(true, goals.SwiftSeconds, deployments ? goals.DeployLimit : 999, deployments)) == StageGoals.All,
            "A win at the time limit and the challenge's limit meets all three goals");
        Check(StageGoals.Evaluate(goals, new(false, 1, 0, false)) == 0, "A loss meets no goal");
        Check(StageGoals.Evaluate(goals, new(true, goals.SwiftSeconds + .1f, 9999, true)) == StageGoals.Win, "A slow, costly win meets only the first");

        async Task<int> Play(int stage, float seconds, bool challenge)
        {
            var gold = state.Gold;
            var played = await OpenBattle(stage);
            Write(played, "_elapsed", seconds);
            var limit = StageGoals.For(stage);
            var keepDeploys = limit.Kind == StageGoals.ChallengeKind.Deployments;
            Write(played, "_playerDeployments", challenge && keepDeploys ? 0 : 999);
            if (!challenge || keepDeploys) Invoke(played, "DamageBusByRatio", .00001f, Colors.White);
            Invoke(played, "EndBattle", true);
            if (stage == 1 && seconds < 2f && challenge)
            {
                var board = (RoyalResult.Goal[])Invoke(played, "ResultGoals");
                Check(board.Length == 3 && board.All(g => g.Met), "The result board ticks every goal a battle met");
            }
            await CloseBattle(played);
            return state.Gold - gold;
        }
        await Play(1, goals.SwiftSeconds + 5f, false);
        Check(state.GetStageStars(1) == 1 && state.GetStageGoals(1) == StageGoals.Win, "A slow, costly first clear holds one star");
        var swiftGold = await Play(1, 1f, false);
        Check(state.GetStageStars(1) == 2 && state.GetStageGoals(1) == (StageGoals.Win | StageGoals.Swift), "A quick replay adds the time star");
        var shards = state.RelicShards;
        await Play(1, goals.SwiftSeconds + 5f, true);
        Check(state.GetStageStars(1) == 3 && state.GetStageGoals(1) == StageGoals.All,
            "A slow replay that meets the challenge completes the stage: stars from different runs add up");
        Check(state.RelicShards == shards + CampaignProgressionCatalog.MasteryShards(1), "Holding all three stars pays the stage's mastery shards");
        var plainGold = await Play(1, goals.SwiftSeconds + 5f, false);
        Check(state.GetStageStars(1) == 3, "A weaker replay keeps every star the stage holds");
        Check(swiftGold == Mathf.RoundToInt(plainGold * StageGoals.GoldScale(StageGoals.Win | StageGoals.Swift)),
            $"Each extra goal a win meets adds a quarter to its gold ({swiftGold} against {plainGold})");
        await Play(1, 1f, true);

        // Star chests: the zone's 15, 22 and 30 stars each pay once.
        var chests = StarChestCatalog.ForZone(0);
        Check(chests.Length == 3 && chests.All(c => c.Gold > 0) && !chests.Any(state.IsStarChestOpened), "Zone 1 has three closed star chests");
        for (var stage = 2; stage <= 5; stage++) state.ApplyVictory(stage, 0, 0, 0, StageGoals.All);
        Check(state.ZoneStars(0) == 15 && state.IsStarChestOpened(chests[0]) && !state.IsStarChestOpened(chests[1]), "Fifteen stars open the first chest only");
        var goldBefore = state.Gold;
        for (var stage = 6; stage <= 10; stage++) state.ApplyVictory(stage, 0, 0, 0, StageGoals.All);
        Check(chests.All(state.IsStarChestOpened) && state.Gold - goldBefore >= chests[1].Gold + chests[2].Gold, "Thirty stars open and pay the other two");
        goldBefore = state.Gold;
        state.ApplyVictory(10, 0, 0, 0, StageGoals.All);
        Check(state.Gold == goldBefore, "An opened chest never pays twice");

        // A loss pays for the foes it cut down and names what broke the wagon.
        var lost = await OpenBattle(11);
        var data = GameData.GetStage(11);
        var foes = data.Waves.Sum(w => w.Entries.Sum(e => e.Count));
        Write(lost, "_enemyDefeats", foes / 2);
        Invoke(lost, "RecordWagonDamage", "enemy_brute", 30f);
        Invoke(lost, "RecordWagonDamage", "enemy_walker", 10f);
        var advice = (string)Invoke(lost, "DefeatAdvice");
        Check(advice.StartsWith(GameData.GetUnit("enemy_brute").DisplayName + " did 75% of the wagon") && advice.Contains("blocker"),
            $"A loss names the enemy that did most of the wagon's damage and its counter ({advice})");
        goldBefore = state.Gold;
        Invoke(lost, "EndBattle", false);
        Check(state.Gold - goldBefore == Mathf.RoundToInt(data.RewardGold * StageGoals.DefeatGoldShare * (foes / 2) / (float)foes) && state.Gold > goldBefore,
            $"A loss pays part of the stage's gold for the foes cut down (+{state.Gold - goldBefore})");
        Check(state.GetStageStars(11) == 0, "An unsuccessful first attempt saves no stars");
        await CloseBattle(lost);

        state.ApplyDefeat(1);
        state.ApplyRetreat(1);
        state.ReloadFromDisk();
        Check(state.GetStageStars(1) == 3 && state.GetStageGoals(1) == StageGoals.All && state.GetStageStars(11) == 0 && chests.All(state.IsStarChestOpened),
            "Save reload, defeat and retreat keep the goals, the stars and the opened chests");

        // Stars saved before the goals count as the first goals, so an old three-star stage keeps all three.
        var legacy = state.BuildSaveData();
        legacy.StageGoals = [];
        legacy.StageStars = new int[GameData.MaxStage];
        legacy.StageStars[0] = 3; legacy.StageStars[1] = 1;
        Invoke(state, "ApplySavedData", legacy);
        Check(state.GetStageGoals(1) == StageGoals.All && state.GetStageGoals(2) == StageGoals.Win && state.GetStageGoals(3) == 0,
            "Stars from before the goals read as the first goals in order");
        Invoke(state, "ApplySavedData", checkpoint);
    }
}
