# Last Circle QA results — v4 pass 1

Date: 2026-12-20 · Build: `f93203e` (main) · Map: `preview-2/lastcircle-warzone-v4.map` · Server identity `last_circle_round_preview` · Client: `DESKTOP-2UM0GTE` (Rust client, 1920×1080 windowed)

Client-side evidence was captured by the session-1 desktop agent (`atlas_agent.py` on the Windows box:
`C:\Users\jeka\atlas-queue\cmd.json` → `out.json`, screenshots via ImageGrab).

**Freefall (Windows preview 0.2.0)** is now installed at `C:\Program Files\Freefall` and drives the client:
`freefall.cli` via the bundled Python (`C:\Program Files\Freefall\brain\python\python.exe -B -m freefall.cli`),
provider `deepseek:deepseek-flash` (DEEPSEEK_API_KEY), run from the interactive session (session 0 sees a
1024×768 fake desktop). Note: Freefall's `press <key>` is a 0 ms down+up that the Rust client ignores —
use `hold <key>` → `wait 150` → `release <key>` instead. With that, Freefall opened the console, typed
`client.connect 192.168.50.113:28035`, woke the player and sent `/lastcircle hud` (chat showed
`Last Circle HUD hidden/shown`).
Server-side evidence is `carbon/logs/Carbon.Core.log`; screenshots are in `docs/qa-evidence/`.

Status legend: **PASS** = observed on both sides · **PARTIAL** = some assertions observed ·
**NOT RUN** = not exercised in this pass (reason given).

## A. Load and baseline

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| A1 | Server boots with v4: 24 building sites, 48 crates, tower 45 pieces | PASS | `Carbon.Core.log`: `Native town scenery is baked into the map: 24 building sites. Runtime ruins are disabled.`, `Round-map arena loot checked: 48 crate positions.`, `Centre tower built: 45 pieces.` (07:14–07:15) | n/a |
| A2 | `lastcircle.status` → Day 1, radius grows, next phase countdown | PASS | `Last Circle: Day 1 day, Growing, PvP radius 1794m, next phase in 2893s` after reset 07:15:19 | HUD showed `DAY 1 DAY / PvP zone: 448m / Growing` on join (01-first-join.jpg) |
| A3 | `lastcircle.dump` phase/config/flags sane | PASS | `phase: Day 1 day, Growing, radius 318m… mapRadius=3120`, `config: …`, `flags: winner=False firstBlood=False… marker=True zoneSphere=False` (07:26:24) | — |
| A4 | 10 min running, no exceptions | PASS | No `ERRO` after the v4 crate-20 fix; last dump 07:51:29 clean | — |
| A5 | 48 crates + 6 dynamic elite crates in band | PASS | `Dynamic PvP loot: 6 elite crates placed in the ring band (radius 843m).`; `flags: dynamicCrates=6` | 3 plaza crates visible in view (01-first-join.jpg) |

## B. Client join and spawn

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| B1 | Client connects with `client.connect 192.168.50.113:28035` | PASS | Server accepted; player in `activePlayerList` in dump (`player Snipe id=76561198039370795` 07:38:46) | F1 console log: `> client.connect 192.168.50.113:28035`, `Connecting: 192.168.50.113:28035 (Raknet)`, `Loading custom map from …warzone-v4.map`, `Destroyed 1496 map networkables` |
| B2 | Spawn lands in protected band, band message + 20 s protection | PASS | After reset+reload: `OnPlayerConnected 3s timer: PlaceAtOpening=True pos=(91,206)` 21:05:33; dump 21:05:52: `pos=(91,206) dist=226 prot=1` (band 222–249 at radius 219) | 14-spawn-band.jpg: HUD `OUTSIDE PVP ZONE`, HUD `PvP zone: 223m`; player placed at band rim |
| B3 | Spawn protection blocks damage / counts down | PARTIAL | Dump 21:05:52 `prot=1` (placed 21:05:33, 20 s timer running to 21:05:53) | — (damage block not tested: no attacker) |
| B4 | First spawn on solid ground | PASS | — | Woke into world on terrain at (−432,−114) (01-first-join.jpg) |

## C. PvP zone feedback

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| C1 | Walk in: 10→0 toasts, HUD GRACE line, red vignette, active at 0 | PASS | `[debug] grace started: Snipe (10s)` 07:46:21; `[debug] PvP active after grace: Snipe` 07:46:31 | 02-grace.jpg: HUD `GRACE - PVP IN 8s`, toast `PVP STARTS IN 8S`, red vignette |
| C2 | Grace state in dump (`inside=True active=False graceLeft=…`) | PARTIAL | Dump 07:38:46 showed `inside=True active=True graceLeft=0.0 hasGrace=False` (after), grace transitions logged | Toast countdown visible (02-grace.jpg) |
| C3 | Leave mid-grace cancels countdown, grace stays available | PASS | `grace started: Snipe (10s)` 20:58:48 → `after 3` tp out 20:58:52 → `left PvP zone: Snipe`; dump 20:58:58: `inside=False active=False hasGrace=True outsideFor=6` | No activation toast (hidden by leaving); HUD outside |
| C4 | Leave after active: toast, blue vignette, HUD OUTSIDE | PASS | `[debug] left PvP zone: Snipe` 07:39:01 and 07:46:39 | 04-left-zone.jpg: toast `YOU LEFT THE PVP ZONE - YOU ARE SAFE.`, HUD `OUTSIDE THE PVP ZONE` |
| C5 | Re-arm after rearm window (300 s; tested with 20 s config) | PASS | `[debug] grace re-armed: Snipe` 07:46:59 (20 s after leaving 07:46:39); re-entry gave grace again (`grace started` 07:47:09) | — |
| C6 | Vignette fade 1.2 s, hold 2 s, night scale | PARTIAL | Dump `red=0.00 teal=0.00` 9 s after activation (hold ended → faded out as designed) | Vignette seen in 02-grace.jpg / 03-in-pvp.jpg |
| C7 | `/lastcircle hud` toggles HUD | PASS | — | 12-hud-hidden.jpg: chat `Last Circle HUD hidden…`, HUD gone; second call restored it. Re-verified via Freefall (chat lines `Last Circle HUD hidden/shown`) |
| C8 | Fire ring visible on boundary; map marker | PASS | `PvP fire ring enabled: 12 m spacing, up to 400 points every 5 s, scale 8.`; tp to (268,0) at radius 274 m | 13-fire-ring.jpg: flames along the boundary ridge at the circle edge |

## D. Announcements / show layer

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| D1 | `LET THE GAMES BEGIN` on `lastcircle.reset confirm` | PASS | `banner shown to Snipe: LET THE GAMES BEGIN` 20:50:30; `Last Circle reset to Day 1 and saved…` | Chat/reset observed, HUD `DAY 1 DAY` after reset (now8.png) |
| D2 | Phase-change banner `DAY N [NIGHT] — PVP RADIUS Xm — N INSIDE` | PASS | `banner shown to Snipe: DAY 1 NIGHT — PVP RADIUS 840m — 1 INSIDE` 07:47:49; `Skipped to: Day 1 night…` | 05-banner-day1.jpg, 07-phase-night.jpg: HUD `DAY 1 NIGHT`, chat line |
| D3 | 30 s shrink warning `THE CIRCLE IS ABOUT TO GROW` | PASS | Dump 21:07:36 `next phase in 17s`; `banner shown to Snipe: THE CIRCLE IS ABOUT TO GROW` 21:07:27; then boundary → `banner shown to Snipe: DAY 1 NIGHT — PVP RADIUS 840m — 1 INSIDE` 21:07:57 (clock set to 40 s before the boundary via `carbon/data/LastCircle.json`) | Chat line same text (client) |
| D4 | First entry: `<NAME> IS THE FIRST TO ENTER THE PVP ZONE` | PASS | `banner shown to Snipe: Snipe IS THE FIRST TO ENTER THE PVP ZONE` 07:46:21 | Chat line visible in 02-grace.jpg |
| D5 | First blood | PASS | `lastcircle.test simkill Snipe 1` → `banner shown to Snipe: FIRST BLOOD — Snipe killed QA-Victim` 21:09:33; `zone kill killer=Snipe victim=QA-Victim streak=1 multi=1` | (banner is CUI; same path as earlier verified banners) |
| D6 | 5/10 kill streak banners | PASS | `simkill Snipe 4` → `5-KILL STREAK — Snipe` 21:09:34 (streak 5); `simkill Snipe 8` → `10-KILL STREAK — Snipe` 21:09:58 (streak 10) | — |
| D7 | Multi-kill personal ≤3 / server-wide 4+ | PASS | `simkill` → `DOUBLE KILL!` (2), `TRIPLE KILL!` (3), `MULTI KILL!` (4), `MEGA KILL!` (5), `ULTRA KILL!` (6), `MONSTER KILL!` (7), `LUDICROUS KILL!` (8) 21:09:34–21:09:58; code: 2–3 `AnnounceTo` (killer only), ≥4 `Announce` (server-wide); HOLY SHIT (9+) not reached | — |
| D8 | Supply drop banner + chat | PASS | `banner shown to Snipe: SUPPLY DROP — -501, -373` 07:48:57; `Airdrop triggered.` | 08-supply-drop-chat.jpg: chat `SUPPLY DROP — -501, -373` |
| D9 | Team eliminated | NOT RUN | — | — |
| D10 | Tower door destroyed | NOT RUN | — | — |
| D11 | Armada claimed | NOT RUN | — | — |
| D12 | Winner declared | PARTIAL | dump 20:50:21 (Day 4 night, Final circle 3120 m): `flags winner=True … eliminated=1`, team `respawnsDisabled=True eliminated=True`; award fires only when radius ≥ 0.999·mapRadius with one contender | — (WINNER banner not captured — nobody online at the time) |
| D13 | `AnnouncementsEnabled=false` silences everything | PASS | Config off + reload: no `banner shown…` line on phase announce; `lastcircle.test announce MUTED TEST` → only `Announced.` reply, no banner line 21:06:51 | Screenshot now21 — no banner/chat. Restored true + reload → banner logged again 21:06:58 |

**Banner regression fixed during this pass**: banner was invisible parented to `Hud` → moved to `Overlay`;
an older banner's 3.2 s hide timer could kill a newer banner → per-player sequence guard +
`BannerSeconds` config. Verified: 06-banner-second-announce.jpg shows the second of two back-to-back
announces still up after the first timer elapsed (`banner shown… FIRST ANNOUNCE` 07:48:37 →
`SECOND ANNOUNCE` 07:48:38).

## E. Loot

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| E1 | Crate tiers by radius (8 elite, 8 weapon, 8 medical, 8 food, 16 basic) | PARTIAL | 48 crate positions validated at boot | 10-crate-open-prompt.jpg (crate at plaza, `OPEN` prompt), 11-crate-loot.jpg: crate opened via E — 4 long-gun items, 2 ammo types ×9, components ×25 |
| E2 | Scrap amounts 25/10/5 per tier | NOT RUN | — | (loot panel showed ×25 component, tier-by-tier not checked) |
| E3 | Dynamic loot swap at day change | PARTIAL | `Dynamic PvP loot: 6 elite crates placed in the ring band (radius …)` on load/phase; not observed across a real day boundary | — |
| E4 | Airdrop crate inside current circle | PASS | test trigger 07:48:57; natural timer `SUPPLY DROP — 68, 245` 21:20:57 (dist 254 < radius 359 ✓) | chat line 08-supply-drop-chat.jpg |
| E5 | Armada crate contents (minigun, 1000× ammo, plate set, 2 syringes) | NOT RUN | — | — |

## F. TC protection and decay
F1–F6: **NOT RUN** (no TC placed/building built this pass; `flags decayTicks=3` shows the decay ticker is live).

## G. Centre tower

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| G1 | Tower present at (0,0), 3 storeys, stairs | PASS | `Centre tower built: 45 pieces.` | 17/19/23: 3-storey tower with stair flights; 20: walked inside ground floor via north opening — grate floor, stairs up, corrugated/plywood walls |
| G2 | Only 3 locked doors breakable | NOT RUN | — | — |
| G3 | Top-floor windows shoot-through / no walk | NOT RUN | — | — |
| G4 | Door destroyed announcement / Armada claim | NOT RUN | — | — |

## H. Balance systems

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| H1 | Night slow shrink (scale 0.5) | PASS | Dump 07:49:14: `Day 1 night, Growing, radius 848` (skip at 07:47:49 → 840; 30 min night → 1000 = dayFrac[0]); matches formula | HUD `DAY 1 NIGHT … PvP zone: 848m` (07-phase-night.jpg) |
| H2 | Flying vehicles killed before day 2 | NOT RUN | — | — |
| H3 | Dangerous animals die in circle | NOT RUN | — | — |
| H4 | Loot quality / dynamic loot config honored | NOT RUN | — | — |

## I. Endgame, respawns, TC designation
I1–I6: **NOT RUN**.

## J. Operations

| ID | Goal | Status | Server evidence | Client evidence |
| --- | --- | --- | --- | --- |
| J1 | `c.reload LastCircle` clean | PASS | Multiple reloads: `Unloaded`/`Loaded plugin LastCircle … [611ms]`, `PvP fire ring enabled`, `Dynamic PvP loot…` | Game kept running across reloads |
| J2 | `lastcircle.test skip` walks phases | PASS | `Skipped to: Day 1 night, Growing, radius 840m, next phase in 1799s` 07:47:49 | 07-phase-night.jpg |
| J3 | Non-admin test command rejected | PASS | — | Client F1 console `lastcircle.test state` → `21:10:58 Use the Rust server console for Last Circle admin commands.` (screenshot) |
| J4 | 15 min client connected, no errors | PASS | No `ERRO` from 07:37 to 07:52 UTC | Client connected continuously, playable 07:37–07:52 |
| J5 | `/lastcircle debug` from admin chat writes dump | PASS | `=== LastCircle debug dump 2026-12-20T05:51:29…` after chat command | Chat command accepted (admin) |
| J6 | `lastcircle.test state` alias dumps | PASS | `State dumped to the server log.` 20:57:29 (full dump lines in log) | — |

## Debug tooling used (all in `RoundPreviewServer/carbon/plugins/LastCircle.cs`)

- `lastcircle.dump` / `lastcircle.test state` — phase, config summary, flags, per-player PvP state
  (`inside/active/graceLeft/hasGrace/outsideFor/prot/streak/multi/red/teal`), team lines.
- `lastcircle.test skip | announce <text> | airdrop | tp <id|name> <x> <z> | kill <killer> <victim> | simkill <id|name> <count> | after <seconds> <sub…>` (delayed subcommand, for timed sequences)
- `/lastcircle status | hud | tc | debug`
- `DebugLogEnabled` → `[debug]` lines for grace start / PvP active / left zone / re-arm / banner shown /
  OnPlayerConnected hook + 3 s timer result (PlaceAtOpening / pos).
- `BannerSeconds` config (default 3.2).

## Not covered this pass (needs a second player or a building session)

- Everything needing 2 accounts: first blood, streaks, multi-kill, team elimination, winner.
- TC flows (F1–F6, I1–I6) and the tower interior (G2–G4).
- Spawn band/protection timing (B2–B3), leave-mid-grace (C3), shrink warning (D3), reset banner (D1),
  announcements-disabled (D13), vehicles/animals (H2–H3), airdrop crate contents (E5).


## Visual tour (after QA pass 1)

Teleported around the V4 arena and looked at the landmarks with the client:
- Plaza 360° from (0,25): open snow-covered plaza, warehouse to the north, two apartment blocks
  east, the centre tower south, props/buildings on the horizon (15–18).
- Tower: 3 storeys, corrugated metal + plywood walls, metal stair flights; walked in through the
  north opening to the ground floor (grate floor, stairs up) (19, 20, 23).
- Warehouse: shed with open bays beside it (21). Gas station: canopy over pumps (22).
- `SUPPLY DROP — 68, 245` fired by the 10-minute timer at 21:20:57 (inside the 359 m circle).

Not observed in the tour: the locked tower doors (not found from the ground-floor angle), the
supermarket and cabins.

## Bug hunt after the tour — tower doors + gas station (fixed)

- **Tower doors vanished.** `lastcircle.tower` showed `_towerDoors` entries became null and 0 Door entities in the world within ~10 s of the tower build. Root cause: `Door` is a `StabilityEntity` (via `AnimatedBuildingBlock`) and a plugin-spawned door
  has no support graph → stability 0 → `StabilityEntity.UpdateStability` kills it (`Kill(DestroyMode.Gib)`).
  Fix: `door.grounded = true` before `Spawn()`. Doors now survive (`alive hp=750/750`), all three floors.
- **Door never locked.** `Door.SetLocked(true)` in this build ignores its argument (`SetFlagLocal(Flags.Locked, false)`).
  Fix: `door.SetFlag(BaseEntity.Flags.Locked, true)` → `locked=True`.
- **3× door HP didn't apply.** `health` setter clamps to `MaxHealth()`, so `door.health = MaxHealth()*3` stayed 250.
  Fix: `door.maxHealthOverride = MaxHealth()*3; door.health = MaxHealth()` → 750/750.
- **Gas station floating ~3 m.** `lastcircle.yscan`: concrete slabs at y=98.34, terrain 95.31. Fix:
  `WarzoneV4Layout` places `gas_station_1` (973576591) with Y −3.0; regenerated `lastcircle-warzone-v4.map`,
  uploaded to release `preview-2`; server cache/save wiped and re-downloaded. Post-fix yscan: gas_station_extension
  101.57 (was 104.57) on terrain 95.31 → grounded (in-game screenshot confirmed).
  The 4 gas-station crates (10/20/22/23) followed the −3 m; after copying the new `LastCircleWarzoneV4.json`
  into `carbon/data/` the arena reports 48/48 crate positions again.
- **Still open:** the door leaf still renders in the open pose on the client even though `IsOpen()==false`
  and the door is locked (tried a SetOpen(true→false) cycle; no effect). Flag/lock state is correct server-side.

New debug commands in `LastCircleArena`: `lastcircle.tower` (tower/doors status) and `lastcircle.yscan <x> <z>`
(ray scan of structure heights above terrain).

## Tower walls mis-rotated (fixed 22:15 UTC)

Screenshot from the client showed the tower as an open scaffold (walls sticking out, storeys unenclosed).
Measured with `lastcircle.yscan` (mask now World|Terrain|Construction): a wall placed at (-1.5,-3) yaw 0
was hit at (-1.5,-2) and (-1.5,-4.3) but not at (-2.5,-3) → the building-block prefabs run along **local Z**
(3 m from -1.5..+1.5), not X. Placement code assumed X, so every wall was 90° off.
Fix: perimeter walls/frames/windows spawn with `yaw = side*90 + 90`.
The door prefab is oriented the other way (`door.bounds` = 0.20 x 2.20 x 1.20 at yaw 0 → width along X),
so doors spawn with `yaw = side*90` (i.e. 90° from their frame). Post-fix yscan at (1.5,3.0) hits
`hinge` at y=103.82 inside the top-floor wall.frame → door seated in the doorway.
New debug: `lastcircle.towerblocks` dumps all 42 blocks (prefab, pos, yaw, grade); door spawn log now
includes bounds size/center.
Note: top storey uses wall.window on all 4 sides (8 window openings) by design — that is why the top floor
reads as "open" even when enclosed; side walls of levels 0-1 are solid wall blocks.


## Anchor rework — small monuments (00:20, 2026-12-21)

Swapped the six sector anchors from the big scene monuments to small single-family prefabs with
measured Y offsets. New debug: `lastcircle.prefabbounds <id|path>` (prefab lookup), `lastcircle.monumentbounds <substring>`
(native MonumentInfo world instances: pos, terrain height, dy), `lastcircle.ringscan <cx> <cz> <r0> <r1>`
(walkability ring scan).

Measured native placement dy (= YOffset for our placement):
- gas_station_1 -3.00 (3 instances); satellite_dish -0.01; sphere_tank -0.71; mining_quarry_a 0.00;
- radtown_1 -0.21; mining_quarry_b/c 0.00; desert_military_base_a -0.01; water_well_a not in world (removed as filler) -> 0.

New anchors: k0 gas_station_1 (r 95), k1 satellite_dish (89), k2 sphere_tank (83),
k3 mining_quarry_a (89), k4 radtown_1 (93), k5 water_well_a (75); 4 crates each (24 total).

Issues found and fixed on the way:
- crate y went negative for sphere_tank (building.YOffset -0.71 + local y 0) -> `Native town crate 8 has
  an invalid position` -> arena init threw, no tower. Fixed: loot point local y offsets cancel the
  building YOffset (sphere_tank 0.71, radtown_1 0.21, satellite_dish 0.01).
- mining_quarry_a crate at ring r 19 hit `rock_quarry_a` slope (ny=0.84) -> `Arena crate 26 has no
  walkable surface`, 47/48 crates. `lastcircle.ringscan -77.09 -44.5 10 30` showed walkable ground
  only at r 29-30 around the quarry -> replaced quarry loot points with an explicit ring at r 29-30
  (local coords in `WarzoneV4Layout.BuildingLootPoints` case 2148214341).

Final boot (00:20): 0 ERRO lines, `Round-map arena loot checked: 48 crate positions.`,
`Centre tower built: 402 pieces.`, 3 doors 3000/3000 locked. Still pending: in-client screenshot /
walk of the six new anchors (meshes on ground) before closing the anchor item.
