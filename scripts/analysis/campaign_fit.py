#!/usr/bin/env python3
"""Turn CombatReviewSmoke --campaign-fit output into CampaignPacing's per-stage strength table.

    godot --headless --path . res://scenes/tests/CombatReviewSmoke.tscn -- --save-suffix=combat-review-campfit-1 \
        --campaign-fit --profiles=lag,cap --stages=1,7,13 > fit-1.log
    python3 scripts/analysis/campaign_fit.py fit-*.log [--write]

Each CAMPAIGN_FIT line is the strongest campaign strength s (enemy health ×(1 + s), damage ×(1 + s/2)) that a player
about to fight the stage beats on two seeds: "cap" has troops, spell and wagon trained to the caps their first clears
allow, "lag" is four troop levels and two wagon ranks behind with untrained spells and no relics. A later line for a
stage and profile replaces an earlier one. Each stage's strength is s_lag + share × (s_cap - s_lag) + offset: leaders
take LEADER_SHARE of the gap, mid-bosses (slot 5, where the zone has one) MIDBOSS_SHARE and zone bosses (slot 10)
BOSS_SHARE; a leader stops OUTLIER above its zone's median leader. A player who
never pays sits at about s_lag (the whole-campaign playthrough showed it), so every stage above that asks for
training they have to grind gold for; a squad trained to its caps (gold a purchase buys at once) wins them all.
The share ramps in from nothing at stage RAMP_FROM to its full value at RAMP_TO, so the first zone stays friendly.

PLAYTEST caps stages where the whole-campaign simulation (docs/PLAYTHROUGH_SIM.md) found a cliff: above some
strength the stage's enemies break the wagon in a minute and a half however well the squad is trained, so a share of
the fitted gap left the simulated free player losing dozens of times. Those stages take the strength the simulated
squad beat after a modest grind.

A stage where s_cap came out below s_lag (seed noise, or both at the search's ceiling) uses their mean for both. Every
stage needs a "cap" fit; a stage without a "lag" fit takes s_cap less the median gap of the stages that have both
(where neither hit the ceiling), and is marked "est" in the report. --write replaces the table in
scripts/core/CampaignPacing.cs; without it the table is printed with the per-stage inputs.
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACING = ROOT / "scripts/core/CampaignPacing.cs"
STAGES = 100
# Stages before FINAL_CAP_FROM all take the zone bosses' share since 9 November 2026 (the user asked for as hard as
# possible while a free player can still finish). It was 0.4 for leaders and 0.65 for mid-bosses, then 0.75 for all
# three until 15 December 2026, when squad orders and the troop cap had made the campaign easy (free 31 days, spender
# $27.96) and the user asked for it harder. Judged on four seeds (--seed-salt), 0.9 left one free player walled at
# stage 80 and another at 13 tries on stage 30; at 0.82 all four finished in 37-72 days.
LEADER_SHARE = 0.82
LEADER_OFFSET = 0.0
MIDBOSS_SHARE = 0.82
BOSS_SHARE = 0.82
# From zone 8 a grinding player's troops are at or near the last level (20), so grinding can't lift the squad any
# further (on earlier stages it can: replays raise the player level, and with it the troop cap), and a share in the
# fit's seed noise is a coin toss for a maxed squad. Those stages keep the earlier shares: at 0.75, squads at level
# 19-20 lost stage 79 15-19 times, stage 87 22 times and stage 89 14 times in a row, and the free player (swapping
# lineups) hit the 300-replay limit at stage 79.
FINAL_CAP_FROM = 71
FINAL_CAP_SHARES = {"leader": 0.46, "midboss": 0.7, "boss": 0.8}
RAMP_FROM, RAMP_TO = 3, 20
# Each zone climbs (12 November 2026): the three leaders after a zone boss take 70%, 80% and 90% of the leader share,
# so a zone opens with a breather and reaches full strength by its fourth stage. Before FINAL_CAP_FROM the share can't
# go above 0.75 (see above), so this eases those three stages rather than moving strength later. From FINAL_CAP_FROM
# the leaders' 0.4 becomes a climb from 0.28 on the zone's first stage to 0.52 on its ninth, the same on average.
# Since 15 December 2026 the climb is 0.34 to 0.58 (mid-bosses 0.7, bosses 0.8), so the last three zones ask as
# much of the squad as the earlier ones.
ZONE_OPENING = {1: 0.7, 2: 0.8, 3: 0.9}
FINAL_CLIMB = (0.4, 0.64)
LOWEST = -0.5
OUTLIER = 0.6
# Stages that field a boss (slot 10 in every zone, slot 5 where the zone has a mid-boss).
_UNITS = {u["Id"]: u for u in json.loads((ROOT / "data/units.json").read_text())["Units"]}
BOSS_STAGES = {s["StageNumber"] for s in json.loads((ROOT / "data/stages.json").read_text())["Stages"]
               if any(_UNITS[e["UnitId"]].get("IsBoss") for w in s["Waves"] for e in w["Entries"])}
# Stage: strength cap from a playthrough that found a cliff there. The caps measured on the old waves (stages 13,
# 25, 30, 80, 85 and 100) went when the waves were redesigned on 2026-11-05. Stage 2 fitted 0.688 between
# neighbours at 0.188: the playthrough's new player (two level-1 troops) lost it three times and replayed stage 1
# eleven times, and so did the spender. At 0.188 it is won first try; 0.35 still lost once.
# Stages 1 and 3 fitted 0.406 and 0.25 on 12 November (they were 0.188, with the same waves: two seeds of noise); the
# opening three stay at the strength the playthrough's new player is known to win first try.
# Stage 85's cliff in the 12 November playthroughs was not a strength problem: Shades (stealth, wagon damage) had
# been cast as zone 9 rank-fillers and broke the wagon in 45 seconds. They were taken out of the fodder instead.
PLAYTEST = {1: 0.188, 2: 0.188, 3: 0.188}
# Leaders and mid-bosses stop at this strength (enemy health ×3.25): fits above it mostly hit the search ceiling, and
# the playthrough found cliffs up there (a squad fitted to win loses every time a little past it).
MAX_STRENGTH = 2.25
# Zone: multiplier on every stage's strength, applied after the outlier caps and stopped at MAX_STRENGTH (bosses
# included). The fit's "cap" and "lag" squads trail the squads the whole-campaign playthrough actually brings from zone
# 6 on (a free player who ground zones 1-5 arrives at level 45+ with the full troop cap), so on the fitted strengths
# zones 6-9 went by with no losses at all (15 December 2026). A 30% push (zone 7 45%) made one seed fight for them and
# walled another at stage 80; 60% walled the free player at stage 87. 15% (zone 7 20%) is what four seeds all finished
# on. Zone 10 is left as fitted: by then the free player has ground zones 6-9.
ZONE_PUSH = {6: 1.15, 7: 1.2, 8: 1.15, 9: 1.15}
# Stage: multiplier replacing its zone's push. Stage 88 cost a free player 26 losses in a row at 1.3; stage 90 (zone
# 9's boss) cost one 29 losses and a spender 14 at 1.15; stage 92 cost the spender 15 (it arrives at level 44 with
# seventeen-level troops; the free player is near 70 there).
STAGE_PUSH = {88: 1.05, 90: 1.0, 92: 0.9}
CEILING = 3.7  # fits at or above this hit the search ceiling (4) and are lower bounds


def main():
    paths = [a for a in sys.argv[1:] if not a.startswith("--")]
    fits = {}
    for path in paths:
        for line in Path(path).read_text(encoding="utf-8", errors="replace").splitlines():
            if "CAMPAIGN_FIT: " in line:
                fit = json.loads(line.split("CAMPAIGN_FIT: ", 1)[1])
                fits[(fit["stage"], fit["profile"])] = fit
    missing = [s for s in range(1, STAGES + 1) if (s, "cap") not in fits]
    if missing:
        print("No cap fit for stages: " + ", ".join(map(str, missing)))
        return 1
    measured = [fits[(s, "cap")]["strength"] - fits[(s, "lag")]["strength"] for s in range(1, STAGES + 1)
                if (s, "lag") in fits and fits[(s, "cap")]["strength"] < CEILING and fits[(s, "lag")]["strength"] < CEILING]
    gap = sorted(measured)[len(measured) // 2] if measured else 0.0
    estimated = [s for s in range(1, STAGES + 1) if (s, "lag") not in fits]
    if estimated:
        print(f"Estimated s_lag as s_cap - {gap:.3f} (median of {len(measured)} measured gaps) for stages: "
              + ", ".join(map(str, estimated)))
    unbeaten = [k for k, fit in fits.items() if not fit["beatsLowest"]]
    if unbeaten:
        print(f"Players lose even at s = {LOWEST}: " + ", ".join(f"{s}/{p}" for s, p in sorted(unbeaten)))
    strengths = []
    report = []
    for stage in range(1, STAGES + 1):
        cap = max(LOWEST, fits[(stage, "cap")]["strength"])
        lag = max(LOWEST, fits[(stage, "lag")]["strength"] if (stage, "lag") in fits else cap - gap)
        if cap < lag:
            lag = cap = (lag + cap) / 2
        slot = (stage - 1) % 10 + 1
        boss = stage in BOSS_STAGES
        kind = "boss" if boss and slot == 10 else "midboss" if boss else "leader"
        final_cap = stage >= FINAL_CAP_FROM
        share = FINAL_CAP_SHARES[kind] if final_cap else {"boss": BOSS_SHARE, "midboss": MIDBOSS_SHARE, "leader": LEADER_SHARE}[kind]
        if kind == "leader":
            share = FINAL_CLIMB[0] + (FINAL_CLIMB[1] - FINAL_CLIMB[0]) * (slot - 1) / 8 if final_cap else share * ZONE_OPENING.get(slot, 1.0)
        ramp = min(1.0, max(0.0, (stage - RAMP_FROM) / (RAMP_TO - RAMP_FROM)))
        target = lag + share * ramp * (cap - lag) + (LEADER_OFFSET * ramp if slot not in (5, 10) else 0.0)
        if not boss:
            target = min(target, MAX_STRENGTH)
        strengths.append(round(target, 3))
        report.append(f"{stage:3d} slot {slot:2d}  lag {lag:6.3f}{' est' if stage in estimated else '    '}  cap {cap:6.3f}  "
                      f"gap {cap - lag:6.3f}  -> {target:6.3f}")
    # A leader at most OUTLIER above its zone's median leader: a fit far above its neighbours is usually two lucky
    # seeds (stage 85 fitted 1.56 against 0-0.5 around it, and a trained squad then lost it every time).
    for zone in range(STAGES // 10):
        leaders = [i for i in range(zone * 10, zone * 10 + 10) if i + 1 not in BOSS_STAGES]
        median = sorted(strengths[i] for i in leaders)[len(leaders) // 2]
        for i in leaders:
            if strengths[i] > median + OUTLIER:
                report[i] += f"  (outlier, capped at {median + OUTLIER:.3f})"
                strengths[i] = round(median + OUTLIER, 3)
    for i in range(STAGES):
        push = STAGE_PUSH.get(i + 1, ZONE_PUSH.get(i // 10 + 1, 1.0))
        if push != 1.0:
            report[i] += f"  (x{push:g})"
            strengths[i] = round(min(MAX_STRENGTH, strengths[i] * push), 3)
    # Playtest caps go on last, so a capped stage doesn't pull its zone's median down and drag its neighbours with
    # it (capping stage 2 first would have cut stages 6, 7 and 9 from 1.288 to 1.059). The median above therefore
    # still counts a capped stage at its fitted strength: zone 1's ceiling of 1.288 is stage 2's fit of 0.688 + 0.6,
    # and a refit that moves stage 2's fit moves stages 6, 7 and 9 with it. Check the first row after a refit.
    for stage, limit in PLAYTEST.items():
        if strengths[stage - 1] > limit:
            report[stage - 1] += f"  (playtest cap {limit:.3f})"
            strengths[stage - 1] = round(limit, 3)
    rows = ["\t\t" + ", ".join(f"{s:.3f}f".replace("-0.000f", "0.000f") for s in strengths[i:i + 10]) + ","
            for i in range(0, STAGES, 10)]
    table = "\n".join(row.replace("\t\t", "        ") for row in rows)
    if "--write" not in sys.argv:
        print("\n".join(report))
        print(table)
        return 0
    source = PACING.read_text(encoding="utf-8")
    updated, count = re.subn(r"(private static readonly float\[\] Strength =\n    \{\n)((?: {8}[^\n]*\n)*)(    \};)",
                             lambda m: m.group(1) + table + "\n" + m.group(3), source)
    if count != 1:
        print("Could not find the Strength table in " + str(PACING))
        return 1
    PACING.write_text(updated, encoding="utf-8")
    print(f"Wrote {STAGES} stages to {PACING.relative_to(ROOT)}; lowest {min(strengths):.3f}, highest {max(strengths):.3f}, "
          f"mean {sum(strengths) / len(strengths):.3f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
