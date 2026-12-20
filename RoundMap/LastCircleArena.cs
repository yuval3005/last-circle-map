using System;
using System.Collections.Generic;
using Oxide.Core;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("LastCircleArena", "Copilot", "0.7.0")]
    [Description("Ruined central compound and scattered loot for the round-map preview.")]
    public class LastCircleArena : RustPlugin
    {
        private const string PreviewIdentity = "last_circle_round_preview";
        private const string EliteCrate = "assets/bundled/prefabs/radtown/crate_elite.prefab";
        private const string BasicCrate = "assets/bundled/prefabs/radtown/crate_normal_2.prefab";
        private const string Foundation = "assets/prefabs/building core/foundation/foundation.prefab";
        private const string Floor = "assets/prefabs/building core/floor/floor.prefab";
        private const string Wall = "assets/prefabs/building core/wall/wall.prefab";
        private const string Doorway = "assets/prefabs/building core/wall.frame/wall.frame.prefab";
        private const string Window = "assets/prefabs/building core/wall.window/wall.window.prefab";
        private const string Concrete = "assets/prefabs/deployable/barricades/barricade.concrete.prefab";
        private const string Sandbags = "assets/prefabs/deployable/barricades/barricade.sandbags.prefab";
        private const string Willow = "Assets/bundled/Prefabs/autospawn/resource/v3_bushes_temp/bush_willow_a.prefab";
        private const string Spicebush = "Assets/bundled/Prefabs/autospawn/resource/v3_bushes_temp/bush_spicebush_c.prefab";
        private const string SmallWillow = "Assets/bundled/Prefabs/autospawn/resource/v3_bushes_temp/bush_willow_b.prefab";
        private const string SmallSpicebush = "Assets/bundled/Prefabs/autospawn/resource/v3_bushes_temp/bush_spicebush_a.prefab";
        private const int ShelterCount = 20;
        private const string TowerDoor = "assets/prefabs/building/door.hinged/door.hinged.toptier.prefab"; // armoured door
        private const string WindowBars = "assets/prefabs/building/wall.window.bars/wall.window.bars.metal.prefab"; // metal bars are shoot-through
        private const string TowerLight = "assets/bundled/prefabs/static/torchholder_on.static.prefab"; // always-lit wall torch
        private const string TowerDoorFrame = "assets/prefabs/building core/wall.doorway/wall.doorway.prefab"; // single-door doorway (has doorway-female sockets)
        private const string TowerStairs = "assets/prefabs/building core/stairs.l/block.stair.lshape.prefab";
        private const string Locker = "assets/prefabs/deployable/locker/locker.deployed.prefab";
        private const string Bed = "assets/prefabs/deployable/bed/bed_deployed.prefab";
        private const string Table = "assets/prefabs/deployable/table/table.deployed.prefab";
        private const string Shelves = "assets/prefabs/deployable/shelves/shelves.prefab";
        private const string WoodBox = "assets/prefabs/deployable/woodenbox/woodbox_deployed.prefab";
        private const string Workbench3 = "assets/prefabs/deployable/tier 3 workbench/workbench3.deployed.prefab";
        private const string ResearchTable = "assets/prefabs/deployable/research table/researchtable_deployed.prefab";
        private const string RepairBench = "assets/prefabs/deployable/repair bench/repairbench_deployed.prefab";
        private const string SamSitePrefab = "assets/prefabs/npc/sam_site_turret/sam_site_turret_deployed.prefab";
        private static readonly float[] CrateRadii = { 20f, 40f, 80f, 100f, 120f, 145f };
        private static readonly Vector3[] CratePositions = CreateCratePositions();
        private static readonly string[] BushPrefabs = { Willow, Spicebush, SmallWillow, SmallSpicebush };
        private readonly HashSet<BaseEntity> _scenery = new HashSet<BaseEntity>();
        private readonly List<BaseEntity> _tower = new List<BaseEntity>();
        private readonly HashSet<BaseEntity> _towerBlocks = new HashSet<BaseEntity>();
        private readonly Dictionary<BaseEntity, int> _towerDoors = new Dictionary<BaseEntity, int>();
        private BaseEntity _armadaCrate;
        private bool _armadaClaimed;
        private readonly Dictionary<int, BaseEntity> _crates = new Dictionary<int, BaseEntity>();
        private Timer _refreshTimer;
        private NativeTownData _nativeTown;

        private class NativeTownData
        {
            public string MapName;
            public int BuildingCount;
            public Vector3[] Crates;
            public int WorldSize;
            public float OpeningPvpRadius;
            public float CenterRadius;
            public float[] CrateRotations;
            public uint[] CrateBuildingIds;
        }

        private class Placement
        {
            public string Prefab;
            public Vector3 Position;
            public float Rotation;
            public bool Building;
            public BuildingGrade.Enum Grade = BuildingGrade.Enum.Stone;
        }

        private class Shelter
        {
            public Vector3 Center;
            public float Rotation;
            public int Width;
            public int Depth;
            public float Clearance;
            public BuildingGrade.Enum Grade;
        }

        private void OnServerInitialized()
        {
            if (!string.Equals(ConVar.Server.identity, PreviewIdentity, StringComparison.Ordinal))
            {
                Puts("Arena preview disabled: this is not the round-map preview server.");
                return;
            }
            Uri mapUri;
            bool nativeMap = Uri.TryCreate(ConVar.Server.levelurl, UriKind.Absolute, out mapUri) &&
                (mapUri.AbsolutePath.EndsWith("/lastcircle-town-v1.map", StringComparison.Ordinal) ||
                mapUri.AbsolutePath.EndsWith("/lastcircle-warzone-v2.map", StringComparison.Ordinal) ||
                mapUri.AbsolutePath.EndsWith("/lastcircle-warzone-v3.map", StringComparison.Ordinal) ||
                mapUri.AbsolutePath.EndsWith("/lastcircle-warzone-v4.map", StringComparison.Ordinal));
            if (nativeMap || string.Equals(Environment.GetEnvironmentVariable("LAST_CIRCLE_ARENA_LAYOUT"), "native-town", StringComparison.Ordinal))
            {
                bool v4 = nativeMap && mapUri.AbsolutePath.EndsWith("/lastcircle-warzone-v4.map", StringComparison.Ordinal);
                bool corrected = nativeMap && mapUri.AbsolutePath.EndsWith("/lastcircle-warzone-v3.map", StringComparison.Ordinal);
                bool warzone = corrected || v4 || nativeMap && mapUri.AbsolutePath.EndsWith("/lastcircle-warzone-v2.map", StringComparison.Ordinal);
                _nativeTown = Interface.Oxide.DataFileSystem.ReadObject<NativeTownData>(v4 ? "LastCircleWarzoneV4" :
                    corrected ? "LastCircleWarzoneV3" : warzone ? "LastCircleWarzoneV2" : "LastCircleNativeTown");
                ValidateNativeTown(_nativeTown, ConVar.Server.levelurl);
                if (warzone && TerrainMeta.Size.x != _nativeTown.WorldSize)
                    throw new InvalidOperationException("Warzone loot data requires the matching 6000m world.");
                Puts($"Native town scenery is baked into the map: {_nativeTown.BuildingCount} building sites. Runtime ruins are disabled.");
            }
            else
            {
                BuildCompound();
            }
            RefreshCrates();
            if (_nativeTown != null)
                BuildTower();
            WaterCheck();
            _refreshTimer = timer.Every(300f, RefreshCrates);
        }

        private static void ValidateNativeTown(NativeTownData data, string mapUrl)
        {
            Uri uri;
            bool v4 = data != null && data.MapName == "lastcircle-warzone-v4.map";
            bool corrected = data != null && data.MapName == "lastcircle-warzone-v3.map";
            bool warzone = corrected || v4 || data != null && data.MapName == "lastcircle-warzone-v2.map";
            bool town = data != null && data.MapName == "lastcircle-town-v1.map";
            if ((!warzone && !town) || data.BuildingCount != (v4 ? 24 : warzone ? 12 : 16) ||
                data.Crates == null || data.Crates.Length != 48 ||
                !Uri.TryCreate(mapUrl, UriKind.Absolute, out uri) ||
                !uri.AbsolutePath.EndsWith("/" + data.MapName, StringComparison.Ordinal))
                throw new InvalidOperationException("Native arena requires a matching versioned map URL and loot data.");
            if (warzone && (data.WorldSize != 6000 || data.OpeningPvpRadius != 200f || data.CenterRadius != 250f))
                throw new InvalidOperationException("Warzone dimensions or opening PvP settings are invalid.");
            if ((corrected || v4) && (data.CrateRotations == null || data.CrateRotations.Length != 48 ||
                data.CrateBuildingIds == null || data.CrateBuildingIds.Length != 48))
                throw new InvalidOperationException("Warzone v3/v4 requires matching building IDs and crate rotations.");
            for (int i = 0; i < data.Crates.Length; i++)
            {
                var position = data.Crates[i];
                if (float.IsNaN(position.x) || float.IsInfinity(position.x) || float.IsNaN(position.z) ||
                    float.IsInfinity(position.z) || float.IsNaN(position.y) || float.IsInfinity(position.y) ||
                    (corrected ? position.y < 0f || position.y > 7f : v4 ? position.y < 0f || position.y > 10f : position.y != 0f) ||
                    position.x * position.x + position.z * position.z > (warzone ? 250f * 250f : 400f * 400f))
                    throw new InvalidOperationException($"Native town crate {i} has an invalid position.");
                if ((corrected || v4) && (float.IsNaN(data.CrateRotations[i]) || float.IsInfinity(data.CrateRotations[i]) ||
                    data.CrateRotations[i] < 0f || data.CrateRotations[i] >= 360f || (corrected && data.CrateBuildingIds[i] == 0)))
                    throw new InvalidOperationException($"Native town crate {i} has invalid building metadata.");
                for (int other = 0; other < i; other++)
                    if ((position - data.Crates[other]).sqrMagnitude < (corrected || v4 ? 2.25f : 36f))
                        throw new InvalidOperationException($"Native town crate {i} overlaps another loot position.");
            }
        }

        private static List<Placement> CreateLayout()
        {
            var result = new List<Placement>();
            var random = new System.Random(43127);
            var shelters = CreateShelters();
            foreach (var shelter in shelters)
            {
                float roofCoverage = (float)random.NextDouble() * 0.65f + 0.25f;
                for (int x = 0; x < shelter.Width; x++)
                {
                    for (int z = 0; z < shelter.Depth; z++)
                    {
                        var local = new Vector3((x - (shelter.Width - 1) / 2f) * 3f, 0f, (z - (shelter.Depth - 1) / 2f) * 3f);
                        AddBuildingPiece(result, shelter, Foundation, local, 0f);
                        if (random.NextDouble() < roofCoverage)
                            AddBuildingPiece(result, shelter, Floor, local + Vector3.up * 3f, 0f);
                    }
                }
                for (int side = 0; side < 4; side++)
                {
                    var sideRotation = Quaternion.Euler(0f, side * 90f, 0f);
                    int segments = side % 2 == 0 ? shelter.Width : shelter.Depth;
                    float distance = (side % 2 == 0 ? shelter.Depth : shelter.Width) * 1.5f;
                    int entrance = random.Next(segments);
                    for (int segment = 0; segment < segments; segment++)
                    {
                        bool doorway = side % 2 == 0 && segment == entrance;
                        if (!doorway && random.NextDouble() < 0.18)
                            continue;
                        var local = sideRotation * new Vector3((segment - (segments - 1) / 2f) * 3f, 0f, -distance);
                        string prefab = doorway ? Doorway : random.NextDouble() < 0.4 ? Window : Wall;
                        AddBuildingPiece(result, shelter, prefab, local, side * 90f);
                    }
                }
                if (shelter.Depth >= 3)
                {
                    int doorway = random.Next(shelter.Width);
                    for (int segment = 0; segment < shelter.Width; segment++)
                    {
                        var local = new Vector3((segment - (shelter.Width - 1) / 2f) * 3f, 0f, shelter.Depth % 2 == 0 ? 0f : 1.5f);
                        AddBuildingPiece(result, shelter, segment == doorway ? Doorway : Wall, local, 0f);
                    }
                }
            }
            for (int i = 0; i < 80; i++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 2000 && !placed; attempt++)
                {
                    var position = RandomPoint(random, 170f);
                    if (!CanPlaceDecoration(position, shelters, result, 4f))
                        continue;
                    result.Add(new Placement { Prefab = i % 5 == 0 ? Wall : i % 2 == 0 ? Concrete : Sandbags, Position = position,
                        Rotation = (float)random.NextDouble() * 360f, Building = i % 5 == 0 });
                    placed = true;
                }
                if (!placed)
                    throw new InvalidOperationException("Could not place arena cover with the required clearances.");
            }
            var patches = new List<Vector3>();
            for (int i = 0; i < 32; i++)
                patches.Add(RandomPoint(random, 160f));
            int bushes = 0;
            for (int attempt = 0; attempt < 20000 && bushes < 320; attempt++)
            {
                var position = patches[random.Next(patches.Count)] + RandomPoint(random, 18f);
                if (!CanPlaceDecoration(position, shelters, result, 2f))
                    continue;
                result.Add(new Placement { Prefab = BushPrefabs[random.Next(BushPrefabs.Length)], Position = position,
                    Rotation = (float)random.NextDouble() * 360f });
                bushes++;
            }
            if (bushes != 320)
                throw new InvalidOperationException("Could not place all arena bushes with the required clearances.");
            return result;
        }

        private static List<Shelter> CreateShelters()
        {
            var random = new System.Random(71339);
            var result = new List<Shelter>();
            for (int i = 0; i < ShelterCount; i++)
            {
                int width = i % 5 == 0 ? 5 : i % 5 == 1 ? 4 : i % 5 == 2 ? 3 : 2;
                int depth = width >= 5 ? 4 : width >= 3 ? 3 : random.Next(2, 4);
                float clearance = Mathf.Sqrt(width * width + depth * depth) * 1.5f + 2f;
                bool placed = false;
                for (int attempt = 0; attempt < 4000 && !placed; attempt++)
                {
                    var position = RandomPoint(random, 165f - clearance);
                    if (Mathf.Abs(position.x) < clearance + 7f || Mathf.Abs(position.z) < clearance + 7f ||
                        position.sqrMagnitude < (clearance + 12f) * (clearance + 12f))
                        continue;
                    int quadrant = (position.x > 0 ? 1 : 0) + (position.z > 0 ? 2 : 0);
                    if (quadrant != i % 4)
                        continue;
                    bool blocked = false;
                    foreach (var other in result)
                        if ((position - other.Center).sqrMagnitude < (clearance + other.Clearance + 7f) * (clearance + other.Clearance + 7f))
                            blocked = true;
                    foreach (var crate in CratePositions)
                        if ((position - crate).sqrMagnitude < (clearance + 5f) * (clearance + 5f))
                            blocked = true;
                    if (blocked)
                        continue;
                    result.Add(new Shelter { Center = position, Width = width, Depth = depth, Clearance = clearance,
                        Rotation = (float)random.NextDouble() * 360f,
                        Grade = width == 2 ? BuildingGrade.Enum.Wood : width == 5 ? BuildingGrade.Enum.Metal : BuildingGrade.Enum.Stone });
                    placed = true;
                }
                if (!placed)
                    throw new InvalidOperationException($"Could not place arena building {i} without blocking lanes or loot.");
            }
            return result;
        }

        private static Vector3 RandomPoint(System.Random random, float radius)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * radius;
            return new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
        }

        private static bool CanPlaceDecoration(Vector3 position, List<Shelter> shelters, List<Placement> placements, float clearance)
        {
            if (position.sqrMagnitude < 144f || position.sqrMagnitude > 175f * 175f ||
                Mathf.Abs(position.x) < 7f + clearance || Mathf.Abs(position.z) < 7f + clearance)
                return false;
            foreach (var shelter in shelters)
                if ((position - shelter.Center).sqrMagnitude < (shelter.Clearance + clearance) * (shelter.Clearance + clearance))
                    return false;
            foreach (var crate in CratePositions)
                if ((position - crate).sqrMagnitude < 25f)
                    return false;
            foreach (var placement in placements)
                if ((position - new Vector3(placement.Position.x, 0f, placement.Position.z)).sqrMagnitude < clearance * clearance)
                    return false;
            return true;
        }

        private static void AddBuildingPiece(List<Placement> result, Shelter shelter, string prefab, Vector3 local, float rotation)
        {
            result.Add(new Placement { Prefab = prefab, Position = shelter.Center + Quaternion.Euler(0f, shelter.Rotation, 0f) * local,
                Rotation = shelter.Rotation + rotation, Building = true, Grade = shelter.Grade });
        }

        private static Vector3[] CreateCratePositions()
        {
            var random = new System.Random(90217);
            var result = new Vector3[48];
            for (int i = 0; i < result.Length; i++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 2000 && !placed; attempt++)
                {
                    float radius = CrateRadii[i / 8] + (float)random.NextDouble() * 14f - 7f;
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    var position = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    if (Mathf.Abs(position.x) < 7f || Mathf.Abs(position.z) < 7f)
                        continue;
                    bool blocked = false;
                    for (int other = 0; other < i; other++)
                        if ((position - result[other]).sqrMagnitude < 36f)
                            blocked = true;
                    if (blocked)
                        continue;
                    result[i] = position;
                    placed = true;
                }
                if (!placed)
                    throw new InvalidOperationException($"Could not place arena crate {i} with sufficient clearance.");
            }
            return result;
        }

        private static Vector3 GetCratePosition(int index)
        {
            return CratePositions[index];
        }

        private void BuildCompound()
        {
            var layout = CreateLayout();
            var checkedPrefabs = new HashSet<string>();
            foreach (var placement in layout)
            {
                if (checkedPrefabs.Add(placement.Prefab) && GameManager.server.FindPrefab(placement.Prefab) == null)
                    throw new InvalidOperationException($"Arena prefab missing: {placement.Prefab}");
            }
            foreach (var placement in layout)
            {
                var position = placement.Position;
                float height = TerrainMeta.HeightMap.GetHeight(position);
                if (height <= TerrainMeta.WaterMap.GetHeight(position) + 1f)
                    throw new InvalidOperationException($"Arena scenery is underwater at {position}.");
                position.y += height + (placement.Building ? 0.3f : 0.05f);
                var entity = GameManager.server.CreateEntity(placement.Prefab, position, Quaternion.Euler(0f, placement.Rotation, 0f));
                if (entity == null)
                    throw new InvalidOperationException($"Could not create arena scenery: {placement.Prefab}");
                var block = entity as BuildingBlock;
                if (placement.Building && block == null)
                {
                    entity.Kill();
                    throw new InvalidOperationException($"Arena construction prefab is not a building block: {placement.Prefab}");
                }
                entity.enableSaving = false;
                _scenery.Add(entity);
                if (block != null)
                {
                    block.grounded = true;
                }
                entity.Spawn();
                if (block != null)
                {
                    block.SetGrade(placement.Grade);
                    block.health = block.MaxHealth();
                    block.UpdateSkin();
                }
            }
            int bushes = layout.FindAll(placement => Array.IndexOf(BushPrefabs, placement.Prefab) >= 0).Count;
            Puts($"Central compound spawned: {_scenery.Count}/{layout.Count} scenery pieces, {ShelterCount} ruined buildings, {bushes} bushes.");
        }

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            // Tower walls/floors/roof and its Armada crate are indestructible; the doors are not
            // in _towerBlocks, so they remain the only way in.
            if (_towerBlocks.Contains(entity))
                return true;
            return _scenery.Contains(entity) ? (object)true : null;
        }

        private object OnBuildingBlockDemolish(BuildingBlock block, BasePlayer player)
        {
            return block != null && _towerBlocks.Contains(block) ? (object)true : null;
        }

        // BetterLoot calls this hook before it populates a container: a non-null return skips it.
        // Our 48 arena crates and the Armada cache are filled explicitly by this plugin - never re-roll them.
        private object ShouldBLPopulate_Container(object netId)
        {
            if (netId == null) return null;
            var s = netId.ToString();
            if (_armadaCrate != null && _armadaCrate.net != null && _armadaCrate.net.ID.Value.ToString() == s)
            {
                Puts($"BetterLoot populate blocked for the Armada crate {s}");
                return false;
            }
            foreach (var kv in _crates)
                if (kv.Value != null && kv.Value.net != null && kv.Value.net.ID.Value.ToString() == s)
                    return false;
            return null;
        }

        [ConsoleCommand("lastcircle.watercheck")]
        private void ConsoleWaterCheck(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            WaterCheck();
            arg.ReplyWith("watercheck written");
        }

        private void WaterCheck()
        {
            int samples = 0, wet = 0;
            float maxDepth = 0f, minW = float.MaxValue, maxW = float.MinValue;
            var examples = new List<string>();
            for (float z = -2500f; z <= 2500f; z += 50f)
            for (float x = -2500f; x <= 2500f; x += 50f)
            {
                var d = Mathf.Sqrt(x * x + z * z);
                if (d > 2500f) continue;
                var p = new Vector3(x, 0f, z);
                samples++;
                var h = TerrainMeta.HeightMap.GetHeight(p);
                var w = TerrainMeta.WaterMap.GetHeight(p);
                if (w < minW) minW = w;
                if (w > maxW) maxW = w;
                if (w > h + 0.05f)
                {
                    wet++;
                    if (w - h > maxDepth) maxDepth = w - h;
                    if (examples.Count < 12) examples.Add($"({x:0},{z:0}) r={d:0} h={h:0.0} w={w:0.0}");
                }
            }
            Puts($"watercheck: {samples} samples, {wet} water-above-ground, waterMin={minW:0.0} waterMax={maxW:0.0} maxDepth={maxDepth:0.0}");
            foreach (var e in examples) Puts("watercheck wet: " + e);
        }

        [ConsoleCommand("lastcircle.lootnear")]
        private void ConsoleLootNear(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            var found = 0;
            foreach (var ent in BaseNetworkable.serverEntities)
            {
                var lc = ent as LootContainer;
                if (lc == null || lc.IsDestroyed) continue;
                var p = lc.transform.position;
                if (p.x * p.x + p.z * p.z > 2500f) continue;
                var inv = lc.inventory;
                var items = new List<string>();
                if (inv != null)
                    foreach (var it in inv.itemList) items.Add($"{it.info.shortname} x{it.amount}");
                Puts($"lootnear: {lc.ShortPrefabName} at ({p.x:0.0},{p.y:0.00},{p.z:0.0}) items={inv?.itemList.Count ?? -1} [{string.Join(", ", items)}]");
                found++;
            }
            Puts($"lootnear: {found} loot containers within 50 m of centre");
            var top = 0;
            foreach (var ent in BaseNetworkable.serverEntities)
            {
                if (ent == null) continue;
                var p = ent.transform.position;
                if (p.y < 135f || p.x * p.x + p.z * p.z > 20f) continue;
                Puts($"topnear: {ent.GetType().Name} {ent.ShortPrefabName} at ({p.x:0.0},{p.y:0.00},{p.z:0.0})");
                top++;
            }
            Puts($"topnear: {top} entities on the top floor");
            arg.ReplyWith("lootnear written");
        }

        [ConsoleCommand("lastcircle.armada")]
        private void ConsoleArmada(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            var loot = _armadaCrate as LootContainer;
            if (loot == null) { Puts("armada: crate is null/not loot"); arg.ReplyWith("armada null"); return; }
            var inv = loot.inventory;
            if (inv == null) { Puts("armada: inventory null"); arg.ReplyWith("armada inv null"); return; }
            var parts = new List<string>();
            foreach (var item in inv.itemList)
                parts.Add($"{item.info.shortname} x{item.amount}");
            Puts("armada contents: " + string.Join(", ", parts));
            arg.ReplyWith("armada written");
        }

        [ConsoleCommand("lastcircle.tower")]
        private void ConsoleTowerCommand(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            Puts($"Tower: {_tower.Count} entities, {_towerBlocks.Count} blocks, {_towerDoors.Count} doors, armada={(_armadaCrate == null ? "null" : (_armadaCrate.IsDestroyed ? "destroyed" : "alive"))}");
            foreach (var kv in _towerDoors)
            {
                var d = kv.Key;
                if (d == null) { Puts($"door floor {kv.Value}: null entry"); continue; }
                if (d.IsDestroyed) { Puts($"door floor {kv.Value}: DESTROYED"); continue; }
                var c = d as BaseCombatEntity;
                Puts($"door floor {kv.Value}: alive hp={(c != null ? c.health : -1f):0}/{(c != null ? c.MaxHealth() : 0f):0} pos={d.transform.position.x:0.0},{d.transform.position.y:0.0},{d.transform.position.z:0.0}");
            }
            var near = 0;
            foreach (var ent in BaseNetworkable.serverEntities)
            {
                var door = ent as Door;
                if (door != null && door.transform.position.magnitude < 20f)
                {
                    near++;
                    Puts($"near door: {door.ShortPrefabName} hp={door.health:0} pos={door.transform.position.x:0.0},{door.transform.position.y:0.0},{door.transform.position.z:0.0}");
                }
            }
            Puts($"Doors within 20 m of centre: {near}");
            arg.ReplyWith("Tower report written to the log.");
        }

        [ConsoleCommand("lastcircle.sockets")]
        private void ConsoleSockets(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            if (arg.Args == null || arg.Args.Length < 1) { arg.ReplyWith("Usage: lastcircle.sockets <prefab-path>"); return; }
            var path = arg.Args[0].ToString();
            var go = GameManager.server.FindPrefab(path);
            if (go == null) { arg.ReplyWith("prefab not found: " + path); return; }
            var ent = go.GetComponent<BaseEntity>();
            if (ent == null) { arg.ReplyWith("no BaseEntity on prefab"); return; }
            var pid = ent.prefabID;
            Puts($"sockets of {path} (prefabID={pid}):");
            var sockets = PrefabAttribute.server.FindAll<Socket_Base>(pid);
            if (sockets != null)
                foreach (var sk in sockets)
                    Puts($"  socket '{sk.socketName}' pos={sk.position.x:0.00},{sk.position.y:0.00},{sk.position.z:0.00} rot={sk.rotation.eulerAngles.x:0},{sk.rotation.eulerAngles.y:0},{sk.rotation.eulerAngles.z:0} male={sk.male} female={sk.female}");
            Puts($"  total {sockets?.Length ?? 0} sockets");
            arg.ReplyWith("sockets written");
        }

        [ConsoleCommand("lastcircle.lighttest")]
        private void ConsoleLightTest(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            float x = 30f, z = 30f, yaw = 0f;
            if (arg.Args != null && arg.Args.Length >= 3)
            {
                float.TryParse(arg.Args[0].ToString(), out x);
                float.TryParse(arg.Args[1].ToString(), out z);
                float.TryParse(arg.Args[2].ToString(), out yaw);
            }
            var pos = new Vector3(x, TerrainMeta.HeightMap.GetHeight(new Vector3(x, 0f, z)) + 1.2f, z);
            var ent = GameManager.server.CreateEntity("assets/prefabs/deployable/search light/searchlight.deployed.prefab", pos, Quaternion.Euler(0f, yaw, 0f));
            if (ent == null) { arg.ReplyWith("create failed"); return; }
            ent.enableSaving = false;
            ent.Spawn();
            ent.SetFlag(BaseEntity.Flags.On, true);
            ent.SendNetworkUpdate();
            Puts($"lighttest searchlight spawned at {x},{z} yaw={yaw} on={ent.HasFlag(BaseEntity.Flags.On)} type={ent.GetType().Name}");
            arg.ReplyWith("lighttest spawned");
        }

        [ConsoleCommand("lastcircle.prefabbounds")]
        private void ConsolePrefabBounds(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            if (arg.Args == null || arg.Args.Length < 1) { arg.ReplyWith("Usage: lastcircle.prefabbounds <prefab-path|prefab-id>"); return; }
            var raw = arg.Args[0].ToString().Trim();
            uint numericId;
            if (uint.TryParse(raw, out numericId))
            {
                var mapped = StringPool.Get(numericId);
                Puts($"prefabbounds id {numericId} -> StringPool '{mapped ?? "(null)"}'");
                if (!string.IsNullOrEmpty(mapped)) raw = mapped;
            }
            var path = raw;
            var go = GameManager.server.FindPrefab(path);
            if (go == null) { Puts("prefabbounds: prefab not found: " + path); arg.ReplyWith("prefab not found: " + path); return; }
            var pos = new Vector3(2000f, 400f, 2000f);
            BaseEntity ent = GameManager.server.CreateEntity(path, pos, Quaternion.identity);
            GameObject root;
            if (ent != null)
            {
                ent.enableSaving = false;
                ent.Spawn();
                root = ent.gameObject;
            }
            else
            {
                root = UnityEngine.Object.Instantiate(go, pos, Quaternion.identity);
            }
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            var used = 0;
            foreach (var r in renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                var b = r.bounds;
                min = Vector3.Min(min, b.min);
                max = Vector3.Max(max, b.max);
                used++;
            }
            if (used > 0)
            {
                var s = max - min;
                var c = (min + max) * 0.5f - pos;
                Puts($"prefabbounds {path}: ent={(ent == null ? "null" : ent.GetType().Name)} prefabID={(ent == null ? 0u : ent.prefabID)} renderers={used} size=({s.x:0.00},{s.y:0.00},{s.z:0.00}) centerRel=({c.x:0.00},{c.y:0.00},{c.z:0.00}) minY={min.y - pos.y:0.00} maxY={max.y - pos.y:0.00} minRel=({min.x - pos.x:0.00},{min.y - pos.y:0.00},{min.z - pos.z:0.00}) maxRel=({max.x - pos.x:0.00},{max.y - pos.y:0.00},{max.z - pos.z:0.00})");
            }
            else
            {
                Puts($"prefabbounds {path}: no renderers found (ent={(ent == null ? "null" : ent.GetType().Name)})");
            }
            if (ent != null) ent.Kill();
            else UnityEngine.Object.Destroy(root);
            arg.ReplyWith("prefabbounds written");
        }

        [ConsoleCommand("lastcircle.monumentbounds")]
        private void ConsoleMonumentBounds(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            if (arg.Args == null || arg.Args.Length < 1) { arg.ReplyWith("Usage: lastcircle.monumentbounds <name substring>"); return; }
            var key = arg.Args[0].ToString().Trim().ToLowerInvariant();
            if (TerrainMeta.Path == null || TerrainMeta.Path.Monuments == null) { arg.ReplyWith("no monument list"); return; }
            var found = 0;
            foreach (var m in TerrainMeta.Path.Monuments)
            {
                if (m == null || string.IsNullOrEmpty(m.name)) continue;
                if (!m.name.ToLowerInvariant().Contains(key)) continue;
                var pos = m.transform.position;
                var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                var used = 0;
                foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r is ParticleSystemRenderer) continue;
                    var b = r.bounds;
                    min = Vector3.Min(min, b.min);
                    max = Vector3.Max(max, b.max);
                    used++;
                }
                var th = TerrainMeta.HeightMap.GetHeight(pos);
                if (used == 0) { Puts($"monumentbounds {m.name}: no renderers, at ({pos.x:0.0},{pos.y:0.00},{pos.z:0.0}) terrain={th:0.00} dy={pos.y - th:0.00}"); found++; continue; }
                var sz = max - min;
                var c = (min + max) * 0.5f - pos;
                Puts($"monumentbounds {m.name} at ({pos.x:0.0},{pos.y:0.00},{pos.z:0.0}) renderers={used} size=({sz.x:0.00},{sz.y:0.00},{sz.z:0.00}) centerRel=({c.x:0.00},{c.y:0.00},{c.z:0.00}) minY={min.y - pos.y:0.00} maxY={max.y - pos.y:0.00} minRel=({min.x - pos.x:0.00},{min.y - pos.y:0.00},{min.z - pos.z:0.00}) maxRel=({max.x - pos.x:0.00},{max.y - pos.y:0.00},{max.z - pos.z:0.00})");
                found++;
            }
            Puts($"monumentbounds '{key}': {found} matches");
            arg.ReplyWith("monumentbounds written");
        }

        [ConsoleCommand("lastcircle.ringscan")]
        private void ConsoleRingScan(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            if (arg.Args == null || arg.Args.Length < 4) { arg.ReplyWith("Usage: lastcircle.ringscan <cx> <cz> <r0> <r1>"); return; }
            float cx, cz, r0, r1;
            if (!float.TryParse(arg.Args[0].ToString(), out cx) || !float.TryParse(arg.Args[1].ToString(), out cz) ||
                !float.TryParse(arg.Args[2].ToString(), out r0) || !float.TryParse(arg.Args[3].ToString(), out r1)) { arg.ReplyWith("bad numbers"); return; }
            for (var i = 0; i < 24; i++)
            {
                double ang = i * 15.0 * Math.PI / 180.0;
                var ok = new List<string>();
                for (float r = r0; r <= r1 + 0.01f; r += 1f)
                {
                    float x = cx + (float)Math.Cos(ang) * r, z = cz + (float)Math.Sin(ang) * r;
                    RaycastHit hit;
                    if (!Physics.Raycast(new Vector3(x, 130f, z), Vector3.down, out hit, 60f, Rust.Layers.Mask.World | Rust.Layers.Mask.Terrain, QueryTriggerInteraction.Ignore))
                        continue;
                    if (hit.normal.y >= 0.9f && hit.point.y < 97f)
                        ok.Add(r.ToString("0"));
                }
                Puts($"ringscan ang={i * 15} valid=[{string.Join(",", ok)}]");
            }
            arg.ReplyWith("ringscan written");
        }

        [ConsoleCommand("lastcircle.doorbreak")]
        private void ConsoleDoorBreak(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            var floor = 0;
            if (arg.Args != null && arg.Args.Length > 0) int.TryParse(arg.Args[0].ToString(), out floor);
            foreach (var kv in new List<KeyValuePair<BaseEntity, int>>(_towerDoors))
            {
                if (floor != 0 && kv.Value != floor) continue;
                var d = kv.Key as BaseCombatEntity;
                if (d == null || d.IsDestroyed) continue;
                Puts($"doorbreak: killing floor {kv.Value} door at {d.transform.position.x:0.0},{d.transform.position.y:0.0},{d.transform.position.z:0.0}");
                d.Die();
            }
            arg.ReplyWith("doorbreak done");
        }

        [ConsoleCommand("lastcircle.doorclose")]
        private void ConsoleDoorClose(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            var mode = arg.Args != null && arg.Args.Length > 0 ? arg.Args[0].ToString() : "cycle";
            foreach (var kv in _towerDoors)
            {
                var d = kv.Key as Door;
                if (d == null || d.IsDestroyed) continue;
                if (mode == "open") d.SetOpen(true, true);
                else if (mode == "close") d.SetOpen(false, true);
                else { d.SetOpen(true, true); d.SetOpen(false, true); }
            }
            Puts("door command sent: " + mode);
            arg.ReplyWith("door close cycle sent");
        }

        [ConsoleCommand("lastcircle.towerblocks")]
        private void ConsoleTowerBlocks(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            var i = 0;
            foreach (var b in _towerBlocks)
            {
                if (b == null || b.IsDestroyed) { Puts($"block[{i}] DESTROYED"); i++; continue; }
                var e = b.transform.eulerAngles;
                var p = b.transform.position;
                var bb = b as BuildingBlock;
                Puts($"block[{i}] {b.ShortPrefabName} pos={p.x:0.00},{p.y:0.00},{p.z:0.00} yaw={e.y:0} grade={(bb != null ? bb.grade.ToString() : "-")}");
                i++;
            }
            arg.ReplyWith("block dump written");
        }

        private readonly List<BaseEntity> _probes = new List<BaseEntity>();

        [ConsoleCommand("lastcircle.probe")]
        private void ConsoleProbe(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            if (arg.Args == null || arg.Args.Length < 4) { arg.ReplyWith("Usage: lastcircle.probe <x> <z> <yaw> <prefab>"); return; }
            float x, z, yaw;
            if (!float.TryParse(arg.Args[0].ToString(), out x) || !float.TryParse(arg.Args[1].ToString(), out z) || !float.TryParse(arg.Args[2].ToString(), out yaw)) { arg.ReplyWith("bad numbers"); return; }
            var prefab = arg.Args[3].ToString();
            var pos = new Vector3(x, TerrainMeta.HeightMap.GetHeight(new Vector3(x, 0f, z)) + 0.3f, z);
            var ent = GameManager.server.CreateEntity(prefab, pos, Quaternion.Euler(0f, yaw, 0f));
            if (ent == null) { arg.ReplyWith("create failed " + prefab); return; }
            ent.enableSaving = false;
            var bb = ent as BuildingBlock;
            if (bb != null) bb.grounded = true;
            ent.Spawn();
            if (bb != null) { bb.SetGrade(BuildingGrade.Enum.TopTier); bb.health = bb.MaxHealth(); bb.UpdateSkin(); }
            _probes.Add(ent);
            var rb = ent.bounds;
            Puts($"probe {prefab} at {pos.x:0.0},{pos.y:0.00},{pos.z:0.0} yaw={yaw} bounds={rb.size.x:0.00},{rb.size.y:0.00},{rb.size.z:0.00}");
            arg.ReplyWith("probe spawned");
        }

        [ConsoleCommand("lastcircle.probeclear")]
        private void ConsoleProbeClear(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            foreach (var e in _probes)
                if (e != null && !e.IsDestroyed) e.Kill();
            Puts($"probes cleared: {_probes.Count}");
            _probes.Clear();
            arg.ReplyWith("probes cleared");
        }

        [ConsoleCommand("lastcircle.yscan")]
        private void ConsoleYScan(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null) { arg.ReplyWith("Server console only."); return; }
            if (arg.Args == null || arg.Args.Length < 2) { arg.ReplyWith("Usage: lastcircle.yscan <x> <z>"); return; }
            float x, z;
            if (!float.TryParse(arg.Args[0].ToString(), out x) || !float.TryParse(arg.Args[1].ToString(), out z)) { arg.ReplyWith("bad numbers"); return; }
            var hits = Physics.RaycastAll(new Vector3(x, 250f, z), Vector3.down, 200f, Rust.Layers.Mask.World | Rust.Layers.Mask.Terrain | Rust.Layers.Mask.Construction, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));
            Puts($"yscan ({x:0.0},{z:0.0}): {hits.Length} hits");
            for (var i = 0; i < hits.Length && i < 40; i++)
                Puts($"  y={hits[i].point.y:0.00} {hits[i].collider.name}");
            arg.ReplyWith("yscan done");
        }

        private void OnEntityKill(BaseNetworkable entity)
        {
            var killedBlock = entity as BaseEntity;
            if (killedBlock != null && _towerBlocks.Contains(killedBlock))
                Puts($"tower piece KILLED: {entity.ShortPrefabName}");
            var door = entity as Door;
            if (door == null)
                return;
            var p = door.transform.position;
            if (new Vector2(p.x, p.z).magnitude < 20f) // horizontal only: p.magnitude includes y (~95) and never matched
                Puts($"tower-area door KILLED: {door.ShortPrefabName} pos={p.x:0.0},{p.y:0.0},{p.z:0.0} isInTowerDoors={_towerDoors.ContainsKey(door)}");
        }

        private void OnEntityDeath(BaseCombatEntity entity, HitInfo info)
        {
            if (entity == null)
                return;
            int floor;
            if (_towerDoors.TryGetValue(entity, out floor))
            {
                _towerDoors.Remove(entity);
                Interface.CallHook("LastCircleAnnounce", $"A DOOR AT THE TOWER HAS BEEN DESTROYED — FLOOR {floor}");
            }
        }

        private void OnLootEntity(BasePlayer player, BaseEntity entity)
        {
            if (_armadaClaimed || player == null || entity == null || entity != _armadaCrate)
                return;
            _armadaClaimed = true;
            Interface.CallHook("LastCircleAnnounce", "THE ARMADA HAS BEEN CLAIMED BY " + player.displayName);
        }

        private void RefreshCrates()
        {
            for (int i = 0; i < 48; i++)
            {
                BaseEntity existing;
                if (_crates.TryGetValue(i, out existing) && existing != null && !existing.IsDestroyed)
                    continue;

                var position = _nativeTown == null ? GetCratePosition(i) : _nativeTown.Crates[i];
                float height = TerrainMeta.HeightMap.GetHeight(position);
                if (height <= TerrainMeta.WaterMap.GetHeight(position) + 1f)
                {
                    PrintError($"Arena crate {i} is underwater; skipping this position.");
                    continue;
                }
                bool v4 = _nativeTown != null && _nativeTown.MapName == "lastcircle-warzone-v4.map";
                bool corrected = _nativeTown != null && _nativeTown.MapName == "lastcircle-warzone-v3.map";
                Quaternion rotation = Quaternion.Euler(0f, corrected || v4 ? _nativeTown.CrateRotations[i] : 0f, 0f);
                if (corrected || v4)
                {
                    position.y += height;
                    RaycastHit hit;
                    bool gotHit = Physics.Raycast(position + Vector3.up * 0.75f, Vector3.down, out hit, 1.5f,
                        Rust.Layers.Mask.World | Rust.Layers.Mask.Terrain, QueryTriggerInteraction.Ignore);
                    if (!gotHit || hit.normal.y < 0.9f)
                    {
                        PrintError($"Arena crate {i} has no walkable surface at its authored floor height (y={position.y:0.00} hit={(gotHit ? hit.collider.name + "@" + hit.point.y.ToString("0.00") + " ny=" + hit.normal.y.ToString("0.00") : "none")}).");
                        continue;
                    }
                    position.y = hit.point.y + 0.15f;
                }
                else
                    position.y = height + 0.2f;
                // Loot quality: V3 uses a radius rule; V4 uses the sorted index (first 8 = elite).
                var radial = Mathf.Sqrt(position.x * position.x + position.z * position.z);
                var prefab = v4 ? (i < 8 ? EliteCrate : BasicCrate) : (radial <= 90f ? EliteCrate : BasicCrate);
                var entity = GameManager.server.CreateEntity(prefab, position, rotation) as LootContainer;
                if (entity == null)
                {
                    PrintError($"Could not create arena crate {i}.");
                    continue;
                }
                entity.enableSaving = false;
                if (i >= 8 && i < 32)
                {
                    entity.initialLootSpawn = false;
                    entity.minSecondsBetweenRefresh = 0f;
                    entity.maxSecondsBetweenRefresh = 0f;
                }
                entity.Spawn();
                _crates[i] = entity;
                if (i >= 8 && i < 32)
                {
                    FillSupplies(entity, i);
                }
            }
            Puts($"Round-map arena loot checked: {_crates.Count} crate positions.");
        }

        private void FillSupplies(LootContainer crate, int index)
        {
            var inventory = crate.inventory;
            if (inventory == null)
                throw new InvalidOperationException($"Arena supply crate {index} has no inventory.");
            foreach (var item in new List<Item>(inventory.itemList))
                item.Remove();
            inventory.capacity = Math.Max(inventory.capacity, 6);
            if (index < 16)
            {
                var v = index % 4;
                if (v == 0) { AddItem(inventory, "smg.uzi", 1); AddItem(inventory, "ammo.pistol", 48); }
                else if (v == 1) { AddItem(inventory, "shotgun.pump", 1); AddItem(inventory, "ammo.shotgun", 24); }
                else if (v == 2) { AddItem(inventory, "rifle.bolt", 1); AddItem(inventory, "ammo.rifle", 20); }
                else { AddItem(inventory, "revolver.hc", 1); AddItem(inventory, "ammo.pistol", 24); }
                AddItem(inventory, "bandage", 2);
                AddItem(inventory, "scrap", 25);
            }
            else if (index < 24)
            {
                AddItem(inventory, "syringe.medical", 2);
                AddItem(inventory, "bandage", 3);
                AddItem(inventory, "cloth", 30);
                AddItem(inventory, "scrap", 10);
                if (index % 2 == 0) AddItem(inventory, "largemedkit", 1);
            }
            else
            {
                AddItem(inventory, "can.beans", 2);
                AddItem(inventory, "chocolate", 2);
                AddItem(inventory, "granolabar", 2);
                AddItem(inventory, "can.tuna", 1);
                AddItem(inventory, "scrap", 5);
            }
        }

        private void AddItem(ItemContainer inventory, string shortname, int amount)
        {
            var item = ItemManager.CreateByName(shortname, amount);
            if (item == null)
                throw new InvalidOperationException($"Arena loot item missing: {shortname}");
            if (!item.MoveToContainer(inventory))
            {
                item.Remove();
                throw new InvalidOperationException($"Could not insert arena loot item: {shortname}");
            }
        }

        private void BuildTower()
        {
            if (_tower.Count > 0)
                return;
            var ground = TerrainMeta.HeightMap.GetHeight(Vector3.zero);
            var y0 = ground + 0.3f;

            // 3x3 foundations on the map centre: 9x9 m footprint.
            var cells = new List<Vector2>();
            for (var ix = -1; ix <= 1; ix++)
                for (var iz = -1; iz <= 1; iz++)
                    cells.Add(new Vector2(ix * 3f, iz * 3f));
            foreach (var c in cells)
                SpawnTowerBlock(Foundation, new Vector3(c.x, y0, c.y), 0f);

            // 15 storeys (levels 0..14): armoured perimeter walls. Top storey = windows + armoured bars.
            // Ground-floor entrance: south side, middle segment.
            for (var level = 0; level < 15; level++)
            {
                var y = y0 + level * 3f;
                for (var side = 0; side < 4; side++)
                {
                    var sideRotation = Quaternion.Euler(0f, side * 90f, 0f);
                    var wallYaw = side * 90f + 90f; // block prefabs run along local Z; +90 turns the face onto the side line
                    for (var segment = 0; segment < 3; segment++)
                    {
                        var local = sideRotation * new Vector3((segment - 1f) * 3f, 0f, -4.5f);
                        var pos = new Vector3(local.x, y, local.z);
                        if (level == 0 && side == 0 && segment == 1)
                        {
                            SpawnTowerBlock(TowerDoorFrame, pos, wallYaw);
                            // the door's 'doorway' male socket sits at (0,1,0)/(90,90,0) - the same pose as wall.frame's
                            // door-dressing female socket, so the door takes the frame's full transform (same yaw).
                            SpawnTowerDoor(pos, wallYaw, 1);
                        }
                        else if (level == 14)
                        {
                            SpawnTowerBlock(Window, pos, wallYaw);
                            SpawnWindowBars(pos + Vector3.up, wallYaw); // bars socket is 1 m below the window socket
                        }
                        else
                            SpawnTowerBlock(Wall, pos, wallYaw);
                    }
                }
            }

            // Stair shafts (L-shaped stair 3x1 blocks, one 3x3 cell each):
            //   levels 0-4   shaft A (3,3)   yaw 270 -> enter across the -X edge, top landing touches the -Z edge
            //   levels 5-9   shaft B (-3,-3) yaw 90  -> enter across the +X edge, top landing touches the +Z edge
            //   levels 10-13 shaft C (3,-3)  yaw 0   -> enter across the +Z edge, top landing touches the -X edge
            var shaftA = new Vector2(3f, 3f);
            var shaftB = new Vector2(-3f, -3f);
            var shaftC = new Vector2(3f, -3f);
            for (var level = 0; level <= 4; level++)
                SpawnTowerBlock(TowerStairs, new Vector3(shaftA.x, y0 + level * 3f, shaftA.y), 270f);
            for (var level = 5; level <= 9; level++)
                SpawnTowerBlock(TowerStairs, new Vector3(shaftB.x, y0 + level * 3f, shaftB.y), 90f);
            for (var level = 10; level <= 13; level++)
                SpawnTowerBlock(TowerStairs, new Vector3(shaftC.x, y0 + level * 3f, shaftC.y), 0f);

            // Floors: every cell except the live stair shaft (levels 1..13); levels 14-15 are solid (top floor + roof).
            // Only the level where a stair arrives is left open (hole to step off the top landing into).
            // Everywhere else the shaft cell gets a floor tile too - the stair stands on it (no void under the stairs).
            for (var level = 1; level <= 15; level++)
            {
                var y = y0 + level * 3f;
                foreach (var c in cells)
                {
                    if (level >= 1 && level <= 5 && c == shaftA) continue;    // stair A stack + arrival hole at 5
                    if (level >= 6 && level <= 10 && c == shaftB) continue;   // stair B stack (floor at its base, level 5)
                    if (level >= 11 && level <= 14 && c == shaftC) continue;  // stair C stack (floor at its base, level 10)
                    SpawnTowerBlock(Floor, new Vector3(c.x, y, c.y), 0f);
                }
            }

            // Two internal stair doors: level 5 (gate into shaft B) and level 10 (gate into shaft C).
            var y5 = y0 + 15f;
            SpawnTowerBlock(TowerDoorFrame, new Vector3(0f, y5, -1.5f), 90f);   // partition along X
            SpawnTowerDoor(new Vector3(0f, y5, -1.5f), 90f, 6);
            SpawnTowerBlock(Wall, new Vector3(3f, y5, -1.5f), 90f);
            SpawnTowerBlock(Wall, new Vector3(-3f, y5, -1.5f), 90f);  // closes the gap over stair shaft B

            var y10 = y0 + 30f;
            SpawnTowerBlock(TowerDoorFrame, new Vector3(1.5f, y10, 0f), 0f);    // partition along Z
            SpawnTowerDoor(new Vector3(1.5f, y10, 0f), 0f, 11);
            SpawnTowerBlock(Wall, new Vector3(1.5f, y10, 3f), 0f);
            SpawnTowerBlock(Wall, new Vector3(1.5f, y10, -3f), 0f);   // closes the gap over stair shaft C

            // One static (always-lit) lantern per storey so the tower interior is not pitch dark.
            // Wall torches: 4 per floor, one at the centre of each wall; none on the top floor (level 14).
            for (var level = 0; level < 14; level++)
            {
                var ly = y0 + level * 3f + 1.6f;
                if (level == 0)
                    SpawnTowerLight(new Vector3(0f, y0 + 2.55f, -4.42f), 0f); // south = entrance lintel above the doorway
                else
                    SpawnTowerLight(new Vector3(0f, ly, -4.42f), 0f);
                SpawnTowerLight(new Vector3(0f, ly, 4.42f), 180f);
                SpawnTowerLight(new Vector3(4.42f, ly, 0f), 270f);
                SpawnTowerLight(new Vector3(-4.42f, ly, 0f), 90f);
            }

            SpawnArmadaCache(new Vector3(0f, y0 + 42.2f, 0f));
            SpawnTowerBenefits();
            SpawnTowerSam();
            Puts($"Centre tower built: {_tower.Count} pieces.");
        }

        private readonly List<BaseEntity> _towerFurniture = new List<BaseEntity>();

        private void SpawnTowerProp(string prefab, Vector3 position, float yaw)
        {
            var entity = GameManager.server.CreateEntity(prefab, position, Quaternion.Euler(0f, yaw, 0f));
            if (entity == null) { PrintError($"Could not create tower prop {prefab}"); return; }
            entity.enableSaving = false;
            entity.Spawn();
            _tower.Add(entity);
            _towerFurniture.Add(entity);
        }

        // Top-floor benefits: workbench 3, research table, repair bench (Armada crate stays in the middle).
        private void SpawnTowerBenefits()
        {
            var y = TerrainMeta.HeightMap.GetHeight(Vector3.zero) + 0.3f + 14 * 3f + 0.16f;
            SpawnTowerProp(Workbench3, new Vector3(-1.8f, y, -3.6f), 0f);
            SpawnTowerProp(ResearchTable, new Vector3(-3.6f, y, 0.4f), 90f);
            SpawnTowerProp(RepairBench, new Vector3(3.6f, y, 1.6f), 270f);
        }

        private const int SamRocketsMinimum = 6000;

        // Roof SAM sites: one on each roof corner, powered, NOT in defender mode (every vehicle is a target),
        // inventory widened and filled with 6000+ rockets.
        private void SpawnTowerSam()
        {
            var y = TerrainMeta.HeightMap.GetHeight(Vector3.zero) + 0.3f + 15 * 3f + 0.05f;
            var corners = new[]
            {
                new Vector3(3.4f, y, 3.4f), new Vector3(-3.4f, y, 3.4f),
                new Vector3(-3.4f, y, -3.4f), new Vector3(3.4f, y, -3.4f)
            };
            foreach (var pos in corners)
            {
                var yaw = Mathf.Atan2(pos.x, pos.z) * Mathf.Rad2Deg; // face outward from the tower centre
                var sam = GameManager.server.CreateEntity(SamSitePrefab, pos, Quaternion.Euler(0f, yaw, 0f)) as SamSite;
                if (sam == null) { PrintError("Could not create a tower SAM site."); continue; }
                sam.enableSaving = false;
                sam.Spawn();
                sam.SetFlag(BaseEntity.Flags.Reserved8, true);   // IsPowered() -> Reserved8 for a deployed SAM
                sam.SetFlag(BaseEntity.Flags.Reserved9, false);  // Flag_TargetMode: false = vehicle targeting (not defender mode)
                sam.SetFlag(BaseEntity.Flags.Reserved10, false); // Flag_ManuallySetMode
                var inventory = sam.inventory;
                var stack = sam.ammoType != null ? Math.Max(1, sam.ammoType.stackable) : 24;
                var loaded = 0;
                if (inventory != null && sam.ammoType != null)
                {
                    var slots = Math.Max(inventory.capacity, (SamRocketsMinimum + stack - 1) / stack);
                    inventory.capacity = slots;
                    for (var i = 0; i < slots; i++)
                    {
                        var item = ItemManager.Create(sam.ammoType, stack);
                        if (item == null) break;
                        if (!item.MoveToContainer(inventory, i)) { item.Remove(); break; }
                        loaded += item.amount;
                    }
                    Puts($"Tower SAM: pos=({pos.x:0.0},{pos.z:0.0}) ammo={sam.ammoType.shortname} stack={stack} slots={inventory.capacity} loaded={loaded}");
                }
                else
                {
                    Puts($"Tower SAM: pos=({pos.x:0.0},{pos.z:0.0}) inventory={(inventory != null)} ammoType={(sam.ammoType != null ? sam.ammoType.shortname : "null")}");
                }
                _tower.Add(sam);
                _towerFurniture.Add(sam);
                _towerBlocks.Add(sam); // indestructible: OnEntityTakeDamage blocks damage for _towerBlocks
            }
        }

        private void SpawnWindowBars(Vector3 position, float yaw)
        {
            var bars = GameManager.server.CreateEntity(WindowBars, position, Quaternion.Euler(0f, yaw, 0f));
            if (bars == null)
                return;
            bars.enableSaving = false;
            var sb = bars as StabilityEntity; // SimpleBuildingBlock : StabilityEntity -> 0 stability without support -> gibbed
            if (sb != null) sb.grounded = true;
            bars.Spawn();
            _tower.Add(bars);
            _towerBlocks.Add(bars); // indestructible, like the blocks
        }

        private void SpawnArmadaCache(Vector3 position)
        {
            var crate = GameManager.server.CreateEntity(EliteCrate, position, Quaternion.identity) as LootContainer;
            if (crate == null)
            {
                PrintError("Could not create the Armada cache.");
                return;
            }
            crate.enableSaving = false;
            crate.initialLootSpawn = false;
            crate.minSecondsBetweenRefresh = 0f; // one-shot: no vanilla re-roll after it is emptied
            crate.maxSecondsBetweenRefresh = 0f;
            crate.Spawn();
            var inventory = crate.inventory;
            if (inventory == null)
                return;
            foreach (var item in new List<Item>(inventory.itemList))
                item.Remove();
            inventory.capacity = Math.Max(inventory.capacity, 24);
            AddItem(inventory, "minigun", 1);
            AddItem(inventory, "ammo.rifle", 1000);
            AddItem(inventory, "heavy.plate.helmet", 1);
            AddItem(inventory, "heavy.plate.jacket", 1);
            AddItem(inventory, "heavy.plate.pants", 1);
            AddItem(inventory, "syringe.medical", 2);
            AddItem(inventory, "apple", 1);
            // Load the minigun itself: 1000 rounds in the gun (the loose 1000 stack is reserve).
            foreach (var gunItem in inventory.itemList)
            {
                if (gunItem == null || gunItem.info.shortname != "minigun") continue;
                var projectile = gunItem.GetHeldEntity() as BaseProjectile;
                if (projectile == null) { PrintError("Armada minigun has no held entity - magazine not set."); break; }
                var mag = projectile.primaryMagazine;
                Puts($"Armada minigun before: cap={mag.capacity} contents={mag.contents} ammo={(mag.ammoType != null ? mag.ammoType.shortname : "null")}");
                if (mag.ammoType == null) mag.ammoType = ItemManager.FindItemDefinition("ammo.rifle");
                mag.capacity = 1000;
                projectile.SetAmmoCount(1000);
                projectile.SendNetworkUpdate();
                Puts($"Armada minigun after: cap={mag.capacity} contents={mag.contents} ammo={(mag.ammoType != null ? mag.ammoType.shortname : "null")}");
                break;
            }
            _tower.Add(crate);
            _towerBlocks.Add(crate);
            _armadaCrate = crate;
        }

        private void SpawnTowerBlock(string prefab, Vector3 position, float yaw)
        {
            var entity = GameManager.server.CreateEntity(prefab, position, Quaternion.Euler(0f, yaw, 0f));
            if (entity == null)
                return;
            entity.enableSaving = false;
            var block = entity as BuildingBlock;
            if (block != null)
                block.grounded = true;
            entity.Spawn();
            if (block != null)
            {
                block.SetGrade(BuildingGrade.Enum.TopTier);
                block.health = block.MaxHealth();
                block.UpdateSkin();
                _towerBlocks.Add(block);
            }
            _tower.Add(entity);
        }

        private void SpawnTowerLight(Vector3 position, float yaw)
        {
            var light = GameManager.server.CreateEntity(TowerLight, position, Quaternion.Euler(0f, yaw, 0f));
            if (light == null)
                return;
            light.enableSaving = false;
            light.Spawn();
            _tower.Add(light);
        }

        private void SpawnTowerDoor(Vector3 position, float yaw, int floor)
        {
            var door = GameManager.server.CreateEntity(TowerDoor, position, Quaternion.Euler(0f, yaw, 0f)) as Door;
            if (door == null)
            {
                Puts($"tower door floor {floor}: CreateEntity returned null or not a Door");
                return;
            }
            door.enableSaving = false;
            door.grounded = true; // plugin-spawned StabilityEntity has no support graph -> stability 0 -> Gib
            door.Spawn();
            door.maxHealthOverride = door.MaxHealth() * 3f; // health setter clamps to MaxHealth()
            door.health = door.MaxHealth();
            door.SetFlag(BaseEntity.Flags.Locked, true); // Door.SetLocked() in this build always clears the flag
            if (door.IsOpen()) door.SetOpen(false, true);
            door.SendNetworkUpdate();
            var bnds = door.bounds;
            Puts($"tower door floor {floor}: spawned hp={door.health:0}/{door.MaxHealth():0} open={door.IsOpen()} locked={door.IsLocked()} pos={door.transform.position.x:0.0},{door.transform.position.y:0.0},{door.transform.position.z:0.0} boundsSize={bnds.size.x:0.00},{bnds.size.y:0.00},{bnds.size.z:0.00} boundsCenter={bnds.center.x:0.00},{bnds.center.y:0.00},{bnds.center.z:0.00}");
            _tower.Add(door);
            _towerDoors[door] = floor;
        }

        private void Unload()
        {
            if (_refreshTimer != null)
                _refreshTimer.Destroy();
            foreach (var crate in _crates.Values)
                if (crate != null && !crate.IsDestroyed)
                    crate.Kill();
            _crates.Clear();
            foreach (var entity in _scenery)
                if (entity != null && !entity.IsDestroyed)
                    entity.Kill();
            _scenery.Clear();
            foreach (var entity in _tower)
                if (entity != null && !entity.IsDestroyed)
                    entity.Kill();
            _tower.Clear();
            _towerBlocks.Clear();
            _towerDoors.Clear();
            _armadaCrate = null;
            _armadaClaimed = false;
        }
    }
}
