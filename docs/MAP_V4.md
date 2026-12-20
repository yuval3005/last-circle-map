# Warzone V4 — designed centre (current map)

Generated from `RoundMap/NativeSource6000/proceduralmap.6000.884422.291.map` with
`dotnet run --project RoundMap.csproj -- <source> RoundMap/WarzoneV4/lastcircle-warzone-v4.map --warzone-v4`.
Source of truth: `RoundMap/WarzoneV4Layout.cs`, `RoundMap/Program.cs` (`--warzone-v4`).
Renders: `docs/img/map-v4-audit.png`, `docs/img/map-v4-centre.png`.

## Terrain

| Band (r) | Shape |
| --- | --- |
| 0–232 m | flat plateau at 95.3 m (unchanged height, spawn band lies on it) |
| 232–252 | smooth ramp 95.3 → 89 m (≈17°) |
| 252–278 | shelf at 89 m |
| 278–296 | smooth ramp 89 → 78 m (≈29°) |
| 296–310 | shelf at 78 m |
| 310–340 | blend 78 → native terrain |
| 340–460 | only changed inside the six gate corridors |

Six **gate ramps** at 0°, 60°, 120°, 180°, 240°, 300°: 14 m wide (7 m half-width + 7 m blend),
linear from 95.3 m at r=232 to the native height at r=460 (~13–21° slope). Native prefabs in
the corridors between 340 m and 480 m are removed; the corridor is painted as road (topology
`ROAD`, splat `DIRT`).

Splat/topology: plaza (`r < 42 m`) dirt; plots and streets dirt; fields grass; terrace bands
(232–252, 278–296, 310–340) rock; shelves grass.

## Town (24 buildings)

- **Plaza**: r < 42 m, clear.
- **Streets**: ring street at r = 60 m (±3 m) and six radial streets at 0..300° (±3 m), painted
  road topology; street distance is used for all placement checks.
- **Anchors** (sector centre = street angle + 30°, yaw = sector angle, radius = 65 + clearance):

| Sector | Building | Clearance | r | YOffset |
| --- | --- | --- | --- | --- |
| 30° | gas_station_1 | 30 | 95 | -3.00 |
| 90° | satellite_dish | 24 | 89 | -0.01 |
| 150° | sphere_tank | 18 | 83 | -0.71 |
| 210° | mining_quarry_a | 24 | 89 | 0.00 |
| 270° | radtown_1 | 28 | 93 | -0.21 |
| 330° | water_well_a | 10 | 75 | 0.00 |

YOffset is the native placement dy measured in-world (`lastcircle.monumentbounds`); prefab
pivots are not at the base for every monument. Anchors hold 4 crates each (24 total).

- **Cabin blocks**: 3 portacabins per sector — target slots (sector −13°, r 155),
  (+13°, r 185), (centre, r 215); placed by collision/street search; types cycle the six
  portacabin prefabs (300×600 a/b, 300×900 a/b, 600×900, 900×1200). 18 cabins → 24 buildings.
- **Loot (48, sorted by radius)**: 6 plaza crates at r = 38 (angles 30+60k), anchors 4/4/6/4/3/3,
  one per cabin. Sorted order: indices 0–5 = plaza, 6–7 = warehouse crates; indices 0–7 are the
  elite crates (V4 uses the index rule, not the V3 ≤90 m rule).
- **Cover**: 300 props — flanks of the six radial streets, ring-street lane, then seeded fill;
  **bushes**: 450, in six sector wedges avoiding streets/buildings/crates.

## Native world curation

- Removed **45** low-value monuments inside r < 3120 m: 12 water wells, 9 caves, 3 swamps,
  9 ue_* nature, 5 jungle ruins + 1 jungle ziggurat, 3 fishing villages, 2 lighthouses,
  1 ferry terminal (`FillerMonuments` set in `WarzoneV4Layout.cs`).
- Remaining native monuments by day (radius schedule 200 → 1000 → 1700 → 2300 → 3120):
  - **D1 (0–1000 m, 7)**: bandit_town, water_treatment_plant_1, radtown_1, warehouse, mountain_1,
    stables_b, entrance_bunker_c
  - **D2 (1000–1700 m, 7)**: sphere_tank, trainyard_1, junkyard_1, arctic_research_base_a,
    radtown_small_3, gas_station_1, ice_lake_1
  - **D3 (1700–2300 m, 9)**: airfield_1, desert_military_base_a, excavator_1, military_tunnel_1,
    mining_quarry_b, supermarket_1, warehouse, gas_station_1, entrance_bunker_d
  - **D4 (2300–3120 m, 21)**: launch_site_1, powerplant_1, nuclear_missile_silo, satellite_dish,
    compound, apartments_complex_1, mining_quarry_a/c, harbor_2, 2 ice lakes, gas station,
    2 supermarkets, warehouse, 6 entrance bunkers
  - **beyond 3120 m (outside final circle, 5)**: stables_a, harbor_1, oilrig_1, oilrig_2, underwater_lab_b

## Radius & spawn config (`config/LastCircle.json`)

| Key | Value | Result |
| --- | --- | --- |
| `MapRadiusFraction` | 0.52 | `_mapRadius` = 3120 m (was hard-coded 0.72 = 4320 m) |
| `InitialRadiusFraction` | 0.06410256 | 200 m |
| `DayEndRadiusFractions` | 0.32051282, 0.54487179, 0.73717949, 1.0 | 1000 / 1700 / 2300 / 3120 m |
| `SpawnBandGapFraction` | 0.00096154 | band starts 3 m outside the circle |
| `SpawnBandWidthFraction` | 0.00865385 | 27 m wide → band r 203–230 m on the flat top |

`LastCircle.cs` gained the `MapRadiusFraction` config key (default 0.72 = old behaviour).
`LastCircleArena.cs` supports `lastcircle-warzone-v4.map` (24 sites, plaza crates with
building id 0, crate y up to 10 m, elite by index). `round-online.py --warzone-v4` and
`start-round-warzone-v4-online.bat` launch it; battle release: `preview-2`.

## Verified

- Generator: `24 buildings, 750 decorations, 48 loot sites`; `removed 1385 prefab records; clipped 1 paths`.
- Map: 6000 m; 58,713 prefab records; 73 Monument records (24 arena + 49 native); crates r 38–223,
  sorted ascending, 6 at r=38, 8 at r ≤ 100.
- Terrain: plateau 95.3 m (std 0), terraces as tabled, gate rays descend 95 → 46–69 m at r=400.
- Server load: `Native town scenery is baked into the map: 24 building sites`, `48 crate positions`,
  `Centre tower built: 45 pieces`; no exceptions. `lastcircle.reset confirm` → Day 1, radius 201 m.

## Known limits

- The outer skirt 310–340 m is still steep around the ring (cliff) except at the six gates.
- Native decor prefabs were removed in the 340–480 m gate corridors (terrain changed there).
- Sightline-lowering of the 260–400 m / 800–1000 m peaks was **not** applied (would float native
  decor); the 6 gates + terraces are the visible landmark instead.
- In-game validation of building interiors/loot floors is still needed.
