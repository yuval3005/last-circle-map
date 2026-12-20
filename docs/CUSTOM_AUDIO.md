# Custom audio / voice lines — the bundle route (investigation)

**Question:** can the server deliver UT-style announcer voice lines ("Double kill!", "Triple kill!",
"M-m-m-m-monster kill!") to vanilla Rust clients?

**Answer: no supported path found.** Rust's server can only name a prefab that already exists in
the client's own game content. There is no "server sends a sound file / asset bundle to clients"
mechanism in the current Rust build.

## What the plugin does today

`SendPvpSound` / `PlaySoundTo` build an `Effect`, set `effect.pooledString` to a prefab path
(`assets/bundled/prefabs/fx/invite_notice.prefab`, `.../kill_notify.prefab`) and call
`EffectNetwork.Send(effect, player.Connection)`. Only the effect *name* travels over the network.

## Evidence (RustDedicated server files, 2026-12 build, Carbon 2.0.273.0)

- `Effect.pooledString` is looked up in the game's string pool:
  `StringPool.Get(effect.pooledString)`; unknown names log
  `String ID is 0 - unknown effect <name>` (Assembly-CSharp decompile, `Effect` class).
  A custom sound would need a new pooled string + prefab inside the client manifest.
- The client resolves effect prefabs through `FileSystem.Backend` only — files that shipped with
  the game (`Bundles/` + `AssetSceneManifest.json`) or Steam Workshop skin bundles.
- **Asset scenes:** custom-map prefab loading works by looking up prefab paths in the client's
  local `AssetSceneManifest.json` (`AssetBundleBackend.GetRequiredAssetScenesForPrefabs`), then
  loading those local `AssetScene-*` bundles (`World.Spawn` → `LoadAssetScenes`). No server URL,
  no map-provided bundle. Prefabs not in the manifest just log
  `Prefab '...' does not have an associated asset scene.`
- **Dynamic bundles:** `Rust.FileSystem.dll` has `SubscribeToDynamicBundle` /
  `LoadAssetFromDynamicBundle`, but they read `assetPath + bundleName` from local disk — used for
  game/workshop content, not downloaded from the server.
- **Rust.Workshop.dll:** asset bundles only for Steam Workshop skins, Facepunch-approved; not a
  server content channel.
- **Server convars/API:** no `server.*` convar or API for custom content bundles/sounds
  (string scan of Assembly-CSharp: no `servercontent`, `customasset`, `server.workshop*`).
- **Map format v10:** header (version + timestamp) + LZ4 stream of protobuf world records:
  world size, named layers (our map: `terrain`, `height`, `splat`, `biome`, `topology`, `alpha`,
  `water`), prefab records (`category`, prefab id from the game manifest, position, rotation,
  scale) and paths. No audio/bundle layer. `MapTools` + `MapInspect` print exactly these layers.
- **RustEdit:** its custom maps only place the game's own prefabs/asset scenes. Its optional server
  extension (`Oxide.Ext.RustEdit.dll`) restores RustEdit *data* (IO, loot profiles, NPCs) on the
  server; it does not send content to clients. Third-party "custom prefab" packs that claim they
  "travel inside the map file" are compositions of vanilla prefabs (no custom assets).
- **Built-in announcer voices:** none — prefab/effect lists contain no announcer, narrator,
  commentator or streak-voice lines.

## Result

The usable palette stays: built-in effect prefabs (`invite_notice.prefab`, `kill_notify.prefab`,
and other `assets/bundled/prefabs/fx/...` one-shots) + the CUI banner text from
`docs/ANNOUNCER.md`. Real spoken lines would require client-side content (modded client), which
vanilla/EAC clients do not accept. Revisit only if Facepunch ships a server-content bundle feature.
