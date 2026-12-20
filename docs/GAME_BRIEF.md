# Last Circle — game description / design brief

*A Rust game mode that is meant to be turned into a standalone game.*

## In one line

A battle-royale survival sandbox: 60+ players (or squads) on a 6 km island; a PvP circle grows
outward from a 15-storey central tower; inside the circle everything is PvP, outside is "safe but
costly" — you build, craft, loot monuments and animals, and the last team with a Tool Cupboard and
a living player at the final circle wins.

## Pillars

1. **Reward follows risk** — the best loot is in the open plaza and at the top of the tower.
2. **Safety has a price** — outside the circle your Tool Cupboard decays, you cannot build in a
   50 m buffer outside the ring, and your base loses protection the moment its TC is swallowed.
3. **Never a dead minute** — dynamic crates move with the circle; an airdrop every 10 minutes.
4. **Readable** — red/teal vignette for zone state, one banner per event, drop coordinates in chat.
5. **Same rules for everyone** — no admin or shop advantage.

## Match flow (current numbers)

| Stage | Length | PvP radius at the end |
|---|---|---|
| Day 1 | 60 min | 1000 m (starts at 200 m) |
| Night 1 | 30 min | keeps growing at half speed |
| Day 2 | 60 min | 1700 m — flying vehicles unlock |
| Night 2 | 30 min | half speed |
| Day 3 | 60 min | 2300 m |
| Night 3 | 30 min | half speed |
| Day 4 | 60 min | 3120 m = final circle |

- Spawn: ring band r 203–230 m (27 m wide) on the plateau, 20 s spawn protection, 10 s PvP grace.
- Win: at the final circle, teams with no standing main TC lose respawn rights; the last team with
  a living member and respawn rights gets `WINNER — TEAM <name>`.

## Zones

- **PvP zone (inside the circle):** after a 10 s grace you are PvP-active — red vignette, sound
  cue, you show in the in-zone counter. Grace re-arms after 300 s fully outside.
- **Safe zone (outside):** teal vignette.
  - Structures are protected while their TC is outside the circle; the moment the TC is inside,
    every structure on it is damageable.
  - Protected TC decays 1.5 %/min, ×(1 + 0.5 per extra team member, capped ×3).
  - No building in a 50 m buffer outside the ring (unless your TC is already inside).
  - Bodies are always lootable.
- **Fire ring:** burning ring on the boundary (12 m spacing) — readable and lethal.
- **Announcer layer:** centred banner + chat + sound: phase change, shrink warning, first blood,
  streaks 5/10, multi-kills 4+ (server-wide; 2–3 personal), most wanted, supply drop, team
  eliminated, tower door breach, Armada claim, winner.

## The island and the centre

- 6000 m map; the designed arena is a flat **95 m plateau** (r 232 m) with terraces stepping down,
  six **gate ramps** and six radial streets; ring street at r 60 m; plaza r 42 m.
- **Town:** 4 desert military bases + 2 apartment complexes ("living quarters"), one per sector,
  18 portacabin blocks, 300 cover props, 450 bushes, 110 trees, 12 streetlights, 6 plaza
  spotlights, 80 pieces of plaza cover; native monuments outside (bandit town, radtowns, harbour,
  airfield, launch site…) are kept for day 2–4.
- **The tower** (centre, 9×9 m, 15 storeys, armoured):
  - 3 armoured doors (3000 hp each): ground entrance, gate at floor 6, gate at floor 11 — with L
    stair stacks between the gates.
  - Top floor: **Armada cache** — minigun with 1000 rounds loaded (+1000 spare), heavy plate
    helmet/jacket/pants, 2 med syringes, an apple. One-shot per match.
  - Top floor benefits: workbench level 3, research table, repair bench.
  - Roof: **4 SAM sites**, one per corner, indestructible, powered, 6000 rockets each, target any
    vehicle (helicopters, etc.).
  - Wall torches on floors 1–14; windows with metal bars (shoot-through, ladder-proof) on the top
    storey.

## Loot economy

- **48 static crates**, radius-sorted; the index sets the tier:
  - 0–7 elite (`crate_elite`): 6 open-plaza crates (r 38 m) + the 2 nearest anchor crates;
  - 8–15 weapon (pistol/shotgun + ammo + 25 scrap);
  - 16–23 medical (2 syringes, 3 bandages, cloth, 10 scrap);
  - 24–31 food (beans, chocolate, granola, 5 scrap);
  - 32–47 basic (`crate_normal_2`) — one per portacabin in the spawn band.
- **Dynamic loot:** 6 fresh elite crates every day change, random ring band 0.55–0.9 × radius.
- **Airdrop:** every 10 minutes, random point inside the circle (0.45–0.85 × radius), announced
  with coordinates, `crate_elite`.
- **World loot:** vanilla Rust tables for barrels/crates/monuments (BetterLoot).
- **Scrap** is in every tier (25/10/5) — fuel for the TC protection economy.

## Players and teams

- Solo/duo/squad; teams are Rust teams (TC/main-TC based). Larger teams pay more safe-zone decay.
- Player actions: spawn in band → rush a cabin crate / push the centre → build a base + TC →
  craft → loot monuments → fight in the circle → take the tower doors → claim the Armada →
  survive to the final circle.
- Vehicles: cars, boats, horses always; minicopters/scrap helis/attack helis/balloons only from
  day 2.
- Animals: dangerous animals (bear, wolf, boar, tiger, snake, crocodile, shark) live only in the
  safe zone (spawner keeps ~6 outside the circle; any that end up inside are removed); passive
  animals everywhere.

## What is "Rust" and what is original design

Rust gives the sandbox: building blocks, tool cupboards, crafting, weapons, loot containers,
monuments, animals, vehicles, NPCs.
The mode's own design (the part to port to a new game): the **growing outward PvP circle**, the
**TC-protection/decay economy**, the **50 m build buffer**, **loot tiers by radius + dynamic loot +
coordinated airdrops**, the **tower with gated floors + one-shot Armada + SAMs**, the **vignette/
banner/sound show layer**, the **spawn band**, and the **final-circle TC win condition**.

## Reference

Implementation: `yuval3005/last-circle-map` (docs: `GAMEPLAY_CORE.md`, `LOOT_TABLE.md`,
`MAP_BUILDING_GUIDE.md`, `PLUGIN_CONFIGURATION.md`).
Plugins in use: LastCircle, LastCircleArena, LastCircleAccess + admin tools (Vanish, Admin Radar,
Admin Hammer, PlayerAdministration, NTeleportation, CopyPaste, Remover Tool, Admin Logger,
No Give Notices) + BetterLoot + Statistics DB / Player Database.
