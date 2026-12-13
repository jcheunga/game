#!/usr/bin/env python3
"""Turn CombatReviewSmoke --goal-fit logs into each campaign stage's star goals (scripts/core/StageGoals.cs).

    godot --headless --path . res://scenes/tests/CombatReviewSmoke.tscn -- --save-suffix=combat-review-goalfit-0 \\
        --goal-fit --stages=1,5,9 > fit-0.log
    python3 scripts/analysis/goal_fit.py fit-*.log [--write]

The reference is the "cap" player: the scripted player with its troops, spell and wagon trained to the caps its first
clears allow, at the stage's campaign strength, on two seeds.

- Second star, win in time: SWIFT_SHARE of its faster win, rounded down to 5 seconds. The goals ask for better play
  than the scripted player's, so it seldom earns them by itself: when the limits matched its own runs, the simulated
  spender met most goals, collected the chests and paid $24 for the campaign instead of $80 (December 2026).
- Third star, the challenge. Keep the wagon unscathed on stages built to go for it (the raider and siege recipes,
  whose briefings say the foes "dive for the wagon" or "make for your wagon"; about two a zone). Elsewhere, deploy no
  more than DEPLOY_SHARE of the fewest troops it deployed in a win: it deploys whatever is ready, so beating it means
  spending courage on the right troop at the right time. (Choosing the wagon wherever the trained player's wagon was
  hit made it 79 of 100 stages: from zone 2 on, most stages scratch the wagon.)

A stage the trained player lost on both seeds keeps the stage's old three-star time and a deploy limit from its
neighbours, and is reported. --write replaces the two tables in StageGoals.cs.
"""
import json
import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GOALS = ROOT / "scripts/core/StageGoals.cs"
SWIFT_SHARE = .9
DEPLOY_SHARE = .75
WAGON_TEXT = ("dive for the wagon", "make for your wagon")


def main():
    logs = [a for a in sys.argv[1:] if not a.startswith("--")]
    rows = []
    for log in logs:
        for line in Path(log).read_text(errors="replace").splitlines():
            if line.startswith("GOAL_FIT: "):
                rows.append(json.loads(line[len("GOAL_FIT: "):]))
    stages = {s["StageNumber"]: s for s in json.loads((ROOT / "data/stages.json").read_text())["Stages"]}
    swift, challenge, notes = {}, {}, []
    for n in sorted(stages):
        cap = [r for r in rows if r["stage"] == n and r["profile"] == "cap"]
        lag = [r for r in rows if r["stage"] == n and r["profile"] == "lag"]
        wins = [r for r in cap if r["won"]]
        text = stages[n]["Description"].lower()
        wagon = any(t in text for t in WAGON_TEXT)
        if wins:
            swift[n] = int(math.floor(SWIFT_SHARE * min(r["seconds"] for r in wins) / 5) * 5)
            deploys = max(4, math.floor(DEPLOY_SHARE * min(r["deployed"] for r in wins)))
        else:
            swift[n] = int(stages[n].get("ThreeStarTimeLimitSeconds") or 180)
            deploys = None
            notes.append(f"stage {n}: the trained player lost {len(cap)} of {len(cap)}; kept {swift[n]} s")
        challenge[n] = 0 if wagon else deploys
        lag_wins = [r for r in lag if r["won"]]
        lag_note = (f"lag won {len(lag_wins)}/{len(lag)}"
                    + (f", {min(r['seconds'] for r in lag_wins):.0f} s, {min(r['deployed'] for r in lag_wins)} deployed" if lag_wins else ""))
        kind = "wagon" if wagon else f"deploy {deploys}"
        print(f"{n:3} swift {swift[n]:3} s  {kind:10}  cap {[(r['seconds'], r['deployed'], r['wagonHit']) for r in cap]}  {lag_note}")
    # A stage without a measured deploy limit borrows its neighbours'.
    for n in sorted(challenge):
        if challenge[n] is None:
            near = [challenge[m] for m in (n - 1, n + 1, n - 2, n + 2) if challenge.get(m)]
            challenge[n] = near[0] if near else 25
    for note in notes:
        print(note)
    kinds = sum(1 for v in challenge.values() if v == 0)
    print(f"{kinds} wagon challenges, {len(challenge) - kinds} deploy limits; swift {min(swift.values())}-{max(swift.values())} s")
    if "--write" not in sys.argv:
        return
    source = GOALS.read_text()

    def table(values):
        ordered = [values[n] for n in sorted(values)]
        return "".join("        " + ", ".join(f"{v}" for v in ordered[i:i + 10]) + ",\n" for i in range(0, len(ordered), 10))

    for name, values in (("SwiftTable", swift), ("ChallengeTable", challenge)):
        source, count = re.subn(rf"(private static readonly int\[\] {name} =\n    \{{\n)((?: {{8}}[^\n]*\n)*)(    \}};)",
                                lambda m: m.group(1) + table(values) + m.group(3), source)
        assert count == 1, name
    GOALS.write_text(source)
    print(f"wrote {GOALS.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
