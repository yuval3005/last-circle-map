# Announcer / show layer (LastCircle.cs + LastCircleArena.cs)

Rust has no announcer voices. The show layer is built from three things that do work on a
vanilla server: a centered **CUI banner**, a **colored chat line**, and a **sound sting** from
Rust's built-in effect prefabs. All three are sent to every online player, except where marked
"personal" (killer only).

Implementation: `Announce(text, color, sound)` (server-wide) and `AnnounceTo(player, text, color, sound)`
(killer only) in `LastCircle.cs`. `ShowBanner` draws the banner on the `Hud` layer for 3.2 s
(`AnchorMin 0.22 0.82`, `AnchorMax 0.78 0.90`, bg `0.05 0.05 0.05 0.6`, font 22, middle center) and
destroys it with a timer; `PlaySoundTo` sends the effect to one player's connection.

## Events

| Event | Trigger | Scope | Banner text | Color | Sound |
| --- | --- | --- | --- | --- | --- |
| Match start | `ResetMatch()` | server-wide | `LET THE GAMES BEGIN` | `#ffbd59` | invite_notice |
| Phase change | day/night boundary | server-wide | `DAY N [NIGHT] — PVP RADIUS Xm — N INSIDE` | `#f0ad4e` | invite_notice |
| Most wanted | same tick as phase change, when top streak >= 3 | server-wide | `MOST WANTED — NAME (N KILLS)` | `#c74c4c` | kill_notify |
| Shrink warning | `SecondsToChange <= 30`, not in final circle | server-wide | `THE CIRCLE IS ABOUT TO GROW` | `#ffbd59` | invite_notice |
| First to enter | first player inside the circle | server-wide | `NAME IS THE FIRST TO ENTER THE PVP ZONE` | `#ffbd59` | invite_notice |
| First blood | first zone kill | server-wide | `FIRST BLOOD — KILLER killed VICTIM` | `#ffbd59` | kill_notify |
| Streak | 5 and 10 kills | server-wide | `N-KILL STREAK — NAME` | `#ffbd59` | kill_notify |
| Multi-kill 4+ | 4th+ kill within 4 s of the previous one | server-wide | see ladder below | `#ff5a3c` | kill_notify |
| Multi-kill 2–3 | 2nd/3rd kill within 4 s | **personal** | see ladder below | `#ff5a3c` | kill_notify |
| Supply drop | airdrop spawned in the circle | server-wide | `SUPPLY DROP — x, z` | `#ffbd59` | invite_notice |
| Team elimination | team has respawns disabled and no living member | server-wide | `TEAM X IS ELIMINATED` | `#c74c4c` | kill_notify |
| Tower breach | a tower door dies | server-wide | `A DOOR AT THE TOWER HAS BEEN DESTROYED — FLOOR N` | `#ffbd59` | invite_notice |
| Armada claimed | first loot of the tower crate | server-wide | `THE ARMADA HAS BEEN CLAIMED BY NAME` | `#ffbd59` | invite_notice |
| Winner | final circle, one team left | server-wide | `WINNER — TEAM X` | `#69c769` | invite_notice |

Tower events are raised from `LastCircleArena.cs` via `Interface.CallHook("LastCircleAnnounce", text)`;
`LastCircle.OnLastCircleAnnounce` forwards to `Announce`. `_armadaClaimed` makes the Armada line fire once.

## Multi-kill ladder

Consecutive kills with **<= 4 s between each pair** (a kill after 4 s resets the counter to 1).

| Rapid kills | Title | Scope |
| --- | --- | --- |
| 2 | `DOUBLE KILL!` | personal |
| 3 | `TRIPLE KILL!` | personal |
| 4 | `MULTI KILL!` | server-wide |
| 5 | `MEGA KILL!` | server-wide |
| 6 | `ULTRA KILL!` | server-wide |
| 7 | `MONSTER KILL!` | server-wide |
| 8 | `LUDICROUS KILL!` | server-wide |
| 9+ | `HOLY SHIT!` | server-wide |

Why 4 is the floor: battle-royale kill counts behave roughly like a single-elimination bracket,
`P(k kills) ~ 1/2^(k+1)`. For a 75-player lobby that is ~37 players with 0 kills, ~19 with 1,
~9 with 2, ~5 with 3, ~2–3 with 4, ~1 with 5, <1 with 6+:
`P(>=4) = 6.25%`, `P(>=5) = 3.1%`, `P(>=6) = 1.6%`
(source: Math StackExchange, "median kill/death ratio in battle royale", question 3760523).
Real lobbies skew harder than the ideal model, so 4+ is a bit more common in practice — which
supports 4 as the floor rather than 2. A rapid multi-kill is rarer still than a raw kill count.
Double and triple were flooding the banner, so they are personal only.

## Config

`AnnouncementsEnabled` (default `true`) — master switch for `Announce`/`AnnounceTo` (banners, chat lines,
stings). Sound sends additionally require `PvpSoundEnabled`.

## Limitations

- **No voice lines.** Custom audio cannot be played to vanilla Rust clients: the server can only
  play prefab paths that exist in the client's own game content. Rust ships no announcer voice
  lines. Available stings are the built-in `assets/bundled/prefabs/fx/invite_notice.prefab` (chime)
  and `assets/bundled/prefabs/fx/kill_notify.prefab` (kill tick). See `docs/CUSTOM_AUDIO.md` for
  the bundle investigation.
- The banner is a plain dark bar — no animation; a second announce within 3.2 s replaces the first.
