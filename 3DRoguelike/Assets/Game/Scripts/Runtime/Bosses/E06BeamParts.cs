using UnityEngine;

namespace Game
{
    /// <summary>
    /// E-06 레이저포 빔 조각(E06BossSetup이 만들고 E06Boss.PlaceBeam이 놓는다). 빔 뿌리 = 총구, 로컬 +z = 빔 방향.
    ///  Core  — 원통(가로 폭 = beamWidth, 세로 0.6배), 총구 쪽 가늘어지는 끝 뒤부터 먼 끝까지
    ///  Taper — 늘인 구: 총구에서 둥글게 시작해 Core 굵기로 이어짐(각진 상자 끝 대신)
    ///  End   — 먼 끝 둥근 마개
    ///  Inner — 가운데 밝은 심(가는 원통)
    ///  Flash — 총구 섬광 구
    /// 보이는 모양만 정한다. 피해 판정은 E06Boss.LaserCannon(몸 가운데 직선 · beamWidth)이 그대로 한다.
    /// </summary>
    public static class E06BeamParts
    {
        public const string Core = "Core";
        public const string Taper = "Taper";
        public const string End = "End";
        public const string Inner = "Inner";
        public const string Flash = "Flash";

        /// <summary>총구 쪽 가늘어지는 길이(m) — 빔 길이의 1/4을 넘지 않는다.</summary>
        public static float TaperLength(float length) => Mathf.Min(1.2f, length * 0.25f);

        public static void Layout(Transform root, float length, float width)
        {
            float height = width * 0.6f;
            float taper = TaperLength(length);
            Quaternion along = Quaternion.Euler(90f, 0f, 0f); // 원통 축(y) → 빔 방향(z)
            Set(root, Core, new Vector3(0f, 0f, (taper + length) * 0.5f), along, new Vector3(width, Mathf.Max(0.001f, (length - taper) * 0.5f), height));
            // 반구 뚜껑(CapMesh, 둥근 쪽 +z): 총구 쪽은 뒤로 돌려 taper 길이로 늘임, 먼 끝은 그대로
            Set(root, Taper, new Vector3(0f, 0f, taper), Quaternion.Euler(0f, 180f, 0f), new Vector3(width, height, taper * 2f));
            Set(root, End, new Vector3(0f, 0f, length), Quaternion.identity, new Vector3(width, height, height));
            Set(root, Inner, new Vector3(0f, 0f, length * 0.5f), along, new Vector3(width * 0.3f, length * 0.5f, height * 0.3f));
            Set(root, Flash, Vector3.zero, Quaternion.identity, Vector3.one * (width * 0.4f));
        }

        private static void Set(Transform root, string name, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            Transform part = root.Find(name);
            if (part == null) return;
            part.localPosition = position;
            part.localRotation = rotation;
            part.localScale = scale;
        }
    

        /// <summary>
        /// 반구 뚜껑 메시: 테두리는 z = 0의 반지름 0.5 원(원통 지름 1과 같음), 둥근 끝은 z = 0.5. 뒷면은 열려 있어
        /// 원통과 겹치는 두 격 반투명이 생기지 않는다(구를 쓰면 뒷반쪽이 원통 안에서 한 격 더 보였다).
        /// </summary>
        public static Mesh BuildCapMesh(int segments = 24, int rings = 8)
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i <= rings; i++)
            {
                float phi = Mathf.PI * 0.5f * i / rings;
                float r = 0.5f * Mathf.Cos(phi), z = 0.5f * Mathf.Sin(phi);
                for (int j = 0; j <= segments; j++)
                {
                    float theta = Mathf.PI * 2f * j / segments;
                    var p = new Vector3(r * Mathf.Cos(theta), r * Mathf.Sin(theta), z);
                    vertices.Add(p);
                    normals.Add(p.normalized);
                    uvs.Add(new Vector2((float)j / segments, (float)i / rings));
                }
            }
            var triangles = new System.Collections.Generic.List<int>();
            int row = segments + 1;
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < segments; j++)
            {
                int a = i * row + j, b = (i + 1) * row + j, c = (i + 1) * row + j + 1, d = i * row + j + 1;
                AddOutward(triangles, vertices, a, b, c);
                AddOutward(triangles, vertices, a, c, d);
            }
            var mesh = new Mesh { name = "E06_BeamCap" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddOutward(System.Collections.Generic.List<int> triangles, System.Collections.Generic.List<Vector3> v, int a, int b, int c)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (n.sqrMagnitude < 1e-12f) return; // 끝(한 점) 쪽 넓이 없는 삼각형
            Vector3 center = (v[a] + v[b] + v[c]) / 3f;
            // Unity 앞면 = 시계 방향(왼손 좌표) → Cross가 바깥(center 쪽)을 향하면 그대로
            if (Vector3.Dot(n, center) >= 0f) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
            else { triangles.Add(a); triangles.Add(c); triangles.Add(b); }
        }
}
}
