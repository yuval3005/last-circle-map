# Rework plan — circle monuments, Vanish, plugin stack

Status: plan for sign-off. Only the Vanish permission revoke in §2 is applied immediately; everything else waits for approval.

## 1. Circle additions — smaller, simpler, mesh-clean

### 1.1 What changed last round (the current state)

The six sector anchors are now: `radtown_small_3` (3257319375, r 50), `warehouse` (891304283, r 35), `supermarket_1` (4255620866, r 45), `junkyard_1` (2200048243, r 45), `lighthouse` (610633799, r 25), `stables_a` (2250041975, r 30). All six are placed at terrain height with no per-prefab Y offset.

Problems reported: too big; meshes look broken.

### 1.2 Root-cause hypothesis for the broken meshes (to confirm in step 1)

1. **Prefab pivot is not at ground level.** Map prefabs are placed at the terrain point with `YOffset = 0`; those monuments have pivots several metres from their base, so they end up sunk into the plateau or floating over it. We already measured this once for `gas_station_1` (base is 3.0 m below pivot → needed y = −3.0) and hard-coded only that one prefab.
2. **Heavy scene prefabs.** These monuments are multi-bundle scene prefabs (HLOD / lighting / LOD variants); raw prefab instantiation can leave parts visibly wrong (missing/detached pieces).

Fix strategy: prefer single-family small prefabs, and bake a **measured per-prefab YOffset** into the layout (with a `bounds.min.y` check) instead of assuming pivot = ground.

### 1.3 Target

- 6 anchors, one per sector (angles 30° + 60·k, same ring formula), radius 75–95 m from the tower.
- Footprint roughly ≤ 18 m → clearance 10–24 m (now 25–50 m).
- Simple prefabs: no NPC/puzzle/event logic, no overlapping extra scenes.
- Base flat on the plateau, facing the tower, no clipping into roads.

### 1.4 Candidate set (from the premade prefab table)

| Slot | Prefab | ID | Clearance | Note |
|---|---|---|---|---|
| k0 | gas_station_1 | 973576591 | 20 | already measured: YOffset −3.0 |
| k1 | satellite_dish | 182769745 | 18 | small dish + hut |
| k2 | sphere_tank | 3903103539 | 14 | single tank |
| k3 | mining_quarry_a | 2148214341 | 20 | small quarry + hut |
| k4 | radtown_1 | 400079324 | 24 | small roadside shack cluster |
| k5 | water_well_a | 3653679896 | 10 | tiny well |

Fallback pool if a candidate fails the bounds/screenshot check: `mining_quarry_b` (2046822015), `mining_quarry_c` (3899974108), `water_well_b/c/d/e` (833926741, 1213154741, 976058547, 2765648982), `fishing_village_a` (1873767918), `desert_military_base_a` (3965959566). No stables/junkyard/warehouse/radtown_small_3/supermarket/lighthouse in the new set.

### 1.5 Steps

**Step 1 — Measure before baking (no map regen yet).**
- Add debug `lastcircle.prefabbounds <prefabId>` to `LastCircleArena` (spawn, read renderer bounds, print min/max/center/size, destroy).
- For each candidate record: `bounds.min.y` → YOffset = −min.y; horizontal half-extent → clearance; then screenshot on the live server via the client (teleport with `lastcircle.test tp3`, drive.py screenshot).
- Confirm or reject hypothesis 1.2.1; drop any candidate that renders wrong.

**Step 2 — Bake into the layout (`WarzoneV4Layout.cs`).**
- `AnchorTypes` rows become `(Id, Clearance, YOffset)`; radius formula unchanged.
- Replace the gas-station-only hard-code with the measured table.
- Loot: crate points from a small ground ring derived from the measured footprint (r = half-extent + 3 m, capped by clearance), 4 per anchor = 24; total stays 48 (24 anchors + 18 cabins + 6 plaza) so `Validate()` and the arena's `48 crate positions` check stay valid.
- `BuildPlazaDefence` (6 spotlights, 80 clutter props) untouched.

**Step 3 — Regenerate, deploy, verify.**
- Regen map → upload to `preview-2` → restart server.
- Server log must show `Round-map arena loot checked: 48 crate positions`, no crate errors, `Centre tower built: 402 pieces`.
- Client walk/screenshot pass on all six anchors; `lastcircle.yscan` spot-check at one anchor; confirm bases sit on terrain (no float/sink).

**Rollback**: previous map + JSON are kept in `/tmp/v4b-old.*`; layout change is one commit — revert and re-upload.

## 2. Vanish — root cause and fix

**Root cause (confirmed in `Vanish.cs`):** the plugin has a separate permission `vanish.permanent`. In `VanishCommand`:
- no `vanish.allow` → "You do not have permission";
- **has `vanish.permanent` → prints "You are in a permanent vanish mode" and returns** (no toggle);
- on load/connect, anyone with `vanish.permanent` is forced back into vanish.

Our bulk grant gave the `admin` group every `vanish.*` permission, including `vanish.permanent` → the first `/vanish` became irreversible.

**Fix (applied now):**
1. `c.revoke group admin vanish.permanent` — verify the string is gone from `carbon/data/oxide.groups.data`.
2. Admin group keeps `vanish.allow`, `vanish.teleport`, `vanish.invviewer`, `vanish.unlock`, `vanish.damage`.
3. Stuck invisible right now? After the revoke, `/vanish` toggles back (Reappear). If it still refuses, `c.reload Vanish` then `/vanish`.
4. Config: set `"Teleport a vanished player above the map on connect": false` (currently true — a vanished admin reconnecting gets moved above the map).
5. Rule for the permission matrix: **never grant `vanish.permanent`.**

## 3. Plugin plan — every plugin, five sections each

Baseline: both admins (`76561198039370795` Snipe, `76561198127381667` yuval3005) are `ownerid` and in the Carbon `admin` group. All plugin permissions are granted to the `admin` group only; regular players get none of them.

### 3.1 Vanish
- **How it works:** hook-based plugin that hides an admin from every other client (`_limitedNetworking`, query removal, collider off, metabolism off, optional noclip); `/vanish` toggles invisible ↔ visible.
- **How you configure it:** `Vanish.json` — keep noclip-on-vanish true, disable-metabolism true, antihack bypass true, GUI icon on; set "teleport above map on connect" false; grant `vanish.allow` etc. **excluding `vanish.permanent`** (§2).
- **How it will be in-game:** admin turns invisible and ghost-like, sees a small corner icon; nobody else sees them.
- **How we will use it:** silent QA watch, flying inside the tower, checking players' builds without being detected; `/vanish` again returns to normal.
- **How players will use it:** they don't — no permission; they simply never see vanished admins.

### 3.2 Admin Radar
- **How it works:** personal HUD radar that draws nearby players/entities with names/health/distance; toggled with `/radar` (also `/radar list`).
- **How you configure it:** `AdminRadar.json` (defaults fine; range/update interval adjustable); grant `adminradar.allowed` + `adminradar.list` (skip `adminradar.auto`).
- **How it will be in-game:** on-screen markers around the admin only; invisible to others.
- **How we will use it:** locate players during QA, spot stuck entities, verify arena spawns (crates, tower pieces) exist.
- **How players will use it:** they can't; nothing changes on their client.

### 3.3 Admin Hammer
- **How it works:** `/ah` toggles "inspect" mode — looking at a building block/entity shows owner, building id, authed players, lock codes, health.
- **How you configure it:** `AdminHammer.json` defaults; grant `adminhammer.allow`.
- **How it will be in-game:** text overlay/highlight on the entity you look at (admin only).
- **How we will use it:** our main QA tool for the tower — identify prefab/block ids, owners, door state; also for "who built this" checks.
- **How players will use it:** they don't; no permission.

### 3.4 Player Administration
- **How it works:** `/padmin` opens a UI grid of online players with per-player actions (kick, ban, mute, spectate, teleport, heal, hurt, kill, clear inventory, reset metabolism/blueprint, perms, detailed info).
- **How you configure it:** `PlayerAdministration.json` defaults; the 18 `playeradministration.access.*` permissions are granted to `admin`.
- **How it will be in-game:** a panel window only the admin sees; actions apply immediately.
- **How we will use it:** moderation during rounds — kick/ban cheaters, check inventories, heal/kill test targets, spectate a reported player.
- **How players will use it:** they don't; they just appear in the list and feel the actions.

### 3.5 NTeleportation
- **How it works:** chat/console teleport commands (`/tp`, `/tpn`, `/tpb`, `/tpr`, homes), with cooldowns/costs controlled by permission.
- **How you configure it:** `NTeleportation.json` — keep defaults; admin group has `nteleportation.admin`, `nteleportation.norestrictions`, `nteleportation.nocosts`; do not grant anything to `default`.
- **How it will be in-game:** admin types `/tp <name|x y z>` in chat; arrives instantly. Players see nothing.
- **How we will use it:** jump to the tower, to a player report, or across the map without the mod's `lastcircle.test tp3`.
- **How players will use it:** admin-only in this mode — no homes/tpr for regular players.

### 3.6 Copy Paste
- **How it works:** `/copy` saves the building you look at (plus nearby entities) to a JSON file; `/paste` shows a ghost and builds it; `/undo` removes the last paste.
- **How you configure it:** `CopyPaste.json` defaults (size limits / attachment options); grant `copypaste.copy/paste/undo/list/pasteback`.
- **How it will be in-game:** admin-only ghost placement; nothing visible to players.
- **How we will use it:** quickly stand up a test structure (e.g. a floor sample) instead of rebuilding by hand; snapshot and restore test pieces during tower QA.
- **How players will use it:** they don't; no permission.

### 3.7 Remover Tool
- **How it works:** `/remove` deletes the entity you look at (instant or timed), respecting permissions and optionally refunding.
- **How you configure it:** `RemoverTool.json` defaults; the `removertool.*` and `remove.*` permissions are granted to `admin`.
- **How it will be in-game:** admin sees a highlight on the target and it disappears; admin only.
- **How we will use it:** clean up probes/entities spawned by QA (`lastcircle.probe`, test structures) without a wipe.
- **How players will use it:** they can't (admin only); no player building in this mode anyway.

### 3.8 Admin Logger
- **How it works:** records admin actions (kick/ban/mute/teleport/noclip/godmode/heal/damage…) to a daily log file and optional Discord webhook.
- **How you configure it:** `AdminLogger.json` — clear the webhook URL (currently malformed → "Failed to post Discord webhook message" every event); keep file logging in `carbon/logs/AdminLogger/`.
- **How it will be in-game:** nothing visible; a log file is written.
- **How we will use it:** audit who did what during QA (who vanished, who broke a door, who teleported).
- **How players will use it:** they don't; they're only the subject when an admin acts on them.

### 3.9 No Give Notices
- **How it works:** suppresses the "You gave …" chat/console notices from `/give`-type admin commands.
- **How you configure it:** none needed (no config; loads and filters notices).
- **How it will be in-game:** `/give` no longer spams the chat/log with give notices.
- **How we will use it:** when testing with `/give` so the chat stays clean.
- **How players will use it:** they don't; they only see cleaner chat.

### 3.10 Better Loot
- **How it works:** replaces vanilla container loot via configurable tables (`carbon/configs/BetterLoot.json` + `carbon/data/BetterLoot/LootGroups.json`); hooks container spawn and fills with the items/chances you define.
- **How you configure it:** author LootGroups (per-container item lists with chance/amounts): normal crate, elite/military crate, barrels, airdrop; enable/disable container types in the JSON; reload with `c.reload BetterLoot`. **Exclude our 48 arena crates** (they are filled by `LastCircleArena`) — verify after install; if Better Loot double-fills them, add them to the exclusion list or set that container type off.
- **How it will be in-game:** world crates/barrels/airdrops contain our configured loot (e.g. more weapons/ammo in elite crates).
- **How we will use it:** tune the loot economy by editing JSON — e.g. "every airdrop has a rifle + meds", "elite crate has 1 gun, 120 ammo, 2 meds".
- **How players will use it:** they loot crates, barrels and airdrops around the map and get exactly what we configured.

### 3.11 Statistics DB
- **How it works:** stores per-player counters — Joins, Leaves, Kills, Deaths, Suicides, Headshots, Shots, SecondsPlayed, Gathered, etc. — through the PlayerDatabase plugin; other plugins can query them via its API.
- **How you configure it:** `StatisticsDB.json` + a working **PlayerDatabase** plugin (it crashed with NRE before PlayerDatabase existed); no gameplay settings.
- **How it will be in-game:** no UI — silent data collection on connect/death/disconnect.
- **How we will use it:** persistent stats across rounds (kills/deaths/playtime); later wire a leaderboard or read the numbers for "best of the night".
- **How players will use it:** they don't interact; their stats accumulate for a future leaderboard.

### 3.12 Player Database (dependency of Statistics DB)
- **How it works:** shared key-value store for plugins (SQLite/MySQL backend) — `SetPlayerData` / `GetPlayerDataRaw` etc.
- **How you configure it:** `PlayerDatabase.json` — pick backend (SQLite file in `carbon/data/`) and it auto-creates; it must load before StatisticsDB.
- **How it will be in-game:** nothing visible.
- **How we will use it:** we don't touch it — StatisticsDB writes through it; persists stats across restarts.
- **How players will use it:** they don't; their data is stored.

## 4. Permission matrix (final)

| Permission | Snipe / yuval3005 (admin group) |
|---|---|
| vanish.allow, vanish.teleport, vanish.invviewer, vanish.unlock, vanish.damage | yes |
| vanish.permanent | **NO — revoked** |
| adminradar.allowed, adminradar.list | yes |
| adminhammer.allow | yes |
| playeradministration.access.* (18) | yes |
| copypaste.*, removertool.*, remove.* | yes |
| nteleportation.admin, norestrictions, nocosts | yes |
| betterloot.admin | yes |
| everything else | no |

## 5. Order of execution after sign-off

1. Vanish revoke + Vanish config tweak (done as part of this plan).
2. Fix Admin Logger webhook config (empty URL).
3. `lastcircle.prefabbounds` + candidate measurements + screenshots.
4. Rewrite `WarzoneV4Layout` anchors + offsets + loot points; regenerate map; upload preview-2; restart; verify 48 crates / 402 tower pieces; in-client walk of the six anchors.
5. Better Loot loot tables (after confirming no clash with the 48 arena crates).
6. Wire StatisticsDB -> PlayerDatabase (verify no NRE on connect, stats row written).
