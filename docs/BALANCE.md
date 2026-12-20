# Last Circle balance notes — safe zone vs PvP zone

Working design doc. The question: how to make "stay safe outside" and "fight in the centre" both
viable, without the safe-zone grinder snowballing into the strongest player.

## The failure mode

Reward sits inside the circle; safety sits outside it; the player picks. Under those rules the
dominant line is: farm and build outside, raid the centre at the edge, retreat to safety. Loot
concentration alone does not break that — it enlarges the prize for the outside raider.

Fix directions (all cheap to implement, each testable in one round):

| Lever | What it does | Why it works |
| --- | --- | --- |
| Loot quality decays with radius from centre | Elite crates only in the inner ring, mid ring, junk outer ring | Makes depth the only source of gear that matters |
| Loot spawns dynamically as the zone grows | Good loot migrates outward with the circle instead of static spots | Players who came in early keep chasing the new edge; nothing is "already looted" |
| Safe-zone TC decays faster (e.g. 2–3×) | Safety is an upkeep cost, not free | Hoarding outside pays a bill; leaving the base inside is cheaper |
| No-build buffer 0–50 m outside the ring | Can't hug the edge to flip in/out | Kills the boundary-straddling cheese; existing bases can't expand until they're swallowed |
| Night movement = slow shrink (not Hold) | Zone keeps moving at night, slower | No static camping spot; forces continuous decisions |
| Raid damage from safe zone into the circle reduced | Standing outside the line and shooting in is weaker | Raiding requires crossing in |
| Kills/loot "count" only while PvP-active | Score/currency only awarded inside | The safe zone can't buy the win condition |

## Player psychology that supports it

- **Loss aversion** (Kahneman & Tversky): losses feel ~2× heavier than equal gains. A safe zone with
  a rising upkeep makes staying outside a *visible loss* every tick — a stronger push than an
  invisible inside reward.
- **Risk-seeking vs risk-averse players** (GeekExtreme, "The Psychology of Risk vs Reward"):
  frequent small rewards keep the risk-averse player (solo grinder) engaged; rare huge spikes keep
  the risk-seeker (centre fighter) engaged. Build both tracks explicitly — solo/duo gets the 5 min
  grace re-arm, the big teams pay more.
- **Variable reward / dopamine anticipation**: dynamic loot spawns at shrinking radii give the
  "is the new crate good?" anticipation without needing new systems.
- **Battle-royale design principles** (Game Design Skills): shrinking safe zone pushes players
  together; rarity spread across the map; low skill floor, high skill ceiling. ARC Raiders is the
  same gamble in extraction form: leave now with what you have, or push deeper — the tension is the
  product.

## Mechanics decisions (agreed direction)

- **Bodies of players who died outside PvP are lootable** — if a wolf got them, that's on them.
  What is protected is the *base* (TC-linked structures), not the corpse.
- **Base protection is TC-based, not owner-based**: a building whose TC sits outside the PvP zone
  cannot be damaged by other players; once the circle covers the TC it is fully destructible.
  The owner (or anyone authed on the TC) can always demolish their own structure.
- **Safe-zone upgrade cap**: while the TC is protected, upgrades limited to stone; metal/HQM
  unlocked once the TC is inside the zone. (Candidate.)
- The 50 m no-build buffer applies to new placement and expansion; an existing base only resumes
  building once its TC is fully inside the ring.

## Open questions

1. Raid start outside → circle expands over the building mid-raid: damageable instantly, or at the
   next phase update? (Instant is simpler and more fair to the raider.)
2. Dynamic loot: per-phase respawn at the new ring, or continuous sliding of the "elite" radius?
3. Should the centre tower / minigun respawn each round, or be one-shot per match?
4. Score/currency that only accrues inside the zone — does the match need it, or is the final
   circle (everyone forced inside) pressure enough?
