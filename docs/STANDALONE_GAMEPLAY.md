# Last Circle — gameplay as a standalone game

*The mode's design stated in its own terms, without Rust-specific systems.*

## In one line

A survival battle royale turned inside out: the storm grows **outward** from a 15-storey tower at
the centre of a 6 km island, and the last team still holding a base when it reaches the far wall wins.

## The inversion

A normal battle royale shrinks a safe circle until everyone is forced together. Last Circle does
the opposite. You spawn in a 27 m band just outside a 200 m circle around the tower; over four
day/night cycles that circle expands — 200 m → 1000 → 1700 → 2300 → 3120 m — until the whole
island is the war. There is no storm chasing you. The *front line* comes to you, and everything
you have built is behind it until it isn't.

**Inside** the circle: open PvP. A 10 s grace on entry is the only mercy; re-arming it requires
300 s fully outside.
**Outside** the circle: safe — but it is a bill, not a strategy. Your base decays 1.5 %/min
(×1.5 per extra teammate, cap ×3), you cannot build within 50 m outside the ring, and structures
are invulnerable only while their core is outside — the moment the circle swallows the core, every
wall it owns is open to raid.

## A round

| Stage | Length | Circle radius at end |
|---|---|---|
| Day 1 | 60 min | 1000 m (starts at 200 m) |
| Night 1 | 30 min | grows at half speed |
| Day 2 | 60 min | 1700 m — flying vehicles unlock |
| Night 2 | 30 min | half speed |
| Day 3 | 60 min | 2300 m |
| Night 3 | 30 min | half speed |
| Day 4 | 60 min | 3120 m — final circle |

Full match ≈ 5.5 h at current tuning; day/night lengths are the main dial (30/15 min works for a
friends' night).

## The loop

1. **Land in the band.** 20 s spawn protection and a starter crate next to you (one per cabin).
2. **Decide.** The 42 m plaza in the centre holds six elite crates inside the opening circle — a
   sprint away and contested from minute one. Or take the crate, claim a plot, build.
3. **Build and gear.** Core, walls, crafting, then outward: town, monuments, transport, raiding.
4. **The circle eats the map.** Every day it takes another ring: town on Day 2, half the island on
   Day 3, everything on Day 4. Night is dark and the circle barely moves — time to move, hide or finish a base.
5. **Loot on the move.** Six fresh elite crates spawn in the live zone each day (0.55–0.9 × radius)
   and an airdrop lands every 10 minutes somewhere inside it — coordinates broadcast to everyone.
6. **Win.** At the final circle, a team without a main core loses respawn rights. The last team with
   a living player and a core is declared WINNER.

## The tower

Centre of the island, 9 × 9 m, 15 storeys, armoured. Three 3000 hp armoured doors — ground, floor 6,
floor 11 — with ladder stacks between them.

- **Top floor:** the Armada cache, one per match — minigun with 1000 rounds (+1000 spare), a heavy
  plate set, 2 syringes. Also workbench 3, research and repair benches.
- **Roof:** four indestructible SAM sites, 6000 rockets each, targeting any aircraft.
- **Floors 1–14:** wall torches; the top storey's windows are barred — shoot-through, ladder-proof.

Taking the tower is the single biggest power play in the game, and the cache is one-shot so the
reward cannot be farmed.

## Loot

| Tier | Where | Contents |
|---|---|---|
| 8 elite | 6 open-plaza crates (r 38 m) + 2 nearest plots | best gear |
| 8 weapon | radius-sorted | pistol/shotgun, ammo, 25 scrap |
| 8 medical | radius-sorted | 2 syringes, 3 bandages, cloth, 10 scrap |
| 8 food | radius-sorted | beans, chocolate, granola, 5 scrap |
| 16 basic | one per cabin in the spawn band | starter kit |

Plus 6 dynamic elite crates per day and an airdrop every 10 minutes — the loot keeps moving with
the circle, so nowhere is ever "already looted".

## Pacing and readability

- Dangerous animals (bear, wolf, boar, tiger, snake, crocodile, shark) live only outside the
  circle; inside it belongs to players.
- Ground vehicles and boats are always available; aircraft only from Day 2 so air power cannot
  trivialise the opening circle.
- Screen tint tells you zone state at a glance: red inside, teal outside.
- A show layer of banners, chat lines and sounds carries the events: phase change, shrink warning,
  first blood, kill streaks (5/10), multi-kills (4+), most wanted, supply drop, team eliminated,
  tower door breach, Armada claimed, winner.
- A burning ring sits on the boundary (12 m spacing) — the edge is visible and lethal.

## Design pillars

1. **Reward follows risk** — best loot is in the open plaza and the tower; the spawn band only
   offers starter kits.
2. **Safety has a price** — decay and the build buffer make hiding a slow loss.
3. **Never a dead minute** — the circle always grows, loot relocates, airdrops land every 10 min.
4. **Readable** — one banner per event, drop coordinates public, red vs teal.
5. **Same rules for everyone** — no admin or shop advantage; nothing decided by luck alone.

## What is original to this design

The growing-outward PvP circle, the core-protection/decay economy, the 50 m build buffer, loot
tiers by radius with dynamic loot and coordinated airdrops, the gated tower with a one-shot
Armada cache and rooftop SAMs, the spawn band, the announcer/vignette show layer, and the
final-circle core win condition. The surrounding survival sandbox (building, crafting, weapons,
vehicles, animals) is the host game's baseline and can be rebuilt or licensed generically.
