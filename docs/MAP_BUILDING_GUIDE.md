# Rust map building guide — how to change the map without breaking it

Everything we learned building `lastcircle-warzone-v4.map`. Read this before touching
`RoundMap/` — it lists the pipeline, the rules that were learned the hard way (each with the
symptom it causes), a step-by-step workflow, and the pre-ship checklist.

## 1. What a Rust `.map` is

A `.map` file is a saved Unity scene: a list of **prefab records** (prefab hash/ID, position,
rotation, scale) + **terrain** (heightmap, splat/topology layers) + path/net data. Rust spawns the
prefabs in that list; the game's normal "map generation" (procedural or custom) just writes
different lists. That is why we can replace our whole town by editing the prefab list and not
touching the game: no mod is needed for the map itself.

Our source is the procedural 6000 m map `RoundMap/NativeSource6000/proceduralmap.6000.884422.291.map`.
`RoundMap/Program.cs --warzone-v4` reads it, removes the low-value native monuments inside
r < 3120 m (`FillerMonuments`), changes the terrain to the designed plateau/terraces/gates, adds the
town prefabs from `RoundMap/WarzoneV4Layout.cs`, and writes:

- `RoundMap/WarzoneV4/lastcircle-warzone-v4.map` — the map (≈68 MB)
- `RoundMap/WarzoneV4/LastCircleWarzoneV4.json` — the loot-site list the mod reads
  (`Crates`, `CrateRotations`, `CrateBuildingIds`, `BuildingCount`, `MapName`, `OpeningPvpRadius`)

## 2. Build — exact commands

```bash
cd /home/snipe/projects/last-circle-map-repo

# the generator refuses to overwrite: delete old outputs first (keep a backup if you care)
cp RoundMap/WarzoneV4/lastcircle-warzone-v4.map /tmp/v4-prev.map
cp RoundMap/WarzoneV4/LastCircleWarzoneV4.json /tmp/v4-prev.json
rm RoundMap/WarzoneV4/lastcircle-warzone-v4.map RoundMap/WarzoneV4/LastCircleWarzoneV4.json

DOTNET_ROLL_FORWARD=LatestMajor dotnet run --project RoundMap/RoundMap.csproj -c Release \
  -p:LZ4AssemblyPath=/home/snipe/rust_test/server/RustDedicated_Data/Managed/LZ4.dll -- \
  RoundMap/NativeSource6000/proceduralmap.6000.884422.291.map \
  RoundMap/WarzoneV4/lastcircle-warzone-v4.map --warzone-v4
```

Expected last lines: `Native town: 24 buildings, 836 decorations, 48 managed loot positions.` and `removed 1385 prefab records; clipped 1 paths`.
Failures seen and what they mean:

- `The provided file path does not exist: RoundMap.csproj` → the project path is `RoundMap/RoundMap.csproj`.
- `Map generation failed: The output already exists; choose a new file name.` → delete both outputs first.
- build fails on `LZ4` → pass `-p:LZ4AssemblyPath=…/Managed/LZ4.dll`; `DOTNET_ROLL_FORWARD=LatestMajor` also required.

## 3. Publish and load on the server

```bash
# 1. upload the map to the release the server pulls from (preview-2)
gh release upload preview-2 RoundMap/WarzoneV4/lastcircle-warzone-v4.map \
  --repo yuval3005/last-circle-map --clobber
sha256sum RoundMap/WarzoneV4/lastcircle-warzone-v4.map | cut -c1-16   # sanity

# 2. the mod reads the JSON from carbon/data — always copy it with the map
cp RoundMap/WarzoneV4/LastCircleWarzoneV4.json \
   /home/snipe/rust_test/server/carbon/data/LastCircleWarzoneV4.json

# 3. discard the server's cached copy so it downloads the new map (otherwise it keeps the old one)
#    stop the server, then:
mv /home/snipe/rust_test/server/server/last_circle_round_preview/lastcircle-warzone-v4* /tmp/v4_cache_old/

# 4. start (from the server root) — same command as always
./carbon.sh -batchmode +server.port 28035 +server.queryport 28036 \
  +server.levelurl "https://github.com/yuval3005/last-circle-map/releases/download/preview-2/lastcircle-warzone-v4.map?download=1" \
  +server.identity last_circle_round_preview +server.hostname "Last Circle QA" \
  +server.maxplayers 75 +server.saveinterval 300
```

First boot after a map change rebuilds the navmesh (2–5 min). Then check the log:

```
Round-map arena loot checked: 48 crate positions.
Centre tower built: 402 pieces.
```

and make sure there is no `Arena crate N has no walkable surface` or exception lines.

## 4. Rules learned the hard way (symptom → rule)

**Building blocks run along their local Z axis.**
`wall.*`, `floor.*`, `wall.window.*` prefabs extend −1.5…+1.5 along Z, not X. A wall placed with
yaw `side*90` is rotated 90° from where you wanted it → *the tower looked like an open scaffold*.
Rule: blocks use `yaw = side*90 + 90`; doors use `yaw = side*90` (they take their transform from the
doorway socket).

**`door.hinged.toptier` fits `wall.doorway` (the 1.2 m opening), not `wall.frame`.**
`wall.frame` is the wide garage frame (~2.5 m) — a single door inside it leaves walkable gaps
(*"I can pass next to the door"*). Rule: doorway block = `wall.doorway.toptier`; door sits in its
`doorway-female` socket. Measured door bounds: 0.20 × 2.20 × 1.20, hinge y 97.83/97.17.

**Window bars sit below the window unless you offset them.**
`wall.window.bars.metal` has its `window-male` socket at (0,0,0), same as the toptier bars, but the
mesh is a lower-half cage: place it +1 m into the window. Rule: bars are shoot-through, no glass;
window block itself is `wall.window.toptier`.

**Never put a floor tile over a stair cell.**
A floor over a stair's start *or* its arrival level caps the staircase (*"blocked by a floor"*).
Rule: skip the floor on every cell belonging to a stair column, including the level its stair
arrives at.

**Stair landing vs the filler wall lip.**
Gate partitions span the full 9 m; the landing exits over the lip (landing 113.41, wall 113.61,
floor 113.71). To test walking up 6→7 and 11→12 in-client — a 0.2–0.3 m lip can read as blocked.

**Measure the prefab pivot — it is not at the base.**
`gas_station_1` pivots 3.0 m above its forecourt (slabs y=98.34 vs terrain 95.31) → needs a
Y offset of −3.0 in `AnchorTypes`. Every other monument was placed at offset 0 and many floated or
sank (*"meshes are messed up"*). Rule: derive `YOffset = −bounds.min.y` from a runtime bounds probe
(`lastcircle.prefabbounds <id>` — to be added) and bake it per prefab; never assume 0.

**Prefer small, single-purpose prefabs over "scene" monuments.**
`radtown_small_3`, `junkyard_1`, `stables_a`, `warehouse`, `supermarket_1`, `lighthouse` are big
multi-bundle scenes (HLOD/lighting dependencies) — they are too large for a sector and render
badly when placed raw. Use `small/` / `tiny/` prefabs: `satellite_dish`, `sphere_tank`,
`mining_quarry_a/b/c`, `water_well_a–e`, `gas_station_1`, `radtown_1` (see
`docs/PLAN_REWORK_V4_PLUGINS.md` §1).

**The generator validates placement — respect its rules.**
It throws on: wrong counts (24 buildings = 6 anchors + 18 cabins; 48 loot sites; 836 decorations =
300 cover + 450 bushes + 6 spotlights + 80 plaza clutter), a building too close to the rim
(`radius + clearance ≤ FlatRadius − 3`), too close to a street (`RoadDistance ≥ clearance + 3.5`),
overlapping buildings (`gap ≥ clearance + clearance + 6`), a crate on a road / too close to
another crate / outside the radius, or a building with fewer usable loot sites than demanded.
Fix the layout numbers, never the validator.

**Crate order is the loot tier.**
The 48 crates are sorted by radius ascending and the mod gives indices 0–7 the elite crate. Any
change in crate counts or positions re-shuffles the tiers — re-check `docs/LOOT_TABLE.md` and the
`48 loot sites` line after every layout change.

**Crates need a walkable floor.**
`LastCircleArena.RefreshCrates` raycasts down from `y+0.75` for 1.5 m and requires `normal.y ≥ 0.9`;
an authored crate height that misses is skipped with an error. Crate `y` in the JSON is the height
above the building base (e.g. `y = 0` = terrain).

**No lighting prefab survives being "just placed" as a torch.**
We replaced lanterns with `torchholder_on.static` (2 per floor) after the user asked for wall
lights; `plight.*` wall lamps exist but were not used. Lights are part of the tower builder —
`c.reload LastCircleArena` re-creates them.

**Everything at runtime belongs to the plugins, not the map.**
`LastCircleArena` builds the tower (402 pieces), doors (3 armoured, 3000 hp, locked), torches,
window bars and the Armada cache in `OnServerInitialized`. `c.reload LastCircleArena` destroys and
rebuilds all of it — a mid-round reload resets the tower and the Armada claim.

## 5. Workflow — change an anchor (example)

1. Edit `RoundMap/WarzoneV4Layout.cs`:
   - `AnchorTypes` rows (id, clearance, YOffset) — keep six, same sector angles 30°+60k;
   - if a new prefab's clearance changes, recompute its radius (formula in `BuildAnchors`);
   - `counts` dictionary in `BuildCrates` (per-building crate counts, total anchors must stay 24 so
     24 + 18 cabins + 6 plaza = 48);
   - `BuildingLootPoints` if the prefab needs custom points (default `GroundRing(radius)`).
2. Build (commands above) and read the generator's summary — it throws if placement math is wrong.
3. Copy the JSON to `carbon/data/`, upload the map to `preview-2`, clear the cache, restart.
4. Log check: `48 crate positions`, no crate errors, `Centre tower built: 402 pieces`.
5. Client pass: `lastcircle.test tp3 <name> <x> <y> <z>` at each anchor, screenshot, check base
   sits on the ground (no float / sink), no clipping into terrain.
6. Update `docs/LOOT_TABLE.md` if crate counts/tiers changed; add a line to `docs/QA_RESULTS.md`.

## 6. Bug-free checklist — run before saying "the map is good"

Generator side:
- [ ] generator throws nothing; summary shows `24 buildings, 836 decorations, 48 loot sites`
- [ ] `sha256sum` of the new map noted in the changelog; `gh release view preview-2` shows the new size
- [ ] no native monument left inside the intended play area that is not in the curated list

Server side (log):
- [ ] `Round-map arena loot checked: 48 crate positions.` (not fewer)
- [ ] `Arena crate … no walkable surface` does NOT appear
- [ ] `Centre tower built: 402 pieces.` and `tower door floor 1/6/11: … hp=3000/3000 locked=True`
- [ ] no `Exception` / `ERR` lines from `LastCircle` / `LastCircleArena` in `Carbon.Core.log`
- [ ] `lastcircle.yscan` at the tower perimeter and at one anchor: walls where expected, no gaps

Client side (screenshots — never text-only):
- [ ] walk each anchor: base flush with ground, no floating/sunk parts, no broken meshes
- [ ] tower: door/doorway alignment, windows with bars, torches on floors 1–14, stairs reachable
- [ ] climb path checked floor 6→7 and 11→12 (the filler-wall lip)
- [ ] spawn band: spawn on the plateau, no spawn inside geometry
- [ ] crates: open one of each tier and see the designed contents

## 7. Known-bugs ledger (as of 2026-12-20)

Open — must be fixed before the map can be called bug-free:
- **Anchors rework** — new small anchors are baked in and pass server boot (48/48 crates, 402 tower
  pieces, 0 errors): gas_station_1, satellite_dish, sphere_tank, mining_quarry_a, radtown_1,
  water_well_a with measured Y offsets (`lastcircle.monumentbounds`). Open: in-client screenshot /
  walk of the six anchors (base flush with ground) still pending.
- **Stair landing lip at floors 6→7 and 11→12** — geometry suggests a 0.2–0.3 m lip; not walked yet.
- **Dynamic loot / airdrop use terrain height only** — no walkable raycast; a crate can land inside
  a rock/building prefab.
- **Crate acceptance is validated only at server boot** — no client-side "can I actually reach it".

Fixed and verified (log / yscan / screenshot evidence in `docs/QA_RESULTS.md`):
- tower walls mis-rotated 90°; `wall.frame` vs `wall.doorway`; metal window bars height;
  floors capping stair stacks; gas station 3 m float; tower doors locking; gate partition gaps;
  door-destroyed announcement; tower built as 3×3×15 armoured with 3 doors (402 pieces).

## 8. Debug commands (server console)

```
lastcircle.debug                round state dump (phase, radius, flags, teams)
lastcircle.tower                tower / doors / Armada report
lastcircle.towerblocks          dump every tower block (prefab, pos, yaw, grade)
lastcircle.yscan <x> <z>        vertical collider scan (structure heights at a column)
lastcircle.sockets <prefab>     list a prefab's sockets (name, position, rotation)
lastcircle.test tp3 <player> <x> <y> <z>   exact-height teleport (tower floors)
lastcircle.doorclose open|close|cycle
lastcircle.doorbreak [floor]    kill a tower door (QA)
lastcircle.probe <x> <z> <yaw> <prefab>    spawn a probe entity;  lastcircle.probeclear
```
