using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// 숲 경계 바위산 13종(VARCO → Blender FBX, `Art/Forest/Cliffs/Cliff_{id}.fbx`, 1 = 1 m, 원점 바닥 가운데, Y 위, 바닥은 열려 있어 0.4~1.2 m 묻어 씀)의
    /// 가져오기 설정 · 텍스처 · 재질 · 프리팹을 만든다(메뉴 Tools/Game/Setup Forest Cliffs, Setup World가 부름). 매번 같은 결과.
    /// - 재질: URP Lit, 노멀, ORM → 금속/매끄러움 맵(B → 금속, 1 - G → 알파) · 차폐 맵(R → 회색) — `ForestPropSetup`과 같은 방식. GPU Instancing 켬. 바람 없음(단단한 바위).
    /// - 정면(-Z) = 길에서 보일 면: 모델 표 faceYaw로 모델을 돌려 맞춘다(CliffSlabTall은 사람 모양 부조 반대 면, CliffCorner는 L자 바깥 면).
    /// - 충돌: 루트 BoxCollider = 바닥 자리(꺼 둠, 배치가 읽음) + Collision 상자 하나(모델 경계 x · z, 바닥 아래부터 위로 <see cref="ClimbGuardTop"/>까지 —
    ///   위가 없어 올라설 수 없고, 메시가 상자 안에 들어 3인칭 카메라가 바위에 박히지 않는다).
    /// - 그림자 드리움, 정적 합치기 안 함(바위가 수백 개라 메시를 합치면 메모리가 큼 — SRP Batcher · GPU Instancing으로 그림), LODGroup 컷.
    /// 프리팹 `Prefabs/World/Forest/Cliffs/Cliff_{id}.prefab`. 새 바위 = Models 표 한 줄 + 메뉴 다시 실행.
    /// </summary>
    public static class ForestCliffSetup
    {
        public const string ArtFolder = "Assets/Game/Art/Forest/Cliffs";
        public const string PrefabFolder = "Assets/Game/Prefabs/World/Forest/Cliffs";
        /// <summary>오염 지대 색조 바위(같은 모델 · 텍스처, 재질 색만 누런 초록). 프리팹 이름은 숲과 같다(Cliff_{id}).</summary>
        public const string PollutedPrefabFolder = "Assets/Game/Prefabs/World/Polluted/Cliffs";
        /// <summary>오염 색조(바위 텍스처에 곱함). 정한 것 (Claude, 확인 필요).</summary>
        public static readonly Color PollutedTint = new Color(0.74f, 0.76f, 0.5f);

        public static bool IsCliffFolder(string folder) => folder == PrefabFolder || folder == PollutedPrefabFolder;
        /// <summary>충돌 상자 꼭대기(모델 기준 m, 크기 배율 1). 0.7배여도 21 m라 뛰어 올라설 수 없다.</summary>
        public const float ClimbGuardTop = 30f;
        /// <summary>충돌 상자 바닥(묻힌 부분까지).</summary>
        private const float ColliderBottom = -2f;
        /// <summary>멀면 안 그림(화면 높이 비율). 12 m 바위가 약 480 m(LOD 배율 1) — 숲 안개 끝(320 m)보다 멀어 보이는 곳에서는 안 사라진다.</summary>
        public const float CullScreenHeight = 0.02f;
        private const int TextureSize = 1024;

        private struct Model
        {
            public string id;
            public string tex;
            /// <summary>모델을 Y로 돌리는 각(도): 길에서 보일 면이 프리팹 정면(-Z)에 오게.</summary>
            public float faceYaw;

            public Model(string id, string tex, float faceYaw = 0f)
            {
                this.id = id;
                this.tex = tex;
                this.faceYaw = faceYaw;
            }
        }

        private static readonly Model[] Models =
        {
            new Model("CliffSlabTall", "cliff_slab_tall", 0f), // 부조는 모델 +Z 면 → 부조 없는 -Z 면이 길 쪽
            new Model("CliffSlabWide", "cliff_slab_wide"),
            new Model("CliffCorner", "cliff_corner", -90f), // L자 오목한 쪽(모델 +X · -Z 면) → 뒤 · 옆, 깨끗한 -X 면이 길 쪽
            new Model("RockSpire", "rock_spire"),
            new Model("RockSpireCluster", "rock_spire_cluster"),
            new Model("LayeredCliff", "layered_cliff"),
            new Model("BoulderHugeRound", "boulder_huge_round"),
            new Model("BoulderHugeAngular", "boulder_huge_angular"),
            new Model("BoulderStack", "boulder_stack"),
            new Model("RockRidge", "rock_ridge"),
            new Model("CliffWithRoots", "cliff_with_roots"),
            new Model("ScreeSlope", "scree_slope", 90f), // 너덜 비탈(모델 +X 쪽으로 내려감)이 길 쪽
            new Model("CrackedCliff", "cracked_cliff"),
        };

        public static int Count => Models.Length;

        public static string PrefabPath(string id) => $"{PrefabFolder}/Cliff_{id}.prefab";

        [MenuItem("Tools/Game/Setup Forest Cliffs")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game/Prefabs/World/Forest")) AssetDatabase.CreateFolder("Assets/Game/Prefabs/World", "Forest");
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Game/Prefabs/World/Forest", "Cliffs");
            if (!AssetDatabase.IsValidFolder("Assets/Game/Prefabs/World/Polluted")) AssetDatabase.CreateFolder("Assets/Game/Prefabs/World", "Polluted");
            if (!AssetDatabase.IsValidFolder(PollutedPrefabFolder)) AssetDatabase.CreateFolder("Assets/Game/Prefabs/World/Polluted", "Cliffs");
            int built = 0;
            foreach (Model model in Models) if (Build(model)) built++;
            AssetDatabase.SaveAssets();
            Debug.Log($"[ForestCliffSetup] 숲 경계 바위 프리팹 {built}/{Models.Length}개: {PrefabFolder}");
        }

        private static bool Build(Model m)
        {
            string fbxPath = $"{ArtFolder}/Cliff_{m.id}.fbx";
            string texFolder = $"{ArtFolder}/{m.tex}_tex";
            string prefix = $"{texFolder}/{m.tex}";
            if (!CitySetup.ConfigureModel(fbxPath))
            {
                Debug.LogError($"[ForestCliffSetup] 모델이 없습니다: {fbxPath}");
                return false;
            }
            Texture2D baseColor = CitySetup.ConfigureTexture(prefix + "_BaseColor.png", srgb: true, TextureSize, normal: false, keepAlpha: false);
            Texture2D normal = CitySetup.ConfigureTexture(prefix + "_Normal.png", srgb: false, TextureSize, normal: true, keepAlpha: false);
            if (CitySetup.ConfigureTexture(prefix + "_ORM.png", srgb: false, 256, normal: false, keepAlpha: false) == null) return false;
            Texture2D metallicSmooth = CitySetup.DerivedTexture(prefix + "_ORM.png", prefix + "_MetallicSmoothness.png", TextureSize, keepAlpha: true,
                p => new Color32(p.b, p.b, p.b, (byte)(255 - p.g)));
            Texture2D occlusion = CitySetup.DerivedTexture(prefix + "_ORM.png", prefix + "_Occlusion.png", 512, keepAlpha: false,
                p => new Color32(p.r, p.r, p.r, 255));
            if (baseColor == null || normal == null) return false;

            Material material = CitySetup.PropMaterial($"{texFolder}/Cliff_{m.id}.mat", baseColor, normal, metallicSmooth, occlusion);
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(material);

            SavePrefab(m, fbxPath, material, PrefabPath(m.id));

            // 오염 지대 색조: 같은 텍스처 · 모양, 색만 곱한 재질
            Material polluted = CitySetup.PropMaterial($"{texFolder}/Cliff_{m.id}_Polluted.mat", baseColor, normal, metallicSmooth, occlusion);
            polluted.SetColor("_BaseColor", PollutedTint);
            polluted.DisableKeyword("_EMISSION");
            polluted.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(polluted);
            SavePrefab(m, fbxPath, polluted, $"{PollutedPrefabFolder}/Cliff_{m.id}.prefab");
            return true;
        }

        private static void SavePrefab(Model m, string fbxPath, Material material, string prefabPath)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var root = new GameObject($"Cliff_{m.id}");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            instance.name = "Model";
            instance.transform.localRotation = Quaternion.Euler(0f, m.faceYaw, 0f);
            var renderers = instance.GetComponentsInChildren<MeshRenderer>();
            foreach (MeshRenderer renderer in renderers)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            Bounds bounds = MeshBounds(renderers, root.transform);

            // 바닥 자리(배치가 읽음, 충돌 아님)
            var footprint = root.AddComponent<BoxCollider>();
            footprint.center = bounds.center;
            footprint.size = bounds.size;
            footprint.enabled = false;
            // 실제 충돌: 경계 상자를 위로 길게(올라서지 못하게 · 카메라가 메시 안으로 들어가지 않게)
            var collision = new GameObject("Collision");
            collision.transform.SetParent(root.transform, false);
            var box = collision.AddComponent<BoxCollider>();
            float top = Mathf.Max(bounds.max.y, ClimbGuardTop);
            box.center = new Vector3(bounds.center.x, (ColliderBottom + top) * 0.5f, bounds.center.z);
            box.size = new Vector3(bounds.size.x, top - ColliderBottom, bounds.size.z);

            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(CullScreenHeight, renderers) });
            lod.RecalculateBounds();

            StaticEditorFlags flags = StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        /// <summary>root 기준 메시 경계(메시 bounds 8 꼭짓점 — 모델이 Y로만 돌아 정확하다).</summary>
        private static Bounds MeshBounds(MeshRenderer[] renderers, Transform root)
        {
            var bounds = new Bounds();
            bool any = false;
            foreach (MeshRenderer renderer in renderers)
            {
                Bounds local = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
                Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? local.min.x : local.max.x, (k & 2) == 0 ? local.min.y : local.max.y, (k & 4) == 0 ? local.min.z : local.max.z);
                    Vector3 p = toRoot.MultiplyPoint3x4(corner);
                    if (any) bounds.Encapsulate(p); else bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
            }
            return bounds;
        }

        // ---------- 월드 숲 경계 ----------

        /// <summary>숲 지역(regions[0], 기본 골짜기)에 경계 바위 띠가 비어 있으면 첫 값으로 채운다(있으면 에셋 값이 기준). 정한 것 (Claude, 확인 필요, BALANCE 13-1).</summary>
        public static bool FillForestCliffs(WorldTuning tuning)
        {
            if (tuning.regions == null || tuning.regions.Length == 0) return false;
            WorldTuning.Region forest = tuning.regions[0];
            if (forest.HasOwnGround || (forest.cliffs != null && forest.cliffs.Length > 0)) return false;
            ApplyForestCliffs(ref forest);
            tuning.regions[0] = forest;
            EditorUtility.SetDirty(tuning);
            Debug.Log("[ForestCliffSetup] 숲 경계 바위 첫 값을 WorldTuning.regions[0]에 넣었습니다.");
            return true;
        }

        public static void ApplyForestCliffs(ref WorldTuning.Region forest)
        {
            WorldTuning.Pick P(string id, float weight) => new WorldTuning.Pick { id = "Cliff_" + id, weight = weight };
            forest.cliffFolder = PrefabFolder;
            forest.cliffClearHalfWidth = 6.5f; // 관문 고개 반폭 6 m + 0.5
            forest.cliffs = new[]
            {
                // 아래: 바닥과 잇는 너덜 · 큰 돌 · 낮은 능선(골짜기 안으로 0.5 ~ 2.5 m)
                new WorldTuning.CliffBand { name = "Foot", front = new Vector2(-2.5f, -0.5f), step = new Vector2(0.9f, 1.5f), scale = new Vector2(0.7f, 1.3f),
                    sink = new Vector2(0.4f, 1.2f), yawJitter = 30f, tiltJitter = 5f,
                    kinds = new[] { P("ScreeSlope", 30f), P("RockRidge", 20f), P("BoulderHugeRound", 18f), P("BoulderHugeAngular", 18f), P("BoulderStack", 14f) } },
                // 벽: 절벽 밑을 빈틈없이(폭의 40 ~ 60%씩 겹쳐 나아감), 키 11 m 넘는 것만
                new WorldTuning.CliffBand { name = "Wall", front = new Vector2(-1f, 0.5f), step = new Vector2(0.4f, 0.6f), scale = new Vector2(0.7f, 1.3f),
                    sink = new Vector2(0.4f, 1.2f), yawJitter = 15f, tiltJitter = 2f,
                    kinds = new[] { P("LayeredCliff", 20f), P("CrackedCliff", 20f), P("CliffWithRoots", 18f), P("CliffSlabTall", 18f), P("CliffCorner", 14f) } },
                // 중간: 벽 바로 뒤에 5 ~ 10 m 띄워 쌓음(밑은 벽에 가려짐), 면이 넓은 것 위주. 절벽이 가팔라(약 70°) 앞면을 가장자리에 가깝게 — 멀면 절벽 속에 묻힌다
                new WorldTuning.CliffBand { name = "Upper", front = new Vector2(0.5f, 2.5f), lift = new Vector2(5f, 10f), step = new Vector2(0.4f, 0.6f), scale = new Vector2(0.7f, 1.3f),
                    sink = new Vector2(0.4f, 1.2f), yawJitter = 20f, tiltJitter = 2f,
                    kinds = new[] { P("CrackedCliff", 22f), P("LayeredCliff", 20f), P("CliffWithRoots", 16f), P("CliffSlabWide", 16f), P("CliffSlabTall", 14f), P("CliffCorner", 12f) } },
                // 위: 11 ~ 17 m 띄워 쌓음
                new WorldTuning.CliffBand { name = "High", front = new Vector2(1.5f, 4f), lift = new Vector2(11f, 17f), step = new Vector2(0.4f, 0.6f), scale = new Vector2(0.7f, 1.3f),
                    sink = new Vector2(0.4f, 1.2f), yawJitter = 25f, tiltJitter = 2f,
                    kinds = new[] { P("CrackedCliff", 22f), P("LayeredCliff", 18f), P("CliffSlabWide", 18f), P("CliffSlabTall", 16f), P("CliffWithRoots", 14f), P("RockSpireCluster", 12f) } },
                // 맨 위: 절벽 끝(28 m) 아래를 덮고 하늘 선을 깨는 봉우리(17 ~ 23 m 띄움)
                new WorldTuning.CliffBand { name = "Top", front = new Vector2(2.5f, 5.5f), lift = new Vector2(17f, 23f), step = new Vector2(0.45f, 0.7f), scale = new Vector2(0.7f, 1.3f),
                    sink = new Vector2(0.4f, 1.2f), yawJitter = 30f, tiltJitter = 2f,
                    kinds = new[] { P("RockSpireCluster", 25f), P("CrackedCliff", 20f), P("LayeredCliff", 15f), P("CliffSlabTall", 15f), P("RockSpire", 15f), P("BoulderStack", 10f) } },
                // 꼭대기 뒤: 절벽 위 평지의 봉우리(드문드문)
                new WorldTuning.CliffBand { name = "Crest", front = new Vector2(10f, 18f), step = new Vector2(1f, 1.8f), scale = new Vector2(0.7f, 1.3f),
                    sink = new Vector2(0.4f, 1.2f), yawJitter = 40f, tiltJitter = 3f,
                    kinds = new[] { P("RockSpireCluster", 30f), P("RockSpire", 30f), P("CrackedCliff", 15f), P("BoulderStack", 15f), P("BoulderHugeAngular", 10f) } },
                // 뒷산: 더 뒤 평지(플레이어가 못 감, 드문드문) — 높은 곳에서 볼 때 평지가 빈 판으로 안 보이게
                new WorldTuning.CliffBand { name = "Back", front = new Vector2(20f, 32f), step = new Vector2(1.5f, 3f), scale = new Vector2(0.7f, 1.3f),
                    sink = new Vector2(0.4f, 1.2f), yawJitter = 60f, tiltJitter = 3f,
                    kinds = new[] { P("RockSpireCluster", 40f), P("RockSpire", 30f), P("LayeredCliff", 15f), P("BoulderStack", 15f) } },
            };
        }
    }
}
