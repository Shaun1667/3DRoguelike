using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 골짜기 경계 바위산 자리(지역 줄 <see cref="WorldTuning.Region.cliffs"/> + layoutSeed, 판마다 같음). 화면용이라 NavMesh를 굽은 뒤 세운다(Setup World).
    /// 골짜기 가장자리 선(길에서 골짜기 반폭만큼 떨어진 선 — 길 시작 뒤 반원 · 꺾인 곳 · 관문 고개로 좁아지는 곳 포함)을 따라 띠마다 바위 폭 × step만큼 나아가며 놓는다.
    /// 바위 정면(-Z)이 길을 보고, 앞면이 띠의 front 거리에 오게 민다. 길 가운데에서 cliffClearHalfWidth 안이나 비울 자리(keepOut)에 걸리면
    /// 바깥으로 0.5 m씩 밀고(최대 <see cref="MaxPush"/>), 그래도 걸리면 건너뛴다. 바위마다 난수 9번이라 건너뛰어도 뒤 자리가 흔들리지 않는다.
    /// 높이(지형)는 부르는 쪽이 정한다 — 여기서는 위에서 본 자리 · 각 · 크기 · 묻힘만.
    /// </summary>
    public static class CliffLayout
    {
        public const float MaxPush = 6f;
        private const float SampleStep = 0.5f;

        /// <summary>위에서 본 돌린 사각형(발자국).</summary>
        public struct Box
        {
            public Vector2 Center;
            public Vector2 Right;
            public Vector2 Forward;
            public Vector2 Half;

            public Vector2 Corner(int k) => Center + Right * (Half.x * ((k & 1) == 0 ? -1f : 1f)) + Forward * (Half.y * ((k & 2) == 0 ? -1f : 1f));

            /// <summary>모서리 4 · 변 가운데 4 · 가운데 1(높이 · 거리 재기용).</summary>
            public IEnumerable<Vector2> Samples()
            {
                for (int k = 0; k < 4; k++) yield return Corner(k);
                yield return Center + Right * Half.x;
                yield return Center - Right * Half.x;
                yield return Center + Forward * Half.y;
                yield return Center - Forward * Half.y;
                yield return Center;
            }

            /// <summary>pivot에 놓고 yaw(도)로 돌린 프리팹 발자국(프리팹 기준 가운데 · 크기, x · z).</summary>
            public static Box Of(Vector2 pivot, float yaw, Vector2 center, Vector2 size)
            {
                float a = yaw * Mathf.Deg2Rad;
                var forward = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                var right = new Vector2(Mathf.Cos(a), -Mathf.Sin(a));
                return new Box { Center = pivot + right * center.x + forward * center.y, Right = right, Forward = forward, Half = size * 0.5f };
            }

            /// <summary>두 돌린 사각형이 겹치는지(분리축).</summary>
            public bool Overlaps(Box b)
            {
                float reach = Half.magnitude + b.Half.magnitude;
                if ((Center - b.Center).sqrMagnitude > reach * reach) return false;
                Vector2 d = b.Center - Center;
                foreach (Vector2 axis in new[] { Right, Forward, b.Right, b.Forward })
                {
                    float ra = Mathf.Abs(Vector2.Dot(Right * Half.x, axis)) + Mathf.Abs(Vector2.Dot(Forward * Half.y, axis));
                    float rb = Mathf.Abs(Vector2.Dot(b.Right * b.Half.x, axis)) + Mathf.Abs(Vector2.Dot(b.Forward * b.Half.y, axis));
                    if (Mathf.Abs(Vector2.Dot(d, axis)) > ra + rb) return false;
                }
                return true;
            }
        }

        /// <summary>바위 하나.</summary>
        public struct Piece
        {
            public string id;
            public int band;
            public Vector2 position;
            public float yaw;
            public float tiltX;
            public float tiltZ;
            public float scale;
            public float sink;
            /// <summary>절벽 밑 땅에서 띄운 바닥 높이(m, 0 = 땅에 놓음).</summary>
            public float lift;
            /// <summary>이 바위를 놓기 시작한 가장자리 점(절벽 밑) — lift의 기준 땅.</summary>
            public Vector2 edge;
            /// <summary>크기 배율을 넣은 발자국.</summary>
            public Box footprint;
            /// <summary>가장자리 선 위 자리(m, 선의 처음부터).</summary>
            public float along;
        }

        public sealed class Result
        {
            public readonly List<Piece> Pieces = new List<Piece>();
            public int Skipped;
            public int Pushed;
            /// <summary>가장자리 선(여러 개일 수 있음).</summary>
            public readonly List<List<Vector2>> Edges = new List<List<Vector2>>();
        }

        /// <summary>
        /// 지역 regionIndex의 바위 자리. footprintOf(id) = 프리팹 발자국(가운데 x · z, 크기 x · z, 크기 배율 1), 없으면 null(건너뜀).
        /// keepOut = 비울 자리(나무 줄기 · 길가 소품 · 적 무리 · 입구 · 시작 자리).
        /// </summary>
        public static Result Plan(WorldTuning tuning, WorldRoute route, int regionIndex, Func<string, (Vector2 center, Vector2 size)?> footprintOf, IReadOnlyList<Box> keepOut)
        {
            var result = new Result();
            WorldTuning.Region r = tuning.regions[regionIndex];
            if (r.cliffs == null || r.cliffs.Length == 0 || r.HasOwnGround) return result;
            float from = r.startDistance;
            float to = tuning.RegionEnd(regionIndex, route.Length);
            result.Edges.AddRange(Edges(tuning, route, from, to, startCap: from <= 0.01f, endCap: to >= route.Length - 0.01f));

            var random = new System.Random(r.layoutSeed * 7919 + 131);
            for (int b = 0; b < r.cliffs.Length; b++)
            {
                WorldTuning.CliffBand band = r.cliffs[b];
                foreach (List<Vector2> edge in result.Edges)
                {
                    float[] lengths = Lengths(edge);
                    float total = lengths[lengths.Length - 1];
                    float t = (float)random.NextDouble() * 6f;
                    for (int guard = 0; t < total && guard < 100000; guard++)
                    {
                        // 바위마다 난수 9번(종류 · 앞 · 크기 · 묻힘 · 띄움 · 각 · 기울기 2 · 다음 간격)
                        string id = Pick(band.kinds, random.NextDouble());
                        float front = Mathf.Lerp(band.front.x, band.front.y, (float)random.NextDouble());
                        float scale = Mathf.Lerp(band.scale.x, band.scale.y, (float)random.NextDouble());
                        float sink = Mathf.Lerp(band.sink.x, band.sink.y, (float)random.NextDouble());
                        float lift = Mathf.Lerp(band.lift.x, band.lift.y, (float)random.NextDouble());
                        float turn = ((float)random.NextDouble() * 2f - 1f) * band.yawJitter;
                        float tiltX = ((float)random.NextDouble() * 2f - 1f) * band.tiltJitter;
                        float tiltZ = ((float)random.NextDouble() * 2f - 1f) * band.tiltJitter;
                        float stepRoll = (float)random.NextDouble();

                        (Vector2 center, Vector2 size)? shape = id != null ? footprintOf(id) : null;
                        if (shape == null)
                        {
                            t += 4f;
                            result.Skipped++;
                            continue;
                        }
                        Vector2 at = At(edge, lengths, t, out Vector2 tangent);
                        route.DistanceFrom(at.x, at.y, out float near);
                        (float nx, float nz) = route.PointAt(near);
                        // 바깥 = 가장자리 선에 수직인 쪽 중 길에서 멀어지는 쪽(관문 고개로 좁아지는 비스듬한 가장자리에서도 바위 앞면이 선과 나란하게)
                        Vector2 away = at - new Vector2(nx, nz);
                        Vector2 outward = new Vector2(tangent.y, -tangent.x);
                        if (Vector2.Dot(outward, away) < 0f) outward = -outward;
                        float yaw = Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg + turn;
                        Vector2 size = shape.Value.size * scale;
                        Vector2 offset = shape.Value.center * scale;

                        Box box = Box.Of(at, yaw, offset, size);
                        float inner = float.MaxValue;
                        for (int k = 0; k < 4; k++) inner = Mathf.Min(inner, Vector2.Dot(box.Corner(k) - at, outward));
                        Vector2 pivot = at + outward * (front - inner);
                        float width = 0f;
                        for (int k = 0; k < 4; k++) width = Mathf.Max(width, Mathf.Abs(Vector2.Dot(box.Corner(k) - box.Center, tangent)));
                        width *= 2f;

                        bool placed = false;
                        for (float push = 0f; push <= MaxPush + 1e-3f; push += 0.5f)
                        {
                            Vector2 p = pivot + outward * push;
                            Box moved = Box.Of(p, yaw, offset, size);
                            if (!Clear(tuning, route, r, band, moved, keepOut)) continue;
                            result.Pieces.Add(new Piece
                            {
                                id = id, band = b, position = p, yaw = yaw, tiltX = tiltX, tiltZ = tiltZ, scale = scale, sink = sink, lift = lift, edge = at, footprint = moved, along = t,
                            });
                            if (push > 0f) result.Pushed++;
                            placed = true;
                            break;
                        }
                        if (!placed) result.Skipped++;
                        t += Mathf.Max(1f, width * Mathf.Lerp(band.step.x, band.step.y, stepRoll));
                    }
                }
            }
            return result;
        }

        /// <summary>발자국이 길 가운데에서 cliffClearHalfWidth 밖이고, 띠의 front만큼만 골짜기 안으로 들어오며, 비울 자리에 걸리지 않는가.</summary>
        public static bool Clear(WorldTuning tuning, WorldRoute route, WorldTuning.Region r, WorldTuning.CliffBand band, Box box, IReadOnlyList<Box> keepOut)
        {
            foreach (Vector2 p in box.Samples())
            {
                float d = route.DistanceFrom(p.x, p.y, out float along);
                if (d < r.cliffClearHalfWidth) return false;
                if (d < tuning.ValleyHalfWidthAt(along) + Mathf.Min(0f, band.front.x) - 0.05f) return false;
            }
            if (keepOut != null)
                foreach (Box other in keepOut)
                    if (box.Overlaps(other)) return false;
            return true;
        }

        /// <summary>
        /// 골짜기 가장자리 선: 왼쪽(끝 → 시작) · 길 시작 뒤 반원 · 오른쪽(시작 → 끝). 길이 꺾인 바깥쪽은 호로 잇고, 안쪽에서 골짜기 안으로 들어온 점은 뺀다.
        /// 시작 반원이 없으면 왼쪽 · 오른쪽 두 선.
        /// </summary>
        public static List<List<Vector2>> Edges(WorldTuning tuning, WorldRoute route, float from, float to, bool startCap, bool endCap)
        {
            List<Vector2> left = Side(tuning, route, from, to, -1f);
            List<Vector2> right = Side(tuning, route, from, to, 1f);
            left.Reverse(); // 끝 → 시작
            var edges = new List<List<Vector2>>();
            if (startCap)
            {
                var line = new List<Vector2>(left);
                line.AddRange(Cap(tuning, route, from, back: true));
                line.AddRange(right);
                if (endCap) line.AddRange(Cap(tuning, route, to, back: false));
                edges.Add(Inside(tuning, route, line));
            }
            else
            {
                edges.Add(Inside(tuning, route, left));
                edges.Add(Inside(tuning, route, right));
            }
            return edges;
        }

        private static List<Vector2> Side(WorldTuning tuning, WorldRoute route, float from, float to, float sign)
        {
            var points = new List<Vector2>();
            Vector2 previous = default;
            float previousS = from;
            int count = Mathf.CeilToInt((to - from) / SampleStep);
            for (int i = 0; i <= count; i++)
            {
                float s = Mathf.Min(to, from + i * SampleStep);
                float half = tuning.ValleyHalfWidthAt(s);
                (float x, float z) = route.BesideAt(s, sign * half);
                var p = new Vector2(x, z);
                if (i > 0 && (p - previous).magnitude > 2f)
                {
                    // 꺾인 곳 바깥: 꼭짓점 둘레 호로 잇는다
                    (float cx, float cz) = route.PointAt((previousS + s) * 0.5f);
                    var c = new Vector2(cx, cz);
                    Vector2 a = previous - c, e = p - c;
                    float radius = (a.magnitude + e.magnitude) * 0.5f;
                    float a0 = Mathf.Atan2(a.y, a.x), delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(e.y, e.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    int n = Mathf.CeilToInt(Mathf.Abs(delta) * radius / 1f);
                    for (int k = 1; k < n; k++)
                    {
                        float angle = a0 + delta * k / n;
                        points.Add(c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                    }
                }
                points.Add(p);
                previous = p;
                previousS = s;
            }
            return points;
        }

        /// <summary>길 끝 반원(back이면 시작 뒤: 왼쪽 → 뒤 → 오른쪽, 아니면 끝 앞: 오른쪽 → 앞 → 왼쪽).</summary>
        private static List<Vector2> Cap(WorldTuning tuning, WorldRoute route, float s, bool back)
        {
            var points = new List<Vector2>();
            (float cx, float cz) = route.PointAt(s);
            (float dx, float dz) = route.DirectionAt(s);
            var c = new Vector2(cx, cz);
            var dir = new Vector2(dx, dz);
            var rightN = new Vector2(dz, -dx);
            float half = tuning.ValleyHalfWidthAt(s);
            int n = Mathf.CeilToInt(Mathf.PI * half / 1f);
            for (int k = 1; k < n; k++)
            {
                float a = Mathf.PI * k / n;
                Vector2 p = back
                    ? c + (-rightN * Mathf.Cos(a) - dir * Mathf.Sin(a)) * half
                    : c + (rightN * Mathf.Cos(a) + dir * Mathf.Sin(a)) * half;
                points.Add(p);
            }
            return points;
        }

        /// <summary>골짜기 안으로 들어온 점(꺾인 곳 안쪽에서 다른 구간에 더 가까운 점)을 뺀다.</summary>
        private static List<Vector2> Inside(WorldTuning tuning, WorldRoute route, List<Vector2> line)
        {
            var kept = new List<Vector2>();
            foreach (Vector2 p in line)
            {
                float d = route.DistanceFrom(p.x, p.y, out float along);
                if (d >= tuning.ValleyHalfWidthAt(along) - 0.25f) kept.Add(p);
            }
            return kept;
        }

        public static float[] Lengths(List<Vector2> line)
        {
            var lengths = new float[Mathf.Max(1, line.Count)];
            for (int i = 1; i < line.Count; i++) lengths[i] = lengths[i - 1] + (line[i] - line[i - 1]).magnitude;
            return lengths;
        }

        /// <summary>선 위 거리 t의 점과 진행 방향.</summary>
        public static Vector2 At(List<Vector2> line, float[] lengths, float t, out Vector2 tangent)
        {
            int i = Array.BinarySearch(lengths, t);
            if (i < 0) i = ~i - 1;
            i = Mathf.Clamp(i, 0, line.Count - 2);
            float span = lengths[i + 1] - lengths[i];
            float u = span > 1e-5f ? Mathf.Clamp01((t - lengths[i]) / span) : 0f;
            Vector2 d = line[i + 1] - line[i];
            tangent = d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.up;
            return Vector2.Lerp(line[i], line[i + 1], u);
        }

        private static string Pick(WorldTuning.Pick[] kinds, double roll)
        {
            if (kinds == null || kinds.Length == 0) return null;
            float total = 0f;
            foreach (WorldTuning.Pick kind in kinds) total += kind.weight;
            if (total <= 0f) return kinds[0].id;
            float pick = (float)roll * total;
            foreach (WorldTuning.Pick kind in kinds)
            {
                pick -= kind.weight;
                if (pick < 0f) return kind.id;
            }
            return kinds[kinds.Length - 1].id;
        }
    }
}
