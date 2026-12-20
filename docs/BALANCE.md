# Last Circle balance notes — safe zone vs PvP zone

Working design doc for the safe-zone / PvP-zone balance work.

## The failure mode

Reward sits inside the circle; safety sits outside it; the player picks. Under those rules the
dominant line is: farm and build outside, raid the centre at the edge, retreat to safety. Loot
concentration alone does not break that — it enlarges the prize for the outside raider.

## Decisions log

### Agreed core mechanics (to build)

| # | Mechanic | Detail |
|---|---|---|
| 1 | Loot quality by radius | Elite crates only inner ring, mid ring, junk outer ring. Loot table follows the phase ring. |
| 2 | Dynamic loot per phase | At each phase change the loot band moves out with the circle (`EliteRadius = phase.Radius * k`). Per-phase respawn, not continuous slide. |
| 3 | Safe-zone TC decay multiplier | Protected TC decays faster (config `SafeTcDecayMultiplier`, start 2–3×). Safety is a bill. |
| 4 | 50 m no-build buffer outside the ring | No new placement / expansion in the band just outside the circle. Existing base can't expand until its TC is inside. |
| 5 | Night slow shrink | Zone keeps expanding at night, slower than day (`NightMovement` → slow shrink). |
| 6 | TC-based base protection | TC outside circle → other players can't damage its structures; TC inside → every object belonging to that TC is damageable **instantly** (as soon as the TC is inside). Auth/owner can always demolish own. |
| 7 | Bodies outside PvP lootable | Corpse looting always allowed; protection is for structures, not bodies. |

### Also chosen (from brainstorm)

| # | Mechanic | Detail |
|---|---|---|
| 8 | Airdrop inside the PvP zone | Vanilla airdrop mechanic spawned at a random point inside the current circle each phase (or every N minutes). Everyone sees the plane — FOMO pull. |
| 9 | TC-swallowed notification + decay reminder | Owner chat: "Your Tool Cupboard is now inside the PvP zone — your base is raidable." + periodic "protected TC lost X to decay". |
| 10 | Live in-zone counter + kill feed | HUD shows players currently PvP-active; kill feed announces zone kills ("X killed Y in the zone"). |
| 11 | Grace visibility blip | During the 10 s grace the player is visible on the map marker (maybe only after first 3 s). |
| 12 | Team-size pressure | 4+ group pays higher safe-zone decay multiplier (+0.5× per extra member) and/or shorter grace re-arm; solo/duo lone-wolf: grace re-arm 5 → 3 min, small carry bonus. |
| 13 | Conflict notifications | Phase change chat ("zone expanding, N players inside"), first blood / kill streak, TC swallowed, decay reminder, clan tag on kill feed. |
| 14 | Scrap economy | Inside-zone crates drop scrap that safe-zone players need for TC protection — cross-flow between the two playstyles. |
| 15 | Animals | Animals spawn anywhere; safe animals may spawn inside the PvP zone; dangerous animals spawn in the PvE zone. |

### Rejected / parked

- Raid damage from safe zone into the circle reduced (not chosen).
- Kills/loot score currency only while PvP-active (not needed — win condition is the final circle).
- Safe-zone upgrade cap at stone (candidate, not confirmed).
- Eliminating animals inside the zone (rejected — animals stay everywhere, see #15).

### Open questions

1. Grace blip visibility timing (after 3 s?).
2. Exact `SafeTcDecayMultiplier` and team-size curve — tune in a live round.
3. Does the centre tower / minigun respawn each round, or one-shot per match?

## Player psychology support

- **Loss aversion** (Kahneman & Tversky): losses feel ~2× heavier than equal gains. A safe zone with
  a rising upkeep makes staying outside a *visible loss* every tick — a stronger push than an
  invisible inside reward.
- **Risk-averse vs risk-seeker** (GeekExtreme, "The Psychology of Risk vs Reward"): frequent small
  rewards keep the risk-averse grinder engaged; rare huge spikes keep the centre fighter engaged.
- **Variable reward / dopamine anticipation**: per-phase loot band movement keeps "is the new
  crate good?" alive without new systems.
- **Battle-royale principles** (Game Design Skills): shrinking zone pushes players together;
  rarity spread across the map; low skill floor, high skill ceiling.
- **ARC Raiders model**: "extract or push deeper" is the product — depth must be the only source
  of the best gear.
