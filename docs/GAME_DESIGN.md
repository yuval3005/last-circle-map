# Last Circle — game design (the original concept, not a change list)

A survival battle royale that ingests the Rust sandbox. You spawn at a tower, build, loot,
fight, and the war grows outward from the tower until the whole island is in it.
Everything below is the design we settled on — the reasoning, the rules, and what is still open.
It is written for someone building this from scratch: no code, no file names, no "already done".

---

## 1. The inversion (this is the whole idea)

Every battle royale shrinks a safe zone until there is nowhere left. Last Circle does the opposite.

The playable region starts as a **200 m circle around a 15-storey tower** at the centre of a
6 km island. The player spawns in a thin ring a few metres outside it. Over four day/night
cycles the PvP circle grows *outward*: 200 m → 1000 → 1700 → 2300 → 3120 m — the last number is
the whole playable island. There is no storm chasing you. The front line comes to you, and
everything you built behind it stays safe until the circle reaches it.

That single inversion creates the game's tension:

- **Reward is inside, safety is outside.** The best loot is in the plaza and the tower, in the
  small circle from minute one. Your base is outside, where it can't be raided.
- **So the dominant strategy is obvious, and boring:** farm outside, raid the centre along its
  edge, run home. Every rule below exists to make that line costly enough that people choose
  otherwise.
- **Safety has a price.** Your base decays faster while its core is outside, and you can't
  build in the band just outside the ring. Hiding is a slow loss, not a strategy that beats
  playing.
- **Nothing is ever "already looted".** Loot bands move with the circle every phase, an airdrop
  lands every 10 minutes somewhere inside it, and the best gear appears in fresh spots every day.

Design pillars, used as the test for every new rule: reward follows risk; safety has a price;
never a dead minute; everything readable at a glance; same rules for everyone (no admin or paid
advantage, nothing decided by luck alone).

---

## 2. A round, hour by hour

The clock is real time, not Rust's day/night. It keeps running while the server is offline.

| Stage | Length | PvP radius at the end | What it means to the player |
|---|---|---|---|
| Day 1 | 60 min | 1000 m | Land, loot the band, decide: push the plaza now or build first |
| Night 1 | 30 min | grows at 0.5× | Dark. The circle barely moves. Move, hide or finish the base |
| Day 2 | 60 min | 1700 m | The circle swallows the town and the first monuments. Flying vehicles unlock |
| Night 2 | 30 min | grows at 0.5× | — |
| Day 3 | 60 min | 2300 m | Half the island is the zone. Native monuments bring loot and NPC danger |
| Night 3 | 30 min | grows at 0.5× | — |
| Day 4 | 60 min | 3120 m | Everything is PvP. Final circle. The win condition is on |

A full round is ~5.5 hours at these numbers. That is long for a friends' evening; 30/15-minute
days are the dial we expect to turn, and nothing in the design depends on the 60/30 default.

Phase tick is 10 s. A banner warns 30 s before a day ends ("THE CIRCLE IS ABOUT TO GROW");
each phase banner names the day, the radius and how many players are inside.

**Spawning.** The player lands in the band between r 203 m and 230 m on the flat plateau at the
top of the island's terraced centre — a 27 m ring, three metres outside the opening circle.
20 s of spawn protection. A starter crate sits next to you (one per cabin, 18 cabins around the
band), so your first minute is never "punch a tree".

**The opening decision.** Six elite crates sit in the open plaza at r 38 m, inside the 200 m
circle — a sprint from spawn and contested from minute one. The only other elite crates in the
world are on the two nearest plots (the lighthouse and the stables). So the first real choice is:
*do I contest the centre with nothing, or take a starter kit, claim a plot and go in when I have
a gun?*

---

## 3. The zone: what is inside and outside

**Inside the circle:** open PvP. Anyone can kill anyone. Structures belonging to a Tool Cupboard
(TC) inside the circle are damageable **immediately** — no raid cost, no raid protection. The
moment the circle swallows a core, every wall that core owns is open.

**Outside the circle:** your structures are invulnerable to other players. But:

- **Decay.** A protected TC decays at 1.5 % per minute, ×1.5 per extra team member up to ×3.
  The team-size multiplier is deliberate: a big group pays more for its safety than a solo, which
  pushes groups to fight.
- **Build buffer.** You cannot place or expand structures within 50 m outside the ring. An
  existing base cannot expand into that band until its core is inside. This kills the "safe base
  one metre outside the line" exploit.
- **Corpses.** Bodies are always lootable. Protection is for structures, not bodies — a kill
  outside the circle still pays.

**Entering the circle** costs a 10-second grace countdown: each second a toast, the red screen
tint ramps, damage is blocked until it ends; leaving early cancels it. The grace re-arms only
after 300 s fully outside, so you cannot dance in and out of the zone every ten seconds.

**Readability.** Red screen tint inside, teal outside. A burning ring sits on the boundary.
A translucent red sphere is optional. The zone state should be readable without reading text.

**Night.** It gets visibly darker (vignette at 0.4 scale) and the circle slows to half speed.
Night is the window to move, hide or finish a base.

---

## 4. The Tool Cupboard is the game's real object

The TC (the object that protects a base) is the unit everything hangs on:

1. **TC-based protection.** TC outside the circle → the structures it owns cannot be damaged by
   other players. TC inside → every structure it owns is damageable instantly.
2. **The main TC.** Each team designates one authorised TC as its main TC (there is a command
   for it: look at your cupboard and nominate it). Up to **three voluntary changes** before the
   final phase; replacing a destroyed TC does not consume one of the three. In the final phase
   the choice is locked.
3. **Win condition.** In the final circle (r 3120 m), a team with no main TC — or whose main TC
   was destroyed and not replaced — **loses respawn rights**. Its remaining living members
   still fight, but they cannot come back. When only one team has a living member *and* respawn
   rights, that team wins: `WINNER — TEAM <name>`.
4. **Notification.** When your TC is swallowed by the circle, you get a chat warning: your base
   is now raidable. Decay reminders arrive periodically while protected.

The main TC is also what makes base defence a decision: you are choosing *which* cupboard the
team is tied to, and the choice is irreversible at the end.

**Known gap, by design or not:** main-TC assignment is remembered only in memory — a server
restart loses it. In a from-scratch build it should be persisted.

---

## 5. Loot: how it is balanced

Three rules: **loot quality falls with distance from the tower; loot moves with the circle;
the best gear is one-shot or contested.**

**Static layout — 48 crates, sorted by radius.** The index in that sorted list *is* the tier:

| Index | Tier | Where | What |
|---|---|---|---|
| 0–7 | elite | 6 plaza (r 38 m) + 2 nearest plots (r 72 m) | best gear |
| 8–15 | weapon | inner ring, r 73–97 m | SMG/shotgun/bolt/revolver + 48/24/20/24 ammo (cycling), bandage ×2, scrap 25 |
| 16–23 | medical | r 104–117 m | 2 syringes, 3 bandages, cloth 30, scrap 10, large medkit on even indices |
| 24–31 | food | further out | beans, chocolate, granola, scrap 5 |
| 32–47 | basic | one per cabin in the spawn band | vanilla normal crate — the starter kit |

The reason for the ordering: the closer a crate is to the tower, the longer you must hold it,
so the closer it is the better it is. The further out, the more the crate is about *keeping a
rotation alive* (weapon → meds → food) and the less it is worth dying for.

**Moving loot.** Every day, six fresh elite crates appear at 0.55–0.9 × the current radius —
inside the live zone, never where the last ones were. They are not a refill of empty crates:
locations move, so somewhere is always lootable.

**Airdrops.** Every 10 minutes, one lands at 0.45–0.85 × the radius, inside the circle, with the
coordinates broadcast to everyone. A planned hot-spot on a clock: you know where the fight will
be before it happens, and you can decide to go or not.

**Scrap.** Every tier carries scrap (25 / 10 / 5). Scrap is the currency a safe-zone player
needs for TC protection — the cross-flow that pushes an outside basebuilder to trade with the
people who go into the circle.

**The tower.** Centre, 9 × 9 m footprint, 15 storeys (3 m per level), armoured. Three armoured doors (ground, floor 6,
floor 11) at 3× normal HP; stair shafts link the levels; the top floor's windows are barred (shoot-
through, ladder-proof). On the top floor: **the Armada cache**, one per session — a minigun with
1000 rounds plus 1000 spare, a heavy plate set, 2 syringes — plus workbenches. On the roof, four
indestructible SAM sites (6000 rockets each) that target any aircraft. Taking the tower is the
biggest single power play in the game, and the cache cannot be farmed.

---

## 6. Monuments and the map we surround the tower with

The centre is a designed plateau, not flat native terrain:

| Band (r) | Shape |
|---|---|
| 0–232 m | flat plateau at 95 m — the plaza and the spawn band sit on it |
| 232–252 m | smooth ramp down to 89 m |
| 252–278 m | a shelf at 89 m |
| 278–296 m | ramp down to 78 m |
| 296–310 m | a shelf at 78 m |
| 310–340 m | blend back to native terrain |

Six **gate ramps** at 0/60/120/180/240/300° run 14 m wide from the plateau edge out to native
terrain (native height at r 460), with the native prefabs in those corridors cleared and painted
as road. The six gates are the designed attack lanes into the centre.

**The town — 24 buildings.** A clear 42 m plaza; a ring street at r 60 m and six radial streets at
the gate angles; six **anchor monuments**, one per sector, each with 4 crates:

| Sector | Anchor | r |
|---|---|---|
| 30° | gas station | 95 m |
| 90° | satellite dish | 89 m |
| 120° | sphere tank | 83 m |
| 210° | mining quarry | 89 m |
| 270° | radtown | 93 m |
| 330° | water well | 75 m |

Plus **18 portacabin blocks** — three per sector at r 155, 185 and 215 m, cycling six prefab
types (300×600 … 900×1200). 24 buildings, 48 crates, 300 cover props, 450 bushes.

**The native world outside.** The base map is one procedural 6,000 m island with its own
monuments and rivers. Forty-five low-value filler monuments inside the play radius (water
wells, caves, swamps, nature ue_*, jungle ruins, fishing villages, lighthouses, a ferry
terminal) are **removed** so they do not dilute the designed centre. The ones that stay — bandit
town, water treatment, radtown, warehouse, mountain, bunker — are what the circle eats on Day 2
and Day 3, and they are where the loot and NPC danger come from after the designed centre is
gone.

Why the balance works: the designed centre teaches the rules in a 200 m circle (here is a
crate, here is a tower, here is a base plot). The native world is the second act: bigger, less
controlled, with its own NPCs, and it arrives only after every player already understands what
the circle does.

---

## 7. What the player is protected from, and by what

- **Spawn protection** — 20 s at spawn, before the 10 s entry grace even starts.
- **Entry grace** — 10 s, with a visible tint ramp, so stepping in is a decision not an accident.
- **Grace re-arm** — 300 s fully outside; no zone-dancing.
- **Safe-zone structures** — invulnerable to other players while their TC is outside.
- **Dangerous animals** (bear, wolf, boar, tiger, snake, crocodile, shark) are removed inside
  the circle — the PvP zone belongs to players, not bears. (Earlier notes said animals stay
  everywhere; the shipped rule is: dangerous animals are killed on spawn inside the circle.)
- **Flying vehicles locked until Day 2.** Cars, boats and horses always. Air mobility would
  trivialise the opening circle; from Day 2 it opens the map up.

---

## 8. The show layer (readability as a feature)

A server-wide banner (3 s), a coloured chat line and a sound sting on: phase change, shrink
warning, first entry into the zone, first blood, kill streaks at 5 and 10, most wanted, supply
drop, team elimination, tower door breach, Armada claim, winner. Multi-kill titles fire at 4+
rapid kills server-wide (MULTI/MEGA/ULTRA/MONSTER/LUDICROUS) and at 2–3 only to the killer.
HUD shows "In PvP now: N".

Why: in a game this long, the events need to land without permanent HUD text. One banner per
event, coordinates public, red vs teal — the player should always know what just happened and
why.

---

## 9. Balance risks we are still watching

- **Length.** ~5.5 h to the final circle is long for a friends' night. Test 30/15 before
  committing to 60/30.
- **Elite supply.** 8 elite crates a day + 6 dynamic + drops. If everybody ignores the centre,
  dynamic loot and airdrops are the only way in — verify that flow actually happens.
- **The Armada.** A minigun plus heavy plate at the tower is huge. If the first claimant
  snowballs, cut the ammo or one armour piece.
- **Spawn distance.** The spawn band is 203–230 m from the centre; a player far from a gate
  walks about a minute to the tower. Verify the first crate is always close.
- **The dominant line** (farm outside, raid the edge, retreat) is the thing every rule is aimed
  at. If it still pays, the next levers are the decay rate, the build buffer and a cap on
  safe-zone upgrades.
- **Main TC is not persisted** across a restart — fix in a from-scratch build.
- **Open:** should the tower/Armada reset every round? Today it is one-shot per session.
- **Open:** grace-blip visibility on the map (a player in grace showing on the map marker) is
  not implemented — only the chat announcement exists.

---

## 10. The shortest possible version, if you read only one paragraph

A 6 km island with a 15-storey tower at its centre. Everyone spawns in a 27 m ring just outside
a 200 m circle. The circle grows outward over four day/night cycles to 3120 m, and everything
inside it is open PvP with instant raiding, while outside your base is invulnerable but decays
fast, can't be built in a 50 m band, and loses protection the moment the circle reaches its
Tool Cupboard. Best loot is closest to the tower; loot moves with the circle and airdrops land
on a clock. Each team nominates a main TC; in the final circle a team without one loses the
right to respawn. Last team with a living player and a live main TC wins.
