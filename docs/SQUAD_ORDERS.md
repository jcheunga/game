# Squad orders, the troop limit and counters

December 2026. The user found battles came down to spamming troops until the enemy was overwhelmed, and asked for
fights that need timing and strategy and are about the troops themselves. Three changes work together, and the whole
field now fits on one screen so the player sees the enemy stronghold and what is coming.

## Fewer, stronger troops

Every troop has twice the health, damage, structure damage and courage cost it had (`data/units.json`, player side).
Medics, coordinators and the healing spells heal twice as much to match (`BattleController.Content.cs`,
`data/spells.json`: Heal, Healing Shrine, Verdant Renewal). A battle starts with 30 courage instead of 10, enough for
one troop. Courage still comes at 2 a second, so a player fields about half as many troops as before, each lasting
about twice as long.

Only so many troops stand on the field at once (`FieldTroopCapByZone` in `data/combat_config.json`): 5 in zones 1-3,
6 in zones 4-7 and 7 in zones 8-10, on ordinary and boss stages. A swarm stage raises it (`CombatTuning.GetFieldTroopCap`,
since 15 December 2026, when the user asked for the limit to depend on the stage): a stage whose waves send at least a
quarter more foes than its zone's non-boss stages usually do (their median; `SwarmFoesScale`), at an average health
no more than a tenth above theirs, lets one more troop on per three extra foes (`SwarmFoesPerTroop`), up to twice the
zone's limit (`SwarmTroopCapScale`). It is worked out from the waves as loaded, so redesigned waves move it. Today 20
stages are swarms, from 7 troops (stage 14) to 13 (stages 74, 84 and 94); the battle guide's Tactics page says when a stage is one. A crew of two counts once. With a full field the cards grey out and a tap spends
nothing. There is one exception. Archers and casters can't damage a stronghold, so a field full of them would leave the battle
unable to end (the first campaign fit found 120 battles stalled that way). While no troop on the field can break walls, one that
can joins past the cap.

## Hold and Charge

Troops leave the wagon under **Hold** (`BattleController.Orders.cs`). Melee troops form a line 150 units in front of
the wagon, and ranged and support troops stand 42 units behind it. They fight a foe that comes within 70 units of their place, don't
chase one further up the field, and walk back if they are further out. An enemy archer close enough to shoot at
the line counts as within reach, and a troop chasing one may go past the leash all the way to it, so a held line is
never picked off from just out of range. (Before 14 December the leash still applied, and troops paced at its edge
short of a long-range thrower such as the Avalanche Bearer; the scripted player stalled on tower floor 79 with both
strongholds untouched.) **Charge** (the order button left of the
cards, or C) sends them at the stronghold as before. **Fall back** calls them back to the line, out of a losing
fight. While the field is clear of foes, the Charge button wears the gold frame of a card ready to play.

A battle opens on Hold, so the player chooses when to push. Gather a squad, break a wave at the line, then charge in
the lull or behind a spell.

## Counters

| Role | Edge |
| --- | --- |
| Frontline | A foe in reach of one attacks it first (`ResolveTargetPriority`), so it guards archers and support. Backline hunters (backstab, vanish) ignore this. |
| Breach | Its physical hits ignore 60% of the target's armor (`UnitBalance.BreachArmorPierce`). |
| Recon | +50% damage against ranged foes: archers, casters and engines (`UnitBalance.ReconHunterScale`). |
| Support | Heals and aids the squad (unchanged). |

Armor is steeper: it stops armor / (armor + 40) of a physical hit (it was armor / (armor + 100)). 10 armor stops 20%,
20 a third and 40 half, so an armored wave shrugs off ordinary blades. Magic still goes through. The armory's troop
page, the card tooltips and the combat guide's new Tactics tab name each role's edge.

## The scripted player

The playthrough sim's player (`SimDrive`) uses the same tools. It holds until the squad is one short of full and no
foe is within 200 of the wagon, then charges. It charges once every wave is out and the field is clear, and also when nothing has come
near the wagon for 12 seconds, since foes that wait (Swamp Maw ambush mounds) have to be gone after. It falls back
when one troop is left facing foes. When choosing a card it skips any the field won't take, and it sends Breach at two or more armored foes (20+
armor) and Recon at two or more ranged foes.

## Refit (14 December 2026)

Every table built on what the scripted player can beat was refitted on the new rules: the campaign strength
(`CampaignPacing`, mean 1.24, from 0.11 to the 2.25 cap; it was 1.16 before the leash fix and about 1.1 before squad
orders), the star goals (`StageGoals`: 19 wagon challenges, 81 deploy limits, time goals 55–355 s), all 100 tower
floors (s from −0.133 to 0.107) and the events (Midwinter Siege 3 to ×0.77 / ×0.87, Harvest Moon Hunt 2 to ×1.06 /
×1.06; the rest held). The tower and event player (`PlayOpened`) now gets 480 seconds a battle, as the campaign's
does: a held line makes battles longer, and at 300 it was counting wins in progress as losses. Tower floor 61 is
written at its fit (0.000) rather than the fit less the usual margin: at −0.020 the reference player lost it, since
holding and charging make a win not quite monotonic in enemy strength.

`playthrough_check.sh` passes: the free player needs 361 battles (205 grind replays) over 31 days, the spender
$27.96 and 114 battles (they were 434 battles over 49 days, and $73.93). The free player's days sit near the bottom of
the 30–150 band, and nine campaign stages are at the fit's 2.25 cap, so there is room to make it harder.

## Harder campaign tried, then reverted (15-17 December 2026)

On 15 December the user asked for the campaign harder, and a harder table was pushed (bf83c9b0): stages 1-70 at 82%
of the way from s_lag to s_cap, the last three zones higher, and zones 6-9 pushed 15-20% on top. It took the free
player 56 days. The user then asked for it "not super harder", with the troop limit set per stage (swarms above), so
`campaign_fit.py` is back to the 14 December shares (75%; 28-52%, 65% and 75% for the last three zones' leaders,
mid-bosses and bosses) with no push. The push mechanism stays, empty (`ZONE_PUSH`, `STAGE_PUSH`), in case it's
wanted again ([the trial](PLAYTHROUGH_SIM.md#a-harder-campaign-judged-on-several-seeds-15-december-2026)).

Every table was refitted on the swarm limits (17 December): the campaign (mean strength 1.25), the goals (19 wagon
challenges, 81 deploy limits, time goals 55-395 s) and the tower (s from -0.133 to 0.107; floor 61 lost at its fit
less the margin, so it sits at -0.060). `--event-fit` kept every event's values. `playthrough_check.sh` passes: free
414 battles over 39 days, spender $37.95 and 117 battles. `--regressions`, `--orders`, `--tower` and `--events`
report 0 failures.

## Checks

`CombatReviewSmoke --orders` (also in `--regressions`) covers opening on Hold, the line and backline, the leash (and chasing a shooter past it),
Charge and Fall back, the button's label and count, the cap (a crew counts once, a full field spends nothing), and
each counter through the battle's own hit resolution. `--camera` checks that the whole field is in view and that the
camera stays put. `StoreScreenshots --only=orders` captures a real stage 3 battle holding and then charging.
