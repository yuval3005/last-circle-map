# Map review — Warzone V3 vs the game design

Measured from `RoundMap/WarzoneV3/lastcircle-warzone-v3.map` (map v10),
`RoundMap/WarzoneV3/LastCircleWarzoneV3.json`, `RoundMap/WarzoneLayout.cs` and
`RoundMap/Program.cs`. Full prefab inventory: `docs/map-inventory-v3.csv` (302 distinct prefab ids).
Map images: `docs/img/map-v3-audit.png`, `docs/img/map-v3-centre.png`.

**Status: superseded by Warzone V4 (see `docs/MAP_V4.md`) — built from the proposal below.**

**Verdict:** the macro idea works — an elevated circular arena in the middle of a 6 km map that the
circle swallows day by day, with players spawning on its rim. The detail design does **not** fit yet:
V3 is a native procedural island with a 500 m flat pancake carved into it and 12 randomly placed
vanilla buildings on top. It reads as "random nature + random buildings", not as a designed arena
or town.

## 1. Terrain

| Item | Measured |
| --- | --- |
| World | 6000 m, heightmap 4097×4097, source = native procedural seed 884422 |
| Height range | −70.3 … 166.1 m, mean 8.5 m |
| Sea | 34.5 % of the map below 0.5 m |
| Centre plateau | **r < 260 m: exactly 95.3 m, std 0.00** (perfectly flat disc) |
| Skirt | 260–340 m blends to native: mean slope 26.5° (260–300) / 35.9° (300–340), **max 77°** |
| Mean height by ring | 0–260 m: 95.3 · 340–500: 44.9 · 500–1080: 41.1 · 1080–2160: 33.3 · 2160–3240: −1.7 |
| Max height by ring | 260–400: 119.7 · 400–600: 110.6 · 600–800: 120.9 · **800–1000: 166.1** · 1000–1300: 163.5 |
| Land inside R | 200 m: 100 % · 1080 m: 100 % · 2160 m: 98.7 % · 3240 m: 73.4 % · 4320 m: 64.3 % |
| Spawn band (V3) | r 265–524 m: `gap 0.015 × 4320 = 65 m`, `width 0.06 × 4320 = 259 m` → spawns land on the mesa skirt and outer terrain, not on the flat top |

What this means:
- The plateau **is** the elevation feature the friend liked: +50 m above the surrounding land, the
  highest thing for ~1 km except a few spikes.
- But it is a perfectly flat disc with a **cliff skirt** around it (up to 77°). There are no terraces,
  ramps, gates or ring road — the only way down is falling/sliding; no readable entrances.
- Some rim hills at 260–400 m reach 119.7 m and the 800–1000 m ring reaches 166.1 m, so sightlines to
  the centre are blocked from behind those hills — "everyone can see it" is only mostly true.
- Radii timeline: opening 200 m → Day 1 1080 → Day 2 2160 → Day 3 3240 → Day 4 4320
  (`_mapRadius = TerrainMeta.Size.x * 0.72 = 4320`; `DayEndRadiusFractions 0.25/0.50/0.75/1.0`).
  By Day 3 a quarter of the circle is sea; by Day 4 35.7 % is sea and the 3240–4200 m band is 2.3 % land.

## 2. Prefabs (whole map, 58,799 records / 302 ids)

| Category | Count |
| --- | --- |
| Decor (autospawn, mostly native trees/rocks) | 54,581 |
| Road `*` (native road objects, many ids) | ~1,500 |
| Bush | 450 (all hand-placed in the town) |
| Dungeon | 436 |
| River `*` (native river debris) | ~1,317 |
| Monument | 106 (12 arena + 94 native) |
| DungeonBase | 87 |
| Paths (records) | 158 |

### 2a. Arena-placed records (inside 340 m)

- **12 buildings** (native prefab ids, placed by `WarzoneLayout` with seeded random position + yaw):

| r (m) | yaw | building | crates |
| --- | --- | --- | --- |
| 61 | 283.7° | portacabin_building_900_1200_a | 2 |
| 84 | 92.0° | portacabin_building_300_600_b_blue | 2 |
| 110 | 49.2° | apartment_complex_b_small | 5 |
| 137 | 131.9° | apartment_complex_b_large | 5 |
| 158 | 326.0° | portacabin_building_600_900_a | 2 |
| 162 | 341.3° | gas_station_1 | 5 |
| 164 | 308.0° | supermarket_1 | 8 |
| 181 | 99.5° | apartment_complex_b_small | 5 |
| 186 | 321.9° | warehouse | 8 |
| 205 | 166.2° | portacabin_building_300_600_a | 2 |
| 219 | 53.8° | portacabin_building_300_900_a | 2 |
| 231 | 97.9° | portacabin_building_300_900_b | 2 |

- **48 crates**: r 57–235 m; 5 within 90 m of centre, 38 within 200 m, 10 in the 200–235 m rim.
  Per building: 2 (portacabins), 5 (apartments, gas station), 8 (supermarket, warehouse).
- **300 cover props**: 12 kinds × 25 — barricade_concrete, barricade_sandbags,
  barricade_cover_wood_static, rubble_pile_3x3, rubble_pile_6x6, rubble_pile_3x3_mossy,
  scrap_heli_wreck, tire_stack_a, tire_stack_b, shipping_container_600_a_blue, pallet_boxes_a,
  pallet_stacks_a — scattered randomly in r < 250 m.
- **450 bushes**: 113 bush_willow_a, 113 bush_willow_b, 112 bush_spicebush_a, 112 bush_spicebush_c,
  in 50 random patches of 15 m radius.
- ~80 native cliff/rock records remain in the 340–350 m band (outside the cleared radius).
- Tower site (0,0) is clear: nearest record is 35 m away (bush/rubble), nearest building 61 m.

### 2b. Native world (beyond 340 m) — 94 monuments by day the circle reaches them

| Day | Ring (m) | Monuments | What is in there |
| --- | --- | --- | --- |
| Day 1 | 0–1080 | 7 | bandit_town, water_treatment_plant_1, radtown_1, mountain_1, warehouse, stables_b, entrance_bunker_c |
| Day 2 | 1080–2160 | 32 | airfield_1, trainyard_1, sphere_tank, junkyard_1, military_tunnel_1, desert_military_base_a, arctic_research_base_a, radtown_small_3, excavator_1, gas_station_1, supermarket_1, warehouse, 6 water wells, 4 caves, 2 jungle_ruins, 6 ue_* nature, ice_lake_1, entrance_bunker_d |
| Day 3 | 2160–3240 | 51 | launch_site_1, powerplant_1, nuclear_missile_silo, satellite_dish, 3 mining quarries, 3 fishing villages, 2 lighthouses, harbor_2, 3 swamps, 5 caves, 3 jungle ruins + jungle_ziggurat_a, 6 water wells, 6 entrance bunkers, 3 ue_*, 2 ice lakes, apartments_complex_1, compound, 2 gas stations, 2 supermarkets, warehouse, stables_a, ferry_terminal_1 |
| Day 4 | 3240–4320 | 4 | harbor_1, oilrig_1, oilrig_2, underwater_lab_b — all water/coast, and this band is ~2 % land |

## 3. Fit against the game design

**Fits:**
- Elevated centre (+50 m) is real and visible from most of the inner map.
- Spawn band is just outside the PvP circle → the "go in or run" start works mechanically (but in V3 the band is 265–524 m because the fractions multiply `_mapRadius`, not the radius — V4 changes the fractions so the band is 203–230 m on the flat top).
- The 4-day radius schedule spans the whole island through Day 2 (98.7 % land inside 2160 m).
- Tower site is clear; 12 buildings give the town enough anchors for loot.

**Does not fit:**

1. **The town is scattered, not designed.** 12 buildings at seeded random positions and yaws,
   one of each type (3 apartments, 1 supermarket, 1 warehouse, 1 gas station, 6 portacabins), no
   plaza, no street grid, no sector identity, no landmark except the plugin tower. Density: 12
   buildings per 0.196 km² circle.
2. **A bare flat disc with a cliff skirt.** r<260 has zero relief (std 0.00) and the rim is a 26–36°
   average (max 77°) slope. No gates, ramps, terraces or ring road; no readable way up/down.
3. **No visual ring identity.** Nothing on the ground marks the circle or its planned rings; only the
   plugin fire ring does, and that appears after the fact.
4. **The POI gradient is seed luck, not design.** Plan said high-value monuments near the centre,
   quality falling outward, water monuments excluded:
   - Day 1 is actually good (bandit town, water treatment, radtown, warehouse) — but it is what the
     seed gave us, not a choice.
   - Day 2 carries 6 water wells, 4 caves, 2 jungle ruins, 6 nature `ue_*` as filler next to the
     real POIs (airfield, trainyard, sphere tank, military tunnel, excavator).
   - Day 3 packs 51 monuments: 6 water wells, 6 entrance bunkers, 5 caves, 3 swamps, 3 fishing
     villages, 2 lighthouses mixed with launch site, power plant and the silo.
   - Day 4 has only 4 monuments left and all are water/coast (2 oilrigs, harbor, underwater lab).
5. **Water waste.** 26.6 % of the R=3240 circle is sea; 35.7 % of the final circle. The last ring
   (3240→4320) adds 25.6 km² of which ~0 is land — Day 4 adds only ocean.
6. **Cover is noise.** 450 bushes in 50 random patches and 300 props in a uniform random scatter —
   no lanes, no sightlines, no choke points, no designed fight geometry; tall bushes vs short
   cover is not balanced per approach.
7. **Loot layout doesn't mirror the plan.** "Elite crates only within 90 m of centre" but only 5 of
   48 crate points are inside 90 m; 10 crates sit in the 200–235 m rim right next to spawn. Crates
   are at fixed per-building offsets, not placed at plaza/entrances.
8. **The tallest peaks (116–166 m) sit at 260–1000 m**, i.e. inside the first-day ring, and block the
   view of the centre from some directions.

## 4. Proposed V4 (concrete)

**A. Terrain — keep the 95 m mesa, make it readable**
- Flat top to ~235 m (spawn band 203–215 stays flat); beyond it two shelves:
  235–275 m at ~82 m, 275–315 m at ~62 m, then 315–340 blend into native.
- Cut 6 gate ramps (one per road exit, 60° apart, 14–18 m wide, ≤20° slope) through both shelves.
- Add ±1–2 m relief inside the town (berms, shallow ditches) so it is not a pancake.
- Lower the 260–400 m spikes and the 800–1000 m peak that block sightlines (or keep 1–2 as sniper
  hills but not directly in the first ring's view of centre).

**B. Town — deterministic layout**
- Central plaza r 42 m around the tower, clear.
- Ring street at r ~120 m + 6 radial streets to the gates (paint topology/splat road).
- 6 sectors: anchor building per sector at r 70–110 m, yaw aligned to its radial street; 2
  portacabin blocks per sector at r 150–220 m; duplicates allowed → ~20–24 buildings.
- Loot by intent: 6 elite at the plaza edge (35–45 m), ~12 inner buildings (70–150 m), remainder in
  the outer blocks (150–230 m); move the 10 rim crates inward.
- Cover in 3 designed rings (60–80, 120–140, 180–220 m) along lanes, containers/rubble/concrete as
  hard cover, bushes as soft cover flanking streets; keep the radial streets open for sightlines.

**C. Native world — curate the 94 monuments**
- Remove filler from D1–D2: all water wells (keep 0–2), most caves/entrance bunkers, swamps, ice
  lakes, fishing villages, lighthouses (leave those for D3–D4 coast).
- Place the top tier into D1/D2 deliberately by editing positions: e.g. D1: bandit town, water
  treatment, radtown, trainyard, sphere tank; D2: launch site, airfield, power plant, military
  tunnel, desert base, excavator, satellite dish; D3: quarries, junkyard, compound, apartments,
  caves, coast villages; D4: only water monuments (or none).
- Cap each repeated prefab (water_well ×6 etc.) to ≤2 per ring.

**D. Radius & water**
- Add a `MapRadiusFraction` config (or change the 0.72 factor) so `_mapRadius` = ~3000 m — the
  island's land radius. Day ends: 200 → 800 → 1500 → 2300 → 3000 m
  (`DayEndRadiusFractions` of 3000: 0.267 / 0.50 / 0.767 / 1.0). Stop paying for ocean; the whole
  map stays meaningful, every day adds land.
- Exclude water monuments from the rotation (design: "not including the ones on the water").

**E. Regenerate + verify**
- Same generator pipeline (`RoundMap --warzone-v4`), same validations (no overlaps, crates inside
  buildings, spawn band flat, tower clearance), new map file + metadata, release as `preview-2`.
