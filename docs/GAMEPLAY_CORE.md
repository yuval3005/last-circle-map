# Last Circle — core gameplay (what everything else serves)

Last Circle is Rust's full survival game — building, crafting, looting, fighting, NPCs, monuments —
on a purpose-built 6000 m arena. A PvP circle grows outward from the centre tower. Inside the
circle everything is PvP; outside is "safe but costly": bases decay faster, you cannot build in the
50 m buffer outside the ring, and your base stops being protected the moment its Tool Cupboard is
swallowed by the circle. The last team with a living player and a main TC at the final circle wins.

## Match structure (from `config/LastCircle.json`)

| Stage | Length | PvP radius at end |
|---|---|---|
| Day 1 | 60 min | 1000 m (starts at 200 m) |
| Night 1 | 30 min | keeps growing at 0.5× speed |
| Day 2 | 60 min | 1700 m |
| Night 2 | 30 min | 0.5× speed |
| Day 3 | 60 min | 2300 m |
| Night 3 | 30 min | 0.5× speed |
| Day 4 | 60 min | 3120 m = final circle (map radius 0.52 × 6000) |

- Phase tick 10 s. A banner warns 30 s before a day ends ("THE CIRCLE IS ABOUT TO GROW"); the
  phase banner announces "DAY N … — PVP RADIUS … m — N INSIDE".
- Spawn: the ring band r 203–230 m on the flat plateau (27 m wide, 3 m outside the opening circle).
  Spawn protection 20 s; the 10 s PvP grace starts when you enter the circle.
- Win: at radius 3120 m the circle stops. Any team with no main TC loses respawn rights; the last
  team with a living member and respawn rights is announced `WINNER — TEAM <name>`.

## The player journey — what a round actually feels like

**Day 1 — land in the band.** You spawn on the plateau edge with a cabin crate next to you
(18 starter crates, one per cabin) and the 200 m circle around the tower a sprint away. First
minutes: grab a cabin crate → find a base spot → place a TC and start building/crafting. The only
8 elite crates in the world are the six open-plaza crates (r 38 m) and the two nearest plots
(lighthouse, stables) — so the opening decision is: *do I push the centre now, or build first and
go in when my gear is ready?*

**Night 1.** Darker (night vignette at 0.4 scale) and the circle only crawls. Time to move, hide
or finish the base.

**Day 2 — the circle swallows the town (1000 m).** The arena town and the first native monuments
(bandit town, water treatment, radtown_1, warehouse, mountain, bunker…) become the zone. Flying
vehicles unlock (`VehicleSpawnUnlockDay` 2). Six new dynamic elite crates spawn in the 0.55–0.9 R
band; an airdrop lands somewhere inside the circle every 10 minutes with its coordinates broadcast.

**Day 3 — 1700 m.** Half the map is the zone; native monuments bring fresh loot and NPC danger.

**Day 4 — 2300 → 3120 m.** The whole playable map is PvP. Final circle: lose your main TC and you
lose respawns; the last team standing wins.

## Rules that shape decisions (and the numbers behind them)

| System | Value | Why it is that number |
|---|---|---|
| PvP flag | Inside circle after 10 s grace (`PvpGraceSeconds`) | A short entry tax, so stepping in is a decision not an accident |
| Grace re-arm | 300 s fully outside | You cannot dance in and out of the zone every 10 s |
| Safe-zone TC decay | 1.5 %/min × (1 + 0.5 per extra member, cap ×3) | Safety is a bill that grows with team size — pushes groups to fight |
| Build buffer | 50 m outside the ring (`BuildBufferMetres`) | Stops the "safe base 1 m outside the line" exploit |
| TC protection | TC outside → structures invulnerable; TC inside → all its structures damageable instantly | The zone takes your base with it; no extra raid rules to learn |
| Bodies | always lootable | Kills pay, wherever they happen |
| Fire ring | ring at circle edge, 12 m spacing, max 400 points, 5 s refresh | Makes the boundary readable and dangerous |
| Vignette | red inside / teal outside; fade 1.2 s, hold 2 s, night scale 0.4 | One glance tells you if you are in the fight |
| Loot tiers | 8 elite / 8 weapon / 8 medical / 8 food / 16 basic | See `docs/LOOT_TABLE.md` |
| Dynamic loot | 6 elite crates per day at 0.55–0.9 R | Moves with the circle; nothing is ever "already looted" |
| Airdrop | every 10 min, 0.45–0.85 R, announced with coordinates | Timed contested hot-spot |
| Armada cache | tower top: minigun, 1000 rifle ammo, heavy plate set, 2 syringes; one per session | One big trophy, not a farm |
| Vehicles | flying gated to Day 2; cars/boats/horses always | Air mobility would trivialise the first circle |
| Animals | dangerous ones removed inside the circle | The PvP zone belongs to players, not bears |
| Announcements | first blood, streaks 5/10, multi-kills 4+ server-wide, most wanted, team eliminated, door breach, Armada claimed, winner | A show layer that makes events land without permanent HUD text |

## Design pillars — the "is it fun?" test

1. **Reward follows risk.** Best loot is in the open plaza and the tower; the spawn band only has
   starter kits. Every rotation inward must feel like a trade, not a chore.
2. **Never a dead minute.** Dynamic loot moves every phase, airdrops every 10 minutes, the circle
   always grows. There is no "wait for the next phase".
3. **Safety has a price.** Faster decay and the build buffer mean hiding outside is a slow loss,
   not a strategy that beats playing.
4. **Readable.** One banner per event; supply drops carry coordinates; red vs teal tells zone state
   at a glance.
5. **Same rules for everyone.** No admin/pay advantage, spawn protection + grace protect the fresh
   spawn, nothing is decided by luck alone (airdrop coords are public).

## Tuning knobs (what to change if a playtest says "too slow / too harsh")

| Key (`config/LastCircle.json`) | Now | Turn it to… |
|---|---|---|
| `DayDurationMinutes` / `NightDurationMinutes` | 60 / 30 | shorter for faster nights, longer for base-building rounds |
| `DayEndRadiusFractions` | 0.32, 0.54, 0.74, 1.0 | move a day's endpoint; keep the array ascending |
| `InitialRadiusFraction` | 0.064 (≈200 m) | smaller = hotter start |
| `PvpGraceSeconds` / `PvpGraceRearmSeconds` | 10 / 300 | entry tax and anti-dance timer |
| `SafeZoneDecayPercentPerMinute` | 1.5 | raise to push teams inside faster |
| `BuildBufferMetres` | 50 | widen to kill edge-base tricks |
| `AirdropIntervalMinutes` | 10 | more drops = more chaos |
| `DynamicLootCount` | 6 | more moving loot = more reasons to rotate |
| `VehicleSpawnUnlockDay` | 2 | Day 1 air mobility only if the map feels too small |
| `NightShrinkScale` | 0.5 | 1.0 to stop the night crawl |

## Known balance risks (watch in the next playtest)

- **Length.** 60-min days + 30-min nights × 4 ≈ 5.5 h to the final circle. That is long for a
  friends' night; test at 30/15 min before deciding.
- **Elite supply.** Only 8 elite crates per day (6 plaza + 2) plus 6 dynamic + drops. If everyone
  ignores the centre, dynamic/airdrop is the only way in — verify the flow.
- **Armada strength.** A minigun + heavy plate at the tower is huge; if the first claimant snowballs,
  lower the ammo or remove one armour piece.
- **Dynamic loot ground check.** `UpdateDynamicLoot` / `SpawnZoneAirdrop` use terrain height only
  (no walkable raycast) — a crate can land inside a rock/building prefab; check the banner
  coordinates in play.
- **Spawn band distance.** The band is 203–230 m from the centre; a player who spawns far from the
  gates walks ~1 min to the tower — verify the first crate is always close (cabins are 18 slots).

## Files

- `docs/LOOT_TABLE.md` — every spawn, where and why.
- `docs/MAP_BUILDING_GUIDE.md` — how the map is built and the bug-free checklist.
- `docs/PLUGIN_CONFIGURATION.md` — plugin configs and their use for the mode.
- `docs/BALANCE.md` — decisions log; `docs/QA_RESULTS.md` — test evidence.
