# Plugin configs (deployable copies)

Copied from the live server `carbon/configs/` on 2026-12-20. To deploy a file:

```
cp configs/plugins/<Name>.json /home/snipe/rust_test/server/carbon/configs/<Name>.json
# then on the server console:  c.reload <Plugin>
```

| File | Plugin | What is customised here |
|---|---|---|
| `Vanish.json` | Vanish | noclip on vanish, metabolism off, antihack bypass, GUI; `Teleport a vanished player above the map on connect` = false |
| `AdminHammer.json` | Admin Hammer | hammer tool, ShowBoxContents / ShowCode / logs on |
| `AdminLogger.json` | Admin Logger | Discord messages off (no webhook), file log on |
| `AdminRadar.json` | Admin Radar | defaults |
| `BetterLoot.json` | Better Loot | default container tables (115/117 types); see docs/LOOT_TABLE.md §Layer E |
| `CopyPaste.json` | Copy Paste | defaults |
| `NTeleportation.json` | NTeleportation | defaults (admin-only grants, no player homes) |
| `PlayerAdministration.json` | Player Administration | permission system on, broadcasts on |
| `PlayerDatabase.json` | Player Database | SQLite (`playerdatabase.db`) |
| `StatisticsDB.json` | Statistics DB | all Collect flags on |

Not copied: `RemoverTool.json` (199 KB generated defaults — leave as-is on the server).

Permissions are stored on the server (`carbon/data/oxide.groups.data`), not in these files —
the admin group has the per-plugin permissions listed in `docs/PLUGIN_CONFIGURATION.md`, and
must never include `vanish.permanent`.
