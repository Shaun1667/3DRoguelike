using Game.Rules;
using UnityEditor;
using UnityEngine;
using P = Game.EditorTools.ShapePropKit;

namespace Game.EditorTools
{
    /// <summary>
    /// Evolution 시설(지역 4, 마지막)의 그레이박스 월드 소품 · 바닥 레이어 · 던전 테마를 만든다(메뉴 Tools/Game/Setup Evolution Facility,
    /// Setup World · Setup Floor Themes가 부름). 매번 같은 결과, 새 모델 없음(도형 + 기존 소품).
    /// - 월드 소품 `Prefabs/World/Facility`: 콘크리트 담(철선) · 경비 초소 · 컨테이너 · 쌓은 컨테이너 · 조명탑 · 연구동 입구(던전 입구).
    /// - 바닥 레이어 `Art/Facility/Ground/Facility_{Road|Side|Ground|Mix}.terrainlayer`(도시 바닥 텍스처에 차가운 색조).
    /// - 던전 테마 "Evolution 연구동" `Data/FloorThemes/EvolutionLab.asset`(흰 · 은색 벽, 차가운 조명, 실험 캡슐 · 콘솔 · 서버 · 작업대 · 상자 도형). 테마 에셋은 없을 때만 만든다.
    /// 지역 줄은 <see cref="FillRegion"/>이 없을 때만 넣는다(있으면 에셋 값이 기준).
    /// </summary>
    public static class FacilitySetup
    {
        public const string PrefabFolder = "Assets/Game/Prefabs/World/Facility";
        public const string ArtFolder = "Assets/Game/Art/Facility";
        private const string GroundFolder = ArtFolder + "/Ground";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string FloorMaterialFolder = "Assets/Game/Art/Floor/Facility";
        private const string CityGroundFolder = "Assets/Game/Art/City/Ground";
        public const string ThemePath = FloorThemeSetup.ThemeFolder + "/EvolutionLab.asset";
        public const string RegionId = "Facility";
        public const string EntrancePath = PrefabFolder + "/Facility_LabEntrance.prefab";
        /// <summary>마지막 관문(시설 던전 뒤) 글자 — 성향 엔딩이 아직 없다.</summary>
        public const string FinalGateLabel = "엔딩 — 준비 중";

        public static string LayerPath(string name) => $"{GroundFolder}/Facility_{name}.terrainlayer";
        private static string Prefab(string name) => $"{PrefabFolder}/{name}.prefab";

        [MenuItem("Tools/Game/Setup Evolution Facility")]
        public static void Run()
        {
            ForestPropSetup.EnsureBuilt();
            EnsureFolders();
            BuildWorldProps();
            BuildGroundLayers();
            BuildTheme();
            AssetDatabase.SaveAssets();
            Debug.Log($"[FacilitySetup] 시설 소품 6 · 바닥 레이어 4 · 테마 {ThemePath}");
        }

        private static void EnsureFolders()
        {
            P.EnsureFolder(PrefabFolder);
            P.EnsureFolder(GroundFolder);
            P.EnsureFolder(MaterialFolder);
            P.EnsureFolder(MeshFolder);
            P.EnsureFolder(FloorMaterialFolder);
            P.EnsureFolder(FloorThemeSetup.ThemeFolder);
        }

        private static Material M(string name, Color color, float metallic = 0f, float smoothness = 0.2f, Color emission = default, string texture = null) =>
            P.Lit($"{MaterialFolder}/{name}.mat", color, metallic, smoothness, emission, texture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texture) : null);

        /// <summary>0 콘크리트 · 1 강철 · 2 어두운 · 3 유리 · 4 조명 · 5 경고 노랑 · 6 흰 패널 · 7 주황 컨테이너 · 8 파랑 컨테이너 · 9 청록 발광 · 10 실험 액체</summary>
        private static Material[] Materials() => new[]
        {
            M("Facility_Concrete", new Color(0.82f, 0.82f, 0.8f), 0f, 0.05f, default, CityGroundFolder + "/City_RubbleConcrete.png"),
            M("Facility_Steel", new Color(0.56f, 0.59f, 0.63f), 0.7f, 0.45f),
            M("Facility_Dark", new Color(0.08f, 0.09f, 0.1f), 0.3f, 0.3f),
            M("Facility_Glass", new Color(0.22f, 0.36f, 0.44f), 0.2f, 0.85f, new Color(0.04f, 0.09f, 0.12f, 1f)),
            M("Facility_Lamp", new Color(1f, 0.97f, 0.88f), 0f, 0.5f, new Color(2.4f, 2.3f, 2f, 1f)),
            M("Facility_Warning", new Color(0.85f, 0.7f, 0.12f), 0.2f, 0.3f),
            M("Facility_White", new Color(0.9f, 0.92f, 0.94f), 0.1f, 0.4f),
            M("Facility_ContainerOrange", new Color(0.62f, 0.3f, 0.14f), 0.4f, 0.3f),
            M("Facility_ContainerBlue", new Color(0.18f, 0.3f, 0.45f), 0.4f, 0.3f),
            M("Facility_Glow", new Color(0.3f, 0.85f, 0.95f), 0f, 0.6f, new Color(0.25f, 1.2f, 1.4f, 1f)),
            M("Facility_Liquid", new Color(0.2f, 0.75f, 0.6f), 0.1f, 0.9f, new Color(0.08f, 0.55f, 0.42f, 1f)),
        };

        // ---------- 월드 소품 ----------

        private static void BuildWorldProps()
        {
            Material[] m = Materials();
            string mesh(string name) => $"{MeshFolder}/{name}.asset";

            // 콘크리트 담 6 m(위에 철선) — 길가 줄(정면 -Z가 길, 아래 노란 띠)
            P.SaveProp(Prefab("Facility_Wall"), mesh("Facility_Wall"), "Facility_Wall", m, new Vector3(6f, 3.6f, 0.6f), new[]
            {
                // 모양은 6.4 m(충돌 6 m) — 길가 줄의 틈(0.3 m 넘게 떼야 겹침 검사를 통과)을 가린다
                P.Cube(0f, 1.6f, 0f, 6.4f, 3.2f, 0.5f, 0), P.Cube(0f, 3.25f, 0f, 6.45f, 0.12f, 0.6f, 1),
                P.Cube(-3.1f, 3.6f, 0f, 0.06f, 0.6f, 0.06f, 1), P.Cube(0f, 3.6f, 0f, 0.06f, 0.6f, 0.06f, 1), P.Cube(3.1f, 3.6f, 0f, 0.06f, 0.6f, 0.06f, 1),
                P.PipeX(0f, 3.5f, 0f, 0.03f, 6.4f, 1), P.PipeX(0f, 3.7f, 0f, 0.03f, 6.4f, 1), P.PipeX(0f, 3.88f, 0f, 0.03f, 6.4f, 1),
                P.Cube(0f, 0.2f, -0.26f, 6.4f, 0.4f, 0.02f, 5),
            });

            // 경비 초소 3 × 3 m(정면 창 · 지붕 조명)
            P.SaveProp(Prefab("Facility_GuardPost"), mesh("Facility_GuardPost"), "Facility_GuardPost", m, new Vector3(3f, 3.2f, 3f), new[]
            {
                P.Cube(0f, 1.3f, 0f, 2.8f, 2.6f, 2.8f, 6), P.Cube(0f, 1.75f, -1.41f, 2.4f, 0.8f, 0.04f, 3),
                P.Cube(-1.41f, 1.75f, 0f, 0.04f, 0.8f, 2.2f, 3), P.Cube(1.41f, 1.75f, 0f, 0.04f, 0.8f, 2.2f, 3),
                P.Cube(0f, 2.75f, 0f, 3.2f, 0.25f, 3.2f, 1), P.Cube(0f, 3.0f, -0.6f, 0.5f, 0.25f, 0.5f, 4),
                P.Cube(0f, 0.15f, -1.45f, 2.8f, 0.3f, 0.06f, 5),
            });

            // 컨테이너 6 × 2.6 × 2.44 m(긴 변이 x — 길가 줄에서 긴 변이 길과 나란히)
            FloorThemeSetup.Part[] Container(float y, int color)
            {
                var parts = new System.Collections.Generic.List<FloorThemeSetup.Part> { P.Cube(0f, y + 1.3f, 0f, 6.06f, 2.6f, 2.44f, color) };
                for (int i = 0; i < 9; i++) parts.Add(P.Cube(-2.8f + i * 0.7f, y + 1.3f, -1.23f, 0.08f, 2.4f, 0.04f, color)); // 골판 무늬
                parts.Add(P.Cube(0f, y + 2.62f, 0f, 6.1f, 0.06f, 2.48f, 2));
                parts.Add(P.Cube(2.99f, y + 1.3f, 0f, 0.1f, 2.5f, 2.3f, 2)); // 문 쪽
                return parts.ToArray();
            }
            P.SaveProp(Prefab("Facility_Container"), mesh("Facility_Container"), "Facility_Container", m, new Vector3(6.06f, 2.6f, 2.44f), Container(0f, 7));
            var stack = new System.Collections.Generic.List<FloorThemeSetup.Part>(Container(0f, 8));
            foreach (FloorThemeSetup.Part part in Container(2.62f, 7))
            {
                FloorThemeSetup.Part moved = part;
                moved.position += new Vector3(0.35f, 0f, 0.1f);
                stack.Add(moved);
            }
            P.SaveProp(Prefab("Facility_ContainerStack"), mesh("Facility_ContainerStack"), "Facility_ContainerStack", m, new Vector3(6.06f, 5.24f, 2.44f), stack.ToArray());

            // 조명탑 11.5 m(머리 조명이 길(-Z) 쪽)
            P.SaveProp(Prefab("Facility_LightTower"), mesh("Facility_LightTower"), "Facility_LightTower", m, new Vector3(1.2f, 12f, 1.2f), new[]
            {
                P.Cube(0f, 0.3f, 0f, 1.1f, 0.6f, 1.1f, 0), P.Cylinder(0f, 5.8f, 0f, 0.3f, 11f, 1),
                P.Cube(0f, 11.4f, -0.2f, 2.2f, 0.7f, 0.5f, 1),
                P.Cube(-0.55f, 11.4f, -0.47f, 0.8f, 0.45f, 0.05f, 4), P.Cube(0.55f, 11.4f, -0.47f, 0.8f, 0.45f, 0.05f, 4),
                P.Cube(0f, 1.2f, -0.17f, 0.35f, 0.5f, 0.06f, 5),
            });

            // 연구동 입구(던전 입구): 16 × 8 × 10 m 흰 건물, 정면 가운데 문 3 × 3 m(WorldTuning doorwayCenter (0, 1.5, -5.02)), 차양 · 청록 띠
            P.SaveProp(EntrancePath, mesh("Facility_LabEntrance"), "Facility_LabEntrance", m, new Vector3(16f, 8f, 10f), new[]
            {
                P.Cube(0f, 4f, 0f, 16f, 8f, 10f, 6), P.Cube(0f, 8.1f, 0f, 16.3f, 0.25f, 10.3f, 1),
                P.Cube(0f, 6.8f, -5.03f, 16f, 0.35f, 0.04f, 9), P.Cube(0f, 0.3f, -5.03f, 16f, 0.6f, 0.04f, 1),
                P.Cube(-1.75f, 1.6f, -5.08f, 0.3f, 3.3f, 0.12f, 1), P.Cube(1.75f, 1.6f, -5.08f, 0.3f, 3.3f, 0.12f, 1), P.Cube(0f, 3.2f, -5.08f, 3.8f, 0.3f, 0.12f, 1),
                P.Cube(0f, 3.75f, -6.1f, 5f, 0.25f, 2.2f, 1), P.Cylinder(-2.3f, 1.85f, -7f, 0.18f, 3.7f, 1), P.Cylinder(2.3f, 1.85f, -7f, 0.18f, 3.7f, 1),
                P.Cube(0f, 5.4f, -5.04f, 6f, 1f, 0.04f, 2), P.Cube(0f, 5.4f, -5.06f, 5.2f, 0.18f, 0.02f, 9),
                P.Cube(-5.5f, 4.2f, -5.03f, 3f, 1.4f, 0.04f, 3), P.Cube(5.5f, 4.2f, -5.03f, 3f, 1.4f, 0.04f, 3),
            });
        }

        // ---------- 바닥 레이어 ----------

        private static void BuildGroundLayers()
        {
            Texture2D T(string name) => CitySetup_GroundTexture(name);
            P.TintedLayer(LayerPath("Road"), T("City_Asphalt"), 10f, 0.1f, new Color(0.7f, 0.72f, 0.76f));
            P.TintedLayer(LayerPath("Side"), T("City_Sidewalk"), 4f, 0.05f, new Color(0.92f, 0.93f, 0.95f));
            P.TintedLayer(LayerPath("Ground"), T("City_RubbleConcrete"), 6f, 0.05f, new Color(0.86f, 0.87f, 0.88f));
            P.TintedLayer(LayerPath("Mix"), T("City_WeedyPavement"), 5f, 0.05f, new Color(0.78f, 0.8f, 0.74f));
        }

        private static Texture2D CitySetup_GroundTexture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{CityGroundFolder}/{name}.png");

        public static string[] GroundLayers() => new[] { LayerPath("Road"), LayerPath("Side"), LayerPath("Ground"), LayerPath("Mix") };

        // ---------- 던전 테마 "Evolution 연구동" ----------

        public static void BuildTheme()
        {
            EnsureFolders();
            string tex(string name) => $"{CityGroundFolder}/{name}.png";
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/LabFloor.mat", tex("City_Sidewalk"), new Color(0.86f, 0.9f, 0.94f), 0f, 0.25f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/LabStartFloor.mat", tex("City_Sidewalk"), new Color(0.78f, 0.96f, 0.86f), 0f, 0.25f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/LabBossFloor.mat", tex("City_Sidewalk"), new Color(0.96f, 0.68f, 0.68f), 0f, 0.25f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/LabTreasureFloor.mat", tex("City_Sidewalk"), new Color(0.98f, 0.9f, 0.6f), 0f, 0.25f);
            FloorThemeSetup.WriteMaterial($"{FloorMaterialFolder}/LabWall.mat", null, new Color(0.86f, 0.89f, 0.93f), 0.25f, 0.45f);
            BuildLabProps();
            AssetDatabase.SaveAssets();

            if (AssetDatabase.LoadAssetAtPath<FloorTheme>(ThemePath) != null) return;
            var theme = ScriptableObject.CreateInstance<FloorTheme>();
            FillTheme(theme);
            AssetDatabase.CreateAsset(theme, ThemePath);
            AssetDatabase.SaveAssets();
        }

        public static FloorTheme LoadTheme() => AssetDatabase.LoadAssetAtPath<FloorTheme>(ThemePath);

        private static void BuildLabProps()
        {
            Material[] m = Materials();
            string mesh(string name) => $"{MeshFolder}/{name}.asset";
            // 실험 캡슐: 강철 받침 · 빛나는 액체 기둥 · 흰 고리 · 위 뚜껑 · 천장 관
            P.SaveProp(Prefab("Lab_Capsule"), mesh("Lab_Capsule"), "Lab_Capsule", m, new Vector3(1.5f, 2.7f, 1.5f), new[]
            {
                P.Cylinder(0f, 0.2f, 0f, 1.5f, 0.4f, 1), P.Cylinder(0f, 1.3f, 0f, 1.1f, 1.9f, 10), P.Cylinder(0f, 0.45f, 0f, 1.24f, 0.1f, 6),
                P.Cylinder(0f, 2.2f, 0f, 1.24f, 0.1f, 6), P.Cylinder(0f, 2.5f, 0f, 1.5f, 0.4f, 1), P.Cylinder(0.45f, 3.1f, 0.3f, 0.14f, 0.8f, 1),
                P.Cube(0f, 0.25f, -0.76f, 0.5f, 0.12f, 0.02f, 9),
            });
            P.SaveProp(Prefab("Lab_Console"), mesh("Lab_Console"), "Lab_Console", m, new Vector3(2.2f, 1.6f, 0.9f), new[]
            {
                P.Cube(0f, 0.45f, 0f, 2.2f, 0.9f, 0.8f, 6), P.Cube(0f, 0.92f, 0f, 2.25f, 0.05f, 0.85f, 1),
                P.Cube(-0.5f, 1.3f, 0.2f, 0.8f, 0.5f, 0.05f, 9), P.Cube(0.5f, 1.3f, 0.2f, 0.8f, 0.5f, 0.05f, 9),
                P.Cube(-0.5f, 1.3f, 0.24f, 0.86f, 0.56f, 0.04f, 2), P.Cube(0.5f, 1.3f, 0.24f, 0.86f, 0.56f, 0.04f, 2),
                P.Cube(0f, 0.97f, -0.15f, 1.2f, 0.04f, 0.3f, 2),
            });
            var rack = new System.Collections.Generic.List<FloorThemeSetup.Part> { P.Cube(0f, 1.1f, 0f, 1.2f, 2.2f, 0.9f, 2) };
            for (int i = 0; i < 6; i++) rack.Add(P.Cube(0f, 0.35f + i * 0.3f, -0.46f, 1f, 0.03f, 0.02f, i % 2 == 0 ? 9 : 4));
            P.SaveProp(Prefab("Lab_ServerRack"), mesh("Lab_ServerRack"), "Lab_ServerRack", m, new Vector3(1.2f, 2.2f, 0.9f), rack.ToArray());
            P.SaveProp(Prefab("Lab_Bench"), mesh("Lab_Bench"), "Lab_Bench", m, new Vector3(2.4f, 1.1f, 1f), new[]
            {
                P.Cube(0f, 0.9f, 0f, 2.4f, 0.08f, 1f, 1),
                P.Cube(-1.1f, 0.45f, -0.42f, 0.08f, 0.9f, 0.08f, 1), P.Cube(1.1f, 0.45f, -0.42f, 0.08f, 0.9f, 0.08f, 1),
                P.Cube(-1.1f, 0.45f, 0.42f, 0.08f, 0.9f, 0.08f, 1), P.Cube(1.1f, 0.45f, 0.42f, 0.08f, 0.9f, 0.08f, 1),
                P.Cube(-0.6f, 1.12f, 0f, 0.5f, 0.35f, 0.4f, 6), P.Cylinder(0.4f, 1.06f, 0.1f, 0.25f, 0.25f, 10), P.Cylinder(0.75f, 1.04f, -0.2f, 0.18f, 0.2f, 10),
            });
            P.SaveProp(Prefab("Lab_Crate"), mesh("Lab_Crate"), "Lab_Crate", m, new Vector3(1.2f, 1.2f, 1.2f), new[]
            {
                P.Cube(0f, 0.6f, 0f, 1.2f, 1.2f, 1.2f, 1), P.Cube(0f, 0.6f, 0f, 1.24f, 0.1f, 1.24f, 2), P.Cube(0f, 0.25f, 0f, 1.24f, 0.1f, 1.24f, 2),
                P.Cube(0f, 0.95f, -0.61f, 0.5f, 0.12f, 0.02f, 5),
            });
        }

        /// <summary>시설 던전 "Evolution 연구동" 첫 값. 정한 것 (Claude, 확인 필요).</summary>
        private static void FillTheme(FloorTheme theme)
        {
            Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{FloorMaterialFolder}/{name}.mat");
            theme.displayName = "Evolution 연구동";
            theme.floor = Mat("LabFloor");
            theme.startFloor = Mat("LabStartFloor");
            theme.bossFloor = Mat("LabBossFloor");
            theme.treasureFloor = Mat("LabTreasureFloor");
            theme.wall = Mat("LabWall");
            theme.floorTile = 4f;
            theme.wallTile = 4f;
            // 차가운 흰빛
            theme.ambientColor = new Color(0.6f, 0.66f, 0.74f);
            theme.fog = true;
            theme.fogColor = new Color(0.55f, 0.62f, 0.7f);
            theme.fogStart = 18f;
            theme.fogEnd = 85f;
            theme.sunColor = new Color(0.85f, 0.92f, 1f);
            theme.sunIntensity = 1.1f;

            FloorTheme.Prop T(string name, float weight, DressingPlace place, float scale, float yawOffset, float yawJitter) =>
                P.ThemeProp(Prefab(name), weight, place, scale, yawOffset, yawJitter);
            theme.props = new[]
            {
                // 벽 앞: 실험 캡슐 · 콘솔 · 서버 · 상자
                T("Lab_Capsule", 24f, DressingPlace.Wall, 1f, 0f, 180f),
                T("Lab_Console", 18f, DressingPlace.Wall, 1f, 0f, 3f),
                T("Lab_ServerRack", 18f, DressingPlace.Wall, 1f, 0f, 3f),
                T("Lab_Crate", 8f, DressingPlace.Wall, 1f, 0f, 15f),
                // 방 안: 작업대 · 상자 · 캡슐
                T("Lab_Bench", 24f, DressingPlace.Open, 1f, 0f, 180f),
                T("Lab_Crate", 22f, DressingPlace.Open, 1f, 0f, 180f),
                T("Lab_Capsule", 14f, DressingPlace.Open, 1f, 0f, 180f),
            };
            theme.wallPropsPerCell = new Vector2Int(4, 6);
            theme.openPropsPerCell = new Vector2Int(1, 3);
            theme.groundPropsPerCell = Vector2Int.zero;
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
        /// Evolution 시설 지역 줄 · 길 점 · 던전 · 길 위 무리 자리를 넣는다(지역 id가 없고 오염 지대 줄이 있을 때만). 정한 것 (Claude, 확인 필요, BALANCE 13-3).
        /// 길: (35, 1060) → (35, 1290) 북쪽 230 m. 지역은 오염 지대 관문 3(1015 m) 고개 끝 1030 m부터 길 끝(약 1310 m)까지 — 마지막 지역이라 시설 던전을 깨면 판 클리어.
        /// </summary>
        public static bool FillRegion(WorldTuning tuning)
        {
            if (tuning.regions == null) return false;
            bool hasPolluted = false;
            foreach (WorldTuning.Region existing in tuning.regions)
            {
                if (existing.id == RegionId) return false;
                if (existing.id == PollutedZoneSetup.RegionId) hasPolluted = true;
            }
            if (!hasPolluted) return false;
            if (AssetDatabase.LoadAssetAtPath<FloorTheme>(ThemePath) == null) BuildTheme();

            var route = new System.Collections.Generic.List<Vector2>(tuning.route) { new Vector2(35f, 1290f) };
            tuning.route = route.ToArray();

            WorldTuning.Pick K(string id, float weight) => new WorldTuning.Pick { id = id, weight = weight };
            var region = new WorldTuning.Region
            {
                id = RegionId, displayName = "Evolution 시설", startDistance = 1030f, blendDistance = 40f,
                // 차갑고 맑은 연구 시설 외곽
                ambientColor = new Color(0.5f, 0.53f, 0.58f), fogColor = new Color(0.6f, 0.64f, 0.68f), fogStart = 35f, fogEnd = 220f,
                skyTint = new Color(0.4f, 0.48f, 0.6f, 1f),
                treeDensity = 0f,
                groundLayers = GroundLayers(), alphamapResolution = 2048, roadHalfWidth = 6f, sideWidth = 3f, roadWear = 0.2f, wearNoiseScale = 0.09f,
                mixAmount = 0.25f, mixNoiseScale = 0.06f, groundBumps = 0.05f, outerRise = 5f, outerRiseStartWidth = new Vector2(40f, 30f),
                layoutSeed = 41, prefabFolder = PrefabFolder, layoutMargin = new Vector2(20f, 10f), clearLaneHalfWidth = 2.5f,
                streetRows = new[]
                {
                    // 콘크리트 담(경계 벽 16 m 바로 안, 빈틈 없이)
                    new WorldTuning.StreetRow { frontOffset = 15.2f, offsetJitter = 0f, gap = new Vector2(0.32f, 0.36f), emptyChance = 0f, yawJitter = 0f,
                        kinds = new[] { K("Facility_Wall", 1f) } },
                    // 담 안 컨테이너(드문드문, 긴 변이 길과 나란히)
                    new WorldTuning.StreetRow { frontOffset = 10.5f, offsetJitter = 0.5f, gap = new Vector2(8f, 30f), emptyChance = 0.55f, yawJitter = 4f,
                        kinds = new[] { K("Facility_Container", 70f), K("Facility_ContainerStack", 30f) } },
                    // 담 밖 컨테이너 야적장(위에서 볼 때 빈 땅이 아니게)
                    new WorldTuning.StreetRow { frontOffset = 19f, offsetJitter = 1.5f, gap = new Vector2(3f, 9f), emptyChance = 0.25f, yawJitter = 5f,
                        kinds = new[] { K("Facility_ContainerStack", 50f), K("Facility_Container", 50f) } },
                },
                props = new[]
                {
                    // 길 옆 방벽 · 철조망
                    new WorldTuning.PropScatter { every = 35f, side = new Vector2(5.2f, 8.5f), yawJitter = 25f, flipChance = 0.5f,
                        kinds = new[] { K("City/City_Barrier", 60f), K("Forest/Props/Forest_BarbedFence", 40f) } },
                },
                boundaryHalfWidth = 16f,
            };
            region.gateProps = new[]
            {
                // 관문 3(오염 지대 던전 뒤) 너머 검문소: 방벽 · 초소 · 조명탑 · 경고판
                new WorldTuning.PlacedProp { id = "City/City_Barrier", position = new Vector2(-4.6f, 18f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "City/City_Barrier", position = new Vector2(4.6f, 18f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_GuardPost", position = new Vector2(-10f, 24f), yaw = 90f },
                new WorldTuning.PlacedProp { id = "Facility_GuardPost", position = new Vector2(10f, 24f), yaw = -90f },
                new WorldTuning.PlacedProp { id = "Facility_LightTower", position = new Vector2(-12.5f, 30f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_LightTower", position = new Vector2(12.5f, 30f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Forest/Props/Forest_EvolutionSign", position = new Vector2(6.8f, 15f), yaw = -15f },
            };
            WorldTuning.RoadsideProp L(string id, float distance, float side, float yaw) => new WorldTuning.RoadsideProp { id = id, routeDistance = distance, side = side, yaw = yaw };
            region.landmarks = new[]
            {
                L("Forest/Props/Forest_EvolutionSign", 1072f, 7f, 0f),
                L("Facility_LightTower", 1088f, -12.5f, 0f),
                L("Facility_LightTower", 1140f, 12.5f, 0f),
                L("Facility_GuardPost", 1172f, 10.5f, 0f),
                L("Facility_LightTower", 1190f, -12.5f, 0f),
                L("Facility_LightTower", 1262f, 12.5f, 0f),
            };
            region.endProps = new[]
            {
                // 길 끝: 담 다섯 장 + 조명탑 · 초소(뒤에 보이지 않는 벽)
                new WorldTuning.PlacedProp { id = "Facility_Wall", position = new Vector2(-12f, 2f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_Wall", position = new Vector2(-6f, 2f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_Wall", position = new Vector2(0f, 2f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_Wall", position = new Vector2(6f, 2f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_Wall", position = new Vector2(12f, 2f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_LightTower", position = new Vector2(-13f, -2f), yaw = 0f },
                new WorldTuning.PlacedProp { id = "Facility_LightTower", position = new Vector2(13f, -2f), yaw = 0f },
            };

            var regions = new System.Collections.Generic.List<WorldTuning.Region>(tuning.regions) { region };
            tuning.regions = regions.ToArray();

            var dungeons = new System.Collections.Generic.List<WorldTuning.DungeonSite>(tuning.dungeons)
            {
                new WorldTuning.DungeonSite
                {
                    displayName = "Evolution 시설 — 연구동", routeDistance = 1235f, sideOffset = -14f,
                    entrancePrefab = EntrancePath, doorwayCenter = new Vector3(0f, 1.5f, -5.02f), doorwaySize = new Vector2(3f, 3f),
                    interiorTheme = LoadTheme(), boss = null,
                },
            };
            tuning.dungeons = dungeons.ToArray();

            var encounters = new System.Collections.Generic.List<WorldTuning.EncounterSite>(tuning.encounters)
            {
                new WorldTuning.EncounterSite { routeDistance = 1095f, sideOffset = -6f, count = 3 },
                new WorldTuning.EncounterSite { routeDistance = 1145f, sideOffset = 6f, count = 4 },
                new WorldTuning.EncounterSite { routeDistance = 1195f, sideOffset = -6f, count = 4 },
            };
            tuning.encounters = encounters.ToArray();
            tuning.nextRegionLabel = FinalGateLabel;
            EditorUtility.SetDirty(tuning);
            Debug.Log("[FacilitySetup] Evolution 시설 지역 줄을 WorldTuning에 넣었습니다(1030 m ~ 길 끝 · 던전 1235 m · 무리 3곳).");
            return true;
        }
    }
}
