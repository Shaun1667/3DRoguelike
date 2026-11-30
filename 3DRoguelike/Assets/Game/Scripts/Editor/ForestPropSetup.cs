using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// 숲 소품 24종(VARCO → Blender FBX, `Art/Forest/Props/Forest_{id}.fbx`, 1 = 1 m, 원점 바닥 가운데, Y 위)의 가져오기 설정 · 텍스처 · 재질 · 프리팹을 만든다
    /// (메뉴 Tools/Game/Setup Forest Props, Setup Floor Themes · Setup World가 부름). 매번 같은 결과.
    /// - 재질: URP Lit, 노멀, ORM → 금속/매끄러움 맵(B → 금속, 1 - G → 알파) · 차폐 맵(R → 회색) — `CitySetup`과 같은 방식. GPU Instancing 켬.
    /// - 발광: GlowMushroom 청록 · ToxicPuddle 초록(약하게), 바탕색에서 빛나는 부분만 골라 발광 맵을 만든다.
    /// - 바닥 장식(Ground): 충돌 없음 · 그림자 안 드리움 · 멀면 안 그림(LODGroup). 중간 · 큰 것: 단순 충돌(상자 · 캡슐), 루트 BoxCollider = 바닥 자리(캡슐 종류는 꺼 둔 채 자리만 알림).
    /// - EvolutionSign: 깨진 글자 위에 읽히는 낡은 "EVOLUTION" 글자 판(쿼드 + 코드로 그린 텍스처, 가상의 글자).
    /// 프리팹 `Prefabs/World/Forest/Props/Forest_{id}.prefab`. 새 소품 = Models 표 한 줄 + 메뉴 다시 실행.
    /// </summary>
    public static class ForestPropSetup
    {
        public const string ArtFolder = "Assets/Game/Art/Forest/Props";
        public const string PrefabFolder = "Assets/Game/Prefabs/World/Forest/Props";
        public const string HedgeFolder = "Assets/Game/Art/Floor/Forest";
        public const string HedgeBaseColorPath = HedgeFolder + "/Hedge_BaseColor.png";
        public const string HedgeNormalPath = HedgeFolder + "/Hedge_Normal.png";

        private const float GroundCullScreenHeight = 0.015f; // 0.5 m 풀 약 30 m(LOD 배율 1)에서 사라짐
        private const float PropCullScreenHeight = 0.006f;

        public enum Group { Ground, Mid, Large }
        public enum ColliderKind { None, Box, Capsule, TrunkAndRoots }
        public enum Glow { None, Cyan, ToxicGreen }

        private struct Model
        {
            public string id;
            public string tex;
            public Group group;
            public ColliderKind collider;
            public float capsuleRadius;
            /// <summary>모델을 X축으로 숙이는 각(도). 쓰러진 나무 줄기 끝이 떠 있어 땅에 닿게.</summary>
            public float tilt;
            public Glow glow;

            public Model(string id, string tex, Group group, ColliderKind collider, float capsuleRadius = 0f, float tilt = 0f, Glow glow = Glow.None)
            {
                this.id = id;
                this.tex = tex;
                this.group = group;
                this.collider = collider;
                this.capsuleRadius = capsuleRadius;
                this.tilt = tilt;
                this.glow = glow;
            }
        }

        private static readonly Model[] Models =
        {
            // 바닥 7종 (1,477 삼각형)
            new Model("GrassClump", "grass_clump", Group.Ground, ColliderKind.None),
            new Model("Fern", "fern", Group.Ground, ColliderKind.None),
            new Model("FlowerWhite", "flower_white", Group.Ground, ColliderKind.None),
            new Model("FlowerYellow", "flower_yellow", Group.Ground, ColliderKind.None),
            new Model("FlowerPurple", "flower_purple", Group.Ground, ColliderKind.None),
            new Model("MossyPebbles", "mossy_pebbles", Group.Ground, ColliderKind.None),
            new Model("LeafLitter", "leaf_litter", Group.Ground, ColliderKind.None),
            // 버섯 · 모닥불 · 웅덩이: 바닥 장식(충돌 없음)
            new Model("MushroomCluster", "mushroom_cluster", Group.Ground, ColliderKind.None),
            new Model("CampfireRemains", "campfire_remains", Group.Ground, ColliderKind.None),
            new Model("ToxicPuddle", "toxic_puddle", Group.Ground, ColliderKind.None, glow: Glow.ToxicGreen),
            // 중간
            new Model("RockLarge", "rock_large", Group.Mid, ColliderKind.Box),
            new Model("RockFlat", "rock_flat", Group.Mid, ColliderKind.Box),
            new Model("RockMossy", "rock_mossy", Group.Mid, ColliderKind.Box),
            new Model("RockPile", "rock_pile", Group.Mid, ColliderKind.Box),
            new Model("Bush", "bush", Group.Mid, ColliderKind.Box),
            new Model("GlowMushroom", "glow_mushroom", Group.Mid, ColliderKind.Capsule, 0.32f, glow: Glow.Cyan),
            new Model("MutantFlower", "mutant_flower", Group.Mid, ColliderKind.Capsule, 0.5f),
            new Model("TentacleVine", "tentacle_vine", Group.Mid, ColliderKind.Capsule, 0.45f),
            new Model("RustyDrum", "rusty_drum", Group.Mid, ColliderKind.Capsule, 0.3f),
            new Model("EvolutionSign", "evolution_sign", Group.Mid, ColliderKind.Box),
            new Model("BarbedFence", "barbed_fence", Group.Mid, ColliderKind.Box),
            new Model("Signpost", "signpost", Group.Mid, ColliderKind.Capsule, 0.16f),
            // 큰 것
            new Model("FallenTreeRoots", "fallen_tree_roots", Group.Large, ColliderKind.TrunkAndRoots, tilt: -17f),
            new Model("AbandonedTent", "abandoned_tent", Group.Large, ColliderKind.Box),
        };

        /// <summary>
        /// 바람에 흔들리는 소품(재질 = Game/Wind Lit, WindSetup). 없는 id(바위 · 드럼통 · 표지판 · 버섯 무더기 · 웅덩이 …)는 단단해서 URP Lit 그대로.
        /// 값: sway · flutter · wiggle · push(m, 모델 1배 기준), height(세기 마스크 기준 높이 m — 모델 키), speed(흔들림 빠르기 배율). 정한 것 (Claude, 확인 필요, BALANCE 바람 절).
        /// 흔들리는 중간 소품은 정적 합치기(BatchingStatic)를 끈다 — 합치면 오브젝트 원점이 사라져 바닥 고정이 깨진다(GPU Instancing · SRP Batcher로 그림).
        /// </summary>
        private static readonly Dictionary<string, WindSetup.Look> WindLooks = new Dictionary<string, WindSetup.Look>
        {
            // 바닥 장식: 고라니가 지나가면 바깥으로 눕는다(push)
            { "GrassClump", new WindSetup.Look(sway: 0.035f, flutter: 0.006f, height: 0.23f, speed: 1f, push: 0.15f) },
            { "Fern", new WindSetup.Look(sway: 0.03f, flutter: 0.008f, height: 0.23f, speed: 0.9f, push: 0.14f) },
            { "FlowerWhite", new WindSetup.Look(sway: 0.03f, flutter: 0.004f, height: 0.16f, speed: 1.2f, push: 0.1f) },
            { "FlowerYellow", new WindSetup.Look(sway: 0.03f, flutter: 0.004f, height: 0.16f, speed: 1.2f, push: 0.1f) },
            { "FlowerPurple", new WindSetup.Look(sway: 0.03f, flutter: 0.004f, height: 0.16f, speed: 1.2f, push: 0.1f) },
            { "LeafLitter", new WindSetup.Look(sway: 0.008f, flutter: 0.003f, height: 0.18f, speed: 1.3f) }, // 낙엽: 약하게
            // 덤불 · 돌연변이 식물
            { "Bush", new WindSetup.Look(sway: 0.04f, flutter: 0.012f, height: 1.13f, speed: 0.7f) },
            { "MutantFlower", new WindSetup.Look(sway: 0.09f, flutter: 0.015f, height: 1.8f, speed: 0.6f) },
            { "TentacleVine", new WindSetup.Look(sway: 0.07f, flutter: 0f, height: 2.2f, speed: 0.8f, wiggle: 0.06f) }, // 꿈틀
            { "GlowMushroom", new WindSetup.Look(sway: 0.012f, flutter: 0f, height: 0.9f, speed: 0.5f) }, // 아주 약하게
        };

        /// <summary>바람에 흔들리는 소품인가(표에 줄이 있음).</summary>
        public static bool Sways(string id) => WindLooks.ContainsKey(id);

        /// <summary>표에 있는 소품 id(프리팹 Forest_{id}).</summary>
        public static IEnumerable<string> Ids
        {
            get { foreach (Model m in Models) yield return m.id; }
        }

        public static bool IsGround(string id)
        {
            foreach (Model m in Models) if (m.id == id) return m.group == Group.Ground;
            return false;
        }

        public static string PrefabPath(string id) => $"{PrefabFolder}/Forest_{id}.prefab";

        public static GameObject LoadPrefab(string id) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(id));

        [MenuItem("Tools/Game/Setup Forest Props")]
        public static void Run()
        {
            WindSetup.EnsureAsset();
            EnsureFolder("Assets/Game/Prefabs/World", "Forest");
            EnsureFolder("Assets/Game/Prefabs/World/Forest", "Props");
            int built = 0;
            foreach (Model model in Models) if (BuildProp(model)) built++;
            AssetDatabase.SaveAssets();
            Debug.Log($"[ForestPropSetup] 숲 소품 프리팹 {built}/{Models.Length}개: {PrefabFolder}");
        }

        /// <summary>모든 소품 프리팹이 있는가(없으면 Run).</summary>
        public static void EnsureBuilt()
        {
            foreach (Model m in Models)
            {
                if (LoadPrefab(m.id) != null) continue;
                Run();
                return;
            }
        }

        private static bool BuildProp(Model m)
        {
            string fbxPath = $"{ArtFolder}/Forest_{m.id}.fbx";
            string texFolder = $"{ArtFolder}/{m.tex}_tex";
            string prefix = $"{texFolder}/{m.tex}";
            if (!CitySetup.ConfigureModel(fbxPath))
            {
                Debug.LogError($"[ForestPropSetup] 모델이 없습니다: {fbxPath}");
                return false;
            }
            int size = m.group == Group.Ground ? 512 : 1024;
            Texture2D baseColor = CitySetup.ConfigureTexture(prefix + "_BaseColor.png", srgb: true, size, normal: false, keepAlpha: false);
            Texture2D normal = CitySetup.ConfigureTexture(prefix + "_Normal.png", srgb: false, size, normal: true, keepAlpha: false);
            if (CitySetup.ConfigureTexture(prefix + "_ORM.png", srgb: false, 256, normal: false, keepAlpha: false) == null) return false;
            Texture2D metallicSmooth = CitySetup.DerivedTexture(prefix + "_ORM.png", prefix + "_MetallicSmoothness.png", size, keepAlpha: true,
                p => new Color32(p.b, p.b, p.b, (byte)(255 - p.g)));
            Texture2D occlusion = CitySetup.DerivedTexture(prefix + "_ORM.png", prefix + "_Occlusion.png", 512, keepAlpha: false,
                p => new Color32(p.r, p.r, p.r, 255));
            if (baseColor == null || normal == null) return false;

            Material material = CitySetup.PropMaterial($"{texFolder}/Forest_{m.id}.mat", baseColor, normal, metallicSmooth, occlusion);
            ApplyGlow(material, m, prefix);
            bool sways = WindLooks.TryGetValue(m.id, out WindSetup.Look look);
            if (sways) WindSetup.Apply(material, look); else WindSetup.Remove(material);

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var root = new GameObject($"Forest_{m.id}");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            instance.name = "Model";
            Quaternion tilt = Quaternion.Euler(m.tilt, 0f, 0f);
            instance.transform.localRotation = tilt;

            var renderers = instance.GetComponentsInChildren<MeshRenderer>();
            // 숙인 뒤 가장 낮은 점을 땅 높이(쓰러진 나무는 조금 묻음)
            Bounds bounds = VertexBounds(renderers, root.transform);
            if (m.tilt != 0f)
            {
                instance.transform.localPosition = new Vector3(0f, -bounds.min.y - 0.08f, 0f);
                bounds = VertexBounds(renderers, root.transform);
            }
            bool ground = m.group == Group.Ground;
            foreach (MeshRenderer renderer in renderers)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ground ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            if (m.id == "EvolutionSign") AddSignLabel(root.transform, texFolder, prefix);

            BuildColliders(m, root, instance.transform, bounds);

            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(ground ? GroundCullScreenHeight : PropCullScreenHeight, root.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();

            // 중간 · 큰 것은 도시 소품처럼 정적, 바닥 장식은 많이 깔아 GPU Instancing으로 그린다(정적 합치기 안 함)
            StaticEditorFlags flags = ground
                ? StaticEditorFlags.OccludeeStatic
                : StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            if (sways) flags &= ~StaticEditorFlags.BatchingStatic; // 바람: 오브젝트 원점이 있어야 바닥이 고정된다
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(m.id));
            Object.DestroyImmediate(root);
            return true;
        }

        private static void BuildColliders(Model m, GameObject root, Transform model, Bounds bounds)
        {
            if (m.collider == ColliderKind.None) return;
            // 루트 BoxCollider = 바닥 자리(FloorTheme.Footprint · 월드 배치가 읽음). 상자 종류만 실제 충돌로 켠다
            var footprint = root.AddComponent<BoxCollider>();
            footprint.center = bounds.center;
            footprint.size = bounds.size;
            if (m.collider == ColliderKind.Box) return;
            footprint.enabled = false;

            var collision = new GameObject("Collision").transform;
            collision.SetParent(root.transform, false);
            if (m.collider == ColliderKind.Capsule)
            {
                var capsule = collision.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.radius = m.capsuleRadius;
                capsule.height = Mathf.Max(bounds.size.y, m.capsuleRadius * 2f);
                capsule.center = new Vector3(0f, bounds.min.y + capsule.height * 0.5f, 0f);
                return;
            }
            // 쓰러진 나무: 숙인 모델과 같이 돌린 줄기 캡슐 + 뿌리 덩어리 상자(모델 좌표, 숙이기 전 값)
            collision.localPosition = model.localPosition;
            collision.localRotation = model.localRotation;
            var trunk = collision.gameObject.AddComponent<CapsuleCollider>();
            trunk.direction = 2;
            trunk.center = new Vector3(-0.15f, 2.1f, -1.2f);
            trunk.height = 4.2f;
            trunk.radius = 0.62f;
            var roots = collision.gameObject.AddComponent<BoxCollider>();
            roots.center = new Vector3(0f, 1.8f, 1.75f);
            roots.size = new Vector3(2.9f, 3.4f, 1.5f);
        }

        /// <summary>root 기준 정점 경계(읽기 끈 메시도 읽는다).</summary>
        private static Bounds VertexBounds(MeshRenderer[] renderers, Transform root)
        {
            var bounds = new Bounds();
            bool any = false;
            foreach (MeshRenderer renderer in renderers)
            {
                Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                using (Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    var vertices = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
                    data[0].GetVertices(vertices);
                    foreach (Vector3 v in vertices)
                    {
                        Vector3 p = toRoot.MultiplyPoint3x4(v);
                        if (any) bounds.Encapsulate(p); else bounds = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                    vertices.Dispose();
                }
            }
            return bounds;
        }

        // ---------- 발광 ----------

        private static void ApplyGlow(Material material, Model m, string prefix)
        {
            if (m.glow == Glow.None)
            {
                material.DisableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", null);
                material.SetColor("_EmissionColor", Color.black);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                return;
            }
            bool cyan = m.glow == Glow.Cyan;
            Texture2D map = EmissionTexture(prefix + "_BaseColor.png", prefix + "_Emission.png", cyan);
            material.SetTexture("_EmissionMap", map);
            // 청록: 버섯 갓 반점이 어두운 숲에서 빛남 / 초록: 웅덩이가 은은하게
            material.SetColor("_EmissionColor", cyan ? new Color(0.35f, 1.6f, 1.5f) : new Color(0.22f, 0.5f, 0.07f));
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // None이면 URP가 _EMISSION을 끈다(CLAUDE.md)
            EditorUtility.SetDirty(material);
        }

        /// <summary>바탕색에서 빛나는 색(청록 · 밝은 초록)만 남긴 발광 맵(sRGB, 512). 내용이 같으면 다시 쓰지 않는다.</summary>
        private static Texture2D EmissionTexture(string sourcePath, string path, bool cyan)
        {
            var source = new Texture2D(2, 2);
            source.LoadImage(File.ReadAllBytes(sourcePath));
            Color32[] pixels = source.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                float r = pixels[i].r / 255f, g = pixels[i].g / 255f, b = pixels[i].b / 255f;
                float t = cyan
                    ? Mathf.Clamp01((Mathf.Min(g, b) - r - 0.1f) / 0.25f) * Mathf.Clamp01((Mathf.Max(g, b) - 0.4f) / 0.3f)
                    : Mathf.Clamp01((g - Mathf.Max(r * 0.9f, b) - 0.1f) / 0.25f) * Mathf.Clamp01((g - 0.45f) / 0.3f);
                pixels[i] = new Color32((byte)(pixels[i].r * t), (byte)(pixels[i].g * t), (byte)(pixels[i].b * t), 255);
            }
            var result = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
            result.SetPixels32(pixels);
            result.Apply();
            WriteIfChanged(path, result.EncodeToPNG());
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(result);
            return CitySetup.ConfigureTexture(path, srgb: true, 512, normal: false, keepAlpha: false);
        }

        // ---------- EVOLUTION 글자 판 ----------

        /// <summary>5 × 7 칸 글자(위 줄부터). 가상의 표지 글자 — 실존 로고 아님.</summary>
        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { 'E', new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" } },
            { 'V', new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" } },
            { 'O', new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" } },
            { 'L', new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" } },
            { 'U', new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" } },
            { 'T', new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" } },
            { 'I', new[] { "11111", "00100", "00100", "00100", "00100", "00100", "11111" } },
            { 'N', new[] { "10001", "11001", "10101", "10101", "10011", "10001", "10001" } },
        };

        private const string SignText = "EVOLUTION";
        // 판 앞면(-Z) 위 글자 자리: 모델 판 x -0.86 ~ 0.88, y 1.2 ~ 2.0, 앞면 z 약 -0.08 ~ -0.11
        private static readonly Vector3 LabelPosition = new Vector3(0.01f, 1.6f, -0.118f);
        private static readonly Vector2 LabelSize = new Vector2(1.46f, 0.46f);

        private static void AddSignLabel(Transform root, string texFolder, string prefix)
        {
            Texture2D texture = SignLabelTexture(prefix + "_Label.png");
            string matPath = $"{texFolder}/Forest_EvolutionSign_Label.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, matPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.12f);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Label";
            quad.transform.SetParent(root, false);
            quad.transform.localPosition = LabelPosition;
            quad.transform.localRotation = Quaternion.Euler(0f, 0f, -1.2f); // 살짝 비뚤게 붙인 판
            quad.transform.localScale = new Vector3(LabelSize.x, LabelSize.y, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// 낡은 페인트 글자 "EVOLUTION"(1024 × 320, 알파 = 글자). 5 × 7 칸 글자를 붓 자국처럼 흔들고, 노이즈로 군데군데 벗겨지고, 아래로 녹물이 흐른다.
        /// 고정 노이즈라 매번 같은 그림.
        /// </summary>
        private static Texture2D SignLabelTexture(string path)
        {
            const int width = 1024, height = 320;
            int columns = SignText.Length * 6 - 1;
            float unit = (width - 40f) / columns;
            float glyphHeight = unit * 7f;
            float left = (width - unit * columns) * 0.5f;
            float bottom = (height - glyphHeight) * 0.5f;
            var pixels = new Color32[width * height];
            var paint = new Color(0.88f, 0.84f, 0.68f);
            var rust = new Color(0.45f, 0.27f, 0.14f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // 붓 자국 흔들림
                    float wx = x + (Mathf.PerlinNoise(x * 0.02f, y * 0.05f + 3.1f) - 0.5f) * unit * 0.35f;
                    float wy = y + (Mathf.PerlinNoise(x * 0.05f + 7.7f, y * 0.02f) - 0.5f) * unit * 0.35f;
                    bool inked = Inked(wx, wy, left, bottom, unit);
                    // 녹물: 글자 아래로 흘러내린 자국
                    float drip = 0f;
                    if (!inked)
                    {
                        float column = Mathf.PerlinNoise(x * 0.09f, 1.3f);
                        for (int k = 1; k <= 3 && drip == 0f; k++)
                            if (column > 0.62f && Inked(wx, wy + k * unit * 0.9f, left, bottom, unit)) drip = (column - 0.62f) * 2.5f / k;
                    }
                    float wear = Mathf.PerlinNoise(x * 0.035f + 11f, y * 0.035f + 5f) * 0.7f + Mathf.PerlinNoise(x * 0.12f, y * 0.12f + 9f) * 0.3f;
                    Color c;
                    byte alpha;
                    if (inked && wear < 0.66f)
                    {
                        float dirt = Mathf.PerlinNoise(x * 0.08f + 2f, y * 0.08f);
                        c = Color.Lerp(paint, rust, Mathf.Clamp01((dirt - 0.55f) * 1.6f) + Mathf.Clamp01((wear - 0.5f) * 2f) * 0.4f);
                        alpha = 255;
                    }
                    else if (drip > 0f)
                    {
                        c = rust;
                        alpha = (byte)(drip > 0.25f ? 255 : 0);
                    }
                    else
                    {
                        c = paint;
                        alpha = 0;
                    }
                    pixels[y * width + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), alpha);
                }
            }
            var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels32(pixels);
            result.Apply();
            WriteIfChanged(path, result.EncodeToPNG());
            Object.DestroyImmediate(result);
            return CitySetup.ConfigureTexture(path, srgb: true, 1024, normal: false, keepAlpha: true);
        }

        private static bool Inked(float x, float y, float left, float bottom, float unit)
        {
            float gx = (x - left) / unit;
            float gy = (y - bottom) / unit;
            if (gx < 0f || gy < 0f || gy >= 7f) return false;
            int letter = Mathf.FloorToInt(gx / 6f);
            if (letter >= SignText.Length) return false;
            int cx = Mathf.FloorToInt(gx - letter * 6f);
            if (cx >= 5) return false;
            int row = 6 - Mathf.FloorToInt(gy); // 텍스처 y는 아래부터
            return Glyphs[SignText[letter]][row][cx] == '1';
        }

        // ---------- 수풀 벽(숲 던전 1) ----------

        /// <summary>
        /// 다듬은 주목 생울타리 텍스처(이음매 없음, 512²): 프로젝트 소나무 잎 카드(`Art/Trees/Pine_Leaf1` · `Pine_Leaf2`)를 진초록으로 물들여
        /// 고정 시드로 수백 번 찍어 촘촘한 잎 덩어리로 만들고, 찍은 깊이로 높이 맵 → 노멀 맵을 만든다. 매번 같은 결과(내용이 같으면 다시 쓰지 않음).
        /// </summary>
        public static (Texture2D baseColor, Texture2D normal) HedgeTextures()
        {
            const int size = 512;
            var leaves = new List<(Color[] pixels, int size)>();
            foreach (string leaf in new[] { "Assets/Game/Art/Trees/Pine_Leaf1.png", "Assets/Game/Art/Trees/Pine_Leaf2.png" })
            {
                var source = new Texture2D(2, 2);
                source.LoadImage(File.ReadAllBytes(leaf));
                const int small = 128;
                var scaled = new Color[small * small];
                for (int y = 0; y < small; y++)
                    for (int x = 0; x < small; x++)
                        scaled[y * small + x] = source.GetPixelBilinear((x + 0.5f) / small, (y + 0.5f) / small);
                Object.DestroyImmediate(source);
                leaves.Add((scaled, small));
            }

            var color = new Color[size * size];
            var height = new float[size * size];
            var background = new Color(0.025f, 0.06f, 0.025f);
            for (int i = 0; i < color.Length; i++) color[i] = background;

            var random = new System.Random(4242);
            const int stamps = 900;
            var order = new List<(float depth, int index)>();
            for (int i = 0; i < stamps; i++) order.Add(((float)random.NextDouble(), i));
            order.Sort((a, b) => a.depth.CompareTo(b.depth));
            foreach ((float depth, int index) in order)
            {
                var r = new System.Random(index * 7919 + 17);
                (Color[] leaf, int leafSize) = leaves[r.Next(leaves.Count)];
                float cx = (float)r.NextDouble() * size, cy = (float)r.NextDouble() * size;
                float radius = Mathf.Lerp(26f, 48f, (float)r.NextDouble());
                float angle = (float)r.NextDouble() * Mathf.PI * 2f;
                float brightness = Mathf.Lerp(0.45f, 1f, depth) * Mathf.Lerp(0.85f, 1.1f, (float)r.NextDouble());
                var tint = new Color(0.32f, 0.62f, 0.26f) * brightness;
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                int extent = Mathf.CeilToInt(radius);
                for (int dy = -extent; dy <= extent; dy++)
                {
                    for (int dx = -extent; dx <= extent; dx++)
                    {
                        float u = (dx * cos - dy * sin) / (radius * 2f) + 0.5f;
                        float v = (dx * sin + dy * cos) / (radius * 2f) + 0.5f;
                        if (u < 0f || v < 0f || u >= 1f || v >= 1f) continue;
                        Color s = leaf[Mathf.FloorToInt(v * leafSize) * leafSize + Mathf.FloorToInt(u * leafSize)];
                        if (s.a < 0.3f) continue;
                        int px = ((Mathf.FloorToInt(cx) + dx) % size + size) % size;
                        int py = ((Mathf.FloorToInt(cy) + dy) % size + size) % size;
                        int p = py * size + px;
                        float gray = s.r * 0.3f + s.g * 0.55f + s.b * 0.15f;
                        Color c = new Color(gray * tint.r * 2.2f, gray * tint.g * 2.2f, gray * tint.b * 2.2f);
                        color[p] = Color.Lerp(color[p], c, Mathf.Clamp01(s.a * 1.3f));
                        float h = depth * 0.8f + (1f - Mathf.Abs(u - 0.5f) - Mathf.Abs(v - 0.5f)) * 0.2f;
                        if (h > height[p]) height[p] = h;
                    }
                }
            }

            var baseBytes = new Color32[size * size];
            var normalBytes = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int p = y * size + x;
                    float occlusion = Mathf.Lerp(0.5f, 1f, height[p]); // 깊은 틈은 어둡게
                    Color c = color[p] * occlusion;
                    baseBytes[p] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 255);
                    float hl = height[y * size + (x + size - 1) % size], hr = height[y * size + (x + 1) % size];
                    float hd = height[((y + size - 1) % size) * size + x], hu = height[((y + 1) % size) * size + x];
                    var n = new Vector3((hl - hr) * 6f, (hd - hu) * 6f, 1f).normalized;
                    normalBytes[p] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            }
            var baseTexture = new Texture2D(size, size, TextureFormat.RGB24, false);
            baseTexture.SetPixels32(baseBytes);
            baseTexture.Apply();
            WriteIfChanged(HedgeBaseColorPath, baseTexture.EncodeToPNG());
            var normalTexture = new Texture2D(size, size, TextureFormat.RGB24, false, linear: true);
            normalTexture.SetPixels32(normalBytes);
            normalTexture.Apply();
            WriteIfChanged(HedgeNormalPath, normalTexture.EncodeToPNG());
            Object.DestroyImmediate(baseTexture);
            Object.DestroyImmediate(normalTexture);
            return (CitySetup.ConfigureTexture(HedgeBaseColorPath, srgb: true, size, normal: false, keepAlpha: false, repeat: true),
                    CitySetup.ConfigureTexture(HedgeNormalPath, srgb: false, size, normal: true, keepAlpha: false, repeat: true));
        }

        // ---------- 월드 숲 길가 ----------

        /// <summary>
        /// 숲 지역(regions[0]) 길가 배치가 비어 있으면 첫 값으로 채운다(있으면 에셋 값이 기준). 정한 것 (Claude, 확인 필요, BALANCE 13-1).
        /// </summary>
        public static bool FillForestRoadside(WorldTuning tuning)
        {
            if (tuning.regions == null || tuning.regions.Length == 0) return false;
            WorldTuning.Region forest = tuning.regions[0];
            if (forest.HasOwnGround || (forest.props != null && forest.props.Length > 0) || (forest.landmarks != null && forest.landmarks.Length > 0)) return false;
            ApplyForestRoadside(ref forest);
            tuning.regions[0] = forest;
            EditorUtility.SetDirty(tuning);
            Debug.Log("[ForestPropSetup] 숲 길가 배치 첫 값을 WorldTuning.regions[0]에 넣었습니다.");
            return true;
        }

        public static void ApplyForestRoadside(ref WorldTuning.Region forest)
        {
            WorldTuning.Pick P(string id, float weight) => new WorldTuning.Pick { id = "Forest_" + id, weight = weight };
            WorldTuning.RoadsideProp L(string id, float distance, float side, float yaw) =>
                new WorldTuning.RoadsideProp { id = "Forest_" + id, routeDistance = distance, side = side, yaw = yaw };

            forest.layoutSeed = 23;
            forest.prefabFolder = PrefabFolder;
            forest.layoutMargin = new Vector2(4f, 18f);
            forest.clearLaneHalfWidth = 4.5f; // 흙길 반폭 4 m + 0.5
            forest.siteClearRadius = 9f; // 적 무리(둘레 3 m) · 길 시작 · 던전 입구 둘레
            forest.boundaryHalfWidth = 0f;
            forest.props = new[]
            {
                // 바위: 길 옆 6 ~ 16 m, 아무 방향
                new WorldTuning.PropScatter { every = 22f, side = new Vector2(6f, 16f), yawJitter = 180f,
                    kinds = new[] { P("RockLarge", 30f), P("RockMossy", 30f), P("RockPile", 25f), P("RockFlat", 15f) } },
                // 덤불
                new WorldTuning.PropScatter { every = 14f, side = new Vector2(5.5f, 14f), yawJitter = 180f, kinds = new[] { P("Bush", 1f) } },
                // 쓰러진 나무(6 m): 길과 나란히 ± 30°, 길에서 조금 떨어져
                new WorldTuning.PropScatter { every = 80f, side = new Vector2(11f, 18f), yawJitter = 30f, flipChance = 0.5f, kinds = new[] { P("FallenTreeRoots", 1f) } },
                // 돌연변이 식물
                new WorldTuning.PropScatter { every = 40f, side = new Vector2(6f, 14f), yawJitter = 180f,
                    kinds = new[] { P("MutantFlower", 40f), P("TentacleVine", 30f), P("GlowMushroom", 30f) } },
                // 버려진 것: 드럼통 · 철조망(길과 나란히)
                new WorldTuning.PropScatter { every = 75f, side = new Vector2(5.5f, 9f), yawJitter = 20f, flipChance = 0.5f,
                    kinds = new[] { P("RustyDrum", 60f), P("BarbedFence", 40f) } },
            };
            forest.landmarks = new[]
            {
                L("Signpost", 12f, -5.5f, 0f), // 길 시작 이정표
                // 캠프 한 곳(무리 90 m · 150 m 사이, 길 왼쪽)
                L("AbandonedTent", 118f, -13f, 70f),
                L("CampfireRemains", 114f, -9.5f, 0f),
                L("RustyDrum", 121.5f, -10f, 0f),
                L("EvolutionSign", 172f, -7f, 15f),
                L("Signpost", 278f, 6.5f, -10f), // 숲 던전 1 갈림길
                L("EvolutionSign", 332f, -6.5f, -12f),
            };
            forest.groundCover = new[]
            {
                new WorldTuning.GroundScatter { perSquareMeter = 0.1f, scale = new Vector2(1.3f, 1.9f), side = new Vector2(4.5f, 20f),
                    kinds = new[] { P("GrassClump", 35f), P("Fern", 25f), P("LeafLitter", 20f), P("FlowerWhite", 7f), P("FlowerYellow", 7f), P("FlowerPurple", 6f) } },
            };
        }

        // ---------- 도움 ----------

        private static void WriteIfChanged(string path, byte[] bytes)
        {
            if (File.Exists(path))
            {
                byte[] old = File.ReadAllBytes(path);
                if (old.Length == bytes.Length)
                {
                    bool same = true;
                    for (int i = 0; i < old.Length && same; i++) same = old[i] == bytes[i];
                    if (same) return;
                }
            }
            File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
