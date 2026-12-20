# Last Circle

A Rust/Carbon survival battle-royale prototype: start together near a dangerous central town, loot or escape, build outside the PvP circle, and survive as it expands over four match days. In the final phase, destroying a team's designated main Tool Cupboard (TC) removes its respawns; the last surviving player/team wins.

This repository contains the complete project-owned source, launchers, clean configuration, generated maps, and procedural source maps. **Warzone V4 is the current map.** Rust Dedicated Server, SteamCMD, and Carbon binaries are installed from their official sources, not redistributed here. Private saves, account IDs, admin lists, logs, and backups are intentionally excluded.

## Quick start: Windows

1. Install Git and **Python 3.10+** (enable its PATH option). Install the .NET 9 SDK only if you want to build the map tools or compile-check plugins.
2. Clone the complete repository; maps are ordinary Git files, not LFS pointers:

   ```powershell
   git clone https://github.com/yuval3005/last-circle-map.git
   Set-Location .\last-circle-map
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\setup.ps1
   ```

3. Setup downloads SteamCMD, anonymously installs Rust Dedicated Server (Steam app **258550**) into `RoundPreviewServer`, installs the official Carbon **Windows production release**, and copies the clean mode config and map metadata. Allow several GB of disk space and time for the server download. It does **not** launch a server or change your firewall/router.
4. Run `RoundPreviewServer\start-round-warzone-v4-online.bat`. Paste this exact map URL when prompted:

   ```text
   https://github.com/yuval3005/last-circle-map/releases/download/preview-2/lastcircle-warzone-v4.map?download=1
   ```

5. Enter your own and each invited player's 17-digit SteamID64, comma-separated. Obtain IDs privately from their owners; never commit the list. EAC and Steam authentication remain enabled.
6. Wait for server startup. Confirm `LastCircle`, `LastCircleArena v0.7.0`, and `LastCircleAccess` load successfully; confirm the online allowlist's entry count and the arena's 48-position loot check. Inspect the fresh Carbon log for placement/load errors.
7. Connect locally using Rust's F1 console: `client.connect 127.0.0.1:28035`.
8. For a fresh round, enter `lastcircle.reset confirm` in the **server console**. Stop cleanly with `server.save`, then `quit`.

The initial 6,000m-map load can take several minutes. Do not start a duplicate instance. Setup refuses an existing Rust installation or occupied game port rather than overwriting a running server. `setup.ps1 -ValidateOnly` checks the packaged files, matching plugins, V4 map checksum, metadata, and Python without installing anything.

If setup fails after partially installing Rust, inspect its error before retrying. For manual installation or updates, use SteamCMD with `+force_install_dir "<absolute path to RoundPreviewServer>" +login anonymous +app_update 258550 validate +quit`, then extract the official [Carbon Windows production archive](https://github.com/CarbonCommunity/Carbon/releases/tag/production_build) into that same server directory while it is stopped. Restore the three project plugins and copy `config\LastCircle.json` only for a **fresh** configuration; do not overwrite customized settings or match data.

## Networking and access

| Setting | Value |
| --- | --- |
| Game port | UDP 28035 |
| Query port | UDP 28036 |
| Identity | `last_circle_round_preview` |
| Player slots | 75 |
| RCON | Not configured by these launchers |
| Opening PvP radius | 200m |

Keep the router's game-port forward closed until access is tested with both an included and an excluded account. Then allow/forward the required UDP ports to the server PC; friends connect with `client.connect YOUR_PUBLIC_IP:28035`. The server and clients must reach the public HTTPS map URL. Port forwarding may not work behind carrier-grade NAT.

**The allowlist is not fail-closed:** if `LastCircleAccess` unloads or fails, it cannot reject connections. Close public access immediately if that happens. Never use the local preview or EAC-disabled compatibility launcher as a public server. A private VPN is safer. A server password is not implemented protection here.

## Gamemode rules and controls

- Four timed match days; defaults are **60 minutes of growth + 30 minutes of nighttime hold** per day, independent of Rust's in-game clock.
- The outer respawn band tracks the expanding PvP circle when suitable dry terrain exists.
- Building/damage outside the circle is protected by the mode; inside it, normal PvP/raiding applies.
- Day-end radii are 25%, 50%, 75%, and 100% of the mode's map-covering radius.
- A ring of fire on the ground marks the live PvP boundary and expands with it (toggle/tune with the `FireRing*` settings in the plugin config; `FireRingEffect` selects the fire effect prefab, `FireRingScale` sizes each flame so the ring is continuous).
- While inside the PvP zone the player gets a red screen vignette (`PvpVignetteEnabled`, image at `PvpVignetteUrl`) and crossing the boundary pops a toast (`PvpToastEnabled`). An optional translucent red zone sphere is available via `ZoneSphereEnabled`.
- Entering the PvP zone starts a 10-second grace countdown (`PvpGraceSeconds`): toast each second, the red vignette ramps, and damage is blocked until it ends; leaving early cancels it. The grace charge re-arms after 5 minutes fully outside (`PvpGraceRearmSeconds`). Leaving the zone shows a blue vignette and a "you are safe" toast.
- Announcer layer (`AnnouncementsEnabled`): server-wide banner + chat line + sound sting on phase changes, first entry, first blood, streaks, most wanted, shrink warning, supply drops, team eliminations, tower door breaches, Armada claim and winner. UT-style multi-kill titles (MULTI/MEGA/ULTRA/MONSTER/LUDICROUS KILL, HOLY SHIT) fire server-wide at 4+ rapid kills; DOUBLE/TRIPLE KILL are shown only to the killer. See [docs/ANNOUNCER.md](docs/ANNOUNCER.md).
- Inside the circle: TC-based base protection, safe-zone TC decay, 50 m no-build buffer, per-day dynamic elite loot, dangerous animals removed, flying vehicles locked until Day 2. Details and shipped status: [docs/BALANCE.md](docs/BALANCE.md).
- Designate a main TC by looking at an authorized cupboard and using `/lastcircle tc`.
- Before the final phase, teams have up to three voluntary main-TC changes; replacing a destroyed TC does not consume one.
- Final-phase main-TC changes are locked. Teams without a main TC, or whose main TC is destroyed, lose respawns; their remaining living members can still fight.
- `/lastcircle` shows status; `/lastcircle hud` toggles the HUD. An optional client bind is `bind f7 "chat.say /lastcircle hud"`, followed by `writecfg`.

Server-console commands:

| Command | Purpose |
| --- | --- |
| `lastcircle.status` | Current day, phase, radius, next phase, and clock start |
| `lastcircle.reset confirm` | Persist fresh Day 1; preserve buildings and assigned main TCs |
| `server.save` | Save the world |
| `quit` | Graceful shutdown |
| `c.plugins` | List Carbon plugins |
| `c.reload LastCircleArena` | Recreate managed arena entities; avoid standing on them |
| `ownerid <STEAMID64> "Admin Name"` then `server.writecfg` | Grant persistent owner/admin permission; reconnect afterward |

The clock persists in `carbon\data\LastCircle.json` and advances while offline. Restarting does **not** reset it. A live reset clears elimination, winner state, opening-spawn tracking, and voluntary TC-change counts without immediately teleporting or reviving players. Main-TC assignments are currently **in memory only**: restarting/reloading the mode loses them. HUD preferences are separate persisted data. Back up saves, configs, and data while stopped before changing maps; old bases do not transfer to a new map.

## Maps and loot

| Map | Repository file | Purpose |
| --- | --- | --- |
| **Warzone V4** | [RoundMap/WarzoneV4/lastcircle-warzone-v4.map](RoundMap/WarzoneV4/lastcircle-warzone-v4.map) | Current: native 6,000m world, designed terraced plateau + 24-building town, 3120m play radius (see [docs/MAP_V4.md](docs/MAP_V4.md)) |
| Warzone V3 | [RoundMap/WarzoneV3/lastcircle-warzone-v3.map](RoundMap/WarzoneV3/lastcircle-warzone-v3.map) | Previous native 6,000m world, compact 500m central town |
| Warzone V2 | [RoundMap/WarzoneV2/lastcircle-warzone-v2.map](RoundMap/WarzoneV2/lastcircle-warzone-v2.map) | Previous stretched-terrain experiment |
| Native Town V1 | [RoundMap/lastcircle-town-v1.map](RoundMap/lastcircle-town-v1.map) | Earlier 800m center |
| Original preview | [RoundMap/lastcircle-preview.map](RoundMap/lastcircle-preview.map) | Runtime-built ruins |
| Native 6,000m source | [RoundMap/NativeSource6000/](RoundMap/NativeSource6000/) | Unmodified procedural source for V3/V4, seed 884422 |
| Native 4,250m source | [RoundMap/NativeSource4250/](RoundMap/NativeSource4250/) | Source for earlier generators |

The four playable maps are also available as separate [GitHub release assets](https://github.com/yuval3005/last-circle-map/releases/tag/preview-1). Use an HTTPS **release download URL**, not a GitHub file-view URL, for multiplayer. Keep each map's matching metadata and arena version together.

V3 preserves the approved 12-building layout, 300 cover/wreckage pieces, and 450 bushes. It fixes the central gas station's height, retains all five native river paths and original-sized exterior underground openings, and relocates loot off escape roads into/around buildings. It does not stretch the original terrain or native building meshes.

There are 48 managed loot sites: eight elite, eight equipment/ammunition, eight medical, eight food, and sixteen basic. Twenty-one sites use authored gas-station/supermarket/warehouse locations; the remainder surround apartments and portacabins. Ten sites are raised. Destroyed crates are replaced on five-minute checks; existing crates are not refilled in place.

V4 changes the centre: terraced 95 m plateau (shelves at 89 m and 78 m) with six gate ramps, a clear 42 m plaza around the tower, a ring street + six radial streets, six anchor buildings in six sectors plus 18 portacabin blocks (24 buildings), 48 loot sites (6 plaza crates, sorted by radius), 300 designed cover props and 450 bushes; 45 filler monuments removed from the inner 3120 m; play radius 3120 m with day ends at 1000 / 1700 / 2300 / 3120 m. Details: [docs/MAP_V4.md](docs/MAP_V4.md).

V4 SHA-256:

```text
39D8241A47149583343D9DE777B467A1C755007474086446F7638A3ED08F422F
```

V3 SHA-256:

```text
3E4E0D89FEE1F938E01947EC40DB4BE8F41A15D8DAD0E44DC5BF25F350710753
```

## Project layout and development

- [LastCircleDev/LastCircle.cs](LastCircleDev/LastCircle.cs): latest mode source, including live timer controls.
- [RoundMap/](RoundMap/): generator, layouts, path clipper, arena source, metadata, and maps.
- [MapTools/](MapTools/): read-only version-10 map inspector.
- [RoundPreviewServer/](RoundPreviewServer/): runnable launchers and matching deployed plugin sources.
- [config/LastCircle.json](config/LastCircle.json): clean V3 defaults, not private live data.
- [docs/](docs/): [BALANCE.md](docs/BALANCE.md) (safe-zone/PvP balance, shipped status), [ANNOUNCER.md](docs/ANNOUNCER.md) (show layer events, multi-kill ladder, limitations), [PVP_FEEDBACK.md](docs/PVP_FEEDBACK.md) (grace, toasts, vignettes), [CUSTOM_AUDIO.md](docs/CUSTOM_AUDIO.md) (voice-line bundle investigation), [MAP_REVIEW.md](docs/MAP_REVIEW.md) (V3 map audit vs the game design + V4 proposal) with [map-inventory-v3.csv](docs/map-inventory-v3.csv) and `docs/img/map-v3-*.png`, [MAP_V4.md](docs/MAP_V4.md) (V4 changes, config, verification).
- [setup.ps1](setup.ps1): fresh Windows installation from official distributions.

No NuGet packages are needed by the map tools; they reference the installed Rust `LZ4.dll`. With .NET 9 and the server installed:

```powershell
dotnet build .\RoundMap\RoundMap.csproj
dotnet build .\MapTools\MapInspect.csproj
dotnet run --project .\MapTools\MapInspect.csproj -- .\RoundMap\WarzoneV3\lastcircle-warzone-v3.map
New-Item -ItemType Directory -Path .\RoundMap\WarzoneV3New
dotnet run --project .\RoundMap\RoundMap.csproj -- .\RoundMap\NativeSource6000\proceduralmap.6000.884422.291.map .\RoundMap\WarzoneV3New\lastcircle-warzone-v3.map --warzone-v3
dotnet run --project .\RoundMap\RoundMap.csproj -- .\RoundMap\NativeSource6000\proceduralmap.6000.884422.291.map .\RoundMap\WarzoneV4New\lastcircle-warzone-v4.map --warzone-v4
```

Use a fresh output folder and the required map filename; the generator refuses overwrites. V3/V4 require the native 6,000m source. Earlier modes use the included 4,250m source and `--town` or `--warzone`. Upload regenerated maps under a new release/version and update matching metadata before deployment; do not replace the published map under a running server.

Carbon compiles plugins at server startup. Optional compile-check projects use Carbon's generated `RoundPreviewServer\Carbon.targets` after Carbon has initialized; `CarbonTargetsPath` can point to an existing SDK targets file. The map-tool `LZ4AssemblyPath` property can similarly point to another installed Rust assembly.

Run the portable launcher regression tests without downloading server binaries:

```powershell
python -m unittest discover -s tests -v
```

The V3/V4 launchers refuse preparation while UDP 28035 is occupied, preserves existing four-day/night settings, and changes only the opening-radius fraction. The legacy launchers remain for compatibility; `start-round-town-preview.bat` and `start-round-preview.bat` are local-only. The Tailscale/no-EAC launcher is an experimental private compatibility test, not a production recommendation.

## Validation and limitations

V3 was loaded by the actual Rust/Carbon engine: 48 crates, 10 raised sites, zero building-collider overlaps, and a gas-station root 3m below terrain. Generator, arena, launcher, and timer regression checks passed. The deployed preview's download/cache checksums, fresh save, 75-slot query response, and Day 1 reset were verified. V4 loaded in the same engine: 24 building sites, 48 crates, 45-piece centre tower, no exceptions; `lastcircle.reset confirm` returned Day 1 at 201 m radius.

This is a prototype, not a production-ready 75-player server. Client-rendered river water, monument/interior access, HUD scale, multiplayer elimination/respawns, loot balance, client FPS, and server tick rate still need in-game/load testing. A new Rust or Carbon update may require source changes or map regeneration. No private server state is published.

The packaged sources were built against the installed Rust/Carbon assemblies. Setup's input validation, official Carbon archive structure, and occupied-port protection were checked; a second full SteamCMD installation was not performed during publishing.