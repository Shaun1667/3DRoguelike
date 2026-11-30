using Game.Rules;
using UnityEditor;
using UnityEngine;
using P = Game.EditorTools.ShapePropKit;

namespace Game.EditorTools
{
    /// <summary>
    /// 오염 지대(지역 3)의 월드 소품 · 바닥 레이어 · 던전 테마를 만든다(메뉴 Tools/Game/Setup Polluted Zone, Setup World · Setup Floor Themes가 부름). 매번 같은 결과.
    /// - 죽은 나무 `Prefabs/World/Polluted/DeadTree_{Oak|Pine|Mutant}`: 숲 나무 프리팹에서 잎을 빼고 줄기 재질을 어둡게(새 모델 없음).
    /// - 던전 입구 `Polluted_PumpHouse`(도형 펌프장: 콘크리트 · 녹슨 관 · 탱크 · 오수).
    /// - 골짜기 바닥 레이어 `Art/Polluted/Ground/Polluted_{Floor|Trail|Rock|Toxic}.terrainlayer`(기존 숲 바닥 텍스처에 색조).
    /// - 던전 테마 "오염된 정수장" `Data/FloorThemes/PollutedWaterworks.asset`(콘크리트 · 녹 · 오수 통 · 관 · 탱크 도형 + VARCO 드럼통 · 독 웅덩이). 테마 에셋은 없을 때만 만든다.
    /// 지역 줄(WorldTuning.regions)은 <see cref="FillRegion"/>이 없을 때만 넣는다(있으면 에셋 값이 기준). 새 소품 = 표 한 줄.
    /// </summary>
    public static class PollutedZoneSetup
    {
        public const string PrefabFolder = "Assets/Game/Prefabs/World/Polluted";
        public const string ArtFolder = "Assets/Game/Art/Polluted";
        private const string GroundFolder = ArtFolder + "/Ground";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string FloorMaterialFolder = "Assets/Game/Art/Floor/Polluted";
        private const string WorldGroundFolder = "Assets/Game/Art/World/Ground";
        private const string CityGroundFolder = "Assets/Game/Art/City/Ground";
        public const string ThemePath = FloorThemeSetup.ThemeFolder + "/PollutedWaterworks.asset";
        public const string RegionId = "Polluted";
        public const string EntrancePath = PrefabFolder + "/Polluted_PumpHouse.prefab";

        private static readonly string[] DeadTreeKinds = { "Oak", "Pine", "Mutant" };
        /// <summary>죽은 줄기 색(VARCO 줄기 텍스처에 곱함) — 마르고 그을린 회갈색.</summary>
        private static readonly Color DeadBark = new Color(0.46f, 0.42f, 0.36f);

        public static string LayerPath(string name) => $"{GroundFolder}/Polluted_{name}.terrainlayer";
        public static string DeadTreePath(string kind) => $"{PrefabFolder}/DeadTree_{kind}.prefab";

        [MenuItem("Tools/Game/Setup Polluted Zone")]
        public static void Run()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(TreeSetup.PrefabPath("Oak")) == null) TreeSetup.Run();
            ForestPropSetup.EnsureBuilt();
            EnsureFolders();
            BuildDeadTrees();
            BuildWorldProps();
            BuildGroundLayers();
            BuildTheme();
            AssetDatabase.SaveAssets();
            Debug.Log($"[PollutedZoneSetup] 죽은 나무 {DeadTreeKinds.Length} · 입구 · 바닥 레이어 4 · 테마 {ThemePath}");
        }

        /// <summary>도시 → 오염 지대 이음매에서 도시 타일이 오염 바닥으로 바뀌는 길이(m) · 오염 타일 첫머리에서 흙길 · 독 얼룩이 서서히 나타나는 길이(m) · 경계선 흔들기(m).</summary>
        private const float SeamCityBlend = 36f, SeamPollutedFade = 24f, SeamEdgeNoise = 7f;

        /// <summary>
        /// 도시 타일(city)과 다음 오염 타일(polluted)의 이음매(직선 z = 오염 타일 시작)를 바닥 칠하기로 잇는다(높이는 이미 같다).
        /// - 도시 타일에 오염 바닥 · 바위 레이어를 더해(5 · 6번) 끝 SeamCityBlend m 동안 도시 바닥을 그것으로 바꾼다(경계는 노이즈로 들쭉날쭉).
        ///   바위 몸은 오염 타일 첫 줄의 바위 몸과 같게(절벽 위 · 옆도 이어짐).
        /// - 오염 타일 첫 SeamPollutedFade m는 흙길 · 독 얼룩을 바닥으로 눌러 이음매에서 양쪽이 같은 바닥이 되게.
        /// 난수 없이 고정 식 — 같은 타일에 한 번(Setup World가 타일을 새로 만든 뒤) 부르면 늘 같다. 이미 레이어가 더해진 타일이면 건너뛴다.
        /// 길 · NavMesh · 배치는 바꾸지 않는다(바닥 그림만).
        /// </summary>
        public static bool BlendCitySeam(Terrain city, Terrain polluted)
        {
            if (city == null || polluted == null) return false;
            TerrainData cd = city.terrainData, pd = polluted.terrainData;
            TerrainLayer[] cityLayers = cd.terrainLayers, pollutedLayers = pd.terrainLayers;
            if (cityLayers.Length != 4 || pollutedLayers.Length != 4) return false; // 이미 잇었거나 모양이 다름
            float seamZ = polluted.transform.position.z;
            Vector3 cityOrigin = city.transform.position, pollutedOrigin = polluted.transform.position;

            // 오염 타일 첫 줄의 바위 몸(x마다) — 도시 쪽 바위 바닥을 거기에 맞춤
            int pRes = pd.alphamapResolution;
            float[,,] firstRow = pd.GetAlphamaps(0, 0, pRes, 1);
            float RockAt(float x)
            {
                int xi = Mathf.Clamp(Mathf.FloorToInt((x - pollutedOrigin.x) / pd.size.x * pRes), 0, pRes - 1);
                return firstRow[0, xi, 2];
            }

            // 1) 오염 타일 첫머리: 흙길(1) · 독(3) → 바닥(0)
            int pRows = Mathf.Clamp(Mathf.CeilToInt((SeamPollutedFade + SeamEdgeNoise) / pd.size.z * pRes), 1, pRes);
            float[,,] pa = pd.GetAlphamaps(0, 0, pRes, pRows);
            for (int zi = 0; zi < pRows; zi++)
            {
                float z = pollutedOrigin.z + pd.size.z * (zi + 0.5f) / pRes;
                for (int xi = 0; xi < pRes; xi++)
                {
                    float x = pollutedOrigin.x + pd.size.x * (xi + 0.5f) / pRes;
                    float keep = Smooth((z - seamZ - 3f + SeamNoise(x, z)) / SeamPollutedFade);
                    float moved = (pa[zi, xi, 1] + pa[zi, xi, 3]) * (1f - keep);
                    pa[zi, xi, 1] *= keep;
                    pa[zi, xi, 3] *= keep;
                    pa[zi, xi, 0] += moved;
                }
            }
            pd.SetAlphamaps(0, 0, pa);

            // 2) 도시 타일 끝: 오염 바닥(4) · 바위(5) 레이어를 더해 서서히 바꾼다
            cd.terrainLayers = new[] { cityLayers[0], cityLayers[1], cityLayers[2], cityLayers[3], pollutedLayers[0], pollutedLayers[2] };
            int cRes = cd.alphamapResolution;
            int cRows = Mathf.Clamp(Mathf.CeilToInt((SeamCityBlend + SeamEdgeNoise) / cd.size.z * cRes), 1, cRes);
            int startRow = cRes - cRows;
            float[,,] ca = cd.GetAlphamaps(0, startRow, cRes, cRows);
            for (int r = 0; r < cRows; r++)
            {
                float z = cityOrigin.z + cd.size.z * (startRow + r + 0.5f) / cRes;
                for (int xi = 0; xi < cRes; xi++)
                {
                    float x = cityOrigin.x + cd.size.x * (xi + 0.5f) / cRes;
                    float t = Smooth((z - (seamZ - SeamCityBlend) + SeamNoise(x, z)) / SeamCityBlend);
                    t = Mathf.Max(t, Smooth((z - (seamZ - 2.5f)) / 2.5f)); // 이음매 바로 앞은 꼭 오염 바닥(오염 타일 첫 줄과 같게)
                    float rock = RockAt(x);
                    for (int k = 0; k < 4; k++) ca[r, xi, k] *= 1f - t;
                    ca[r, xi, 4] = t * (1f - rock);
                    ca[r, xi, 5] = t * rock;
                }
            }
            cd.SetAlphamaps(0, startRow, ca);
            EditorUtility.SetDirty(cd);
            EditorUtility.SetDirty(pd);
            AssetDatabase.SaveAssetIfDirty(cd);
            AssetDatabase.SaveAssetIfDirty(pd);
            Debug.Log($"[PollutedZoneSetup] 도시 → 오염 지대 바닥 이음매(z {seamZ:0.0}) 잇기: 도시 끝 {SeamCityBlend:0} m · 오염 첫 {SeamPollutedFade:0} m");
            return true;
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>이음매 경계선 흔들기(m, ±SeamEdgeNoise) — 직선으로 보이지 않게. 고정 식.</summary>
        private static float SeamNoise(float x, float z) =>
            ((Mathf.PerlinNoise(x * 0.06f + 2100f, z * 0.06f + 2100f) - 0.5f) * 1.4f + (Mathf.PerlinNoise(x * 0.21f + 2300f, z * 0.21f + 2300f) - 0.5f) * 0.6f) * SeamEdgeNoise;


        private static void EnsureFolders()
        {
            P.EnsureFolder(PrefabFolder);
            P.EnsureFolder(GroundFolder);
            P.EnsureFolder(MaterialFolder);
            P.EnsureFolder(MeshFolder);
            P.EnsureFolder(FloorMaterialFolder);
            P.EnsureFolder(FloorThemeSetup.ThemeFolder);
        }

        // ---------- 죽은 나무 ----------

        private static void BuildDeadTrees()
        {
            foreach (string kind in DeadTreeKinds)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(TreeSetup.PrefabPath(kind));
                if (source == null)
                {
                    Debug.LogError($"[PollutedZoneSetup] 나무 프리팹이 없습니다: {TreeSetup.PrefabPath(kind)}");
                    continue;
                }
                var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = $"DeadTree_{kind}";
                // 잎 카드(이름 *_Leaves)를 뺀다 — 가지만 남은 마른 나무
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (renderer.name.EndsWith("_Leaves")) Object.DestroyImmediate(renderer.gameObject);
                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer renderer in renderers)
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = BarkMaterial(kind, materials[i]);
                    renderer.sharedMaterials = materials;
                }
                var lod = root.GetComponent<LODGroup>();
                if (lod != null)
                {
                    lod.SetLODs(new[] { new LOD(0.05f, renderers) });
                    lod.RecalculateBounds();
                }
                // 바닥 자리(배치가 읽음, 충돌 아님 — 충돌은 나무의 줄기 캡슐 그대로)
                var trunk = root.GetComponent<CapsuleCollider>();
                var footprint = root.AddComponent<BoxCollider>();
                footprint.center = trunk != null ? new Vector3(trunk.center.x, 2f, trunk.center.z) : new Vector3(0f, 2f, 0f);
                footprint.size = new Vector3(1.6f, 4f, 1.6f);
                footprint.enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, DeadTreePath(kind));
                Object.DestroyImmediate(root);
            }
        }

        private static Material BarkMaterial(string kind, Material source)
        {
            string path = $"{MaterialFolder}/DeadTree_{kind}_Bark.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = source.shader;
            material.CopyPropertiesFromMaterial(source);
            material.SetColor("_BaseColor", DeadBark);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- 월드 소품(던전 입구) ----------

        private static Material M(string name, Color color, float metallic = 0f, float smoothness = 0.1f, Color emission = default, string texture = null) =>
            P.Lit($"{MaterialFolder}/{name}.mat", color, metallic, smoothness, emission, texture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texture) : null);

        private static Material[] PlantMaterials() => new[]
        {
            M("Polluted_Concrete", new Color(0.7f, 0.72f, 0.6f), 0f, 0.05f, default, CityGroundFolder + "/City_RubbleConcrete.png"), // 0
            M("Polluted_Rust", new Color(0.42f, 0.27f, 0.17f), 0.5f, 0.3f), // 1
            M("Polluted_Dark", new Color(0.07f, 0.07f, 0.06f), 0.2f, 0.2f), // 2
            M("Polluted_Sludge", new Color(0.32f, 0.55f, 0.1f), 0f, 0.7f, new Color(0.18f, 0.45f, 0.04f, 1f)), // 3 오수(약하게 빛남)
            M("Polluted_Warning", new Color(0.82f, 0.66f, 0.12f), 0.2f, 0.3f), // 4
            M("Polluted_Tank", new Color(0.26f, 0.36f, 0.27f), 0.4f, 0.35f), // 5 녹색 칠한 탱크
        };

        private static void BuildWorldProps()
        {
            Material[] mats = PlantMaterials();
            // 펌프장(던전 입구): 12 × 7 m, 정면(-Z) 문 x -1 · 폭 2.4 · 높이 2.8(WorldTuning doorwayCenter (-1, 1.4, -3.52))
            P.SaveProp(EntrancePath, $"{MeshFolder}/Polluted_PumpHouse.asset", "Polluted_PumpHouse", mats, new Vector3(12f, 5.6f, 7f), new[]
            {
                P.Cube(-1f, 2.5f, 0f, 9f, 5f, 7f, 0),
                P.Cube(-1f, 5.15f, 0f, 9.6f, 0.3f, 7.6f, 0),
                P.Cube(-2.35f, 1.5f, -3.6f, 0.3f, 3f, 0.2f, 1), P.Cube(0.35f, 1.5f, -3.6f, 0.3f, 3f, 0.2f, 1), P.Cube(-1f, 3.05f, -3.6f, 3f, 0.3f, 0.2f, 1),
                P.Cube(-1f, 3.9f, -3.56f, 3.6f, 0.7f, 0.08f, 4), // 경고판
                P.PipeX(-1f, 4.35f, -3.75f, 0.45f, 9f, 1), P.Cylinder(3.1f, 2.2f, -3.75f, 0.35f, 4.3f, 1), P.Cylinder(-5.1f, 2.2f, -3.2f, 0.3f, 4.3f, 1),
                P.Cylinder(4.6f, 2.3f, 0.8f, 2.6f, 4.6f, 5), P.Sphere(4.6f, 4.6f, 0.8f, 2.6f, 0.9f, 2.6f, 5), P.Cylinder(4.6f, 0.3f, 0.8f, 2.66f, 0.6f, 1),
                P.PipeX(3.4f, 3.6f, 0.8f, 0.4f, 1.6f, 1),
                P.Cylinder(4.2f, 0.06f, -2.6f, 2.2f, 0.12f, 3), // 오수 웅덩이
                P.Cylinder(-4.3f, 0.45f, -3.9f, 0.6f, 0.9f, 1), P.Cylinder(-3.6f, 0.45f, -4.1f, 0.6f, 0.9f, 4), // 드럼통
            });
        }

        // ---------- 바닥 레이어 ----------

        private static void BuildGroundLayers()
        {
            Texture2D dirt = AssetDatabase.LoadAssetAtPath<Texture2D>(WorldGroundFolder + "/Ground_DirtTrail.png");
            Texture2D polluted = AssetDatabase.LoadAssetAtPath<Texture2D>(WorldGroundFolder + "/Ground_PollutedSoil.png");
            Texture2D rock = P.SolidTexture($"{GroundFolder}/Polluted_RockSolid.asset", new Color(0.25f, 0.24f, 0.15f));
            // 채널 순서 = 숲 골짜기와 같음: 바닥 · 길 · 절벽 바위 · 오염 토양. 정한 것 (Claude, 확인 필요)
            P.TintedLayer(LayerPath("Floor"), dirt, 5f, 0.05f, new Color(0.78f, 0.74f, 0.5f)); // 마른 누런 흙
            P.TintedLayer(LayerPath("Trail"), dirt, 4f, 0.1f, new Color(0.55f, 0.5f, 0.38f)); // 밟힌 어두운 길
            P.TintedLayer(LayerPath("Rock"), rock, 4f, 0.05f, Color.white);
            P.TintedLayer(LayerPath("Toxic"), polluted, 5f, 0.05f, new Color(0.85f, 1f, 0.6f)); // 오염 토양(초록 기)
        }

        public static string[] ValleyLayers() => new[] { LayerPath("Floor"), LayerPath("Trail"), LayerPath("Rock"), LayerPath("Toxic") };

        // ---------- 던전 테마 "오염된 정수장" ----------

        /// <summary>테마 재질 · 도형 소품을 매번 같은 값으로 만들고, 테마 에셋은 없을 때만 만든다(고친 값 그대로).</summary>
        public static void BuildTheme()
        {
            EnsureFolders();
            ForestPropSetup.EnsureBuilt();
            string tex(string name) => $"{CityGroundFolder}/{name}.png";
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/PlantFloor.mat", tex("City_RubbleConcrete"), new Color(0.66f, 0.68f, 0.55f), 0f, 0.05f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/PlantStartFloor.mat", tex("City_WeedyPavement"), new Color(0.8f, 0.95f, 0.75f), 0f, 0.05f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/PlantBossFloor.mat", tex("City_RubbleConcrete"), new Color(1f, 0.62f, 0.55f), 0f, 0.05f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/PlantTreasureFloor.mat", tex("City_RubbleConcrete"), new Color(1f, 0.88f, 0.5f), 0f, 0.05f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/PlantWall.mat", tex("City_RubbleConcrete"), new Color(0.6f, 0.57f, 0.48f), 0f, 0.05f);
            BuildPlantProps();
            AssetDatabase.SaveAssets();

            if (AssetDatabase.LoadAssetAtPath<FloorTheme>(ThemePath) != null) return;
            var theme = ScriptableObject.CreateInstance<FloorTheme>();
            FillTheme(theme);
            AssetDatabase.CreateAsset(theme, ThemePath);
            AssetDatabase.SaveAssets();
        }

        public static FloorTheme LoadTheme() => AssetDatabase.LoadAssetAtPath<FloorTheme>(ThemePath);

        private static string Plant(string name) => $"{PrefabFolder}/{name}.prefab";

        private static void BuildPlantProps()
        {
            Material[] m = PlantMaterials();
            // 0 콘크리트 · 1 녹 · 2 어두운 쇠 · 3 오수 · 4 경고 노랑 · 5 녹색 탱크
            var rungs = new System.Collections.Generic.List<FloorThemeSetup.Part>
            {
                P.Cylinder(0f, 1.5f, 0f, 2.4f, 3f, 5), P.Sphere(0f, 3f, 0f, 2.4f, 0.8f, 2.4f, 5), P.Cylinder(0f, 0.25f, 0f, 2.46f, 0.5f, 1),
                P.Cylinder(0f, 2.2f, 0f, 2.44f, 0.25f, 4), P.Cube(-0.25f, 1.6f, -1.25f, 0.06f, 3f, 0.06f, 2), P.Cube(0.25f, 1.6f, -1.25f, 0.06f, 3f, 0.06f, 2),
            };
            for (int i = 0; i < 7; i++) rungs.Add(P.Cube(0f, 0.35f + i * 0.4f, -1.25f, 0.5f, 0.04f, 0.04f, 2));
            P.SaveProp(Plant("Plant_Tank"), $"{MeshFolder}/Plant_Tank.asset", "Plant_Tank", m, new Vector3(2.6f, 3.4f, 2.6f), rungs.ToArray());

            P.SaveProp(Plant("Plant_PipeRun"), $"{MeshFolder}/Plant_PipeRun.asset", "Plant_PipeRun", m, new Vector3(4f, 1.5f, 0.9f), new[]
            {
                P.PipeX(0f, 0.55f, 0f, 0.55f, 4f, 1), P.PipeX(0f, 1.2f, 0.05f, 0.38f, 4f, 1),
                P.PipeX(-1.2f, 0.55f, 0f, 0.7f, 0.08f, 2), P.PipeX(1.2f, 0.55f, 0f, 0.7f, 0.08f, 2), P.PipeX(-0.4f, 1.2f, 0.05f, 0.5f, 0.08f, 2),
                P.Cube(-1.6f, 0.4f, 0.15f, 0.12f, 0.8f, 0.5f, 2), P.Cube(1.6f, 0.4f, 0.15f, 0.12f, 0.8f, 0.5f, 2),
                P.PipeZ(0.6f, 1.2f, -0.35f, 0.45f, 0.06f, 4), P.PipeZ(0.6f, 1.2f, -0.22f, 0.06f, 0.25f, 2),
                P.Cylinder(0.9f, 0.04f, -0.25f, 0.9f, 0.04f, 3), // 새어 나온 오수
            });

            P.SaveProp(Plant("Plant_SludgeVat"), $"{MeshFolder}/Plant_SludgeVat.asset", "Plant_SludgeVat", m, new Vector3(3f, 1.1f, 3f), new[]
            {
                P.Cylinder(0f, 0.5f, 0f, 3f, 1f, 0), P.Cylinder(0f, 1.0f, 0f, 3.06f, 0.12f, 1), P.Cylinder(0f, 1.03f, 0f, 2.6f, 0.04f, 3),
                P.PipeX(1.7f, 0.7f, 0f, 0.3f, 0.6f, 1),
            });

            P.SaveProp(Plant("Plant_ValvePanel"), $"{MeshFolder}/Plant_ValvePanel.asset", "Plant_ValvePanel", m, new Vector3(1.8f, 2.1f, 0.5f), new[]
            {
                P.Cube(0f, 1.05f, 0f, 1.8f, 2.1f, 0.4f, 2), P.PipeZ(-0.45f, 1.3f, -0.24f, 0.5f, 0.05f, 4), P.PipeZ(0.45f, 1.3f, -0.24f, 0.5f, 0.05f, 4),
                P.PipeZ(0f, 1.75f, -0.22f, 0.22f, 0.04f, 3), P.Cylinder(-0.55f, 2.6f, 0f, 0.18f, 1f, 1), P.Cylinder(0.55f, 2.6f, 0f, 0.18f, 1f, 1),
                P.Cube(0f, 0.45f, -0.21f, 1.4f, 0.12f, 0.02f, 4),
            });

            P.SaveProp(Plant("Plant_DrumStack"), $"{MeshFolder}/Plant_DrumStack.asset", "Plant_DrumStack", m, new Vector3(1.4f, 1f, 1.4f), new[]
            {
                P.Cylinder(-0.33f, 0.45f, -0.3f, 0.6f, 0.9f, 1), P.Cylinder(0.33f, 0.45f, -0.2f, 0.6f, 0.9f, 5), P.Cylinder(0f, 0.45f, 0.35f, 0.6f, 0.9f, 4),
                P.Cylinder(0.1f, 0.02f, -0.6f, 0.9f, 0.03f, 3),
            });

            P.SaveProp(Plant("Plant_PipeElbow"), $"{MeshFolder}/Plant_PipeElbow.asset", "Plant_PipeElbow", m, new Vector3(1.8f, 1.4f, 1.4f), new[]
            {
                P.PipeX(-0.1f, 0.35f, 0f, 0.5f, 1.6f, 1), P.Cylinder(0.7f, 0.8f, 0f, 0.5f, 0.9f, 1), P.Sphere(0.7f, 0.35f, 0f, 0.55f, 0.55f, 0.55f, 1),
                P.Cylinder(0.7f, 1.27f, 0f, 0.5f, 0.05f, 4), P.Cube(-0.6f, 0.15f, 0f, 0.15f, 0.3f, 0.8f, 2), P.PipeX(-0.95f, 0.35f, 0f, 0.62f, 0.08f, 2),
            });
        }

        /// <summary>오염 지대 던전 "오염된 정수장" 첫 값. 정한 것 (Claude, 확인 필요).</summary>
        private static void FillTheme(FloorTheme theme)
        {
            Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{FloorMaterialFolder}/{name}.mat");
            theme.displayName = "오염된 정수장";
            theme.floor = Mat("PlantFloor");
            theme.startFloor = Mat("PlantStartFloor");
            theme.bossFloor = Mat("PlantBossFloor");
            theme.treasureFloor = Mat("PlantTreasureFloor");
            theme.wall = Mat("PlantWall");
            theme.floorTile = 6f;
            theme.wallTile = 5f;
            // 독성 초록 안개 · 누런 빛
            theme.ambientColor = new Color(0.42f, 0.46f, 0.34f);
            theme.fog = true;
            theme.fogColor = new Color(0.3f, 0.38f, 0.18f);
            theme.fogStart = 12f;
            theme.fogEnd = 65f;
            theme.sunColor = new Color(0.9f, 0.95f, 0.7f);
            theme.sunIntensity = 0.75f;

            string varco = ForestPropSetup.PrefabFolder;
            const string city = "Assets/Game/Prefabs/World/City";
            FloorTheme.Prop T(string path, float weight, DressingPlace place, float scale, float yawOffset, float yawJitter) =>
                P.ThemeProp(path, weight, place, scale, yawOffset, yawJitter);
            theme.props = new[]
            {
                // 벽 앞: 관 · 탱크 · 밸브판 · 드럼통 · 잔해(정면이 방 안쪽)
                T(Plant("Plant_PipeRun"), 30f, DressingPlace.Wall, 1f, 0f, 3f),
                T(Plant("Plant_Tank"), 12f, DressingPlace.Wall, 1f, 0f, 20f),
                T(Plant("Plant_ValvePanel"), 14f, DressingPlace.Wall, 1f, 0f, 3f),
                T(Plant("Plant_DrumStack"), 10f, DressingPlace.Wall, 1f, 0f, 180f),
                T($"{varco}/Forest_RustyDrum.prefab", 10f, DressingPlace.Wall, 1f, 0f, 180f),
                T($"{city}/City_Debris.prefab", 8f, DressingPlace.Wall, 0.6f, 0f, 8f),
                T($"{city}/City_Barrier.prefab", 8f, DressingPlace.Wall, 1f, 0f, 6f),
                T($"{varco}/Forest_BarbedFence.prefab", 6f, DressingPlace.Wall, 1f, 0f, 4f),
                T($"{varco}/Forest_TentacleVine.prefab", 4f, DressingPlace.Wall, 1f, 0f, 180f),
                T($"{varco}/Forest_MutantFlower.prefab", 3f, DressingPlace.Wall, 1f, 0f, 180f),
                T($"{varco}/Forest_GlowMushroom.prefab", 3f, DressingPlace.Wall, 1f, 0f, 180f),
                // 방 안 엄폐물(높이 1.6 m 이하): 오수 통 · 굽은 관 · 드럼통 · 방벽 · 잔해
                T(Plant("Plant_SludgeVat"), 18f, DressingPlace.Open, 1f, 0f, 180f),
                T(Plant("Plant_PipeElbow"), 16f, DressingPlace.Open, 1f, 0f, 180f),
                T(Plant("Plant_DrumStack"), 14f, DressingPlace.Open, 1f, 0f, 180f),
                T($"{city}/City_Barrier.prefab", 14f, DressingPlace.Open, 1f, 0f, 180f),
                T($"{city}/City_Debris.prefab", 12f, DressingPlace.Open, 0.75f, 0f, 180f),
                T($"{varco}/Forest_RustyDrum.prefab", 8f, DressingPlace.Open, 1f, 0f, 180f),
                // 바닥 장식(충돌 없음): 독 웅덩이 많이 · 이끼 자갈 · 낙엽 · 버섯
                T($"{varco}/Forest_ToxicPuddle.prefab", 40f, DressingPlace.Ground, 1.3f, 0f, 180f),
                T($"{varco}/Forest_MossyPebbles.prefab", 15f, DressingPlace.Ground, 1.3f, 0f, 180f),
                T($"{varco}/Forest_LeafLitter.prefab", 10f, DressingPlace.Ground, 1.4f, 0f, 180f),
                T($"{varco}/Forest_MushroomCluster.prefab", 6f, DressingPlace.Ground, 1.3f, 0f, 180f),
            };
            theme.wallPropsPerCell = new Vector2Int(4, 6);
            theme.openPropsPerCell = new Vector2Int(1, 3);
            theme.groundPropsPerCell = new Vector2Int(10, 16);
            theme.wallBandDepth = 3.2f;
            theme.doorClearance = 4f;
            theme.spawnClearance = 2f;
            theme.centerClearance = 4f;
            theme.laneHalfWidth = 2.5f;
            theme.propGap = 0.4f;
            theme.openWallMargin = 5f;
        }

        // ---------- 월드 지역 줄 ----------

        /// <summary>
        /// 오염 지대 지역 줄 · 길 점 · 던전 · 길 위 무리를 WorldTuning에 넣는다(지역 id가 없을 때만 — 있으면 에셋 값이 기준). 정한 것 (Claude, 확인 필요, BALANCE 13-3).
        /// 길: 도시 끝(40, 700)에서 북쪽으로 140 m 곧게(도시 지형 타일 z 805 m까지 길이 휘지 않아 도시 쪽 높이 · 바닥이 그대로) → (15, 960) → (35, 1060).
        /// 지역은 도시 길 끝(그때 길 길이 = 약 715.6 m)에서 시작해 도시 배치 · 경계 벽이 그대로이고, 지형 타일은 도시 타일 끝 z 805 m부터(tileStartZ).
        /// </summary>
        public static bool FillRegion(WorldTuning tuning)
        {
            if (tuning.regions == null || tuning.regions.Length < 2) return false;
            foreach (WorldTuning.Region existing in tuning.regions) if (existing.id == RegionId) return false;
            float start = tuning.ToRoute().Length; // 도시 길 끝(도시 지역 끝 = 이 값이어야 도시 배치 난수가 그대로)
            float cityTileEnd = tuning.ToRoute().PointAt(start).z + tuning.valleyHalfWidth + tuning.cliffWidth + tuning.terrainMargin;
            if (AssetDatabase.LoadAssetAtPath<FloorTheme>(ThemePath) == null) BuildTheme();

            var route = new System.Collections.Generic.List<Vector2>(tuning.route)
            {
                new Vector2(40f, 840f), new Vector2(15f, 960f), new Vector2(35f, 1060f),
            };
            tuning.route = route.ToArray();

            var region = new WorldTuning.Region
            {
                id = RegionId, displayName = "오염 지대", startDistance = start, blendDistance = 40f, tileStartZ = cityTileEnd,
                // 독성 초록 안개 · 누런 하늘빛
                ambientColor = new Color(0.47f, 0.48f, 0.33f), fogColor = new Color(0.5f, 0.55f, 0.32f), fogStart = 14f, fogEnd = 190f,
                skyTint = new Color(0.72f, 0.6f, 0.24f, 1f),
                treeDensity = 0f,
                valleyLayers = ValleyLayers(), valleyPollution = 0.6f,
                layoutSeed = 31, prefabFolder = PrefabFolder, layoutMargin = new Vector2(30f, 18f), clearLaneHalfWidth = 4.5f, siteClearRadius = 9f,
                // 골짜기 바깥 보이지 않는 벽: 섞이는 동안(절벽이 낮을 때) 골짜기 밖 절벽 위로 나가지 않게(골짜기 반폭 55 + 2)
                boundaryHalfWidth = 57f,
            };
            WorldTuning.Pick K(string id, float weight) => new WorldTuning.Pick { id = id, weight = weight };
            const string forest = "Forest/Props/";
            const string city = "City/";
            region.props = new[]
            {
                // 죽은 나무: 길 가까이 드문드문 · 골짜기 안쪽은 촘촘히
                new WorldTuning.PropScatter { every = 16f, side = new Vector2(8f, 22f), yawJitter = 180f,
                    kinds = new[] { K("DeadTree_Oak", 40f), K("DeadTree_Pine", 30f), K("DeadTree_Mutant", 30f) } },
                new WorldTuning.PropScatter { every = 9f, side = new Vector2(22f, 50f), yawJitter = 180f,
                    kinds = new[] { K("DeadTree_Oak", 35f), K("DeadTree_Pine", 30f), K("DeadTree_Mutant", 35f) } },
                // 녹슨 드럼통
                new WorldTuning.PropScatter { every = 26f, side = new Vector2(5.5f, 12f), yawJitter = 180f, kinds = new[] { K(forest + "Forest_RustyDrum", 1f) } },
                // 철조망(길과 나란히)
                new WorldTuning.PropScatter { every = 45f, side = new Vector2(5.5f, 10f), yawJitter = 20f, flipChance = 0.5f, kinds = new[] { K(forest + "Forest_BarbedFence", 1f) } },
                // 도시 잔해 · 버려진 차 · 바리케이드
                new WorldTuning.PropScatter { every = 40f, side = new Vector2(7f, 20f), yawJitter = 180f,
                    kinds = new[] { K(city + "City_Debris", 50f), K(city + "City_Car", 30f), K(city + "City_Barricade", 20f) } },
                // 돌연변이 식물
                new WorldTuning.PropScatter { every = 30f, side = new Vector2(6f, 16f), yawJitter = 180f,
                    kinds = new[] { K(forest + "Forest_MutantFlower", 35f), K(forest + "Forest_TentacleVine", 35f), K(forest + "Forest_GlowMushroom", 30f) } },
                // 바위 무더기
                new WorldTuning.PropScatter { every = 35f, side = new Vector2(6f, 18f), yawJitter = 180f,
                    kinds = new[] { K(forest + "Forest_RockPile", 50f), K(forest + "Forest_RockLarge", 50f) } },
            };
            WorldTuning.RoadsideProp L(string id, float distance, float side, float yaw) => new WorldTuning.RoadsideProp { id = id, routeDistance = distance, side = side, yaw = yaw };
            region.landmarks = new[]
            {
                L(forest + "Forest_EvolutionSign", start + 24f, -6.5f, 12f), // 오염 지대 들머리 경고판
                L(forest + "Forest_Signpost", 905f, 6.5f, -10f), // 정수장 갈림길
                L(forest + "Forest_EvolutionSign", 985f, -7f, -12f), // 관문 3 앞
            };
            region.gateProps = new[]
            {
                // 관문 2(도시 던전 뒤) 너머 좁은 고개: 철조망 · 드럼통 · 경고판(가운데 5 m 비움)
                new WorldTuning.PlacedProp { id = forest + "Forest_BarbedFence", position = new Vector2(-4.3f, 9f), yaw = 0f },
                new WorldTuning.PlacedProp { id = forest + "Forest_BarbedFence", position = new Vector2(4.3f, 9f), yaw = 0f },
                new WorldTuning.PlacedProp { id = forest + "Forest_RustyDrum", position = new Vector2(4.6f, 12.5f), yaw = 0f },
                new WorldTuning.PlacedProp { id = forest + "Forest_RustyDrum", position = new Vector2(-4.7f, 14f), yaw = 30f },
            };
            region.groundCover = new[]
            {
                // 독 웅덩이 많이(충돌 없음, 발광)
                new WorldTuning.GroundScatter { perSquareMeter = 0.025f, scale = new Vector2(1f, 1.8f), side = new Vector2(4.5f, 35f), kinds = new[] { K(forest + "Forest_ToxicPuddle", 1f) } },
                // 마른 낙엽 · 이끼 자갈 · 버섯
                new WorldTuning.GroundScatter { perSquareMeter = 0.03f, scale = new Vector2(1.2f, 1.7f), side = new Vector2(4.5f, 30f),
                    kinds = new[] { K(forest + "Forest_LeafLitter", 50f), K(forest + "Forest_MossyPebbles", 30f), K(forest + "Forest_MushroomCluster", 20f) } },
            };
            // 경계 바위산: 숲 띠 그대로 + 오염 색조 프리팹
            WorldTuning.Region forestCopy = tuning.regions[0];
            if (forestCopy.cliffs == null || forestCopy.cliffs.Length == 0) ForestCliffSetup.ApplyForestCliffs(ref forestCopy);
            region.cliffs = (WorldTuning.CliffBand[])forestCopy.cliffs.Clone();
            region.cliffFolder = ForestCliffSetup.PollutedPrefabFolder;
            region.cliffClearHalfWidth = 6.5f;

            var regions = new System.Collections.Generic.List<WorldTuning.Region>(tuning.regions) { region };
            tuning.regions = regions.ToArray();

            var dungeons = new System.Collections.Generic.List<WorldTuning.DungeonSite>(tuning.dungeons)
            {
                new WorldTuning.DungeonSite
                {
                    displayName = "오염 지대 던전 — 오염된 정수장", routeDistance = 945f, sideOffset = 20f,
                    entrancePrefab = EntrancePath, doorwayCenter = new Vector3(-1f, 1.4f, -3.52f), doorwaySize = new Vector2(2.4f, 2.8f),
                    interiorTheme = LoadTheme(), boss = null, // 보스는 비움(보스 방도 일반 적) — 후보는 보고
                },
            };
            tuning.dungeons = dungeons.ToArray();

            var encounters = new System.Collections.Generic.List<WorldTuning.EncounterSite>(tuning.encounters)
            {
                new WorldTuning.EncounterSite { routeDistance = 775f, sideOffset = -8f, count = 3 },
                new WorldTuning.EncounterSite { routeDistance = 830f, sideOffset = 9f, count = 4 },
                new WorldTuning.EncounterSite { routeDistance = 880f, sideOffset = -7f, count = 4 },
                new WorldTuning.EncounterSite { routeDistance = 922f, sideOffset = 8f, count = 4 },
            };
            tuning.encounters = encounters.ToArray();
            EditorUtility.SetDirty(tuning);
            Debug.Log($"[PollutedZoneSetup] 오염 지대 지역 줄을 WorldTuning에 넣었습니다(시작 {start:0.0} m · 타일 z {cityTileEnd:0.0} m · 던전 945 m · 무리 4곳).");
            return true;
        }
    }
}
