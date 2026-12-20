# Last Circle — plugin stack & admin commands

Server: Carbon 2.x (Linux), identity `last_circle_round_preview`, map `lastcircle-warzone-v4.map` (preview-2).
Plugins live in `carbon/plugins/`, configs in `carbon/configs/`, data in `carbon/data/`.

## Installed (all free, from uMod)

| Plugin | What it does | Notes |
|---|---|---|
| Vanish | invisible admin mode `/vanish` | perm `vanish.allow` |
| Admin Radar | `/radar` entity/player radar | 5.4.4 |
| Admin Hammer | `/ah` look-at entity info | 1.13.1 |
| PlayerAdministration | `/padmin` kick/ban/mute/spectate menu | 1.6.10 |
| NTeleportation | `/tp`, `/tpn`, `/tpb` + homes | 1.9.6 |
| Copy Paste | `/copy` `/paste` `/undo` | 4.3.3 — used for test structures |
| Remover Tool | `/remove` entity removal | 4.3.48 |
| Admin Logger | logs staff actions | 2.4.2 |
| No Give Notices | hides F1 give notices | 0.3.1 |
| Better Loot | loot tables for world containers | 4.5.6 — config + `carbon/data/BetterLoot/LootGroups.json` |
| Statistics DB | per-player stats store + API | 1.2.7 |

Removed after load: **Rust Statistics** — it phones home to plugins.ruststatistics.com (DNS error on this host) and is redundant with Statistics DB.

## Planned (not installed yet)

- **Loot authoring**: Better Loot tables — per-container item lists (`crate_normal`, `crate_elite`, barrels, airdrop, …).
  Our 48 arena crates are filled explicitly by `LastCircleArena` (AddItem) — do NOT let Better Loot overwrite them; check its "crates" list / disable for `crate_normal_2` + `crate_elite` if it conflicts.
- **Stats persistence**: optional Player Ranks (Codefling, check licence) or Ultimate Leaderboard (paid) on top of Statistics DB.
- **Players QoL** (only if the mode ever gets base building/crafting): Backpacks, Quick Sort, Furnace Splitter, Stack Size Controller.
- **Premium options if wanted**: AlphaLoot (paid loot), Raidable Bases (free base / paid premium), ZombieHorde / Convoy / BetterNPC (paid).

## Admins

`server/last_circle_round_preview/cfg/users.cfg` has both:
```
ownerid 76561198039370795 "Snipe"
ownerid 76561198127381667 "yuval3005"
```
Both are added to the Carbon `admin` group and the `admin` group was granted `*`:
```
c.usergroup add 76561198039370795 admin
c.usergroup add 76561198127381667 admin
c.grant group admin *
```

## Commands

**Carbon console (server panel / stdin):**
```
c.plugins            c.load <Name>     c.unload <Name>     c.reload <Name>
c.grant group admin <perm>              c.show perms
```
(use `oxide.*` on Oxide servers)

**Last Circle mod (server console):**
```
lastcircle.reset confirm          restart the round (Day 1, radius 200)
lastcircle.debug                  dump round state to log
lastcircle.test tp <name> <x> <z>
lastcircle.test tp3 <name> <x> <y> <z>   teleport to exact height (tower floors)
lastcircle.test announce <text>   test banner/chat/sound
lastcircle.test kill <killer> <victim>
lastcircle.tower                  tower/doors/armada report
lastcircle.towerblocks            dump all tower blocks (prefab, pos, yaw)
lastcircle.yscan <x> <z>          vertical collider scan (structure heights)
lastcircle.sockets <prefab path>  list prefab sockets
lastcircle.doorclose open|close|cycle
lastcircle.doorbreak [floor]      kill a tower door (QA)
lastcircle.probe <x> <z> <yaw> <prefab>   spawn a probe entity
lastcircle.probeclear
```
In-game chat: `/lastcircle hud` (toggle HUD block).

**Plugin chat commands (admins):**
```
/vanish            Admin Radar: /radar   /radar list
/ah                /padmin
/tp /tpn /tpb      /copy /paste /undo     /remove
/betterloothelp  /blhelp  /bl-show /bl-hide
```
