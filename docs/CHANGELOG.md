# Last Circle — changelog

What changed since the first playable version. Everything below is live in `main`
(server plugins `LastCircle.cs`, `LastCircleArena.cs`, `LastCircleAccess.cs`, config, map).

## New: the show layer (announcer)

Rust has no announcer voices, so the mode now speaks through a top-centre **CUI banner**, a
**coloured chat line** and a **sound sting** (built-in effect prefabs) — sent to every online
player unless marked personal.

| Event | Banner |
| --- | --- |
| Match start (`lastcircle.reset confirm`) | `LET THE GAMES BEGIN` |
| Phase change | `DAY N [NIGHT] — PVP RADIUS Xm — N INSIDE` |
| Shrink warning (30 s before) | `THE CIRCLE IS ABOUT TO GROW` |
| First player inside the circle | `<NAME> IS THE FIRST TO ENTER THE PVP ZONE` |
| First zone kill | `FIRST BLOOD — A killed B` |
| 5 / 10 kills | `N-KILL STREAK — NAME` |
| Most wanted (top streak ≥ 3, at phase change) | `MOST WANTED — NAME (N KILLS)` |
| Supply drop | `SUPPLY DROP — x, z` |
| Team elimination | `TEAM X IS ELIMINATED` |
| Tower door destroyed | `A DOOR AT THE TOWER HAS BEEN DESTROYED — FLOOR N` |
| Armada claimed | `THE ARMADA HAS BEEN CLAIMED BY NAME` |
| Winner | `WINNER — TEAM X` |

**Multi-kill titles** (Unreal-Tournament style): consecutive kills ≤ 4 s apart —
DOUBLE KILL / TRIPLE KILL are shown **to the killer only**; from 4 rapid kills up it goes
server-wide: MULTI KILL → MEGA KILL → ULTRA KILL → MONSTER KILL → LUDICROUS KILL → HOLY SHIT.
Kept rare on purpose: in a 75-player lobby only ~6 % of players ever reach 4 kills in a round.

## New: PvP feedback

- **Red vignette** while in the PvP zone + **blue (teal) vignette** for a moment after leaving;
  10 s grace on entry (countdown toast every second, vignette ramps, PvP activates with a sound
  at 0; leaving mid-grace cancels it and the grace charge stays).
- Grace re-arms after 5 minutes fully outside the zone.
- **Fire ring** on the boundary that scales with the circle (12 m spacing, up to 400 fire points).
- Toast on crossing the boundary, in-zone counter on the HUD, zone kill feed.
- Grace announces in chat (`X is entering the PvP zone`).
- HUD line can be toggled with `/lastcircle hud` (preference persisted per player).

## New: balance systems

- **Loot by radius**: elite crates in the inner ring, weapons/medical/food mid, basic outer.
- **Dynamic per-day loot**: 6 elite crates re-spawn each day at 0.55–0.9 of the current radius.
- **TC-based protection**: a Tool Cupboard outside the circle protects its structures; as soon as
  the TC is inside, everything of that TC becomes damageable instantly (owners/authed can still
  demolish their own). TC swallowed → owner notice.
- **Safe-zone decay**: protected TCs decay 1.5 %/min, ×(1 + 0.5 per extra team member), cap ×3.
- **50 m no-build buffer** outside the circle (bypassed if the builder's TC is inside).
- **Night slow shrink**: the circle keeps growing at night at half speed (`NightShrinkScale` 0.5).
- **Supply drop** inside the circle every 10 minutes (elite crate + chat coordinates).
- **Scrap** in every crate tier (25 / 10 / 5).
- **Dangerous animals** (bear, wolf, boar, tiger, snake, croc, shark) are removed inside the PvP
  circle; flying vehicles don't spawn until Day 2; vehicle locks.
- **Centre tower**: 3-storey indestructible tower with an Armada cache on top — only its three
  locked metal doors break; top floor has windows (shoot through, can't walk through).
- Endgame: designated main TC (`/lastcircle tc`), up to 3 voluntary TC changes before the final
  phase, final phase locks changes and destroys respawns for teams without a live main TC.

## Map: Warzone V4 (new, current)

- 6 km map, **3,120 m play radius** (was hard-coded 4,320 m), rounds run 200 → 1000 → 1700 → 2300 → 3120 m.
- Designed **centre town (24 buildings)**: flat plateau, clear 42 m plaza, ring street + six radial
  streets, six landmark anchors 60° apart (large apartment block, warehouse, supermarket, gas
  station, two small apartment blocks) and 18 portacabin cabins on the rim.
- **6 gate ramps** through a terraced plateau edge; 48 loot crates (6 plaza elite crates, sorted
  by radius into tiers); 300 cover props; 450 bushes.
- Native world curated: 45 low-value monuments removed inside 3,120 m; the remaining monuments are
  spread across the four day rings (7 / 7 / 9 / 21, plus 5 outside the final circle).

## Fixes and improvements

- PvP map marker scale fixed for 6,000 m worlds.
- Vignette rewritten: preloaded image with in-place colour updates (no black flash / re-download),
  30 Hz smooth fade, 2 s hold, night dimming, no raycast blocking (map stays clickable).
- Announcement banner now draws on the `Overlay` layer (was invisible on `Hud`) and repeated
  announcements no longer cut each other short (sequence-guarded hide timer, `BannerSeconds` config).
- V4 crate height validation in the arena plugin and launcher (crate y ≤ 10 for V4).
- Config gains `MapRadiusFraction`, `BannerSeconds`, `DebugLogEnabled`.

## QA tooling (server side)

- `lastcircle.dump` / `lastcircle.test state` — full debug dump: phase, config, flags, per-player
  PvP state (grace, streak, multi, vignette alpha, protection), team lines.
- `lastcircle.test skip | announce <text> | airdrop | tp <name> <x> <z> | kill <a> <b>`.
- `/lastcircle debug` (admin chat) — dump to server log + client console.
- `docs/TEST_PLAN.md` (goals checklist) and `docs/QA_RESULTS.md` (first pass: PASS/FAIL + evidence,
  screenshots in `docs/qa-evidence/`).
- Docs: `docs/ANNOUNCER.md`, `docs/PVP_FEEDBACK.md`, `docs/BALANCE.md`, `docs/MAP_V4.md`,
  `docs/CUSTOM_AUDIO.md`.
