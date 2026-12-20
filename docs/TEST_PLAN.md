# Last Circle QA — test goals (V4)

Living checklist for the gameplay QA passes. Server side: Carbon console (`lastcircle.*` commands) and
`carbon/logs/Carbon.Core.log`. Client side: the Rust client on DESKTOP-2UM0GTE, driven through the
session-1 Atlas desktop agent (`atlas_agent.py` → `C:\Users\jeka\atlas-queue\cmd.json`).

Results of the first pass (PASS/FAIL + evidence): [docs/QA_RESULTS.md](QA_RESULTS.md).

## Debug tooling in the mod

| Command | Where | What it does |
| --- | --- | --- |
| `lastcircle.dump` | server console | Writes a full JSON-ish state dump to the log: phase, map radius, config summary, flags, per-player PvP state (inside/active/grace/retarget/outsideFor/spawnProtection/streak/multi/vignette alphas), teams (main TC, voluntary changes, respawns disabled, eliminated). |
| `lastcircle.test state` | server console | Same dump (alias). |
| `lastcircle.test skip` | server console | Advances the persistent match clock to the next phase boundary (day→night, night→next day) — for fast phase tests. |
| `lastcircle.test announce <text>` | server console | Fires the announcer banner + chat + sting with custom text. |
| `lastcircle.test airdrop` | server console | Triggers the zone airdrop immediately. |
| `lastcircle.test tp <id\|name> <x> <z>` | server console | Teleports a player to (x,z) at terrain height +1.5 m. |
| `lastcircle.test kill <killerId> <victimId>` | server console | Simulates a zone kill (same code path as a real zone kill: first blood, streaks, multi-kill titles). |
| `lastcircle.test after <seconds> <sub…>` | server console | Schedules any of the above after a delay (timed sequences: grace/leave/re-arm). |
| `lastcircle.test simkill <id|name> <count>` | server console | Runs the shared kill-announcer path N times (first blood, streak, multi-kill titles) without a second player — victim is labelled `QA-Victim`. |
| `/lastcircle debug` | admin chat | Writes the dump to the server log and the client F1 console. |
| `DebugLogEnabled` (config) | config | `[debug]` log lines for grace start / PvP active / leave / re-arm / zone kills. |

## A. Load and baseline (server side)

- [ ] A1 Server boots with `lastcircle-warzone-v4.map`: log shows `24 building sites`, `48 crate positions`, `Centre tower built: 45 pieces`, `Pvp fire ring enabled`.
- [ ] A2 `lastcircle.status` → Day 1, radius 200→ grows, next phase in ~3600 s.
- [ ] A3 `lastcircle.dump` → phase/config/flags sane; `mapRadius=3120`; `dayFrac=[0.32051,0.54487,0.73718,1]`.
- [ ] A4 10 minutes running: no `Exception`/`ERRO` in `Carbon.Core.log`.
- [ ] A5 48 crates spawn at authored floors (no `no walkable surface` errors); 6 dynamic elite crates placed in the ring band.

## B. Client join and spawn (client)

- [ ] B1 Rust client launches and connects with `client.connect 192.168.50.113:28035` (F1 console).
- [ ] B2 Spawn lands on the flat plateau rim in the protected band (r 203–230), chat shows the band message + 20 s protection.
- [ ] B3 Spawn protection: `lastcircle.dump` shows `prot=` counting down; damage blocked during it.
- [ ] B4 First spawn is on solid ground (not on terrace/gate/water).

## C. PvP zone feedback (client + dump)

- [ ] C1 Walk in (r < radius): toasts count 10→0 each second, HUD `GRACE - PVP IN Ns`, red vignette ramps, audio at 0, `PvP is now active!`.
- [ ] C2 During grace: `dump` shows `inside=True active=False graceLeft=…`, neither deals nor takes damage.
- [ ] C3 Leave mid-grace: countdown cancels; `HasGraceAvailable` stays true; re-enter restarts countdown.
- [ ] C4 Leave after active: `You left the PvP zone - you are safe.` toast, blue vignette + sound.
- [ ] C5 Re-arm after 300 s fully outside: `dump` `hasGrace=True`, `[debug] grace re-armed`.
- [ ] C6 Vignette: fade 1.2 s, hold 2 s, night scale 0.4 — no steps, no black flash.
- [ ] C7 `/lastcircle hud` toggles the HUD line and persists across reconnect.
- [ ] C8 Fire ring visible on the boundary at current radius; red zone marker on the map.

## D. Announcements / show layer

- [ ] D1 `LET THE GAMES BEGIN` on `lastcircle.reset confirm`.
- [ ] D2 Phase change banner `DAY N … — PVP RADIUS …m — N INSIDE` (+ MOST WANTED when a streak ≥ 3).
- [ ] D3 Shrink warning `THE CIRCLE IS ABOUT TO GROW` when ≤ 30 s to boundary.
- [ ] D4 First entry: `<NAME> IS THE FIRST TO ENTER THE PVP ZONE`.
- [ ] D5 First blood `FIRST BLOOD — A killed B` (once per match) — via `lastcircle.test kill`.
- [ ] D6 Session streak announcements at 5 and 10 kills only.
- [ ] D7 Multi-kill: 2–3 → personal banner only; 4+ → server-wide MULTI/MEGA/ULTRA/MONSTER/LUDICROUS/HOLY SHIT; 4 s window resets.
- [ ] D8 Supply drop banner `SUPPLY DROP — x, z` (also via `lastcircle.test airdrop`).
- [ ] D9 Team elimination `TEAM X IS ELIMINATED` when respawns disabled and no living member.
- [ ] D10 Tower door: `A DOOR AT THE TOWER HAS BEEN DESTROYED — FLOOR N`.
- [ ] D11 Armada claimed: `THE ARMADA HAS BEEN CLAIMED BY <NAME>` once.
- [ ] D12 Winner `WINNER — TEAM X` when final circle & one team left.
- [ ] D13 `AnnouncementsEnabled=false` silences all banners/chat/stings.

## E. Loot

- [ ] E1 48 crates: first 8 elite (6 plaza r=38 + 2 warehouse), then 8 weapon / 8 medical / 8 food / 16 basic by sorted radius.
- [ ] E2 Crates open and give loot; scrap amounts 25/10/5 per tier.
- [ ] E3 Dynamic loot: at each day change the 6 old band crates vanish and 6 new ones spawn in the new band; log line `Dynamic PvP loot: 6 elite crates …`.
- [ ] E4 Airdrop (every 10 min or via test): crate inside the current circle, chat coords match, plane seen/heard.
- [ ] E5 Armada crate: minigun, 1000× ammo.rifle, heavy plate set, 2 syringes.

## F. TC protection and decay

- [ ] F1 TC outside the circle → its structures cannot be damaged by other players.
- [ ] F2 TC moves inside → its structures become damageable immediately (`dump`: tcInsideStates).
- [ ] F3 Owner/authed can always demolish.
- [ ] F4 Safe-zone decay: 1.5 %/min, team scaling ×(1+0.5/member, cap ×3), owner chat reminders.
- [ ] F5 Build buffer: no building between radius and radius+50 m (unless TC inside).
- [ ] F6 TC swallowed → owner notice; HUD count changes.

## G. Centre tower

- [ ] G1 Tower at (0,0): 3 storeys, stairs passable to top.
- [ ] G2 Walls/floors/roof/crate indestructible; only the 3 locked metal doors break (×3 HP).
- [ ] G3 Top-floor windows: can shoot through, cannot walk through.
- [ ] G4 Door destroyed → announcement; walk in, loot Armada → announcement.

## H. Balance systems

- [ ] H1 Night slow shrink: NightMovement Slow, NightShrinkScale 0.5 → radius grows ~half speed at night.
- [ ] H2 Flying vehicles killed before Day 2; cars/boats/horses unaffected.
- [ ] H3 Dangerous animals (bear/wolf/boar/tiger/snake/croc/shark) die when spawned inside the circle.
- [ ] H4 Loot quality radius rule / DynamicLootCount settings respected.

## I. Endgame, respawns, TC designation

- [ ] I1 `/lastcircle tc` sets the main TC (looking at an authorised TC); `/lastcircle` shows `Main TC: id. Voluntary changes: n/3`.
- [ ] I2 Before the final phase: up to 3 voluntary main-TC changes; replacing a destroyed TC does not consume one.
- [ ] I3 Final phase: main-TC changes locked.
- [ ] I4 Final phase + team without main TC / destroyed main TC → respawns disabled; death message; elimination announcement.
- [ ] I5 Winner declared when one team remains in the final circle.
- [ ] I6 `lastcircle.reset confirm` → Day 1 clock reset, buildings and main TCs kept.

## J. Operations

- [ ] J1 `c.reload LastCircle` / `c.reload LastCircleArena` clean.
- [ ] J2 `lastcircle.test skip` walks D1 day → night → D2 … → final; announcements fire at each boundary.
- [ ] J3 Non-admin commands rejected (`lastcircle.test` from client console → console-only message).
- [ ] J4 Server survives 15 min with the client connected: no errors, tick rate stable.
