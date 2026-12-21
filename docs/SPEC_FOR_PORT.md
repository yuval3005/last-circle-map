# Last Circle — porting spec (hand this to Claude)

Written from the shipped source, not from intent. Every number below is a live constant in
`config/LastCircle.json`, `LastCircle.cs`, `LastCircleArena.cs`, or the map generator, and was
verified against the running mode. Where the design doc and the code disagree, the code wins —
the disagreements are listed at the end.

## 1. The one-sentence pitch

Survival battle royale **turned inside out**: the storm starts as a 200 m circle around a
15-storey tower and grows *outward* until the whole 6 km island is PvP; the last team holding
a living player and a main Tool Cupboard wins.

## 2. What already exists (do not rebuild it)

| Thing | Where | What it gives a port |
|---|---|---|
| Match clock + phases | `LastCircle.cs` (`Tick`, `AdvancePhase`) | day/night cycle, radius interpolation, persistence across restarts |
| PvP zone logic | `LastCircle.cs` (`InPvpZone`, grace, `UpdateVignette`) | who is flagged, grace, re-arm |
| TC / main-TC rules | `LastCircle.cs` (`AssignMainTc`, `HandleTcDestroyed`) | 3 voluntary changes before final phase, locked in final |
| Dynamic loot + airdrops | `LastCircle.cs` (`UpdateDynamicLoot`, `SpawnZoneAirdrop`) | moving loot and timed contested drops |
| Arena crates + tower | `LastCircleArena.cs` (`RefreshCrates`, `FillSupplies`, `ArmadaCrate`) | 48 radius-sorted crates, tower cache |
| Map | `RoundMap/WarzoneV4/` | 6,000 m world, 24 buildings, 3,120 m play radius |
| Announcer / vignette / fire ring | `LastCircle.cs` | the readability layer |

## 3. Core loop (port this verbatim)

1. Spawn in the ring band **r 203–230 m** on the plateau, 20 s spawn protection, a starter
   crate within reach (18 cabins, one crate each).
2. Opening circle is **r 200 m** around the tower. Six elite crates sit in the 42 m plaza
   (r 38 m) — reachable in a sprint, contested from minute one.
3. Build, craft, loot. The circle grows; everything you built stays behind until the ring
   reaches it.
4. Every day the ring takes another band; at night it keeps growing at **0.5×** speed.
5. Final circle r **3120 m** (map radius × 0.52): a team with no main TC loses respawn rights.
   Last team with a living member and a TC wins.

## 4. Numbers that must match

| Constant | Value | Note |
|---|---|---|
| Day length | 60 min | `DayDurationMinutes` |
| Night length | 30 min | `NightDurationMinutes`, growth ×0.5 |
| Day-end radii | 1000 / 1700 / 2300 / 3120 m | = fractions 0.32051282, 0.54487179, 0.73717949, 1.0 of 3120 |
| Opening radius | 200 m | `InitialRadiusFraction` 0.064 |
| Phase tick | 10 s | banner warns 30 s before a day ends |
| PvP grace | 10 s | `PvpGraceSeconds`; re-arm after 300 s fully outside |
| Safe-zone decay | 1.5 %/min | ×(1 + 0.5 per extra member), cap ×3 |
| Build buffer | 50 m outside the ring | `BuildBufferMetres` |
| Dynamic elite crates | 6 per day, band 0.55–0.9 R | `DynamicLootCount` |
| Airdrop | every 10 min, band 0.45–0.85 R | coordinates broadcast |
| Vehicles | aircraft locked until Day 2 | `VehicleSpawnUnlockDay` |
| Fire ring | 12 m spacing, max 400 points, 5 s refresh | boundary read |
| Announcer | streaks 5/10, multi-kill 4+, most wanted, etc. | `docs/ANNOUNCER.md` |

## 5. Loot (48 static + moving)

Radius-sorted index → tier: `0–7` elite (6 plaza r38 + 2 plots r72) · `8–15` weapon (uzi/pump/
bolt/revolver + 48/24/20/24 ammo + bandage×2 + scrap 25, cycling) · `16–23` medical (2 syringes,
3 bandages, cloth 30, scrap 10, +large medkit on even) · `24–31` food (5 scrap) · `32–47` basic
(single vanilla normal crate). Destroyed crates respawn on a 5-minute check; existing crates are
never refilled in place.

## 6. Win condition (exact)

At final radius: teams with no main TC, or whose main TC was destroyed, lose respawn rights —
remaining members still fight. When only one team has a living member **and** respawn rights,
announce `WINNER — TEAM <name>`. Before final phase: up to 3 voluntary main-TC changes;
replacing a destroyed TC does not consume one. Main-TC assignment is **in-memory only** and is
lost on restart — that is a known gap, not a design choice.

## 7. The one thing that is NOT portable as-is

The Rust host supplies movement, building, crafting, weapons, vehicles, animals and NPCs.
A port needs either a Rust server (what ships today) or those systems rebuilt generically.
The mode itself is: clock + circle + flag + decay + loot + win check (~1,800 lines of C#).

## 8. Where the docs and the code disagree (verify before trusting)

- `docs/README` table says Warzone **V4** is current and gives V3 SHA; V4 is the one the
  launchers use — treat V4 as current.
- `docs/GAMEPLAY_CORE.md` says day ends 25% / 50% / 75% / 100% in one table and
  0.32 / 0.54 / 0.74 / 1.0 in its tuning table. The config (and the code) use
  0.32 / 0.54 / 0.74 / 1.0 → 1000 / 1700 / 2300 / 3120 m. The 25/50/75 figure is stale.
- README says "75 player slots"; the map metadata is the authority for the deployed build.
- Elite crates: docs say 8 elite per day + 6 dynamic; the plaza holds 6 and the two plots
  hold 2 — both statements are true, do not "fix" one of them.
