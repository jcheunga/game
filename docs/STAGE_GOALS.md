# Stage goals, star chests and what a battle pays

Implemented · December 2026

Until now a campaign stage's stars only measured how much damage the war wagon took. The simulated free player's
median first clear left the wagon untouched, so three stars came almost free. The rules were never shown, and playing
well paid nothing extra: no more gold for winning fast or cleanly, and no gold at all for a loss. The way past a wall
was replaying old stages for upgrades. The free player fought 484 battles to finish, and 304 of them were farming
replays. This pass makes good play pay, without making any wall weaker.

## Three goals, three stars

Every campaign stage has three goals, one star each (`scripts/core/StageGoals.cs`):

1. **Win**: break the stronghold.
2. **Win in time**: win within the stage's time (for example 2:35).
3. **The stage's challenge**, one of:
   - **Keep the wagon unscathed**, on the 19 stages built to go for the wagon (the raider and siege recipes, about
     two a zone). Choosing it wherever the trained reference player's wagon was hit put it on 79 of 100 stages,
     because from zone 2 on most stages scratch the wagon.
   - **Deploy no more than N troops** everywhere else. The scripted player deploys whatever is ready, so beating its
     count means spending courage on the right troop at the right time.

The time and the challenge count only on a win. A star is kept once earned, and stars from different runs add up:
a quick, costly win and a slow, careful one make three stars between them. Stars saved before this change count as
the first goals in order, so an old three-star stage keeps all three.

Where the goals show:
- **Preparation card**: under the objective, a star for the time and one for the challenge, lit where the stage
  already holds it. The card's tip spells out all three.
- **During the battle**: a plaque under the mana meter shows the time left and the challenge
  (`12/25 deployed`, or `Wagon unscathed`). Each star dims once missed.
- **Result board**: the big stars light for the goals this battle met. The line under them names each goal: gold if
  met now, faint if the stage already held it, dark if it's still to earn.

### Fitting the goals

`CombatReviewSmoke --goal-fit` plays every stage on two seeds with the campaign fit's players at the stage's
campaign strength ("cap": trained to the caps its first clears allow; "lag": four levels and two wagon ranks behind).
`scripts/analysis/goal_fit.py --write` turns the "cap" runs into the tables:

- **Time**: 90% of the trained player's faster win, rounded down to 5 seconds.
- **Deploy limit**: 75% of the fewest troops it deployed in a win.

Every goal asks for better play than a trained scripted player's, so the stars and their gold reward skill rather
than coming with training. The first fit set the limits at the scripted player's own runs (its slower time, 85% of its
average deployments). The trained player then met most goals by itself. The simulated free player finished in 280
battles instead of 484, and the spender paid $24 instead of $80.

Refit after the stages, troops or campaign strength change:

```sh
# Four processes, a quarter of the stages each (about 50 minutes):
godot --headless --path . res://scenes/tests/CombatReviewSmoke.tscn -- --save-suffix=combat-review-goalfit-0 \
    --goal-fit --stages=4,8,12 > fit-0.log
python3 scripts/analysis/goal_fit.py fit-*.log --write
```

## What a battle pays

- **Goal gold.** A win pays the stage's gold plus a quarter for each extra goal that battle met
  (`StageGoals.GoldScale`): ×1.25 for two goals and ×1.5 for all three, on replays too. A clean, quick win farms
  faster than a scraped one, so a skilled player needs fewer replays at a wall. The grudge bounty still applies on
  top.
- **Losses.** A lost battle pays up to 40% of the stage's gold, by the share of the stage's foes it cut down
  (`DefeatGold`). The result board says which enemy did most of the wagon's damage and how to counter it (the
  enemy's own counter text), in the place where a win shows its stars.
- **Mastery shards** now come when a stage holds all three stars, whichever runs earned them.
- **Star chests** (`StarChestCatalog`). Each zone opens a chest at 15, 22 and 30 of its 30 stars. Winning all ten
  stages gives 10, so every chest needs goals beyond plain wins. They pay 4, 6 and 10 times the zone's average stage
  gold, plus 2 and 5 relic shards on the last two. Chests open on the win that reaches them. Each pays once, and they
  reset with prestige, like the stars. The map's star counter shows the zone's stars out of 30, and its tip names the
  next chest.

The tower, events, challenges and the other modes keep their own star rules.

## Pacing (`scripts/tests/playthrough_check.sh`, December 2026)

The scripted player plays like a floor: it doesn't aim for goals, and it meets one only when its play happens to be
good enough. These runs show what the new payouts do to a player who never tries for stars. A person who does should
need fewer replays.

| Run | Battles | Losses | Grind replays | Days at 1 h/day | Money |
| --- | --- | --- | --- | --- | --- |
| Free, before the goals | 484 | 142 | 304 | 46 | $0 |
| Free, goals at the scripted player's own runs | 280 | 37 | 149 | 27 | $0 |
| Free, goals asking for better play | 434 | 106 | 281 | 49 | $0 |
| Free, squad orders and the troop cap | 361 | 90 | 205 | 31 | $0 |
| Free, the harder campaign of 15 December (reverted) | 489 | 96 | 324 | 56 | $0 |
| Free, back to the 14 December level with swarm stages (current) | 414 | 81 | 262 | 39 | $0 |
| Spender, before the goals | 129 | 29 | 0 | 9 | $79.93 |
| Spender, goals at the scripted player's own runs | 114 | 14 | 0 | 8 | $23.97 |
| Spender, goals asking for better play | 126 | 26 | 0 | 9 | $73.93 |
| Spender, squad orders and the troop cap | 114 | 14 | 0 | 8 | $27.96 |
| Spender, the harder campaign of 15 December (reverted) | 119 | 19 | 0 | 8 | $33.96 |
| Spender, back to the 14 December level with swarm stages (current) | 117 | 17 | 0 | 8 | $37.95 |

With goals asking for better play, the free player's longest walls were stages 26 (61 replays), 46 (41) and 87 (120).
After squad orders and the troop cap ([squad orders](SQUAD_ORDERS.md), 14 December 2026) the goals were refitted, and
the longest walls were stages 88 (52 replays), 37 (46) and 18 (30). On the harder campaign of 15 December (goals refitted
again) they are stages 77 (105 replays), 50 (96) and 95 (33); other seeds of the simulator take the free player 37-72
days and the spender $78.90-$96.84 ([the simulator](PLAYTHROUGH_SIM.md#a-harder-campaign-judged-on-several-seeds-15-december-2026)). That table was reverted on 17 December ([squad orders](SQUAD_ORDERS.md#harder-campaign-tried-then-reverted-15-17-december-2026)); back at the 14 December level with swarm stages and the goals refitted, the longest walls are stages 77 (75 replays), 95 (60) and 50 (52).
