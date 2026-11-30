using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// VARCO 숲 소품 24종(2026-11-30): 프리팹 · 재질, 숲 던전 1 꾸미기(벽 · 엄폐물 · 바닥 장식) · 수풀 벽, 월드 숲 길가 배치.
    /// 맵 · 적 · 보상은 그대로(해시), 바닥 장식은 문 · 길 · 적 자리 · 가운데를 비우고 벽 · 엄폐물 자리를 바꾸지 않는다.
    /// </summary>
    public class ForestPropsTests
    {
        const string ForestThemePath = "Assets/Game/Data/FloorThemes/ForestKennel.asset";
        static readonly uint[] Seeds = { 0x5EEDu, 0x1234ABCDu, 0xC0FFEEu };
        const string PrefabFolder = "Assets/Game/Prefabs/World/Forest/Props";
        static readonly string[] GroundIds = { "GrassClump", "Fern", "FlowerWhite", "FlowerYellow", "FlowerPurple", "MossyPebbles", "LeafLitter", "MushroomCluster", "CampfireRemains", "ToxicPuddle" };
        static readonly string[] SolidIds =
        {
            "RockLarge", "RockFlat", "RockMossy", "RockPile", "Bush", "GlowMushroom", "MutantFlower", "TentacleVine", "RustyDrum", "EvolutionSign", "BarbedFence", "Signpost",
            "FallenTreeRoots", "AbandonedTent",
        };
        static GameObject LoadProp(string id) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Forest_{id}.prefab");

        static FloorTuning Floor => AssetDatabase.LoadAssetAtPath<FloorTuning>("Assets/Game/Data/FloorTuning.asset");
        static EnemyRoster Roster => AssetDatabase.LoadAssetAtPath<EnemyRoster>("Assets/Game/Data/EnemyRoster.asset");
        static FloorTheme Theme => AssetDatabase.LoadAssetAtPath<FloorTheme>(ForestThemePath);

        static string Md5(string text)
        {
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 16);
        }

        /// <summary>숲 던전 1(던전 0) 층을 FloorRun과 같은 순서로 정한다.</summary>
        static (FloorLayout layout, FloorEncounters encounters, FloorRewards rewards, int treasure, FloorDressing dressing, FloorDressing ground) Plan(uint seed)
        {
            FloorTuning floor = Floor;
            var random = new RunRandom(new RunSeed(seed));
            FloorLayout layout = FloorGenerator.Generate(floor.ToSettings(), random.Create(RandomPurpose.Map, 0));
            int treasure = SpecialRoomPlanner.AssignTreasure(layout, random.Create(RandomPurpose.Decor, 0));
            FloorEncounters encounters = EncounterPlanner.Plan(layout, floor.ToEncounterSettings(), Roster.ToMix(), 0, random.Create(RandomPurpose.Enemy, 0));
            var table = AssetDatabase.LoadAssetAtPath<RewardTable>("Assets/Game/Data/RewardTable.asset");
            FloorRewards rewards = RewardPlanner.Plan(layout, floor.ToRewardSettings(), table.ToDefinitions(), random.Create(RandomPurpose.Reward, 0), 0, new UpgradeSheet());
            FloorTheme theme = Theme;
            DressingSettings settings = theme.ToDressingSettings(floor);
            IRandom dressingRandom = random.Create(RandomPurpose.Dressing, 0);
            FloorDressing dressing = RoomDressingPlanner.Plan(layout, encounters, settings, dressingRandom);
            FloorDressing ground = RoomDressingPlanner.PlanGround(layout, encounters, settings, dressing, theme.groundPropsPerCell.x, theme.groundPropsPerCell.y, dressingRandom);
            return (layout, encounters, rewards, treasure, dressing, ground);
        }

        /// <summary>
        /// 맵 · 적 · 보상 해시가 숲 소품을 넣기 전(2026-11-30, 도형 장식 때)과 같다. 기대값은 바꾸기 전 코드로 잰 값.
        /// </summary>
        [TestCase(0x5EEDu, "300498C7C6C93639", "9238B382F28A49CC", "6BE765BAC9F5F270")]
        [TestCase(0x1234ABCDu, "EEF7BDB3C3EEE360", "A83D9D78E8AD9588", "EE3B6198C3672BBD")]
        [TestCase(0xC0FFEEu, "5C62E5B2D9E39281", "4E7E76299B49AFE3", "79D14C24D3CB7203")]
        public void MapEnemyReward_Unchanged(uint seed, string map, string enemy, string reward)
        {
            var plan = Plan(seed);
            Assert.That(Md5(plan.layout.ToAscii() + plan.treasure), Is.EqualTo(map), "맵");
            var enemies = new StringBuilder();
            for (int i = 0; i < plan.layout.Rooms.Count; i++)
                foreach (SpawnPoint s in plan.encounters.SpawnsFor(i))
                    enemies.Append(i).Append(s.X.ToString("F4")).Append(s.Z.ToString("F4")).Append(s.Kind.Species).Append(s.Kind.Grade).Append('\n');
            Assert.That(Md5(enemies.ToString()), Is.EqualTo(enemy), "적");
            var rewards = new StringBuilder().Append(plan.rewards.GuaranteedRoom);
            for (int i = 0; i < plan.layout.Rooms.Count; i++)
                foreach (RewardDefinition d in plan.rewards.OffersFor(i)) rewards.Append(i).Append(d.Name).Append(';');
            Assert.That(Md5(rewards.ToString()), Is.EqualTo(reward), "보상");
        }

        /// <summary>장식 해시(벽 · 엄폐물 + 바닥 장식). 같은 시드면 같고, 시드마다 다르다.</summary>
        [Test]
        public void Dressing_SameSeedSamePlan()
        {
            string Describe(uint seed)
            {
                var plan = Plan(seed);
                return string.Join(" ", plan.dressing.All()) + "|" + string.Join(" ", plan.ground.All());
            }
            Assert.That(Describe(Seeds[0]), Is.EqualTo(Describe(Seeds[0])));
            Assert.That(Describe(Seeds[0]), Is.Not.EqualTo(Describe(Seeds[1])));
        }

        /// <summary>바닥 장식을 정해도 벽 · 엄폐물 자리는 그대로(같은 꾸미기 난수를 그 뒤에 이어 씀).</summary>
        [Test]
        public void GroundCover_DoesNotMoveWallAndOpenDressing()
        {
            FloorTuning floor = Floor;
            foreach (uint seed in Seeds)
            {
                var plan = Plan(seed);
                var random = new RunRandom(new RunSeed(seed));
                FloorDressing alone = RoomDressingPlanner.Plan(plan.layout, plan.encounters, Theme.ToDressingSettings(floor), random.Create(RandomPurpose.Dressing, 0));
                Assert.That(string.Join(" ", alone.All()), Is.EqualTo(string.Join(" ", plan.dressing.All())), $"seed {seed:X}");
            }
        }

        /// <summary>바닥 장식: 모든 방에 깔리고, 문 · 문 → 가운데 길 · 가운데 · 적 자리를 비우며, 벽 · 엄폐물 · 서로와 겹치지 않고 방 안에 있다(시드 60개).</summary>
        [Test]
        public void GroundCover_KeepsDoorsSpawnsCenterAndLanesClear()
        {
            FloorTuning floor = Floor;
            DressingSettings settings = Theme.ToDressingSettings(floor);
            float cell = floor.cellSize;
            int total = 0;
            for (uint n = 0; n < 60; n++)
            {
                uint seed = n < Seeds.Length ? Seeds[n] : n * 7919u + 11u;
                var plan = Plan(seed);
                foreach (FloorRoom room in plan.layout.Rooms)
                {
                    (float cx, float cz) = FloorSpace.RoomCenter(plan.layout, cell, room);
                    float halfX = room.Width * cell * 0.5f, halfZ = room.Height * cell * 0.5f;
                    var doors = new List<(float x, float z)>();
                    foreach (FloorDoor door in plan.layout.Doors)
                        if (door.RoomA == room.Id || door.RoomB == room.Id) doors.Add(FloorSpace.DoorCenter(plan.layout, cell, door));
                    var boxes = new List<(float x, float z, float ex, float ez)>();
                    foreach (DressingPlacement p in plan.dressing.For(room.Id))
                    {
                        (float ex, float ez) = RoomDressingPlanner.Extents(settings.Kinds[p.Kind], p.Yaw);
                        boxes.Add((p.X, p.Z, ex, ez));
                    }
                    int inRoom = 0;
                    foreach (DressingPlacement p in plan.ground.For(room.Id))
                    {
                        total++;
                        inRoom++;
                        DressingKind kind = settings.Kinds[p.Kind];
                        Assert.That(kind.Place, Is.EqualTo(DressingPlace.Ground));
                        (float ex, float ez) = RoomDressingPlanner.Extents(kind, p.Yaw);
                        string where = $"seed {seed:X} room {room.Id} {p}";
                        Assert.That(Math.Abs(p.X - cx) + ex, Is.LessThanOrEqualTo(halfX - 0.5f + 1e-3f), "방 안 " + where);
                        Assert.That(Math.Abs(p.Z - cz) + ez, Is.LessThanOrEqualTo(halfZ - 0.5f + 1e-3f), "방 안 " + where);
                        Assert.That(Distance(p.X, p.Z, ex, ez, cx, cz), Is.GreaterThanOrEqualTo(settings.CenterClearance - 1e-3f), "가운데 " + where);
                        foreach ((float x, float z) in doors)
                        {
                            Assert.That(Distance(p.X, p.Z, ex, ez, x, z), Is.GreaterThanOrEqualTo(settings.DoorClearance - 1e-3f), "문 " + where);
                            for (float t = 0f; t <= 1f; t += 0.02f)
                                Assert.That(Distance(p.X, p.Z, ex, ez, x + (cx - x) * t, z + (cz - z) * t), Is.GreaterThanOrEqualTo(settings.LaneHalfWidth - 0.06f), "길 " + where);
                        }
                        foreach (SpawnPoint s in plan.encounters.SpawnsFor(room.Id))
                            Assert.That(Distance(p.X, p.Z, ex, ez, s.X, s.Z), Is.GreaterThanOrEqualTo(settings.SpawnClearance - 1e-3f), "적 자리 " + where);
                        foreach (var b in boxes)
                            Assert.That(Math.Abs(p.X - b.x) >= ex + b.ex || Math.Abs(p.Z - b.z) >= ez + b.ez, Is.True, "겹침 " + where);
                        boxes.Add((p.X, p.Z, ex, ez));
                    }
                    Assert.That(inRoom, Is.GreaterThan(10), $"방마다 바닥 장식 seed {seed:X} room {room.Id}");
                }
            }
            Assert.That(total, Is.GreaterThan(60 * 200));
        }

        /// <summary>숲 소품 24종 프리팹: 바닥 장식은 충돌 없음 · 그림자 없음 · GPU Instancing, 나머지는 바닥 자리 BoxCollider + 실제 충돌 하나 이상, 발광 두 종.</summary>
        [Test]
        public void Prefabs_Built()
        {
            int count = 0;
            foreach (string id in GroundIds.Concat(SolidIds))
            {
                count++;
                GameObject prefab = LoadProp(id);
                Assert.That(prefab, Is.Not.Null, id);
                var renderer = prefab.GetComponentInChildren<MeshRenderer>();
                Material material = renderer.sharedMaterial;
                // 흔들리는 소품은 Lit 기반 바람 셰이더(WindTests), 나머지는 URP Lit
                Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit").Or.EqualTo("Game/Wind Lit"), id);
                Assert.That(material.GetTexture("_BumpMap"), Is.Not.Null, id);
                Assert.That(material.GetTexture("_MetallicGlossMap"), Is.Not.Null, id);
                Assert.That(material.enableInstancing, Is.True, id);
                Assert.That(prefab.GetComponent<LODGroup>(), Is.Not.Null, id);
                if (Array.IndexOf(GroundIds, id) >= 0)
                {
                    Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty, id);
                    Assert.That(renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off), id);
                }
                else
                {
                    Assert.That(prefab.GetComponent<BoxCollider>(), Is.Not.Null, id);
                    bool solid = false;
                    foreach (Collider c in prefab.GetComponentsInChildren<Collider>(true)) solid |= c.enabled;
                    Assert.That(solid, Is.True, id);
                }
                bool glow = id == "GlowMushroom" || id == "ToxicPuddle";
                Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.EqualTo(glow), id);
            }
            Assert.That(count, Is.EqualTo(24));
            Transform label = LoadProp("EvolutionSign").transform.Find("Label");
            Assert.That(label, Is.Not.Null, "EVOLUTION 글자 판");
            Assert.That(label.GetComponent<MeshRenderer>().sharedMaterial.mainTexture, Is.Not.Null);
        }

        /// <summary>월드 숲 길가(regions[0]): 프리팹이 있고, 길(흙길 반폭 4 m) · 적 무리 · 입구 자리를 비우고, 바닥 장식은 충돌이 없다. 나무 자리 규칙 그대로.</summary>
        [Test]
        public void WorldForestRoadside_Table()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<WorldTuning>("Assets/Game/Data/WorldTuning.asset");
            WorldTuning.Region forest = tuning.regions[0];
            Assert.That(forest.HasOwnGround, Is.False);
            Assert.That(forest.prefabFolder, Is.EqualTo(PrefabFolder));
            Assert.That(forest.clearLaneHalfWidth, Is.GreaterThan(tuning.pathHalfWidth), "흙길은 비움");
            Assert.That(forest.siteClearRadius, Is.GreaterThan(tuning.encounterSpread + 3f), "적 무리 자리 비움");
            Assert.That(forest.props.Length, Is.EqualTo(5));
            Assert.That(forest.landmarks.Length, Is.EqualTo(7));
            Assert.That(forest.groundCover.Length, Is.EqualTo(1));
            foreach (WorldTuning.PropScatter scatter in forest.props)
            {
                Assert.That(scatter.side.x, Is.GreaterThan(forest.clearLaneHalfWidth));
                foreach (WorldTuning.Pick kind in scatter.kinds)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{forest.prefabFolder}/{kind.id}.prefab");
                    Assert.That(prefab, Is.Not.Null, kind.id);
                    Assert.That(prefab.GetComponent<BoxCollider>(), Is.Not.Null, kind.id);
                }
            }
            foreach (WorldTuning.RoadsideProp piece in forest.landmarks)
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>($"{forest.prefabFolder}/{piece.id}.prefab"), Is.Not.Null, piece.id);
                Assert.That(Math.Abs(piece.side), Is.GreaterThan(forest.clearLaneHalfWidth), piece.id);
                foreach (WorldTuning.EncounterSite site in tuning.encounters)
                    Assert.That(Math.Abs(site.routeDistance - piece.routeDistance) > 15f || Math.Sign(site.sideOffset) != Math.Sign(piece.side), Is.True, $"{piece.id}은 적 무리 자리에서 떨어짐");
            }
            foreach (WorldTuning.Pick kind in forest.groundCover[0].kinds)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{forest.prefabFolder}/{kind.id}.prefab");
                Assert.That(prefab, Is.Not.Null, kind.id);
                Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty, "바닥 장식은 NavMesh를 바꾸지 않게 충돌 없음 " + kind.id);
            }
            Assert.That(forest.groundCover[0].side.x, Is.GreaterThan(forest.clearLaneHalfWidth - 0.01f));
            Assert.That(tuning.treeReference.route.Length, Is.EqualTo(9), "나무 자리 고정 기준 그대로");
        }

        /// <summary>도시 · 회색 층 쪽은 그대로: 도시 테마 장식 표에 숲 소품이 없고 바닥 장식도 없다.</summary>
        [Test]
        public void CityTheme_Untouched()
        {
            var city = AssetDatabase.LoadAssetAtPath<FloorTheme>("Assets/Game/Data/FloorThemes/CityShelter.asset");
            Assert.That(city.HasGroundCover, Is.False);
            Assert.That(city.wall.mainTexture.name, Is.EqualTo("City_RubbleConcrete"));
            foreach (FloorTheme.Prop prop in city.props) Assert.That(prop.place, Is.Not.EqualTo(DressingPlace.Ground));
        }

        static float Distance(float x, float z, float ex, float ez, float px, float pz)
        {
            float dx = Math.Max(0f, Math.Abs(px - x) - ex);
            float dz = Math.Max(0f, Math.Abs(pz - z) - ez);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
