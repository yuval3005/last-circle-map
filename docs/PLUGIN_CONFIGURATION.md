# Plugin configuration — what each plugin is for, how it is set up, how we use it

Server: Carbon 2.0.273 (Linux), identity `last_circle_round_preview`.
Plugins: `carbon/plugins/*.cs` · configs: `carbon/configs/*.json` · data: `carbon/data/`.
A copy of the active configs is in `configs/plugins/` in this repo (README there says where each
file goes on the server).

Access model: both admins (`76561198039370795` Snipe, `76561198127381667` yuval3005) are Rust
`ownerid` and members of the Carbon `admin` group. Every plugin permission is on the admin group
only; `default` gets nothing. Console prefix is `c.` (Carbon), not `oxide.`.

```
c.usergroup add <steamid> admin      c.grant group admin <perm>     c.revoke group admin <perm>
c.reload <Plugin>                    c.unload <Plugin>              c.plugins
```

| Permission (admin group) | Plugin |
|---|---|
| `vanish.allow`, `vanish.unlock`, `vanish.damage`, `vanish.invviewer`, `vanish.teleport` — **never `vanish.permanent`** | Vanish |
| `adminradar.allowed`, `adminradar.list` | Admin Radar |
| `adminhammer.allow` | Admin Hammer |
| `playeradministration.access.*` (18) | Player Administration |
| `nteleportation.admin`, `.norestrictions`, `.nocosts` | NTeleportation |
| `copypaste.copy/paste/undo/list/pasteback` | Copy Paste |
| `removertool.*`, `remove.*` | Remover Tool |
| `betterloot.admin` | Better Loot |
| none (no perms needed) | Admin Logger, No Give Notices, Statistics DB, Player Database |

---

## Vanish — invisible-admin mode for QA

- **Use for the mode:** watch a live round silently (see who pushes the tower, whether spawns work,
  what door HP really is), fly through the tower without being seen, take evidence for QA.
- **Configured:** `Vanish.json` — noclip on vanish `true` (admins fly), metabolism off `true`,
  antihack bypass `true`, GUI icon `true`, sounds on.
  - **`"Teleport a vanished player above the map on connect"` → `false`** (was `true`).
  - **`vanish.permanent` NOT granted** — that permission makes `/vanish` print "You are in a
    permanent vanish mode" and refuse to toggle, and the plugin re-vanishes those players on
    connect. This was the "Vanish is permanent; I cannot reappear" bug: it had been included in the
    bulk `vanish.*` grant. Fixed with `c.revoke group admin vanish.permanent` and the config
    change above.
- **Commands:** `/vanish` toggles (use `/vanish false` to force reappear, `/vanish true` to force
  vanish); `vanish.invviewer` gives the inventory-view chat cmds `inv` / `invspy`.
- **How we use it:** fly inside the tower for screenshots, watch a player's push without changing
  the outcome, check a real round without HUD noise.
- **Players:** they never see vanished admins; they don't have any vanish permission.

## Admin Radar — the "where is everything" HUD

- **Use for the mode:** find players during QA, confirm arena spawns exist (crates at their 48
  sites), spot stuck entities / lost NPCs, observe a fight as a moderator.
- **Configured:** `AdminRadar.json` — defaults (range/update intervals). Permission
  `adminradar.allowed` (+ `adminradar.list`, not `adminradar.auto`).
- **Commands:** `/radar` toggle; `/radar list` prints players within range.
- **How we use it:** during a QA round, toggle radar to see crate/player positions before
  teleporting; use list when a player reports "someone is cheating".
- **Players:** nothing visible on their client; no permission.

## Admin Hammer — inspect what is under the crosshair

- **Use for the mode:** the main QA instrument for the tower: which prefab/block is at a location,
  who owns it, door state, lock code, contents (config `ShowBoxContents: true`, `ShowCode: true`).
- **Configured:** `AdminHammer.json` — default hammer tool, `ChatCommand: "b"`, `ToolDistance:
  200`, `LogAdminInfo: true`, `LogToConsole: true`, `ShowBoxContents: true`, `ShowCode: true`.
  Permission `adminhammer.allow`.
- **Commands:** `/ah` toggle (default; check the config's `ChatCommand` if changed
  `ToolUsed: "hammer"` use the hammer on a building block).
- **How we use it:** "what block is this / why is there a hole here" — during tower builds and door
  tests. It was built for admin info, and we use it constantly.
- **Players:** they never see the overlay; no permission.

## Player Administration — moderation menu

- **Use for the mode:** one window for kick/ban/mute/spectate/teleport/heal/kill/clear inventory/
  reset metabolism & bp/perms/detailed info while a round is running.
- **Configured:** `PlayerAdministration.json` — `Use Permission System: true`, Discord webhooks
  empty, `Broadcast Kicks: true`, `Broadcast Bans: true`; the 18
  `playeradministration.access.*` perms granted to admin.
- **Commands:** `/padmin`.
- **How we use it:** ban a cheater mid-round; spectate a reported player; heal/kill a test target
  without console commands; clear inventory after a `/give` test.
- **Players:** they don't run it; they appear in the list and feel the action (kick/ban broadcast).

## NTeleportation — admin teleports

- **Use for the mode:** jump to a player report, to an anchor, to the tower; bring a test player to
  you. (Our mod's `lastcircle.test tp3` stays for exact-height tower teleports.)
- **Configured:** `NTeleportation.json` — default settings. Admin group has
  `nteleportation.admin`, `nteleportation.norestrictions`, `nteleportation.nocosts`; nothing
  granted to `default` (no player homes/tpr in this mode).
- **Commands:** `/tp <player>`, `/tp <x> <y> <z>`, `/tpn`, `/tpb`, `/tpr` — admin perms bypass
  cooldowns.
- **How we use it:** quick nav during tests and moderation.
- **Players:** no permission → no homes/tpr in this mode.

## Copy Paste — snapshot and rebuild test structures

- **Use for the mode:** stand up a test build (a floor, a door frame) in seconds, copy a working
  configuration before editing it, undo if a paste is wrong. Pairs with the tower QA work.
- **Configured:** `CopyPaste.json` — defaults (batch sizes, loop mode timed/balanced). Perms
  `copypaste.copy/paste/undo/list/pasteback`.
- **Commands:** `/copy` (look at the building), `/paste`, `/undo`, `/copy list`.
- **How we use it:** quick experiments on the arena without hand-building from scratch.
- **Players:** no permission; invisible.

## Remover Tool — delete entities cleanly

- **Use for the mode:** clean up `lastcircle.probe` entities, leftover test structures and
  misplaced props without restarting/wipe.
- **Configured:** `RemoverTool.json` — defaults. Perms `removertool.*`, `remove.*`.
- **Commands:** `/remove` (look at the entity), `/remove <seconds>` timed.
- **How we use it:** after QA spawns / probe tests.
- **Players:** no permission in this mode.

## Admin Logger — who did what

- **Use for the mode:** audit trail for admin actions (noclip, godmode, teleports, kills, gives,
  vanish, padmin actions, connections).
- **Configured:** `AdminLogger.json` — `Enable Discord Messages: false` (the webhook was empty
  and every event logged "Malformed URL"), file log on: `carbon/logs/AdminLogger/adminlog-<date>.txt`.
- **Commands:** none.
- **How we use it:** after a QA session, read the log to see what was actually done (e.g. "who
  broke the tower door").
- **Players:** no UI; they are only the subject of an entry.

## No Give Notices — clean chat when giving items

- **Use for the mode:** when we `/give` test gear the chat isn't spammed with "You gave …".
- **Configured:** no config (`NoGiveNotices.cs` → loads and filters).
- **Commands:** none.
- **How we use it:** passive during tests.
- **Players:** they only see less spam.

## Better Loot — world container loot tables

- **Use for the mode:** controls loot of *world* containers (crates, barrels, monuments) — the
  background economy outside our 48 mod crates.
- **Configured:** `BetterLoot.json` (115 of 117 supported container types active, ore spawning
  disabled) + `carbon/data/BetterLoot/LootGroups.json` (custom groups; only example group, disabled)
  + `LootTables.json` (generated, 7 MB). Policy in `docs/LOOT_TABLE.md` §Layer E: keep vanilla
  tables for world containers; **verify after each change that it does not re-roll our 48 arena
  crates** (the mod fills its own crates and disables refresh for indices 8–31).
- **Commands:** `/betterloothelp`, `/blhelp`, `/bl-show`, `/bl-hide`, `/blacklist`; admin perm
  `betterloot.admin`; reload `c.reload BetterLoot`.
- **How we use it:** tune world loot later (e.g. lower scrap); check `LootGroups.json` for custom
  tables.
- **Players:** every crate/barrel/airdrop they open in the world uses those tables.

## Statistics DB — persistent player stats

- **Use for the mode:** aggregate kills/deaths/playtime/gathered across rounds — foundation for a
  leaderboard or a "best of the night" summary.
- **Configured:** `StatisticsDB.json` — all `Collect *` flags on, `Inactive Entry Lifetime` 3 days,
  Debug off. **Requires Player Database** (below) — without it `OnPlayerConnected` throws NRE.
- **Commands:** none in-game.
- **How we use it:** after a round, read stats through the Player Database or a future leaderboard
  plugin.
- **Players:** no UI; their stats are collected silently.

*Known issue:* right after the first restart with Player Database loaded, one `OnPlayerDeath`
still threw an NRE (`PlayerStats.Find` returned null for that player) — verify the stats row is
created on connect before relying on numbers (plan §5 step 6).

## Player Database — storage layer for Statistics DB

- **Use for the mode:** shared key-value store; Statistics DB writes through it.
- **Configured:** `PlayerDatabase.json` — `Data Type: 1 (SQLite)`,
  `SQLite - Database Name: playerdatabase.db` (created under `carbon/data/`).
- **Commands:** none.
- **How we use it:** never directly; it just has to be loaded before Statistics DB (it is).
- **Players:** nothing visible; their data persists across restarts.

---

## Deploy / rollback of configs

- Copy the JSON from `configs/plugins/<file>.json` to `carbon/configs/<file>.json`, then
  `c.reload <Plugin>` (or restart).
- After a Vanish/config change verify: `strings carbon/data/oxide.groups.data | grep vanish`
  must NOT list `vanish.permanent`.
- If a plugin breaks a round: `c.unload <Plugin>` and remove its file from `carbon/plugins/`.
  None of the admin plugins touch round mechanics; the only gameplay-affecting plugin is Better Loot.
