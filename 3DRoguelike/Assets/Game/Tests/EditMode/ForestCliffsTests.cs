using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// 숲 경계 바위산(2026-11-30): VARCO 바위 13종 프리팹, 숲 지역 줄의 cliffs 띠, 배치 규칙 <see cref="CliffLayout"/>
    /// (같은 값 = 같은 결과, 길 · 관문 고개 · 비울 자리를 침범하지 않음, 절벽 밑을 빈틈없이 덮음, 길 시작 뒤 반원까지).
    /// </summary>
    public class ForestCliffsTests
    {
        const string PrefabFolder = "Assets/Game/Prefabs/World/Forest/Cliffs";
        static readonly string[] Ids =
        {
            "CliffSlabTall", "CliffSlabWide", "CliffCorner", "RockSpire", "RockSpireCluster", "LayeredCliff", "BoulderHugeRound",
            "BoulderHugeAngular", "BoulderStack", "RockRidge", "CliffWithRoots", "ScreeSlope", "CrackedCliff",
        };

        static WorldTuning Tuning => AssetDatabase.LoadAssetAtPath<WorldTuning>("Assets/Game/Data/WorldTuning.asset");

        static (Vector2 center, Vector2 size)? Footprint(string folder, string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{id}.prefab");
            BoxCollider box = prefab != null ? prefab.GetComponent<BoxCollider>() : null;
            if (box == null) return null;
            return (new Vector2(box.center.x, box.center.z), new Vector2(box.size.x, box.size.z));
        }

        static CliffLayout.Result Plan(WorldTuning tuning, IReadOnlyList<CliffLayout.Box> keepOut = null)
        {
            WorldRoute route = tuning.ToRoute();
            string folder = tuning.regions[0].cliffFolder;
            return CliffLayout.Plan(tuning, route, 0, id => Footprint(folder, id), keepOut ?? new List<CliffLayout.Box>());
        }

        /// <summary>13종 프리팹: URP Lit(바람 없음) · 노멀 · 금속/매끄러움 맵 · GPU Instancing · 그림자 · LODGroup, 바닥 자리(꺼 둔 상자) + 위로 긴 충돌 상자.</summary>
        [Test]
        public void Prefabs_Built()
        {
            foreach (string id in Ids)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Cliff_{id}.prefab");
                Assert.That(prefab, Is.Not.Null, id);
                var renderer = prefab.GetComponentInChildren<MeshRenderer>();
                Material material = renderer.sharedMaterial;
                Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"), id + " 단단한 바위 = 바람 셰이더 아님");
                Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null, id);
                Assert.That(material.GetTexture("_BumpMap"), Is.Not.Null, id);
                Assert.That(material.GetTexture("_MetallicGlossMap"), Is.Not.Null, id + " ORM 파생 맵");
                Assert.That(material.GetTexture("_OcclusionMap"), Is.Not.Null, id);
                Assert.That(material.enableInstancing, Is.True, id);
                Assert.That(renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.On), id);
                Assert.That(prefab.GetComponent<LODGroup>(), Is.Not.Null, id);
                Assert.That(GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & StaticEditorFlags.BatchingStatic, Is.EqualTo((StaticEditorFlags)0), id + " 정적 합치기 안 함");

                var footprint = prefab.GetComponent<BoxCollider>();
                Assert.That(footprint, Is.Not.Null, id);
                Assert.That(footprint.enabled, Is.False, id + " 바닥 자리는 충돌 아님");
                var collision = prefab.transform.Find("Collision").GetComponent<BoxCollider>();
                Assert.That(collision.enabled, Is.True, id);
                Assert.That(collision.center.y + collision.size.y * 0.5f, Is.GreaterThanOrEqualTo(30f - 1e-3f), id + " 위로 길어 올라설 수 없음");
                Assert.That(collision.center.y - collision.size.y * 0.5f, Is.LessThan(0f), id + " 묻힌 부분까지");
                // 메시가 충돌 상자 안(x · z) — 3인칭 카메라가 메시 안으로 들어가지 않는다
                Assert.That(collision.size.x, Is.GreaterThanOrEqualTo(footprint.size.x - 1e-3f), id);
                Assert.That(collision.size.z, Is.GreaterThanOrEqualTo(footprint.size.z - 1e-3f), id);
                Assert.That(renderer.bounds.size.y, Is.GreaterThan(3f), id);
            }
        }

        /// <summary>숲 지역 줄: 바위 띠 · 프리팹 · 크기 0.7~1.3 · 묻힘 0.4~1.2 m, 관문 고개보다 넓게 비움. 도시 줄은 바위 없음.</summary>
        [Test]
        public void ForestRegion_CliffTable()
        {
            WorldTuning tuning = Tuning;
            WorldTuning.Region forest = tuning.regions[0];
            Assert.That(forest.HasOwnGround, Is.False);
            Assert.That(forest.cliffFolder, Is.EqualTo(PrefabFolder));
            Assert.That(forest.cliffs.Length, Is.GreaterThanOrEqualTo(5));
            Assert.That(forest.cliffClearHalfWidth, Is.GreaterThan(tuning.passHalfWidth), "관문 고개 길을 좁히지 않음");
            var used = new HashSet<string>();
            foreach (WorldTuning.CliffBand band in forest.cliffs)
            {
                Assert.That(band.scale.x, Is.GreaterThanOrEqualTo(0.7f - 1e-4f), band.name);
                Assert.That(band.scale.y, Is.LessThanOrEqualTo(1.3f + 1e-4f), band.name);
                Assert.That(band.sink.x, Is.GreaterThanOrEqualTo(0.4f - 1e-4f), band.name);
                Assert.That(band.sink.y, Is.LessThanOrEqualTo(1.2f + 1e-4f), band.name);
                Assert.That(band.step.x, Is.GreaterThan(0f), band.name);
                foreach (WorldTuning.Pick kind in band.kinds)
                {
                    Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>($"{forest.cliffFolder}/{kind.id}.prefab"), Is.Not.Null, kind.id);
                    used.Add(kind.id);
                }
            }
            Assert.That(used.Count, Is.EqualTo(Ids.Length), "13종 모두 쓰임");
            // 길가 지형 지역(도시 · 시설)은 바위산 없음. 골짜기 지역(오염 지대, 2026-11-30)은 같은 띠를 오염 색조 프리팹으로(WorldTests.WorldTuning_LateRegionsTable)
            for (int i = 1; i < tuning.regions.Length; i++)
            {
                if (!tuning.regions[i].HasOwnGround) continue;
                Assert.That(tuning.regions[i].cliffs == null || tuning.regions[i].cliffs.Length == 0, Is.True, $"{tuning.regions[i].displayName} 경계는 그대로");
            }
        }

        /// <summary>같은 값이면 같은 배치(Setup World를 다시 돌려도 같다).</summary>
        [Test]
        public void Plan_SameValuesSameResult()
        {
            string Describe(CliffLayout.Result r) => string.Join("\n", r.Pieces.Select(p => $"{p.id} {p.position.x:F3} {p.position.y:F3} {p.yaw:F2} {p.scale:F3} {p.sink:F3} {p.lift:F3}"));
            CliffLayout.Result a = Plan(Tuning), b = Plan(Tuning);
            Assert.That(a.Pieces.Count, Is.GreaterThan(500));
            Assert.That(Describe(a), Is.EqualTo(Describe(b)));
        }

        /// <summary>바위 발자국은 길 가운데에서 cliffClearHalfWidth 밖, 골짜기 안으로는 띠의 front만큼만(최대 2.5 m). 적 무리 · 시작 · 던전 입구에서 멀다.</summary>
        [Test]
        public void Plan_KeepsRoadPassAndSitesClear()
        {
            WorldTuning tuning = Tuning;
            WorldRoute route = tuning.ToRoute();
            WorldTuning.Region forest = tuning.regions[0];
            CliffLayout.Result plan = Plan(tuning);
            var sites = new List<Vector2>();
            foreach (WorldTuning.EncounterSite site in tuning.encounters)
            {
                (float x, float z) = route.BesideAt(site.routeDistance, site.sideOffset);
                sites.Add(new Vector2(x, z));
            }
            foreach (WorldTuning.DungeonSite site in tuning.dungeons)
            {
                (float x, float z) = route.BesideAt(site.routeDistance, site.sideOffset);
                sites.Add(new Vector2(x, z));
            }
            (float sx, float sz) = route.PointAt(6f);
            sites.Add(new Vector2(sx, sz));
            foreach (CliffLayout.Piece piece in plan.Pieces)
            {
                WorldTuning.CliffBand band = forest.cliffs[piece.band];
                foreach (Vector2 p in piece.footprint.Samples())
                {
                    float d = route.DistanceFrom(p.x, p.y, out float along);
                    Assert.That(d, Is.GreaterThanOrEqualTo(forest.cliffClearHalfWidth - 1e-3f), $"{piece.id} 길 · 관문 고개");
                    Assert.That(d, Is.GreaterThanOrEqualTo(tuning.ValleyHalfWidthAt(along) - 2.5f - 0.06f), $"{piece.id} 골짜기 안으로 2.5 m까지");
                    Assert.That(d, Is.GreaterThanOrEqualTo(tuning.ValleyHalfWidthAt(along) + Mathf.Min(0f, band.front.x) - 0.06f), $"{piece.id} {band.name}");
                    Assert.That(along, Is.LessThanOrEqualTo(tuning.RegionEnd(0, route.Length) + 20f), "숲 지역 안");
                }
                foreach (Vector2 site in sites)
                    Assert.That(Vector2.Distance(site, piece.footprint.Center) - piece.footprint.Half.magnitude, Is.GreaterThan(forest.siteClearRadius), piece.id);
            }
        }

        /// <summary>비울 자리(나무 줄기 · 길가 소품 등)에 걸리는 바위는 바깥으로 밀거나 건너뛴다.</summary>
        [Test]
        public void Plan_AvoidsKeepOut()
        {
            WorldTuning tuning = Tuning;
            WorldRoute route = tuning.ToRoute();
            var keepOut = new List<CliffLayout.Box>();
            for (float s = 20f; s < 300f; s += 25f)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    (float x, float z) = route.BesideAt(s, side * (tuning.ValleyHalfWidthAt(s) - 1.5f));
                    keepOut.Add(new CliffLayout.Box { Center = new Vector2(x, z), Right = Vector2.right, Forward = Vector2.up, Half = new Vector2(1f, 1f) });
                }
            }
            CliffLayout.Result plan = Plan(tuning, keepOut);
            Assert.That(plan.Pieces.Count, Is.GreaterThan(500));
            foreach (CliffLayout.Piece piece in plan.Pieces)
                foreach (CliffLayout.Box box in keepOut)
                    Assert.That(piece.footprint.Overlaps(box), Is.False, piece.id);
        }

        /// <summary>벽 띠가 가장자리 선을 빈틈없이 덮는다(선 위 1 m마다 97% 넘게), 가장자리는 길 시작 뒤 반원까지 하나로 이어진다.</summary>
        [Test]
        public void Plan_WallCoversWholeEdge()
        {
            WorldTuning tuning = Tuning;
            WorldTuning.Region forest = tuning.regions[0];
            CliffLayout.Result plan = Plan(tuning);
            Assert.That(plan.Edges.Count, Is.EqualTo(1), "왼쪽 · 시작 뒤 반원 · 오른쪽이 한 선");
            List<Vector2> edge = plan.Edges[0];
            Assert.That(edge.Min(p => p.y), Is.LessThan(-tuning.valleyHalfWidth + 1f), "길 시작 뒤(남쪽) 반원");
            float[] lengths = CliffLayout.Lengths(edge);
            float total = lengths[lengths.Length - 1];
            int wall = Array.FindIndex(forest.cliffs, b => b.name == "Wall");
            Assert.That(wall, Is.GreaterThanOrEqualTo(0));
            var spans = new List<(float from, float to)>();
            foreach (CliffLayout.Piece piece in plan.Pieces)
            {
                if (piece.band != wall) continue;
                CliffLayout.At(edge, lengths, piece.along, out Vector2 tangent);
                float half = 0f;
                for (int k = 0; k < 4; k++) half = Mathf.Max(half, Mathf.Abs(Vector2.Dot(piece.footprint.Corner(k) - piece.footprint.Center, tangent)));
                spans.Add((piece.along - half, piece.along + half));
            }
            int covered = 0, samples = 0;
            for (float t = 0f; t < total; t += 1f)
            {
                samples++;
                if (spans.Any(s => t >= s.from && t <= s.to)) covered++;
            }
            Assert.That(covered / (float)samples, Is.GreaterThan(0.97f), $"덮인 비율 {covered}/{samples}");
        }
    }
}
