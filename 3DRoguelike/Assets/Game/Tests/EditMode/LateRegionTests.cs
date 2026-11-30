using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// 오염 지대 · Evolution 시설(2026-11-30): 던전 테마 에셋 · 도형 소품 프리팹 · 죽은 나무 · 지역 단계 적 배율 · 테마 장식이 문 · 적 자리를 비우는지.
    /// </summary>
    public class LateRegionTests
    {
        const string PollutedThemePath = "Assets/Game/Data/FloorThemes/PollutedWaterworks.asset";
        const string LabThemePath = "Assets/Game/Data/FloorThemes/EvolutionLab.asset";

        static IEnumerable<string> ShapePropPaths()
        {
            foreach (string name in new[] { "Polluted_PumpHouse", "Plant_Tank", "Plant_PipeRun", "Plant_SludgeVat", "Plant_ValvePanel", "Plant_DrumStack", "Plant_PipeElbow" })
                yield return $"Assets/Game/Prefabs/World/Polluted/{name}.prefab";
            foreach (string name in new[] { "Facility_Wall", "Facility_GuardPost", "Facility_Container", "Facility_ContainerStack", "Facility_LightTower", "Facility_LabEntrance",
                         "Lab_Capsule", "Lab_Console", "Lab_ServerRack", "Lab_Bench", "Lab_Crate" })
                yield return $"Assets/Game/Prefabs/World/Facility/{name}.prefab";
        }

        /// <summary>도형 소품: 하위 메시 수 = 재질 수, 빈 하위 메시 없음(빈 칸이 빠져 재질이 밀리던 문제), 루트 BoxCollider = 바닥 자리.</summary>
        [Test]
        public void ShapeProps_MaterialsMatchSubmeshes()
        {
            foreach (string path in ShapePropPaths())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab, Is.Not.Null, path);
                Assert.That(prefab.GetComponent<BoxCollider>(), Is.Not.Null, path);
                var filter = prefab.GetComponentInChildren<MeshFilter>();
                var renderer = prefab.GetComponentInChildren<MeshRenderer>();
                Mesh mesh = filter.sharedMesh;
                Assert.That(mesh.subMeshCount, Is.EqualTo(renderer.sharedMaterials.Length), path);
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    Assert.That(mesh.GetSubMesh(i).indexCount, Is.GreaterThan(0), $"{path} 하위 메시 {i}");
                    Assert.That(renderer.sharedMaterials[i], Is.Not.Null, $"{path} 재질 {i}");
                }
            }
        }

        /// <summary>죽은 나무: 숲 나무에서 잎을 뺀 것(새 모델 없음), 줄기 충돌 그대로 · 바닥 자리 상자는 꺼 둠.</summary>
        [Test]
        public void DeadTrees_NoLeaves_TrunkCollider()
        {
            foreach (string kind in new[] { "Oak", "Pine", "Mutant" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Prefabs/World/Polluted/DeadTree_{kind}.prefab");
                Assert.That(prefab, Is.Not.Null, kind);
                foreach (MeshRenderer renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Assert.That(renderer.name.EndsWith("_Leaves"), Is.False, kind);
                    foreach (Material material in renderer.sharedMaterials) Assert.That(material.name, Does.StartWith("DeadTree_"), kind);
                }
                Assert.That(prefab.GetComponent<CapsuleCollider>(), Is.Not.Null, kind);
                Assert.That(prefab.GetComponent<BoxCollider>().enabled, Is.False, "바닥 자리만");
            }
        }

        [Test]
        public void Themes_MatchBalance()
        {
            var polluted = AssetDatabase.LoadAssetAtPath<FloorTheme>(PollutedThemePath);
            var lab = AssetDatabase.LoadAssetAtPath<FloorTheme>(LabThemePath);
            Assert.That(polluted, Is.Not.Null);
            Assert.That(lab, Is.Not.Null);
            Assert.That(polluted.displayName, Is.EqualTo("오염된 정수장"));
            Assert.That(lab.displayName, Is.EqualTo("Evolution 연구동"));
            foreach (FloorTheme theme in new[] { polluted, lab })
            {
                Assert.That(theme.floor, Is.Not.Null);
                Assert.That(theme.wall, Is.Not.Null);
                Assert.That(theme.startFloor, Is.Not.Null);
                Assert.That(theme.bossFloor, Is.Not.Null);
                Assert.That(theme.treasureFloor, Is.Not.Null);
                Assert.That(theme.fog, Is.True);
                foreach (FloorTheme.Prop prop in theme.props) Assert.That(prop.prefab, Is.Not.Null, $"{theme.displayName} 장식");
                bool open = false, wall = false;
                foreach (FloorTheme.Prop prop in theme.props)
                {
                    open |= prop.place == DressingPlace.Open;
                    wall |= prop.place == DressingPlace.Wall;
                }
                Assert.That(open && wall, Is.True, theme.displayName);
            }
            // 오염: 독 웅덩이를 바닥에 많이, 초록 안개
            Assert.That(polluted.HasGroundCover, Is.True);
            Assert.That(polluted.fogColor.g, Is.GreaterThan(polluted.fogColor.b));
            // 연구동: 차가운(푸른) 빛, 바닥 장식 없음
            Assert.That(lab.HasGroundCover, Is.False);
            Assert.That(lab.ambientColor.b, Is.GreaterThan(lab.ambientColor.r));
        }

        /// <summary>두 테마 장식도 문 · 적 자리 · 가운데 · 문 → 가운데 길을 비운다(실제 에셋 값, 던전 2 · 3 순서의 적 구성).</summary>
        [Test]
        public void Themes_Dressing_KeepsDoorsSpawnsCenterAndLanesClear()
        {
            var floor = AssetDatabase.LoadAssetAtPath<FloorTuning>("Assets/Game/Data/FloorTuning.asset");
            var roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>("Assets/Game/Data/EnemyRoster.asset");
            float cell = floor.cellSize;
            int dungeonIndex = 2;
            foreach (string path in new[] { PollutedThemePath, LabThemePath })
            {
                var theme = AssetDatabase.LoadAssetAtPath<FloorTheme>(path);
                DressingSettings settings = theme.ToDressingSettings(floor);
                int total = 0;
                for (uint seed = 0; seed < 40; seed++)
                {
                    var random = new RunRandom(new RunSeed(seed * 104729u + 11u));
                    FloorLayout layout = FloorGenerator.Generate(floor.ToSettings(), random.Create(RandomPurpose.Map, dungeonIndex));
                    SpecialRoomPlanner.AssignTreasure(layout, random.Create(RandomPurpose.Decor, dungeonIndex));
                    FloorEncounters encounters = EncounterPlanner.Plan(layout, floor.ToEncounterSettings(), roster.ToMix(), dungeonIndex, random.Create(RandomPurpose.Enemy, dungeonIndex));
                    FloorDressing dressing = RoomDressingPlanner.Plan(layout, encounters, settings, random.Create(RandomPurpose.Dressing, dungeonIndex));
                    foreach (FloorRoom room in layout.Rooms)
                    {
                        (float cx, float cz) = FloorSpace.RoomCenter(layout, cell, room);
                        var doors = new List<(float x, float z)>();
                        foreach (FloorDoor door in layout.Doors)
                            if (door.RoomA == room.Id || door.RoomB == room.Id) doors.Add(FloorSpace.DoorCenter(layout, cell, door));
                        foreach (DressingPlacement p in dressing.For(room.Id))
                        {
                            total++;
                            DressingKind kind = settings.Kinds[p.Kind];
                            (float ex, float ez) = RoomDressingPlanner.Extents(kind, p.Yaw);
                            string where = $"{theme.displayName} seed {seed} room {room.Id} {p}";
                            foreach ((float x, float z) in doors) Assert.That(Distance(p.X, p.Z, ex, ez, x, z), Is.GreaterThanOrEqualTo(settings.DoorClearance - 1e-3f), "문 " + where);
                            foreach (SpawnPoint s in encounters.SpawnsFor(room.Id)) Assert.That(Distance(p.X, p.Z, ex, ez, s.X, s.Z), Is.GreaterThanOrEqualTo(settings.SpawnClearance - 1e-3f), "적 자리 " + where);
                            if (kind.Place != DressingPlace.Open) continue;
                            Assert.That(Distance(p.X, p.Z, ex, ez, cx, cz), Is.GreaterThanOrEqualTo(settings.CenterClearance - 1e-3f), "가운데 " + where);
                        }
                    }
                }
                Assert.That(total, Is.GreaterThan(40 * 30), $"{theme.displayName}: 층마다 장식이 충분히 놓임");
                dungeonIndex++;
            }
        }

        /// <summary>지역 단계 배율: 최대 체력 × 배율(반올림) · 주는 피해 배율. 1이면 그대로(숲 · 도시).</summary>
        [Test]
        public void Enemy_StageScale_HealthAndDamage()
        {
            var roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>("Assets/Game/Data/EnemyRoster.asset");
            GameObject prefab = roster.PrefabFor(new EnemyKind(EnemySpecies.Badger, EnemyGrade.Mutant));
            var instance = Object.Instantiate(prefab);
            try
            {
                var enemy = instance.GetComponent<Enemy>();
                (float health, float damage) = roster.StageScale(2);
                enemy.ApplyStageScale(health, damage);
                Assert.That(enemy.Health.Max, Is.EqualTo(Mathf.RoundToInt(enemy.Tuning.HealthFor(EnemyGrade.Mutant) * 1.3f)));
                Assert.That(enemy.Health.Current, Is.EqualTo(enemy.Health.Max), "가득 채움");
                Assert.That(enemy.DamageScale, Is.EqualTo(1.2f));
                enemy.ApplyStageScale(1f, 1f);
                Assert.That(enemy.DamageScale, Is.EqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static float Distance(float x, float z, float ex, float ez, float px, float pz)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(px - x) - ex);
            float dz = Mathf.Max(0f, Mathf.Abs(pz - z) - ez);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
