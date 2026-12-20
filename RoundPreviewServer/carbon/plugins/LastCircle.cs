using System;
using System.Collections.Generic;
using System.Text;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("LastCircle", "Copilot", "0.1.0")]
    [Description("Prototype for a day-by-day expanding PvP zone with a moving protected spawn band.")]
    public class LastCircle : RustPlugin
    {
        private PluginConfig _config;
        private Timer _phaseTimer;
        private DateTime _matchStartedUtc;
        private float _mapRadius;
        private int _announcedDay = -1;
        private bool _announcedNight;
        private readonly Dictionary<ulong, DateTime> _spawnProtection = new Dictionary<ulong, DateTime>();
        private readonly Dictionary<string, TeamState> _teams = new Dictionary<string, TeamState>();
        private readonly Dictionary<ulong, string> _playerTeams = new Dictionary<ulong, string>();
        private readonly Dictionary<string, bool> _alive = new Dictionary<string, bool>();
        private bool _winnerDeclared;
        private bool _firstBloodAnnounced;
        private readonly Dictionary<ulong, int> _killStreaks = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, int> _multiKills = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, DateTime> _lastKillAt = new Dictionary<ulong, DateTime>();
        private readonly Dictionary<ulong, bool> _tcInsideState = new Dictionary<ulong, bool>();
        private int _tcSwallowedCount;
        private MatchData _matchData;
        private HudPreferences _hudPreferences;
        private MapMarkerGenericRadius _zoneMarker;
        private Timer _fireRingTimer;
        private Timer _zoneStateTimer;
        private Timer _hudTimer;
        private Timer _vignetteTimer;
        private Timer _decayTimer;
        private Timer _airdropTimer;
        private Timer _animalTimer;
        private int _decayTicks;
        private int _lootDay;
        private bool _shrinkWarned;
        private bool _firstEnterAnnounced;
        private readonly HashSet<string> _eliminatedTeams = new HashSet<string>();
        private readonly List<BaseEntity> _dynamicCrates = new List<BaseEntity>();
        private SphereEntity _zoneSphere;
        private readonly Dictionary<ulong, PvpState> _pvpState = new Dictionary<ulong, PvpState>();
        private readonly Dictionary<ulong, int> _bannerSeq = new Dictionary<ulong, int>();
        private const string HudName = "LastCircle.Hud";
        private const string HudDataName = "LastCircleHudPreferences";
        private const string VignetteName = "LastCircle.Vignette";
        private const string SafeVignetteName = "LastCircle.SafeVignette";
        private const string BannerName = "LastCircle.Banner";
        // MapMarkerGenericRadius.radius is world-size relative, not metres: the client scales
        // it with the world. A 150 m grid square is ~0.34 marker units on a 6000 m world,
        // i.e. one unit is about 0.036742 * World.Size metres.
        private const float MarkerUnitMetresPerWorldMetre = 0.036742f;

        private class TeamState
        {
            public uint MainTcId;
            public int VoluntaryChanges;
            public bool RespawnsDisabled;
        }

        private class PluginConfig
        {
            public float DayDurationMinutes = 60f;
            public float NightDurationMinutes = 30f;
            public string NightMovement = "Hold";
            public float NightShrinkScale = 0.5f;
            public int VehicleSpawnUnlockDay = 2;
            public float SafeZoneDecayPercentPerMinute = 1.5f;
            public float SafeZoneDecayIntervalSeconds = 60f;
            public float BuildBufferMetres = 50f;
            public float AirdropIntervalMinutes = 10f;
            public int DynamicLootCount = 6;
            public bool AnnouncementsEnabled = true;
            public float BannerSeconds = 3.2f;
            public bool DebugLogEnabled = true;
            public float InitialRadiusFraction = 0.08f;
            public float MapRadiusFraction = 0.72f;
            public float[] DayEndRadiusFractions = { 0.25f, 0.50f, 0.75f, 1.0f };
            public float SpawnBandGapFraction = 0.015f;
            public float SpawnBandWidthFraction = 0.06f;
            public float SpawnProtectionSeconds = 20f;
            public float PhaseUpdateSeconds = 10f;
            public bool FireRingEnabled = true;
            public float FireRingSpacingMetres = 12f;
            public int FireRingMaxPoints = 400;
            public float FireRingIntervalSeconds = 5f;
            public string FireRingEffect = "assets/bundled/prefabs/fx/fire/fire_v2.prefab";
            public float FireRingScale = 8f;
            public bool PvpToastEnabled = true;
            public bool PvpSoundEnabled = true;
            public string PvpSoundEffect = "assets/bundled/prefabs/fx/invite_notice.prefab";
            public float PvpGraceSeconds = 10f;
            public float PvpGraceRearmSeconds = 300f;
            public bool PvpVignetteEnabled = true;
            public float PvpVignetteOpacity = 1f;
            public float PvpVignetteHoldSeconds = 2f;
            public float PvpVignetteFadeSeconds = 0.75f;
            public float PvpSafeVignetteStrength = 1f;
            public float PvpVignetteNightScale = 0.4f;
            public string PvpVignetteUrl = "https://raw.githubusercontent.com/yuval3005/last-circle-map/807229fd421aa3c04cc43a756f1c6a2dbf29f7d0/ui/pvp-vignette.png";
            public string PvpSafeVignetteUrl = "https://raw.githubusercontent.com/yuval3005/last-circle-map/807229fd421aa3c04cc43a756f1c6a2dbf29f7d0/ui/safe-vignette.png";
            public bool ZoneSphereEnabled = false;
            public string ZoneSpherePrefab = "assets/bundled/prefabs/modding/events/twitch/br_sphere_red.prefab";
        }

        private class PvpState
        {
            public bool Inside;
            public bool Active;
            public DateTime GraceUntil;
            public DateTime OutsideSince;
            public DateTime VignetteOffAt;
            public DateTime SafeVignetteOffAt;
            public int LastCountdownSec = -1;
            public bool HasGraceAvailable;
            public float RedAlpha;
            public float RedTarget;
            public float TealAlpha;
            public float TealTarget;
        }

        private class MatchData
        {
            public string StartedUtc;
            public HashSet<ulong> OpeningPlayers = new HashSet<ulong>();
        }

        private class HudPreferences
        {
            public HashSet<ulong> HiddenPlayers = new HashSet<ulong>();
        }

        protected override void LoadDefaultConfig()
        {
            _config = new PluginConfig();
            SaveConfig();
        }

        private void Init()
        {
            _config = Config.ReadObject<PluginConfig>();
            ValidateConfig();
        }

        private void OnServerInitialized()
        {
            _mapRadius = TerrainMeta.Size.x * _config.MapRadiusFraction;
            _hudPreferences = Interface.Oxide.DataFileSystem.ReadObject<HudPreferences>(HudDataName);
            if (_hudPreferences == null || _hudPreferences.HiddenPlayers == null)
                throw new InvalidOperationException("Last Circle HUD preferences are invalid; check the HUD preferences data file.");
            var data = Interface.Oxide.DataFileSystem.ReadObject<MatchData>(Name);
            _matchData = data ?? new MatchData();
            if (_matchData.OpeningPlayers == null)
                _matchData.OpeningPlayers = new HashSet<ulong>();
            if (data != null && !string.IsNullOrEmpty(data.StartedUtc))
            {
                DateTime parsed;
                if (!DateTime.TryParse(data.StartedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out parsed))
                    throw new InvalidOperationException("The saved match start time is invalid; remove the LastCircle data file to begin a new match.");
                _matchStartedUtc = parsed.ToUniversalTime();
            }
            else
            {
                _matchStartedUtc = DateTime.UtcNow;
                SaveMatchData();
            }

            _phaseTimer = timer.Every(_config.PhaseUpdateSeconds, UpdatePhase);
            if (_config.FireRingEnabled)
            {
                _fireRingTimer = timer.Every(Mathf.Max(1f, _config.FireRingIntervalSeconds), UpdateFireRing);
                Puts($"PvP fire ring enabled: {_config.FireRingSpacingMetres:0} m spacing, up to {_config.FireRingMaxPoints} points every {_config.FireRingIntervalSeconds:0.#} s, scale {_config.FireRingScale:0.#}.");
            }
            _zoneStateTimer = timer.Every(0.25f, UpdatePvpState);
            _hudTimer = timer.Every(1f, RefreshHud);
            _vignetteTimer = timer.Every(0.033f, TickVignetteFade);
            _decayTimer = timer.Every(Mathf.Max(10f, _config.SafeZoneDecayIntervalSeconds), ApplySafeZoneDecay);
            if (_config.AirdropIntervalMinutes > 0f)
                _airdropTimer = timer.Every(_config.AirdropIntervalMinutes * 60f, SpawnZoneAirdrop);
            _animalTimer = timer.Every(30f, EnsureSafeZoneAnimals);
            if (_config.ZoneSphereEnabled)
                Puts("PvP zone sphere enabled.");
            UpdatePhase();
            RefreshTeams();
            foreach (var player in BasePlayer.activePlayerList)
                OnPlayerConnected(player);
        }

        private void Unload()
        {
            if (_phaseTimer != null)
                _phaseTimer.Destroy();
            if (_fireRingTimer != null)
                _fireRingTimer.Destroy();
            if (_zoneStateTimer != null)
                _zoneStateTimer.Destroy();
            if (_hudTimer != null)
                _hudTimer.Destroy();
            if (_vignetteTimer != null)
                _vignetteTimer.Destroy();
            if (_decayTimer != null)
                _decayTimer.Destroy();
            if (_airdropTimer != null)
                _airdropTimer.Destroy();
            if (_animalTimer != null)
                _animalTimer.Destroy();
            if (_zoneSphere != null && !_zoneSphere.IsDestroyed)
                _zoneSphere.Kill();
            if (_zoneMarker != null && !_zoneMarker.IsDestroyed)
                _zoneMarker.Kill();
            _pvpState.Clear();
            foreach (var crate in _dynamicCrates)
                if (crate != null && !crate.IsDestroyed)
                    crate.Kill();
            _dynamicCrates.Clear();
            foreach (var player in BasePlayer.activePlayerList)
            {
                CuiHelper.DestroyUi(player, HudName);
                CuiHelper.DestroyUi(player, VignetteName);
                CuiHelper.DestroyUi(player, SafeVignetteName);
                CuiHelper.DestroyUi(player, BannerName);
            }
        }

        private void ValidateConfig()
        {
            if (_config.DayDurationMinutes <= 0f || _config.NightDurationMinutes < 0f)
                throw new InvalidOperationException("Day duration must be positive and night duration cannot be negative.");
            if (_config.MapRadiusFraction <= 0.1f || _config.MapRadiusFraction > 1f)
                throw new InvalidOperationException("MapRadiusFraction must be in (0.1, 1].");
            if (_config.DayEndRadiusFractions == null || _config.DayEndRadiusFractions.Length != 4)
                throw new InvalidOperationException("DayEndRadiusFractions must contain exactly four values.");
            if (_config.InitialRadiusFraction <= 0f || _config.InitialRadiusFraction >= 1f)
                throw new InvalidOperationException("InitialRadiusFraction must be greater than 0 and less than 1.");
            var previous = _config.InitialRadiusFraction;
            foreach (var fraction in _config.DayEndRadiusFractions)
            {
                if (fraction <= previous || fraction > 1f)
                    throw new InvalidOperationException("DayEndRadiusFractions must increase and end at no more than 1.0.");
                previous = fraction;
            }
            if (Math.Abs(_config.DayEndRadiusFractions[3] - 1f) > 0.0001f)
                throw new InvalidOperationException("The fourth day radius must be 1.0 so the zone eventually covers the whole map.");
            if (!string.Equals(_config.NightMovement, "Hold", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(_config.NightMovement, "Continue", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(_config.NightMovement, "Slow", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("NightMovement must be Hold, Continue or Slow.");
            if (_config.NightShrinkScale <= 0f || _config.NightShrinkScale > 1f)
                throw new InvalidOperationException("NightShrinkScale must be in (0, 1].");
            if (_config.VehicleSpawnUnlockDay < 0 || _config.VehicleSpawnUnlockDay > 5)
                throw new InvalidOperationException("VehicleSpawnUnlockDay must be between 0 and 5 (0 = always allowed).");
            if (_config.SafeZoneDecayPercentPerMinute < 0f || _config.SafeZoneDecayIntervalSeconds < 10f)
                throw new InvalidOperationException("Safe zone decay settings are invalid.");
            if (_config.BuildBufferMetres < 0f || _config.AirdropIntervalMinutes < 0f)
                throw new InvalidOperationException("BuildBufferMetres and AirdropIntervalMinutes cannot be negative.");
            if (_config.SpawnBandGapFraction < 0f || _config.SpawnBandWidthFraction <= 0f)
                throw new InvalidOperationException("Spawn band gap cannot be negative and its width must be positive.");
            if (_config.SpawnProtectionSeconds < 0f || _config.PhaseUpdateSeconds <= 0f)
                throw new InvalidOperationException("Spawn protection cannot be negative and phase update interval must be positive.");
            if (_config.FireRingEnabled &&
                (_config.FireRingSpacingMetres <= 0f || _config.FireRingMaxPoints < 8 || _config.FireRingIntervalSeconds <= 0f ||
                 string.IsNullOrWhiteSpace(_config.FireRingEffect) || _config.FireRingScale <= 0f))
                throw new InvalidOperationException("Fire ring spacing, interval and scale must be positive, its maximum point count must be at least 8 and it needs an effect prefab path.");
            if (_config.PvpVignetteOpacity < 0f || _config.PvpVignetteOpacity > 1f)
                throw new InvalidOperationException("PvpVignetteOpacity must be between 0 and 1.");
            if (_config.PvpVignetteHoldSeconds < 0f)
                throw new InvalidOperationException("PvpVignetteHoldSeconds cannot be negative.");
            if (_config.PvpVignetteFadeSeconds <= 0f)
                throw new InvalidOperationException("PvpVignetteFadeSeconds must be positive.");
            if (_config.PvpSafeVignetteStrength < 0f || _config.PvpSafeVignetteStrength > 1f)
                throw new InvalidOperationException("PvpSafeVignetteStrength must be between 0 and 1.");
            if (_config.PvpVignetteNightScale < 0f || _config.PvpVignetteNightScale > 1f)
                throw new InvalidOperationException("PvpVignetteNightScale must be between 0 and 1.");
            if (_config.PvpVignetteEnabled && string.IsNullOrWhiteSpace(_config.PvpVignetteUrl))
                throw new InvalidOperationException("PvpVignetteEnabled requires a PvpVignetteUrl image.");
            if (_config.PvpGraceSeconds < 0f)
                throw new InvalidOperationException("PvpGraceSeconds cannot be negative.");
            if (_config.PvpGraceRearmSeconds < 0f)
                throw new InvalidOperationException("PvpGraceRearmSeconds cannot be negative.");
            if (_config.ZoneSphereEnabled && string.IsNullOrWhiteSpace(_config.ZoneSpherePrefab))
                throw new InvalidOperationException("ZoneSphereEnabled requires a ZoneSpherePrefab prefab path.");
        }

        private void SaveMatchData()
        {
            _matchData.StartedUtc = _matchStartedUtc.ToString("o");
            Interface.Oxide.DataFileSystem.WriteObject(Name, _matchData);
        }

        private bool CanUseServerConsole(ConsoleSystem.Arg arg)
        {
            if (arg.Connection != null)
            {
                arg.ReplyWith("Use the Rust server console for Last Circle admin commands.");
                return false;
            }
            if (_matchData == null || _phaseTimer == null)
            {
                arg.ReplyWith("Last Circle is not initialized yet.");
                return false;
            }
            return true;
        }

        private void Dbg(string message)
        {
            if (_config != null && _config.DebugLogEnabled)
                Puts("[debug] " + message);
        }

        private string DescribePhase(Phase phase) =>
            $"Day {phase.Day} {(phase.IsNight ? "night" : "day")}, {phase.Movement}, radius {phase.Radius:0}m, next phase in {phase.SecondsToChange:0}s";

        private string BuildDebugDump()
        {
            var now = DateTime.UtcNow;
            var phase = GetPhase();
            var sb = new StringBuilder();
            sb.AppendLine("=== LastCircle debug dump " + now.ToString("o") + " ===");
            sb.AppendLine($"phase: {DescribePhase(phase)} mapRadius={_mapRadius:0} started={_matchStartedUtc:o}");
            sb.AppendLine($"config: mapFrac={_config.MapRadiusFraction} initFrac={_config.InitialRadiusFraction:0.######} " +
                          $"dayFrac=[{string.Join(",", Array.ConvertAll(_config.DayEndRadiusFractions, f => f.ToString("0.#####")))}] " +
                          $"spawnGap={_config.SpawnBandGapFraction:0.######} spawnW={_config.SpawnBandWidthFraction:0.000###} " +
                          $"grace={_config.PvpGraceSeconds} rearm={_config.PvpGraceRearmSeconds} nightMove={_config.NightMovement} nightScale={_config.NightShrinkScale} " +
                          $"announcer={_config.AnnouncementsEnabled} sound={_config.PvpSoundEnabled} toast={_config.PvpToastEnabled} vignette={_config.PvpVignetteEnabled} " +
                          $"decay={_config.SafeZoneDecayPercentPerMinute}%/min/{_config.SafeZoneDecayIntervalSeconds}s buffer={_config.BuildBufferMetres}m " +
                          $"airdropEvery={_config.AirdropIntervalMinutes}min dynamicLoot={_config.DynamicLootCount} vehicleUnlockDay={_config.VehicleSpawnUnlockDay} fireRing={_config.FireRingEnabled}");
            sb.AppendLine($"flags: winner={_winnerDeclared} firstBlood={_firstBloodAnnounced} firstEnter={_firstEnterAnnounced} shrinkWarned={_shrinkWarned} " +
                          $"lootDay={_lootDay} dynamicCrates={_dynamicCrates.Count} decayTicks={_decayTicks} tcSwallowed={_tcSwallowedCount} " +
                          $"tcInsideStates={_tcInsideState.Count} teams={_teams.Count} eliminated={_eliminatedTeams.Count} " +
                          $"marker={(_zoneMarker != null && !_zoneMarker.IsDestroyed)} zoneSphere={_zoneSphere != null}");
            foreach (var p in BasePlayer.activePlayerList)
            {
                if (p == null || p.IsNpc)
                    continue;
                PvpState st = null;
                _pvpState.TryGetValue(p.userID, out st);
                DateTime sp;
                var prot = _spawnProtection.TryGetValue(p.userID, out sp) ? Math.Max(0d, (sp - now).TotalSeconds) : 0d;
                string teamKey;
                _playerTeams.TryGetValue(p.userID, out teamKey);
                int streak, multi;
                _killStreaks.TryGetValue(p.userID, out streak);
                _multiKills.TryGetValue(p.userID, out multi);
                var pos = p.transform.position;
                var dist = Mathf.Sqrt(pos.x * pos.x + pos.z * pos.z);
                sb.AppendLine($"player {p.displayName} id={p.userID} pos=({pos.x:0},{pos.z:0}) dist={dist:0} hp={p.health:0} team={teamKey ?? "-"} " +
                              $"inside={(st != null && st.Inside)} active={(st != null && st.Active)} graceLeft={(st != null && st.GraceUntil > now ? (st.GraceUntil - now).TotalSeconds : 0d):0.0} " +
                              $"hasGrace={(st != null && st.HasGraceAvailable)} outsideFor={(st != null && st.OutsideSince != DateTime.MinValue ? (now - st.OutsideSince).TotalSeconds : 0d):0} " +
                              $"prot={prot:0} streak={streak} multi={multi} red={st?.RedAlpha ?? 0f:0.00} teal={st?.TealAlpha ?? 0f:0.00}");
            }
            foreach (var kv in _teams)
                sb.AppendLine($"team {kv.Key}: mainTc={kv.Value.MainTcId} voluntary={kv.Value.VoluntaryChanges} respawnsDisabled={kv.Value.RespawnsDisabled} eliminated={_eliminatedTeams.Contains(kv.Key)}");
            return sb.ToString();
        }

        private BasePlayer FindOnlinePlayer(string idOrName)
        {
            ulong id;
            if (ulong.TryParse(idOrName, out id))
                return BasePlayer.FindByID(id);
            return BasePlayer.Find(idOrName);
        }

        [ConsoleCommand("lastcircle.dump")]
        private void ConsoleDumpCommand(ConsoleSystem.Arg arg)
        {
            if (!CanUseServerConsole(arg))
                return;
            var text = BuildDebugDump();
            Puts(text);
            arg.ReplyWith("LastCircle state dumped to the server log (" + text.Length + " chars).");
        }

        [ConsoleCommand("lastcircle.test")]
        private void ConsoleTestCommand(ConsoleSystem.Arg arg)
        {
            if (!CanUseServerConsole(arg))
                return;
            var args = arg.Args;
            if (args == null || args.Length == 0)
            {
                arg.ReplyWith("Usage: lastcircle.test <skip | state | announce <text> | airdrop | tp <id|name> <x> <z> | kill <killerId> <victimId> | after <seconds> <subcommand>>");
                return;
            }
            var parts = new string[args.Length];
            for (var i = 0; i < args.Length; i++)
                parts[i] = args[i].ToString();
            var sub = parts[0].ToLowerInvariant();
            if (sub == "after")
            {
                if (parts.Length < 3) { arg.ReplyWith("Usage: lastcircle.test after <seconds> <subcommand ...>"); return; }
                float delay;
                if (!float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out delay) || delay < 0f)
                {
                    arg.ReplyWith("Invalid delay.");
                    return;
                }
                var rest = string.Join(" ", parts, 2, parts.Length - 2);
                timer.Once(delay, () => ConsoleSystem.Run(ConsoleSystem.Option.Server, "lastcircle.test " + rest));
                arg.ReplyWith($"Scheduled in {delay:0.#}s: lastcircle.test {rest}");
                return;
            }
            if (sub == "skip")
            {
                var phase = GetPhase();
                if (phase.SecondsToChange <= 0d || phase.Day >= 4 && phase.IsNight)
                {
                    arg.ReplyWith("Nothing to skip: " + DescribePhase(phase));
                    return;
                }
                _matchStartedUtc = _matchStartedUtc.AddSeconds(-(phase.SecondsToChange + 1d));
                SaveMatchData();
                UpdatePhase();
                arg.ReplyWith("Skipped to: " + DescribePhase(GetPhase()));
                return;
            }
            if (sub == "state")
            {
                Puts(BuildDebugDump());
                arg.ReplyWith("State dumped to the server log.");
                return;
            }
            if (sub == "announce")
            {
                if (parts.Length < 2) { arg.ReplyWith("Usage: lastcircle.test announce <text>"); return; }
                Announce(string.Join(" ", parts, 1, parts.Length - 1));
                arg.ReplyWith("Announced.");
                return;
            }
            if (sub == "airdrop")
            {
                SpawnZoneAirdrop();
                arg.ReplyWith("Airdrop triggered.");
                return;
            }
            if (sub == "tp")
            {
                if (parts.Length != 4) { arg.ReplyWith("Usage: lastcircle.test tp <id|name> <x> <z>"); return; }
                var player = FindOnlinePlayer(parts[1]);
                float x, z;
                if (player == null || !float.TryParse(parts[2], out x) || !float.TryParse(parts[3], out z))
                {
                    arg.ReplyWith("Player not found or coordinates invalid.");
                    return;
                }
                var pos = new Vector3(x, 0f, z);
                pos.y = TerrainMeta.HeightMap.GetHeight(pos) + 1.5f;
                player.Teleport(pos);
                arg.ReplyWith($"Teleported {player.displayName} to ({x:0},{z:0}).");
                return;
            }
            if (sub == "tp3")
            {
                if (parts.Length != 5) { arg.ReplyWith("Usage: lastcircle.test tp3 <id|name> <x> <y> <z>"); return; }
                var player3 = FindOnlinePlayer(parts[1]);
                float x3, y3, z3;
                if (player3 == null || !float.TryParse(parts[2], out x3) || !float.TryParse(parts[3], out y3) || !float.TryParse(parts[4], out z3))
                {
                    arg.ReplyWith("Player not found or coordinates invalid.");
                    return;
                }
                player3.Teleport(new Vector3(x3, y3, z3));
                arg.ReplyWith($"Teleported {player3.displayName} to ({x3:0},{y3:0},{z3:0}).");
                return;
            }
            if (sub == "kill")
            {
                if (parts.Length != 3) { arg.ReplyWith("Usage: lastcircle.test kill <killerId> <victimId>"); return; }
                var killer = FindOnlinePlayer(parts[1]);
                var victim = FindOnlinePlayer(parts[2]);
                if (killer == null || victim == null || killer == victim)
                {
                    arg.ReplyWith("Both players must be online and different.");
                    return;
                }
                HandleZoneKill(killer, victim, true);
                arg.ReplyWith($"Simulated zone kill: {killer.displayName} -> {victim.displayName}.");
                return;
            }
            if (sub == "simkill")
            {
                if (parts.Length < 3) { arg.ReplyWith("Usage: lastcircle.test simkill <id|name> <count>"); return; }
                var killer = FindOnlinePlayer(parts[1]);
                int count;
                if (killer == null || !int.TryParse(parts[2], out count) || count <= 0)
                {
                    arg.ReplyWith("Player not found or count invalid.");
                    return;
                }
                for (var i = 0; i < count; i++)
                    ApplyZoneKillEffects(killer, "QA-Victim");
                arg.ReplyWith($"Simulated {count} kill(s) by {killer.displayName}.");
                return;
            }
            arg.ReplyWith("Unknown test subcommand: " + sub);
        }

        [ConsoleCommand("lastcircle.status")]
        private void ConsoleStatusCommand(ConsoleSystem.Arg arg)
        {
            if (!CanUseServerConsole(arg))
                return;
            var phase = GetPhase();
            arg.ReplyWith($"Last Circle: Day {phase.Day} {(phase.IsNight ? "night" : "day")}, " +
                          $"{phase.Movement}, PvP radius {phase.Radius:0}m, " +
                          $"next phase in {phase.SecondsToChange:0}s. Started UTC: {_matchStartedUtc:o}.\n" +
                          "To begin a fresh match clock: lastcircle.reset confirm");
        }

        [ConsoleCommand("lastcircle.reset")]
        private void ConsoleResetCommand(ConsoleSystem.Arg arg)
        {
            if (!CanUseServerConsole(arg))
                return;
            if (arg.Args == null || arg.Args.Length != 1 ||
                !arg.Args[0].Equals("confirm", StringComparison.OrdinalIgnoreCase))
            {
                arg.ReplyWith("Usage: lastcircle.reset confirm. Resets the timer, opening-spawn tracking, " +
                              "elimination and TC switch counts; keeps buildings and designated main TCs.");
                return;
            }
            ResetMatch();
            arg.ReplyWith("Last Circle reset to Day 1 and saved. No players were teleported. Main TCs retained.");
        }

        private void ResetMatch()
        {
            var startedUtc = DateTime.UtcNow;
            var data = new MatchData { StartedUtc = startedUtc.ToString("o") };
            Interface.Oxide.DataFileSystem.WriteObject(Name, data);
            _matchData = data;
            _matchStartedUtc = startedUtc;
            _announcedDay = -1;
            _announcedNight = false;
            _winnerDeclared = false;
            _firstBloodAnnounced = false;
            _shrinkWarned = false;
            _firstEnterAnnounced = false;
            _eliminatedTeams.Clear();
            _killStreaks.Clear();
            _multiKills.Clear();
            _lastKillAt.Clear();
            _tcInsideState.Clear();
            _tcSwallowedCount = 0;
            _spawnProtection.Clear();
            _playerTeams.Clear();
            _alive.Clear();
            foreach (var team in _teams.Values)
            {
                team.VoluntaryChanges = 0;
                team.RespawnsDisabled = false;
            }
            RefreshTeams();
            UpdatePhase();
            Announce("LET THE GAMES BEGIN", "#ffbd59");
        }

        private void RefreshHud()
        {
            var phase = GetPhase();
            foreach (var player in BasePlayer.activePlayerList)
                ShowHud(player, phase);
        }

        private void UpdatePhase()
        {
            var phase = GetPhase();
            UpdateMarker(phase);
            UpdateZoneSphere(phase);
            foreach (var player in BasePlayer.activePlayerList)
                ShowHud(player, phase);
            UpdateTcZoneNotifications(phase);

            if (phase.Day != _lootDay)
            {
                _lootDay = phase.Day;
                UpdateDynamicLoot(phase);
            }

            if (phase.Day != _announcedDay || phase.IsNight != _announcedNight)
            {
                _announcedDay = phase.Day;
                _announcedNight = phase.IsNight;
                _shrinkWarned = false;
                Announce($"DAY {phase.Day}{(phase.IsNight ? " NIGHT" : "")} — PVP RADIUS {phase.Radius:0}m — {CountPvpPlayers()} INSIDE", "#f0ad4e");
                ulong topId = 0;
                var top = 0;
                foreach (var entry in _killStreaks)
                {
                    if (entry.Value > top) { top = entry.Value; topId = entry.Key; }
                }
                if (top >= 3)
                {
                    var topPlayer = BasePlayer.FindByID(topId);
                    if (topPlayer != null)
                        Announce($"MOST WANTED — {topPlayer.displayName} ({top} KILLS)", "#c74c4c", "assets/bundled/prefabs/fx/kill_notify.prefab");
                }
            }
            if (!_shrinkWarned && phase.Movement != "Final circle" && phase.SecondsToChange > 0f && phase.SecondsToChange <= 30f)
            {
                _shrinkWarned = true;
                Announce("THE CIRCLE IS ABOUT TO GROW", "#ffbd59");
            }
            CheckEliminations();

            if (phase.Radius >= _mapRadius * 0.999f)
            {
                BeginFinalCircle();
            }
        }

        private void BeginFinalCircle()
        {
            RefreshTeams();
            foreach (var team in _teams)
            {
                if (team.Value.MainTcId == 0)
                    team.Value.RespawnsDisabled = true;
            }
            CheckWinner();
        }

        private void RefreshTeams()
        {
            foreach (var player in BasePlayer.activePlayerList)
            {
                if (player == null || player.IsNpc)
                    continue;
                var teamKey = GetTeamKey(player);
                if (!_teams.ContainsKey(teamKey))
                    _teams[teamKey] = new TeamState();
                _playerTeams[player.userID] = teamKey;
                if (!_alive.ContainsKey(teamKey))
                    _alive[teamKey] = true;
            }
        }

        private string GetTeamKey(BasePlayer player)
        {
            if (player.currentTeam != 0)
                return "team-" + player.currentTeam;
            return "solo-" + player.userID;
        }

        private TeamState GetTeam(BasePlayer player)
        {
            var key = GetTeamKey(player);
            TeamState team;
            if (!_teams.TryGetValue(key, out team))
            {
                team = new TeamState();
                _teams[key] = team;
            }
            _playerTeams[player.userID] = key;
            return team;
        }

        private class Phase
        {
            public int Day;
            public bool IsNight;
            public float Radius;
            public double SecondsToChange;
            public string Movement;
        }

        private Phase GetPhase()
        {
            var elapsed = Math.Max(0d, (DateTime.UtcNow - _matchStartedUtc).TotalSeconds);
            var daySeconds = _config.DayDurationMinutes * 60d;
            var nightSeconds = _config.NightDurationMinutes * 60d;
            var cycleSeconds = daySeconds + nightSeconds;
            var completedCycles = (int)(elapsed / cycleSeconds);

            if (completedCycles >= 4)
                return new Phase { Day = 4, IsNight = true, Radius = _mapRadius, Movement = "Final circle", SecondsToChange = 0 };

            var dayIndex = Math.Min(completedCycles, 3);
            var withinCycle = elapsed - completedCycles * cycleSeconds;
            var isNight = withinCycle >= daySeconds && nightSeconds > 0d;
            var startFraction = dayIndex == 0 ? _config.InitialRadiusFraction : _config.DayEndRadiusFractions[dayIndex - 1];
            var endFraction = _config.DayEndRadiusFractions[dayIndex];
            double progress;
            if (string.Equals(_config.NightMovement, "Continue", StringComparison.OrdinalIgnoreCase))
                progress = cycleSeconds <= 0d ? 1d : Math.Min(1d, withinCycle / cycleSeconds);
            else if (string.Equals(_config.NightMovement, "Slow", StringComparison.OrdinalIgnoreCase))
            {
                var slow = Math.Max(0.05d, Math.Min(1d, _config.NightShrinkScale));
                var effective = withinCycle <= daySeconds ? withinCycle : daySeconds + (withinCycle - daySeconds) * slow;
                var total = daySeconds + nightSeconds * slow;
                progress = total <= 0d ? 1d : Math.Min(1d, effective / total);
            }
            else
                progress = daySeconds <= 0d ? 1d : Math.Min(1d, withinCycle / daySeconds);
            var fraction = Mathf.Lerp(startFraction, endFraction, (float)progress);

            bool continues = string.Equals(_config.NightMovement, "Continue", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(_config.NightMovement, "Slow", StringComparison.OrdinalIgnoreCase);
            bool final = dayIndex == 3 && progress >= 1d;
            return new Phase
            {
                Day = dayIndex + 1,
                IsNight = isNight,
                Radius = fraction * _mapRadius,
                Movement = final ? "Final circle" : isNight && !continues ? "Paused" : "Growing",
                SecondsToChange = final ? 0 : (isNight ? cycleSeconds - withinCycle : daySeconds - withinCycle)
            };
        }

        private void UpdateMarker(Phase phase)
        {
            if (_zoneMarker == null || _zoneMarker.IsDestroyed)
            {
                _zoneMarker = GameManager.server.CreateEntity("assets/prefabs/tools/map/genericradiusmarker.prefab", Vector3.zero) as MapMarkerGenericRadius;
                if (_zoneMarker == null)
                {
                    PrintError("Could not create the PvP map marker.");
                    return;
                }
                _zoneMarker.enableSaving = false;
                _zoneMarker.alpha = 0.3f;
                _zoneMarker.color1 = new Color(0.9f, 0.12f, 0.08f);
                _zoneMarker.color2 = new Color(1f, 0.3f, 0.15f);
                _zoneMarker.radius = MarkerRadiusUnits(phase.Radius);
                _zoneMarker.Spawn();
            }
            _zoneMarker.radius = MarkerRadiusUnits(phase.Radius);
            _zoneMarker.SendUpdate();
        }

        private static float MarkerRadiusUnits(float metres)
        {
            // One marker unit is ~0.036742 * World.Size metres, so the conversion has to use the
            // live world size. The old flat "/ 145" only fitted the 4250 m maps and made the red
            // circle run ~1.4x ahead of the real PvP radius on the 6000 m worlds.
            return metres / (MarkerUnitMetresPerWorldMetre * World.Size);
        }

        private void UpdateFireRing()
        {
            if (!_config.FireRingEnabled)
                return;
            var phase = GetPhase();
            var radius = phase.Radius;
            if (radius <= 1f)
                return;
            var count = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * radius / _config.FireRingSpacingMetres), 8, _config.FireRingMaxPoints);
            var step = 2f * Mathf.PI / count;
            for (var i = 0; i < count; i++)
            {
                var angle = i * step;
                var point = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (Mathf.Abs(point.x) > World.Size * 0.5f || Mathf.Abs(point.z) > World.Size * 0.5f)
                    continue;
                var terrainHeight = TerrainMeta.HeightMap.GetHeight(point);
                if (terrainHeight <= TerrainMeta.WaterMap.GetHeight(point) + 0.5f)
                    continue;
                point.y = terrainHeight + 0.2f;
                var effect = new Effect();
                effect.Init(Effect.Type.Generic, point, Vector3.up);
                effect.pooledString = _config.FireRingEffect;
                effect.scale = _config.FireRingScale;
                EffectNetwork.Send(effect);
            }
        }

        private void UpdateZoneSphere(Phase phase)
        {
            if (!_config.ZoneSphereEnabled)
                return;
            if (_zoneSphere == null || _zoneSphere.IsDestroyed)
            {
                var entity = GameManager.server.CreateEntity(_config.ZoneSpherePrefab, Vector3.zero);
                _zoneSphere = entity as SphereEntity;
                if (_zoneSphere == null)
                {
                    if (entity != null)
                        entity.Kill();
                    PrintError("Could not create the PvP zone sphere.");
                    return;
                }
                _zoneSphere.enableSaving = false;
                _zoneSphere.Spawn();
            }
            _zoneSphere.LerpRadiusTo(phase.Radius, 4f);
            _zoneSphere.SendNetworkUpdate();
        }

        private int CountPvpPlayers()
        {
            var count = 0;
            foreach (var entry in _pvpState)
            {
                if (entry.Value.Inside && entry.Value.Active)
                    count++;
            }
            return count;
        }

        private void LastCircleAnnounce(string text) // Interface.CallHook("LastCircleAnnounce") matches the method name exactly
        {
            Announce(text);
        }

        private static string MultiKillTitle(int count)
        {
            switch (count)
            {
                case 2: return "DOUBLE KILL!";
                case 3: return "TRIPLE KILL!";
                case 4: return "MULTI KILL!";
                case 5: return "MEGA KILL!";
                case 6: return "ULTRA KILL!";
                case 7: return "MONSTER KILL!";
                case 8: return "LUDICROUS KILL!";
                default: return "HOLY SHIT!";
            }
        }

        private void CheckEliminations()
        {
            foreach (var entry in _teams)
            {
                var team = entry.Value;
                if (!team.RespawnsDisabled || _eliminatedTeams.Contains(entry.Key))
                    continue;
                var alive = false;
                foreach (var player in BasePlayer.activePlayerList)
                {
                    if (player != null && !player.IsNpc && GetTeamKey(player) == entry.Key && !player.IsDead())
                    {
                        alive = true;
                        break;
                    }
                }
                if (!alive)
                {
                    _eliminatedTeams.Add(entry.Key);
                    Announce($"TEAM {entry.Key} IS ELIMINATED", "#c74c4c", "assets/bundled/prefabs/fx/kill_notify.prefab");
                }
            }
        }

        private void UpdateTcZoneNotifications(Phase phase)
        {
            foreach (var entity in BaseNetworkable.serverEntities)
            {
                var tc = entity as BuildingPrivlidge;
                if (tc == null || tc.net == null)
                    continue;
                var id = tc.net.ID.Value;
                var inside = IsInside(tc.transform.position, phase.Radius);
                bool previous;
                if (_tcInsideState.TryGetValue(id, out previous))
                {
                    if (previous != inside)
                    {
                        _tcInsideState[id] = inside;
                        if (inside)
                        {
                            _tcSwallowedCount++;
                            PrintToChat($"<color=#c74c4c>Last Circle:</color> A Tool Cupboard was swallowed by the PvP zone — its base is now raidable.");
                            var owner = BasePlayer.FindByID(tc.OwnerID);
                            if (owner != null)
                                owner.ChatMessage("Your Tool Cupboard is now inside the PvP zone — your base is raidable.");
                        }
                        else
                        {
                            var owner = BasePlayer.FindByID(tc.OwnerID);
                            if (owner != null)
                                owner.ChatMessage("Your Tool Cupboard is outside the PvP zone — your base is protected again.");
                        }
                    }
                }
                else
                {
                    _tcInsideState[id] = inside;
                }
            }
        }

        private void ApplySafeZoneDecay()
        {
            if (_config.SafeZoneDecayPercentPerMinute <= 0f)
                return;
            var radius = GetPhase().Radius;
            var perTick = _config.SafeZoneDecayPercentPerMinute / 100f * (_config.SafeZoneDecayIntervalSeconds / 60f);
            _decayTicks++;
            var notify = _decayTicks % 5 == 0;
            var notified = new HashSet<ulong>();
            foreach (var entity in BaseNetworkable.serverEntities)
            {
                var block = entity as BuildingBlock;
                if (block == null || block.IsDestroyed)
                    continue;
                var tc = block.GetBuildingPrivilege();
                if (tc == null || IsInside(tc.transform.position, radius))
                    continue;
                var teamSize = 1;
                var team = RelationshipManager.ServerInstance.FindPlayersTeam(tc.OwnerID);
                if (team != null && team.members != null)
                    teamSize = Mathf.Max(1, team.members.Count);
                var mult = 1f + 0.5f * Mathf.Clamp(teamSize - 1, 0, 4);
                var dmg = block.MaxHealth() * perTick * mult;
                if (dmg <= 0f)
                    continue;
                block.Hurt(dmg, Rust.DamageType.Decay, null, false);
                if (notify && notified.Add(tc.OwnerID))
                {
                    var owner = BasePlayer.FindByID(tc.OwnerID);
                    if (owner != null)
                        owner.ChatMessage($"Your protected Tool Cupboard base is decaying ({_config.SafeZoneDecayPercentPerMinute:0.#}%/min, team x{mult:0.#}).");
                }
            }
        }

        private void SpawnZoneAirdrop()
        {
            var phase = GetPhase();
            var radius = phase.Radius;
            if (radius < 30f)
                return;
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var r = radius * UnityEngine.Random.Range(0.45f, 0.85f);
                var point = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                var h = TerrainMeta.HeightMap.GetHeight(point);
                if (h <= TerrainMeta.WaterMap.GetHeight(point) + 1f)
                    continue;
                point.y = h + 0.3f;
                var entity = GameManager.server.CreateEntity("assets/bundled/prefabs/radtown/crate_elite.prefab", point, Quaternion.identity) as LootContainer;
                if (entity == null)
                    continue;
                entity.enableSaving = false;
                entity.Spawn();
                Announce($"SUPPLY DROP — {point.x:0}, {point.z:0}", "#ffbd59", "assets/bundled/prefabs/fx/invite_notice.prefab");
                return;
            }
        }

        private void UpdateDynamicLoot(Phase phase)
        {
            foreach (var crate in _dynamicCrates)
                if (crate != null && !crate.IsDestroyed)
                    crate.Kill();
            _dynamicCrates.Clear();
            if (_config.DynamicLootCount <= 0 || phase.Radius < 150f)
                return;
            var spawned = 0;
            for (var attempt = 0; attempt < 60 && spawned < _config.DynamicLootCount; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var r = phase.Radius * UnityEngine.Random.Range(0.55f, 0.9f);
                var point = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                var h = TerrainMeta.HeightMap.GetHeight(point);
                if (h <= TerrainMeta.WaterMap.GetHeight(point) + 1f)
                    continue;
                point.y = h + 0.3f;
                var entity = GameManager.server.CreateEntity("assets/bundled/prefabs/radtown/crate_elite.prefab", point, Quaternion.identity) as LootContainer;
                if (entity == null)
                    continue;
                entity.enableSaving = false;
                entity.Spawn();
                _dynamicCrates.Add(entity);
                spawned++;
            }
            Puts($"Dynamic PvP loot: {spawned} elite crates placed in the ring band (radius {phase.Radius:0}m).");
        }

        private void OnEntityBuilt(Planner planner, GameObject gameObject)
        {
            if (_config.BuildBufferMetres <= 0f || planner == null || gameObject == null)
                return;
            var player = planner.GetOwnerPlayer();
            if (player == null)
                return;
            var entity = gameObject.GetComponent<BaseEntity>();
            if (entity == null)
                return;
            var pos = entity.transform.position;
            var dist = Mathf.Sqrt(pos.x * pos.x + pos.z * pos.z);
            var radius = GetPhase().Radius;
            if (dist <= radius || dist > radius + _config.BuildBufferMetres)
                return;
            var tc = player.GetBuildingPrivilege();
            if (tc != null && IsInside(tc.transform.position, radius))
                return;
            NextTick(() => { if (entity != null && !entity.IsDestroyed) entity.Kill(); });
            player.ChatMessage($"You cannot build within {_config.BuildBufferMetres:0} m outside the PvP zone.");
        }

        private void UpdatePvpState()
        {
            var radius = GetPhase().Radius;
            var now = DateTime.UtcNow;
            foreach (var player in BasePlayer.activePlayerList)
            {
                if (player == null || player.IsNpc || !player.IsConnected)
                    continue;
                var inside = IsInside(player.transform.position, radius);
                PvpState state;
                if (!_pvpState.TryGetValue(player.userID, out state))
                {
                    state = new PvpState
                    {
                        Inside = inside,
                        Active = inside,
                        OutsideSince = DateTime.MinValue,
                        HasGraceAvailable = !inside,
                        VignetteOffAt = inside ? now.AddSeconds(_config.PvpVignetteHoldSeconds) : DateTime.MinValue
                    };
                    state.RedAlpha = state.RedTarget = inside ? 1f : 0f;
                    _pvpState[player.userID] = state;
                    SetVignette(player, state.RedAlpha);
                    continue;
                }
                if (inside != state.Inside)
                {
                    state.Inside = inside;
                    if (inside)
                    {
                        if (!_firstEnterAnnounced)
                        {
                            _firstEnterAnnounced = true;
                            Announce($"{player.displayName} IS THE FIRST TO ENTER THE PVP ZONE", "#ffbd59");
                        }
                        if (_config.PvpGraceSeconds > 0f && state.HasGraceAvailable)
                        {
                            state.Active = false;
                            state.GraceUntil = now.AddSeconds(_config.PvpGraceSeconds);
                            state.LastCountdownSec = Mathf.CeilToInt(_config.PvpGraceSeconds);
                            state.VignetteOffAt = DateTime.MinValue;
                            state.RedTarget = 0f;
                            state.TealTarget = 0f;
                            state.SafeVignetteOffAt = DateTime.MinValue;
                            SendToast(player, 1, "Entering the PvP zone - PvP starts in " + state.LastCountdownSec + "s");
                            PrintToChat($"<color=#ffbd59>Last Circle:</color> {player.displayName} is entering the PvP zone.");
                            Dbg($"grace started: {player.displayName} ({state.LastCountdownSec}s)");
                        }
                        else
                        {
                            state.Active = true;
                            state.HasGraceAvailable = false;
                            state.TealTarget = 0f;
                            state.RedTarget = 1f;
                            state.VignetteOffAt = now.AddSeconds(_config.PvpVignetteHoldSeconds);
                            SendToast(player, 1, "You entered the PvP zone - PvP is active!");
                            if (_config.PvpSoundEnabled)
                                SendPvpSound(player);
                            Dbg($"entered PvP (no grace): {player.displayName}");
                        }
                    }
                    else
                    {
                        state.Active = false;
                        state.GraceUntil = DateTime.MinValue;
                        state.OutsideSince = now;
                        state.VignetteOffAt = DateTime.MinValue;
                        state.RedTarget = 0f;
                        state.TealTarget = 1f;
                        state.SafeVignetteOffAt = now.AddSeconds(_config.PvpVignetteHoldSeconds);
                        SendToast(player, 0, "You left the PvP zone - you are safe.");
                        if (_config.PvpSoundEnabled)
                            SendPvpSound(player);
                        Dbg($"left PvP zone: {player.displayName}");
                    }
                }
                else if (inside && !state.Active)
                {
                    var remaining = (state.GraceUntil - now).TotalSeconds;
                    if (remaining <= 0)
                    {
                        state.Active = true;
                        state.HasGraceAvailable = false;
                        state.RedTarget = 1f;
                        state.VignetteOffAt = now.AddSeconds(_config.PvpVignetteHoldSeconds);
                        SendToast(player, 1, "PvP is now active!");
                        if (_config.PvpSoundEnabled)
                            SendPvpSound(player);
                        Dbg($"PvP active after grace: {player.displayName}");
                    }
                    else
                    {
                        var sec = Mathf.Max(1, Mathf.CeilToInt((float)remaining));
                        if (sec != state.LastCountdownSec)
                        {
                            state.LastCountdownSec = sec;
                            SendToast(player, 1, "PvP starts in " + sec + "s");
                        }
                    }
                }

                if (!inside && !state.HasGraceAvailable && (now - state.OutsideSince).TotalSeconds >= _config.PvpGraceRearmSeconds)
                {
                    state.HasGraceAvailable = true;
                    Dbg($"grace re-armed: {player.displayName}");
                }
                if (state.Active && state.VignetteOffAt != DateTime.MinValue && now >= state.VignetteOffAt)
                {
                    state.VignetteOffAt = DateTime.MinValue;
                    state.RedTarget = 0f;
                }
                if (state.SafeVignetteOffAt != DateTime.MinValue && now >= state.SafeVignetteOffAt)
                {
                    state.SafeVignetteOffAt = DateTime.MinValue;
                    state.TealTarget = 0f;
                }
            }
        }

        private void TickVignetteFade()
        {
            var now = DateTime.UtcNow;
            foreach (var player in BasePlayer.activePlayerList)
            {
                if (player == null || player.IsNpc || !player.IsConnected)
                    continue;
                PvpState state;
                if (!_pvpState.TryGetValue(player.userID, out state))
                    continue;
                if (state.Inside && !state.Active && state.GraceUntil != DateTime.MinValue && _config.PvpGraceSeconds > 0f)
                    state.RedTarget = Mathf.Clamp01(1f - (float)((state.GraceUntil - now).TotalSeconds / _config.PvpGraceSeconds));
                ApplyVignetteFade(state, player, 0.033f);
            }
        }

        private void ApplyVignetteFade(PvpState state, BasePlayer player, float dt)
        {
            var step = dt / Mathf.Max(0.05f, _config.PvpVignetteFadeSeconds);
            if (!Mathf.Approximately(state.RedAlpha, state.RedTarget))
            {
                state.RedAlpha = Mathf.MoveTowards(state.RedAlpha, state.RedTarget, step);
                SetVignette(player, state.RedAlpha);
            }
            if (!Mathf.Approximately(state.TealAlpha, state.TealTarget))
            {
                state.TealAlpha = Mathf.MoveTowards(state.TealAlpha, state.TealTarget, step);
                SetSafeVignette(player, state.TealAlpha);
            }
        }

        private bool IsPvpActive(BasePlayer player, float radius)
        {
            if (!IsInside(player.transform.position, radius))
                return false;
            PvpState state;
            if (_pvpState.TryGetValue(player.userID, out state))
                return state.Active;
            return true;
        }

        private void SendPvpSound(BasePlayer player)
        {
            if (string.IsNullOrEmpty(_config.PvpSoundEffect))
                return;
            var effect = new Effect();
            effect.Init(Effect.Type.Generic, player.transform.position, Vector3.up);
            effect.pooledString = _config.PvpSoundEffect;
            EffectNetwork.Send(effect, player.Connection);
        }

        private void SendToast(BasePlayer player, int style, string message)
        {
            if (!_config.PvpToastEnabled)
                return;
            player.SendConsoleCommand("gametip.showtoast " + style + " \"" + message + "\"");
        }

        private void Announce(string text, string color = "#ffbd59", string sound = "assets/bundled/prefabs/fx/invite_notice.prefab")
        {
            if (!_config.AnnouncementsEnabled)
                return;
            PrintToChat($"<color={color}>{text}</color>");
            foreach (var player in BasePlayer.activePlayerList)
            {
                if (player == null || player.IsNpc || !player.IsConnected)
                    continue;
                ShowBanner(player, text, color);
                if (!string.IsNullOrEmpty(sound) && _config.PvpSoundEnabled)
                    PlaySoundTo(player, sound);
            }
        }

        private void AnnounceTo(BasePlayer player, string text, string color = "#ffbd59", string sound = "assets/bundled/prefabs/fx/invite_notice.prefab")
        {
            if (!_config.AnnouncementsEnabled || player == null || !player.IsConnected)
                return;
            player.ChatMessage($"<color={color}>{text}</color>");
            ShowBanner(player, text, color);
            if (!string.IsNullOrEmpty(sound) && _config.PvpSoundEnabled)
                PlaySoundTo(player, sound);
        }

        private void ShowBanner(BasePlayer player, string text, string color)
        {
            CuiHelper.DestroyUi(player, BannerName);
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.05 0.05 0.05 0.6", BlocksRaycast = false },
                RectTransform = { AnchorMin = "0.22 0.82", AnchorMax = "0.78 0.90" }
            }, "Overlay", BannerName);
            ui.Add(new CuiLabel
            {
                Text = { BlocksRaycast = false, Text = $"<color={color}>{text}</color>", FontSize = 22, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }
            }, BannerName);
            CuiHelper.AddUi(player, ui);
            Dbg($"banner shown to {player.displayName}: {text}");
            int seq;
            _bannerSeq.TryGetValue(player.userID, out seq);
            seq++;
            _bannerSeq[player.userID] = seq;
            timer.Once(_config.BannerSeconds, () =>
            {
                int current;
                if (player != null && player.IsConnected && _bannerSeq.TryGetValue(player.userID, out current) && current == seq)
                    CuiHelper.DestroyUi(player, BannerName);
            });
        }

        private void PlaySoundTo(BasePlayer player, string effectName)
        {
            if (string.IsNullOrEmpty(effectName))
                return;
            var effect = new Effect();
            effect.Init(Effect.Type.Generic, player.transform.position, Vector3.up);
            effect.pooledString = effectName;
            EffectNetwork.Send(effect, player.Connection);
        }

        private void SetVignette(BasePlayer player, float strength)
        {
            if (!_config.PvpVignetteEnabled || string.IsNullOrEmpty(_config.PvpVignetteUrl))
                return;
            // The element is created once (PreloadVignette) with the URL; every change is an
            // in-place update that only touches the color, so the texture is never re-downloaded.
            var nightScale = GetPhase().IsNight ? _config.PvpVignetteNightScale : 1f;
            var alpha = Mathf.Clamp01(_config.PvpVignetteOpacity) * Mathf.Clamp01(strength) * nightScale;
            var ui = new CuiElementContainer();
            ui.Add(new CuiElement
            {
                Name = VignetteName,
                Parent = "Overlay",
                Update = true,
                Components =
                {
                    new CuiRawImageComponent { Color = "1 1 1 " + alpha.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), BlocksRaycast = false }
                }
            });
            CuiHelper.AddUi(player, ui);
        }

        private void SetSafeVignette(BasePlayer player, float strength)
        {
            if (!_config.PvpVignetteEnabled || string.IsNullOrWhiteSpace(_config.PvpSafeVignetteUrl))
                return;
            var nightScale = GetPhase().IsNight ? _config.PvpVignetteNightScale : 1f;
            var alpha = Mathf.Clamp01(_config.PvpVignetteOpacity) * Mathf.Clamp01(strength) * Mathf.Clamp01(_config.PvpSafeVignetteStrength) * nightScale;
            var ui = new CuiElementContainer();
            ui.Add(new CuiElement
            {
                Name = SafeVignetteName,
                Parent = "Overlay",
                Update = true,
                Components =
                {
                    new CuiRawImageComponent { Color = "1 1 1 " + alpha.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), BlocksRaycast = false }
                }
            });
            CuiHelper.AddUi(player, ui);
        }

        private void PreloadVignette(BasePlayer player)
        {
            if (!_config.PvpVignetteEnabled || string.IsNullOrEmpty(_config.PvpVignetteUrl))
                return;
            CuiHelper.DestroyUi(player, VignetteName);
            var ui = new CuiElementContainer();
            ui.Add(new CuiElement
            {
                Name = VignetteName,
                Parent = "Overlay",
                Components =
                {
                    new CuiRawImageComponent { Url = _config.PvpVignetteUrl, Color = "1 1 1 0", BlocksRaycast = false },
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
                }
            });
            CuiHelper.AddUi(player, ui);
            if (!string.IsNullOrWhiteSpace(_config.PvpSafeVignetteUrl))
            {
                CuiHelper.DestroyUi(player, SafeVignetteName);
                var safeUi = new CuiElementContainer();
                safeUi.Add(new CuiElement
                {
                    Name = SafeVignetteName,
                    Parent = "Overlay",
                    Components =
                    {
                        new CuiRawImageComponent { Url = _config.PvpSafeVignetteUrl, Color = "1 1 1 0", BlocksRaycast = false },
                        new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
                    }
                });
                CuiHelper.AddUi(player, safeUi);
            }
        }

        private void ShowHud(BasePlayer player, Phase phase)
        {
            if (player == null || !player.IsConnected || player.IsNpc || _hudPreferences.HiddenPlayers.Contains(player.userID))
                return;
            CuiHelper.DestroyUi(player, HudName);
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.05 0.05 0.05 0.8", BlocksRaycast = false },
                RectTransform = { AnchorMin = "0.015 0.78", AnchorMax = "0.24 0.94" }
            }, "Hud", HudName);
            var time = TimeSpan.FromSeconds(Math.Max(0, phase.SecondsToChange));
            string countdown = phase.Movement == "Final circle" ? "Whole map: PvP" :
                (phase.IsNight ? "Day begins in " : "Night begins in ") + time.ToString(@"hh\:mm\:ss");
            string location;
            PvpState pvpState;
            if (_pvpState.TryGetValue(player.userID, out pvpState) && pvpState.Inside && !pvpState.Active)
            {
                var graceLeft = Math.Max(0.0, (pvpState.GraceUntil - DateTime.UtcNow).TotalSeconds);
                location = $"<color=#ffbd59>GRACE - PVP IN {Mathf.CeilToInt((float)graceLeft)}s</color>";
            }
            else
            {
                location = IsInside(player.transform.position, phase.Radius)
                    ? "<color=#ff7474>INSIDE PVP ZONE</color>"
                    : "<color=#8fe6a0>OUTSIDE PVP ZONE</color>";
            }
            ui.Add(new CuiLabel
            {
                Text = { BlocksRaycast = false, Text = $"<color=#ffbd59>LAST CIRCLE</color>  |  DAY {phase.Day} {(phase.IsNight ? "NIGHT" : "DAY")}\nPvP zone: {phase.Radius:0}m  |  <color=#ffbd59>{phase.Movement}</color>\n<color=#9ed8ff>{countdown}</color>\n{location}\n<color=#9ed8ff>In PvP now: {CountPvpPlayers()}</color>\n<color=#c7c7c7>/lastcircle hud to hide</color>", FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.04 0.04", AnchorMax = "0.98 0.96" }
            }, HudName);
            CuiHelper.AddUi(player, ui);
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            if (player == null || player.IsNpc)
                return;
            Dbg($"OnPlayerConnected hook: {player.displayName} connected={player.IsConnected} dead={player.IsDead()}");
            PreloadVignette(player);
            timer.Once(3f, () =>
            {
                if (player == null || !player.IsConnected || player.IsDead())
                {
                    Dbg($"OnPlayerConnected 3s timer skipped: connected={(player != null && player.IsConnected)} dead={(player != null && player.IsDead())}");
                    return;
                }
                var placed = PlaceAtOpening(player);
                Dbg($"OnPlayerConnected 3s timer: PlaceAtOpening={placed} pos=({player.transform.position.x:0},{player.transform.position.z:0})");
                ShowHud(player, GetPhase());
            });
        }

        private bool PlaceAtOpening(BasePlayer player)
        {
            if (_matchData.OpeningPlayers.Contains(player.userID))
                return false;
            Vector3 point;
            if (!TryGetSpawnPoint(out point))
            {
                PrintWarning($"Could not find an outer opening spawn for player {player.userID}.");
                player.ChatMessage("Could not find an opening spawn outside the PvP zone. Please contact an admin.");
                return false;
            }
            player.Teleport(point);
            if (_config.SpawnProtectionSeconds > 0f)
                _spawnProtection[player.userID] = DateTime.UtcNow.AddSeconds(_config.SpawnProtectionSeconds);
            _matchData.OpeningPlayers.Add(player.userID);
            SaveMatchData();
            player.ChatMessage("Welcome to Last Circle! You start outside the red PvP zone. Head inward for combat or outward to gather and build.");
            return true;
        }

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            var attacker = info == null ? null : info.InitiatorPlayer;
            var victim = entity as BasePlayer;
            if (victim == null)
            {
                // TC-based base protection: a structure whose Tool Cupboard is outside the
                // PvP zone cannot be damaged by other players (owners/auth stay allowed).
                if (entity == null)
                    return null;
                var tc = entity.GetBuildingPrivilege();
                if (tc != null && !IsInside(tc.transform.position, GetPhase().Radius))
                {
                    var authed = attacker != null && !attacker.IsNpc && tc.IsAuthed(attacker);
                    var isDecay = info != null && info.damageTypes != null &&
                                  info.damageTypes.GetMajorityDamageType() == Rust.DamageType.Decay;
                    if (!authed && !isDecay)
                        return true;
                }
                return null;
            }
            if (attacker == null || victim.IsNpc || attacker.IsNpc)
                return null;

            var now = DateTime.UtcNow;
            if (IsSpawnProtected(victim.userID, now) || IsSpawnProtected(attacker.userID, now))
                return true;

            var radius = GetPhase().Radius;
            if (!IsPvpActive(victim, radius) || !IsPvpActive(attacker, radius))
                return true;

            return null;
        }

        private void OnEntityDeath(BaseCombatEntity entity, HitInfo info)
        {
            var tc = entity as BuildingPrivlidge;
            if (tc == null)
                return;

            var tcId = tc.net == null ? 0u : (uint)tc.net.ID.Value;
            foreach (var teamEntry in _teams)
            {
                var team = teamEntry.Value;
                if (team.MainTcId != tcId)
                    continue;

                team.MainTcId = 0;
                if (GetPhase().Radius >= _mapRadius * 0.999f)
                    team.RespawnsDisabled = true;
                PrintToChat($"<color=#c74c4c>Last Circle:</color> Team {teamEntry.Key} lost its main TC.");
                if (!team.RespawnsDisabled)
                    PrintToChat($"<color=#f0ad4e>Last Circle:</color> Team {teamEntry.Key} must designate a replacement main TC.");
                CheckWinner();
                break;
            }
        }

        private object OnServerCommand(ConsoleSystem.Arg arg)
        {
            if (arg == null)
                return null;
            var command = arg.cmd == null ? "" : arg.cmd.FullName;
            if (!command.Equals("global.respawn", StringComparison.OrdinalIgnoreCase) &&
                !command.Equals("global.respawn_sleepingbag", StringComparison.OrdinalIgnoreCase))
                return null;

            var player = arg.Player();
            if (player != null && IsRespawnsDisabled(player))
            {
                player.ChatMessage("You are eliminated: this team no longer has respawn rights.");
                return true;
            }
            return null;
        }

        private bool IsRespawnsDisabled(BasePlayer player)
        {
            if (player == null)
                return false;
            var team = GetTeam(player);
            return team.RespawnsDisabled;
        }

        private void OnEntitySpawned(BaseNetworkable entity)
        {
            if (entity == null)
                return;
            var animal = entity as BaseAnimalNPC;
            if (animal != null && IsDangerousAnimal(animal))
            {
                if (IsInside(animal.transform.position, GetPhase().Radius))
                {
                    Dbg($"dangerous animal killed in circle: {animal.ShortPrefabName}");
                    NextTick(() => { if (animal != null && !animal.IsDestroyed) animal.Kill(); });
                }
                return;
            }
            var scientist = entity as ScientistNPC;
            if (scientist != null)
            {
                Dbg("scientist killed: pure PVP zone");
                NextTick(() => { if (scientist != null && !scientist.IsDestroyed) scientist.Kill(); });
                return;
            }
            if (_config.VehicleSpawnUnlockDay <= 0)
                return;
            if (entity is Minicopter || entity is ScrapTransportHelicopter || entity is AttackHelicopter || entity is HotAirBalloon)
            {
                if (GetPhase().Day < _config.VehicleSpawnUnlockDay)
                {
                    Dbg($"vehicle killed before day {_config.VehicleSpawnUnlockDay}: {entity.ShortPrefabName}");
                    NextTick(() => { if (entity != null && !entity.IsDestroyed) entity.Kill(); });
                }
            }
        }

        private const int SafeZoneAnimalTarget = 6;
        private const int CircleAnimalTarget = 8;
        private static readonly string[] PassiveAnimalPrefabs =
        {
            "assets/rust.ai/agents/chicken/chicken.prefab",
            "assets/rust.ai/agents/stag/stag.prefab"
        };
        private static readonly string[] DangerousAnimalPrefabs =
        {
            "assets/rust.ai/agents/bear/bear.prefab",
            "assets/rust.ai/agents/wolf/wolf.prefab",
            "assets/rust.ai/agents/boar/boar.prefab"
        };

        // Keep dangerous animals living in the safe zone (outside the PvP circle): top up to 6 outside.
        // Any that end up inside the circle anyway are killed by OnEntitySpawned.
        private void EnsureSafeZoneAnimals()
        {
            var radius = GetPhase().Radius;
            EnsureCircleAnimals(radius);
            var outside = 0;
            foreach (var ent in BaseNetworkable.serverEntities)
            {
                var a = ent as BaseAnimalNPC;
                if (a == null || a.IsDestroyed || !IsDangerousAnimal(a)) continue;
                var p = a.transform.position;
                if (Mathf.Sqrt(p.x * p.x + p.z * p.z) > radius) outside++;
            }
            if (outside >= SafeZoneAnimalTarget) return;
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var r = Mathf.Min(_mapRadius * 0.92f, radius * UnityEngine.Random.Range(1.15f, 1.5f));
                var point = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                var h = TerrainMeta.HeightMap.GetHeight(point);
                if (h <= TerrainMeta.WaterMap.GetHeight(point) + 1f) continue;
                point.y = h + 0.2f;
                var prefab = DangerousAnimalPrefabs[UnityEngine.Random.Range(0, DangerousAnimalPrefabs.Length)];
                var ent = GameManager.server.CreateEntity(prefab, point, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                if (ent == null) continue;
                ent.enableSaving = false;
                ent.Spawn();
                Dbg($"safe-zone animal spawned: {prefab} at ({point.x:0},{point.z:0}) r={r:0}");
                return;
            }
        }

        // Passive animals (chicken / stag) inside the PvP circle so the zone feels alive.
        private void EnsureCircleAnimals(float radius)
        {
            if (radius < 60f) return;
            var inside = 0;
            foreach (var ent in BaseNetworkable.serverEntities)
            {
                var a = ent as BaseAnimalNPC;
                if (a == null || a.IsDestroyed || IsDangerousAnimal(a)) continue;
                var p = a.transform.position;
                if (Mathf.Sqrt(p.x * p.x + p.z * p.z) < radius) inside++;
            }
            if (inside >= CircleAnimalTarget) return;
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var r = radius * UnityEngine.Random.Range(0.25f, 0.9f);
                var point = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                var h = TerrainMeta.HeightMap.GetHeight(point);
                if (h <= TerrainMeta.WaterMap.GetHeight(point) + 1f) continue;
                point.y = h + 0.2f;
                var prefab = PassiveAnimalPrefabs[UnityEngine.Random.Range(0, PassiveAnimalPrefabs.Length)];
                var ent = GameManager.server.CreateEntity(prefab, point, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                if (ent == null) continue;
                ent.enableSaving = false;
                ent.Spawn();
                Dbg($"circle animal spawned: {prefab} at ({point.x:0},{point.z:0}) r={r:0}");
                return;
            }
        }

        private static bool IsDangerousAnimal(BaseAnimalNPC animal)
        {
            var name = animal.ShortPrefabName ?? "";
            name = name.ToLowerInvariant();
            return name.Contains("bear") || name.Contains("wolf") || name.Contains("boar") ||
                   name.Contains("tiger") || name.Contains("snake") || name.Contains("croc") ||
                   name.Contains("shark");
        }

        private void OnPlayerDeath(BasePlayer player, HitInfo info)
        {
            if (player == null || player.IsNpc)
                return;
            var killer = info == null ? null : info.InitiatorPlayer;
            PvpState victimPvp;
            if (_pvpState.TryGetValue(player.userID, out victimPvp) && victimPvp.Inside && victimPvp.Active &&
                killer != null && killer != player && !killer.IsNpc)
            {
                HandleZoneKill(killer, player, false);
            }
            var team = GetTeam(player);
            if (team.RespawnsDisabled)
            {
                player.ChatMessage("You are eliminated and cannot respawn.");
                CheckWinner();
            }
        }

        private void HandleZoneKill(BasePlayer killer, BasePlayer victim, bool ignoreZone)
        {
            if (killer == null || victim == null || killer == victim || killer.IsNpc)
                return;
            PvpState victimPvp;
            var inZone = _pvpState.TryGetValue(victim.userID, out victimPvp) && victimPvp.Inside && victimPvp.Active;
            if (!inZone && !ignoreZone)
                return;
            ApplyZoneKillEffects(killer, victim.displayName);
        }

        // Shared kill-announcer path (real zone kills and lastcircle.test kills/simkill).
        private void ApplyZoneKillEffects(BasePlayer killer, string victimName)
        {
            int streak;
            _killStreaks.TryGetValue(killer.userID, out streak);
            streak++;
            _killStreaks[killer.userID] = streak;
            if (!_firstBloodAnnounced)
            {
                _firstBloodAnnounced = true;
                Announce($"FIRST BLOOD — {killer.displayName} killed {victimName}", "#ffbd59", "assets/bundled/prefabs/fx/kill_notify.prefab");
            }
            else
            {
                PrintToChat($"<color=#c74c4c>Last Circle:</color> {killer.displayName} killed {victimName} in the PvP zone. Kill streak: {streak}.");
            }
            if (streak == 5 || streak == 10)
                Announce($"{streak}-KILL STREAK — {killer.displayName}", "#ffbd59", "assets/bundled/prefabs/fx/kill_notify.prefab");

            var killNow = DateTime.UtcNow;
            DateTime previousKill;
            var multi = 1;
            if (_lastKillAt.TryGetValue(killer.userID, out previousKill) && (killNow - previousKill).TotalSeconds <= 4.0)
            {
                int previousMulti;
                _multiKills.TryGetValue(killer.userID, out previousMulti);
                multi = previousMulti + 1;
            }
            _lastKillAt[killer.userID] = killNow;
            _multiKills[killer.userID] = multi;
            if (multi >= 4)
                Announce(MultiKillTitle(multi), "#ff5a3c", "assets/bundled/prefabs/fx/kill_notify.prefab");
            else if (multi >= 2)
                AnnounceTo(killer, MultiKillTitle(multi), "#ff5a3c", "assets/bundled/prefabs/fx/kill_notify.prefab");
            Dbg($"zone kill killer={killer.displayName} victim={victimName} streak={streak} multi={multi}");
        }

        private void OnPlayerRespawned(BasePlayer player)
        {
            if (player == null || player.IsNpc)
                return;

            if (!_matchData.OpeningPlayers.Contains(player.userID))
            {
                PlaceAtOpening(player);
                return;
            }
            Vector3 spawnPoint;
            if (!TryGetSpawnPoint(out spawnPoint))
                return;

            player.Teleport(spawnPoint);
            if (_config.SpawnProtectionSeconds > 0f)
                _spawnProtection[player.userID] = DateTime.UtcNow.AddSeconds(_config.SpawnProtectionSeconds);
            player.ChatMessage($"You spawned in the protected band outside the PvP zone. Protection lasts {_config.SpawnProtectionSeconds:0} seconds.");
        }

        private bool IsSpawnProtected(ulong userId, DateTime now)
        {
            DateTime expires;
            if (!_spawnProtection.TryGetValue(userId, out expires))
                return false;
            if (now < expires)
                return true;
            _spawnProtection.Remove(userId);
            return false;
        }

        private bool TryGetSpawnPoint(out Vector3 spawnPoint)
        {
            spawnPoint = Vector3.zero;
            var phase = GetPhase();
            var innerRadius = phase.Radius + _config.SpawnBandGapFraction * _mapRadius;
            var outerRadius = innerRadius + _config.SpawnBandWidthFraction * _mapRadius;
            var usableOuterRadius = _mapRadius - 30f;
            if (innerRadius >= usableOuterRadius)
                return false;
            outerRadius = Mathf.Min(outerRadius, usableOuterRadius);

            for (var attempt = 0; attempt < 30; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var radius = Mathf.Sqrt(UnityEngine.Random.Range(innerRadius * innerRadius, outerRadius * outerRadius));
                var point = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                var terrainHeight = TerrainMeta.HeightMap.GetHeight(point);
                var waterHeight = TerrainMeta.WaterMap.GetHeight(point);
                if (terrainHeight <= waterHeight + 1f)
                    continue;

                point.y = terrainHeight + 1.5f;
                spawnPoint = point;
                return true;
            }

            return false;
        }

        private bool IsInside(Vector3 position, float radius)
        {
            var offset = new Vector2(position.x, position.z);
            return offset.sqrMagnitude <= radius * radius;
        }

        [ChatCommand("lastcircle")]
        private void StatusCommand(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            if (args != null && args.Length > 0 && args[0].Equals("hud", StringComparison.OrdinalIgnoreCase))
            {
                if (_hudPreferences.HiddenPlayers.Remove(player.userID))
                {
                    Interface.Oxide.DataFileSystem.WriteObject(HudDataName, _hudPreferences);
                    ShowHud(player, GetPhase());
                    player.ChatMessage("Last Circle HUD shown. Use /lastcircle hud to hide it.");
                }
                else
                {
                    _hudPreferences.HiddenPlayers.Add(player.userID);
                    Interface.Oxide.DataFileSystem.WriteObject(HudDataName, _hudPreferences);
                    CuiHelper.DestroyUi(player, HudName);
                    player.ChatMessage("Last Circle HUD hidden. Use /lastcircle hud to show it.");
                }
                return;
            }

            if (args != null && args.Length > 0 && args[0].Equals("tc", StringComparison.OrdinalIgnoreCase))
            {
                SetMainTcFromAim(player);
                return;
            }

            if (args != null && args.Length > 0 && args[0].Equals("debug", StringComparison.OrdinalIgnoreCase))
            {
                if (!player.IsAdmin)
                {
                    player.ChatMessage("Only admins can use /lastcircle debug.");
                    return;
                }
                Puts(BuildDebugDump());
                player.ConsoleMessage(BuildDebugDump());
                player.ChatMessage("Last Circle debug dump written to the server log and the client console (F1).");
                return;
            }

            var phase = GetPhase();
            var inner = phase.Radius + _config.SpawnBandGapFraction * _mapRadius;
            var outer = Mathf.Min(inner + _config.SpawnBandWidthFraction * _mapRadius, _mapRadius - 30f);
            var team = GetTeam(player);
            player.ChatMessage($"Day {phase.Day}{(phase.IsNight ? " night" : "")}. PvP radius: {phase.Radius:0}m. " +
                               (inner < outer
                                   ? $"Protected spawn band: {inner:0}–{outer:0}m from map center."
                                   : "The zone now covers the map; no outer spawn band remains.") +
                               (team.MainTcId == 0
                                   ? " No main TC designated."
                                   : $" Main TC: {team.MainTcId}. Voluntary changes: {team.VoluntaryChanges}/3."));
        }

        private void SetMainTcFromAim(BasePlayer player)
        {
            var team = GetTeam(player);
            if (GetPhase().Radius >= _mapRadius * 0.999f)
            {
                player.ChatMessage("Main TC changes are locked after the final circle begins.");
                return;
            }

            RaycastHit hit;
            if (!Physics.Raycast(player.eyes.HeadRay(), out hit, 10f))
            {
                player.ChatMessage("Look at a Tool Cupboard and use /lastcircle tc.");
                return;
            }

            var tc = hit.GetEntity() as BuildingPrivlidge;
            if (tc == null)
            {
                player.ChatMessage("You are not looking at a Tool Cupboard.");
                return;
            }

            if (!tc.IsAuthed(player))
            {
                player.ChatMessage("You must be authorized on that Tool Cupboard.");
                return;
            }

            var tcId = tc.net == null ? 0u : (uint)tc.net.ID.Value;
            if (tcId == 0)
            {
                player.ChatMessage("Could not identify that Tool Cupboard.");
                return;
            }

            foreach (var entry in _teams)
            {
                if (entry.Key != GetTeamKey(player) && entry.Value.MainTcId == tcId)
                {
                    player.ChatMessage("That Tool Cupboard is already designated by another team.");
                    return;
                }
            }

            if (team.MainTcId == tcId)
            {
                player.ChatMessage("This Tool Cupboard is already your team's main TC.");
                return;
            }

            var destroyedReplacement = team.MainTcId == 0;
            if (!destroyedReplacement)
            {
                if (team.VoluntaryChanges >= 3)
                {
                    player.ChatMessage("Your team has used all three voluntary main TC changes.");
                    return;
                }
                team.VoluntaryChanges++;
            }

            team.MainTcId = tcId;
            team.RespawnsDisabled = false;
            player.ChatMessage(destroyedReplacement
                ? $"Replacement main TC set: {tcId}."
                : $"Main TC changed to {tcId}. Changes used: {team.VoluntaryChanges}/3.");
        }

        private void CheckWinner()
        {
            if (_winnerDeclared || GetPhase().Radius < _mapRadius * 0.999f)
                return;

            RefreshTeams();
            var contenders = new List<string>();
            foreach (var entry in _teams)
            {
                if (!entry.Value.RespawnsDisabled)
                {
                    contenders.Add(entry.Key);
                    continue;
                }

                var aliveMember = false;
                foreach (var player in BasePlayer.activePlayerList)
                {
                    if (player != null && !player.IsNpc && GetTeamKey(player) == entry.Key && !player.IsDead())
                    {
                        aliveMember = true;
                        break;
                    }
                }
                if (aliveMember)
                    contenders.Add(entry.Key);
            }

            if (contenders.Count == 1)
            {
                _winnerDeclared = true;
                Announce($"WINNER — TEAM {contenders[0]}", "#69c769", "assets/bundled/prefabs/fx/invite_notice.prefab");
            }
            else if (contenders.Count == 0)
            {
                _winnerDeclared = true;
                PrintToChat("<color=#69c769>Last Circle:</color> No surviving team. Draw.");
            }
        }
    }
}
