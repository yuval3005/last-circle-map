# PvP feedback (LastCircle.cs)

What the player sees/feels at the PvP-zone boundary. The server-wide show layer
(banners, chat lines, stings for kills / phase changes / tower events) is separate and
documented in [ANNOUNCER.md](ANNOUNCER.md).

## Entering the zone

- If the player has a grace charge (`HasGraceAvailable`): 10 s countdown.
  - Toast each second: `PvP starts in Ns` (red toast).
  - Red screen vignette ramps continuously 0 -> full over the 10 s.
  - HUD line: amber `GRACE - PVP IN Ns`.
  - At 0: toast `PvP is now active!`, sound (`PvpSoundEffect`), vignette holds full for `PvpVignetteHoldSeconds` then fades out.
- Otherwise (no charge): instant PvP - toast `You entered the PvP zone - PvP is active!`, sound, red vignette fades in, holds, fades out.

## Leaving the zone

- Toast `You left the PvP zone - you are safe.` (blue), sound.
- Blue vignette (toast blue) fades in, holds `PvpVignetteHoldSeconds`, fades out.
- The outside timer starts (`OutsideSince = now`).

## Grace charge rules

- Consumed only when PvP actually activates at the end of the countdown.
- Leaving mid-grace does NOT consume it - re-entering restarts the countdown.
- Re-arms after `PvpGraceRearmSeconds` (300 s) continuously outside the zone.

## Damage rule

`IsPvpActive(player)` = inside the circle && state.Active. Damage is blocked unless both victim and attacker are PvP-active (so grace players can neither deal nor take damage).

## Config keys

| Key | Default | Meaning |
| --- | --- | --- |
| `PvpGraceSeconds` | 10 | countdown length |
| `PvpGraceRearmSeconds` | 300 | continuous outside time to re-arm grace |
| `PvpVignetteEnabled` | true | master switch for both vignettes |
| `PvpVignetteUrl` | pinned raw URL | red mask (commit-SHA-pinned!) |
| `PvpSafeVignetteUrl` | pinned raw URL | blue mask |
| `PvpVignetteOpacity` | 1.0 | overall alpha |
| `PvpSafeVignetteStrength` | 1.0 | extra multiplier for blue mask |
| `PvpVignetteNightScale` | 0.4 | multiplier during night phase |
| `PvpVignetteHoldSeconds` | 2 | hold time after show/full |
| `PvpVignetteFadeSeconds` | 1.2 | fade in/out duration |
| `PvpSoundEnabled` / `PvpSoundEffect` | true / invite_notice.prefab | per-player cue via EffectNetwork.Send(..., player.Connection) |
| `PvpToastEnabled` | true | `gametip.showtoast` countdown/notifications |

## CUI implementation notes (learned the hard way)

- Vignettes are ONE full-screen `CuiRawImageComponent` element per colour on the `Overlay` layer, created once at player connect with alpha 0 (`PreloadVignette`); all later changes are `"update": true` elements carrying only `Color` (no url) - Rust re-downloads the image on every element creation that includes `url`, which caused black flashes.
- All overlay/HUD graphics use `BlocksRaycast = false`: a fullscreen raycast-target blocks Rust's map drag/UI clicks.
- Alpha is animated on a 30 Hz timer (`timer.Every(0.033f, TickVignetteFade)`) with `Mathf.MoveTowards`; targets during grace come continuously from `GraceUntil` (a 0.25 s target tick produced visible stair-steps).
- Vignette masks (`ui/pvp-vignette.png`, `ui/safe-vignette.png`): 512x512 RGBA, colour constant, alpha = distance-to-edge profile (121 at the edge -> 0 at ~35 px). URLs are pinned to a commit SHA because `raw.githubusercontent.com/<repo>/<branch>/...` is CDN-cached and serves stale bytes; after changing a mask, bump the SHA in both the C# default and `config/LastCircle.json` and verify `curl | md5sum`.
