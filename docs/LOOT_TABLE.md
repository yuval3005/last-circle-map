# Loot spawn table — every spawn, where it is, why it is there

Source of truth: `RoundMap/WarzoneV4Layout.cs` (positions/tiers, 48 sorted sites),
`RoundPreviewServer/carbon/plugins/LastCircleArena.cs` (`RefreshCrates`, `FillSupplies`, `ArmadaCrate`),
`RoundPreviewServer/carbon/plugins/LastCircle.cs` (`UpdateDynamicLoot`, `SpawnZoneAirdrop`),
`config/LastCircle.json` (`DynamicLootCount`, `AirdropIntervalMinutes`), plus BetterLoot for world containers.

Design rule that drives every entry: **reward follows risk.** The closer a crate is to the tower
(and the longer a player must fight to hold it), the better its tier; the further out, the more the
crate is about *keeping a rotation alive* (weapons → meds → food) and the less it is worth dying for.
The index column below is the crate's position in the radius-sorted list — the mod uses that index
for the tier, so the table order is exact.

## Layer A — 48 static arena crates (index → tier)

Tier by index (set in `LastCircleArena.RefreshCrates` / `FillSupplies`):
`0–7` elite (`crate_elite`, vanilla loot) · `8–15` weapon cache · `16–23` medical cache ·
`24–31` food/supply cache · `32–47` basic (`crate_normal_2`, vanilla loot).

| # | Where (building) | x, z | r (m) | Tier | Contents | Why it belongs here |
|---|---|---|---|---|---|---|
| 0 | plaza | 32.9, -19.0 | 38 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 1 | plaza | -32.9, -19.0 | 38 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 2 | plaza | -32.9, 19.0 | 38 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 3 | plaza | 0.0, 38.0 | 38 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 4 | plaza | 32.9, 19.0 | 38 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 5 | plaza | -0.0, -38.0 | 38 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 6 | lighthouse | 0.0, -70.0 | 70 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 7 | stables_a | 70.3, -26.7 | 75 | elite | vanilla crate_elite loot | hot-zone elite — the best loot sits in the middle where the fight is; this is the reward for pushing/first in |
| 8 | lighthouse | -14.1, -75.9 | 77 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 9 | stables_a | 88.5, -24.3 | 92 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 10 | lighthouse | -20.0, -90.0 | 92 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 11 | warehouse | -10.6, 94.5 | 95 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 12 | warehouse | -4.0, 100.4 | 100 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 13 | supermarket_1 | -85.3, 56.1 | 102 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 14 | supermarket_1 | -90.9, 49.4 | 104 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 15 | supermarket_1 | -94.5, 44.6 | 104 | weapon | pistol.semiauto + 32 ammo / shotgun.pump + 12 ammo (alternating); scrap 25 | inner-ring weapon cache — first real firepower after spawn; close enough to contest, far enough to require a move |
| 16 | supermarket_1 | -97.6, 38.5 | 105 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 17 | warehouse | -11.9, 106.1 | 107 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 18 | stables_a | 103.1, -35.5 | 109 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 19 | warehouse | -1.7, 109.0 | 109 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 20 | supermarket_1 | -99.8, 45.1 | 110 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 21 | supermarket_1 | -92.4, 74.0 | 118 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 22 | junkyard_1 | -85.9, -89.8 | 124 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 23 | radtown_small_3 | 89.2, 96.1 | 131 | medical | syringe.medical x2, bandage x3, cloth 30, scrap 10 | mid-ring medical cache — keeps a squad alive while rotating with the circle |
| 24 | junkyard_1 | -126.4, -37.0 | 132 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | outer-ring supply cache — sustains a long rotation / long night away from base |
| 25 | radtown_small_3 | 134.2, 37.5 | 139 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | outer-ring supply cache — sustains a long rotation / long night away from base |
| 26 | junkyard_1 | -113.3, -86.2 | 142 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | outer-ring supply cache — sustains a long rotation / long night away from base |
| 27 | junkyard_1 | -130.0, -64.3 | 145 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | outer-ring supply cache — sustains a long rotation / long night away from base |
| 28 | cabin_d | -144.8, -34.5 | 149 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 29 | cabin_a | 148.5, 23.8 | 150 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 30 | radtown_small_3 | 119.6, 92.1 | 151 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | outer-ring supply cache — sustains a long rotation / long night away from base |
| 31 | radtown_small_3 | 138.2, 67.9 | 154 | food | can.beans x2, chocolate x2, granolabar x2, scrap 5 | outer-ring supply cache — sustains a long rotation / long night away from base |
| 32 | cabin_d | 110.2, -111.1 | 156 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 33 | cabin_a | -103.5, 117.5 | 157 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 34 | cabin_a | -32.7, -155.1 | 159 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 35 | cabin_d | 31.8, 156.5 | 160 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 36 | cabin_e | 171.7, -57.6 | 181 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 37 | cabin_b | -173.0, 56.6 | 182 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 38 | cabin_e | -129.7, -128.9 | 183 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 39 | cabin_b | 131.2, 128.4 | 184 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 40 | cabin_b | 41.8, -184.9 | 190 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 41 | cabin_e | -42.0, 186.5 | 191 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 42 | cabin_f | -178.1, -109.4 | 209 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 43 | cabin_c | 180.1, 108.9 | 210 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 44 | cabin_f | 180.5, -113.6 | 213 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 45 | cabin_c | -181.9, 112.1 | 214 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 46 | cabin_c | 1.8, -221.0 | 221 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |
| 47 | cabin_f | -2.4, 223.0 | 223 | basic | vanilla crate_normal_2 loot | cabin starter crate — safe-ish first loot in the spawn band (r 148-223 m) |

Notes:
- Indices 0–5 are the six open-plaza crates (r = 38 m, angles 30°+60°·k) — the only elite loot that
  does not require opening a tower door. They are deliberately in the open: looting them is a
  fight, not a chore.
- Indices 6–7 (lighthouse r 70 and stables_a r 75) are the next-nearest spawns, so the very first
  minute already has a reasonable "run for the elite" route.
- Every anchor building holds 3–6 crates (lighthouse 3, stables 3, warehouse 4, junkyard 4,
  radtown_small_3 4, supermarket 6) — the bigger the plot, the more crates, so big buildings are
  worth clearing.
- Every portacabin holds exactly 1 basic crate — 18 starter crates in the spawn band (r 148–223 m).
- Crates are spawned by `LastCircleArena` on server init, are `enableSaving=false`, and respawn on
  the same positions after a plugin reload. Crates 8–31 have their vanilla refresh disabled so the
  mod's own contents (`FillSupplies`) cannot be replaced; 0–7 and 32–47 use vanilla loot tables.

## Layer B — dynamic elite loot (6 crates per day)

| Where | When | Contents | Why |
|---|---|---|---|
| Random ring band: `0.55–0.90 × current radius`, any angle (terrain height +0.3 m, never water); old set killed at each phase change | At every day-phase change (`UpdateDynamicLoot`) | `crate_elite` (vanilla) | The circle is moving, the loot must move with it: fresh elite crates in the *new* safe-of-the-moment ring give late joiners and outside-line players a reason to push in. They live in the band, not the centre, so the tower keeps its status. |

Config: `DynamicLootCount` = 6 in `config/LastCircle.json`.

## Layer C — airdrop (every 10 min)

| Where | When | Contents | Why |
|---|---|---|---|
| Random point inside the current circle, `0.45–0.85 × radius`; announced in chat/banner with coordinates (`SUPPLY DROP — x, z`) | `AirdropIntervalMinutes` = 10 | `crate_elite` (vanilla) | A timed, announced, contestable hot-spot — it pulls players together without forcing anyone; the coordinate banner makes it a race and a trap at the same time. |

## Layer D — the Armada cache (tower top, one per session)

| Where | When | Contents | Why |
|---|---|---|---|
| Top storey of the centre tower, behind 3 armoured doors (3000 hp each) | Spawned with the tower; claimed by first player to loot it (`OnLootEntity`) | minigun, 1000 rifle ammo, heavy plate armour set, 2 medical syringes (from `LastCircleArena` `ArmadaCrate`) | The prize for the hardest place on the map. It is one-shot per session, announced when claimed, so it is a trophy, not a farm. |

## Layer E — world containers (BetterLoot)

Global BetterLoot tables stay for the normal world (crates, barrels, monuments), **outside** the
mod's 48 arena crates and the 3 mod-spawned loot paths above. Intended policy:
- `crate_normal_2` / `crate_normal` / `crate_basic`: vanilla Rust tables (baseline).
- `crate_elite` (native monuments), airdrop: vanilla Rust tables.
- Barrels/road signs: vanilla scrap/components tables.
- Our mod crates (Layer A) and dynamic/airdrop (B/C) must never be re-rolled by BetterLoot — verify
  `Round-map arena loot checked` + crate contents after any BetterLoot change.

Why: the mod's economy is the scarce/important one; world loot is Rust's normal background noise.
Changing vanilla tables later (e.g. cutting scrap) is a deliberate balance lever, not a default.

## Anti-patterns (what NOT to do)

- Do not add a crate tier at the tower base — the tower already has the Armada and 3 doors; more there
  just concentrates everything in one room.
- Do not give cabins elite crates — the spawn band must be safe-ish; elite loot must require a move.
- Do not put crates inside locked rooms without a door path — unreachable loot is a bug (the arena
  validates a walkable raycast hit at the authored floor height; `Arena crate N has no walkable
  surface` means a crate was dropped/hidden and skipped).
- Do not change crate counts per building without re-balancing the 8/8/8/8/16 index split — the
  radius sort is what maps building → tier.
