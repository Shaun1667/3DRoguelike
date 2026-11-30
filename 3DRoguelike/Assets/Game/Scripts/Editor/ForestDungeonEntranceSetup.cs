using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// 숲 던전 입구(입구 프리팹이 없는 던전 줄 — 숲 던전 1 "무너진 사육장")의 모습: 다듬은 수풀 덩어리 + 잎이 우거진 아치 터널 + 둘레 숲 소품.
    /// 메뉴 Tools/Game/Setup Forest Dungeon Entrance(Setup World가 부름). 모양은 코드로 만든 메시(고정 노이즈) · 고정 배치 표라 매번 같은 결과.
    /// - 몸통(Body): 둥근 상자 덩어리 여럿 + 아치 구멍이 난 앞면 + 아치 가장자리 잎 뭉치 — 던전 안 수풀 벽 재질(`Art/Floor/Forest/ForestWall.mat`, Hedge 텍스처 · 노멀). 흔들리지 않음.
    ///   어두운 터널 안벽 · 바닥(같은 잎 텍스처를 어둡게), 녹슨 우리 문짝(KennelMetal)이 기대 있음.
    /// - 잎 뭉치(Leaves) · 늘어진 잎(Drapes): 바람 셰이더(Game/Wind Lit, <see cref="WindSetup"/>)로 살짝 흔들림.
    /// - 둘레(Dressing): 숲 소품 프리팹(`Prefabs/World/Forest/Props`, 우리 `Kennel_Cage`) — 충돌은 꺼 둠(NavMesh · 길이 그대로).
    /// 프리팹 = 바닥 가운데 피벗, 정면 -Z(길 쪽), 몸통은 +Z로 6 m. 충돌은 없다 — 들어설 수 없는 상자 충돌은 WorldSetup이 예전 그대로 세운다.
    /// 안쪽 끝 어두운 면(Doorway, 던전을 깨면 회색)은 WorldSetup이 <see cref="DoorwayDepth"/>에 세운다.
    /// </summary>
    public static class ForestDungeonEntranceSetup
    {
        public const string PrefabPath = "Assets/Game/Prefabs/World/Forest/ForestDungeonEntrance.prefab";
        public const string ArtFolder = "Assets/Game/Art/Forest/Entrance";
        private const string HedgeWallPath = "Assets/Game/Art/Floor/Forest/ForestWall.mat";
        private const string KennelMetalPath = "Assets/Game/Art/Floor/Forest/KennelMetal.mat";
        private const string CagePrefabPath = "Assets/Game/Prefabs/World/Forest/Kennel_Cage.prefab";
        private const string DrapeTexturePath = "Assets/Game/Art/Trees/Oak_Leaf1.png";

        /// <summary>아치 구멍 반폭(m) · 곧은 옆면 높이 · 터널 깊이(안쪽 끝 면 자리, 프리팹 +Z). 아치 꼭대기 = 곧은 높이 + 반폭.</summary>
        public const float ArchHalfWidth = 1.7f;
        public const float ArchSpring = 2.6f;
        public const float DoorwayDepth = 3.1f;
        public static float ArchTop => ArchSpring + ArchHalfWidth;

        private const float Tile = 2.5f; // 잎 텍스처 한 장 = 2.5 m(던전 수풀 벽 wallTile과 같음)
        private const float Bottom = -0.2f; // 앞면 · 터널 아래 끝(땅속)
        private const float SkinZ = -0.15f;
        private static readonly Vector3 NoiseOffset = new Vector3(37.3f, 11.9f, 73.1f);

        // 바람: 잎 뭉치 · 늘어진 잎(정한 것, Claude, 확인 필요 — 숲 소품 덤불보다 약하게)
        private static readonly WindSetup.Look LeavesWind = new WindSetup.Look(sway: 0.035f, flutter: 0.01f, height: 1f, speed: 0.75f);
        private static readonly WindSetup.Look DrapesWind = new WindSetup.Look(sway: 0.02f, flutter: 0.02f, height: 4f, speed: 0.9f);

        // ---------- 모양 표 ----------

        /// <summary>둥근 상자 덩어리: 가운데 · 반 크기 · 모서리 반지름 · 돌림(도) · 울퉁불퉁(바깥으로 m).</summary>
        private struct Blob
        {
            public Vector3 center, half;
            public float round, yaw, noise;

            public Blob(float x, float y, float z, float hx, float hy, float hz, float round = 0.8f, float yaw = 0f, float noise = 0.35f)
            {
                center = new Vector3(x, y, z);
                half = new Vector3(hx, hy, hz);
                this.round = round;
                this.yaw = yaw;
                this.noise = noise;
            }
        }

        /// <summary>
        /// 수풀 몸통(흔들리지 않음). 구멍(|x| &lt; 1.7, 아치 아래, z 0 ~ 3.1)에는 거의 들어오지 않게 — 울퉁불퉁(바깥으로 최대 noise m)을 빼고 잰 자리.
        /// 윗면 · 옆 혹은 상자 실루엣을 깨는 것. 앞 가장자리 혹은 z 0.8 뒤로(앞 z -0.5에 떠 있는 이름 글자를 가리지 않게).
        /// </summary>
        private static readonly Blob[] BodyBlobs =
        {
            new Blob(-3.85f, 3.0f, 2.9f, 1.8f, 3.6f, 3.1f, 0.9f, 0f, 0.5f), // 왼쪽 기둥(위 6.6 m)
            new Blob(3.85f, 3.3f, 2.9f, 1.8f, 3.9f, 3.1f, 0.9f, 0f, 0.5f), // 오른쪽 기둥(위 7.2 m)
            new Blob(0f, 6.1f, 3.0f, 2.4f, 1.45f, 3.2f, 0.9f, 0f, 0.45f), // 아치 위(아래 4.65 m)
            new Blob(0f, 3.0f, 5.2f, 2.3f, 3.6f, 1.5f, 0.9f, 0f, 0.45f), // 터널 뒤(앞 3.7 m)
            new Blob(-3.0f, 6.6f, 2.2f, 2.0f, 1.0f, 2.0f, 0.7f, 12f, 0.45f), // 윗면 덩어리
            new Blob(2.8f, 7.1f, 3.5f, 2.2f, 1.0f, 2.3f, 0.7f, -8f, 0.45f),
            new Blob(-0.6f, 7.2f, 4.8f, 1.7f, 0.8f, 1.6f, 0.6f, 20f, 0.4f),
            new Blob(-4.3f, 6.8f, 1.0f, 1.3f, 0.85f, 1.1f, 0.7f, 18f, 0.4f), // 앞 윗 가장자리 혹
            new Blob(-1.3f, 7.25f, 1.5f, 1.5f, 0.8f, 1.1f, 0.7f, -14f, 0.4f),
            new Blob(1.8f, 7.5f, 1.6f, 1.3f, 0.9f, 1.2f, 0.7f, 28f, 0.4f),
            new Blob(4.6f, 7.3f, 1.1f, 1.1f, 0.95f, 1.2f, 0.7f, -20f, 0.4f),
            new Blob(5.3f, 5.6f, 1.4f, 0.9f, 1.5f, 1.6f, 0.6f, 6f, 0.4f), // 어깨
            new Blob(-5.2f, 5.0f, 4.6f, 1.0f, 1.6f, 1.8f, 0.6f, -10f, 0.4f),
            new Blob(-5.9f, 3.6f, 2.6f, 0.8f, 1.3f, 1.4f, 0.6f, 30f, 0.35f), // 옆 혹
            new Blob(6.0f, 3.0f, 3.2f, 0.8f, 1.2f, 1.5f, 0.6f, -25f, 0.35f),
            new Blob(-5.7f, 1.0f, 1.0f, 0.9f, 1.4f, 1.4f, 0.6f, 15f, 0.35f), // 밑동 불룩
            new Blob(5.8f, 0.9f, 4.2f, 0.8f, 1.3f, 1.7f, 0.6f, -12f, 0.35f),
            new Blob(-5.6f, 0.8f, 5.7f, 0.9f, 1.1f, 1.2f, 0.6f, 25f, 0.35f),
            new Blob(4.6f, 0.9f, -0.1f, 1.1f, 1.2f, 0.7f, 0.6f, -6f, 0.3f), // 앞 밑동
            new Blob(-4.9f, 0.7f, 0.0f, 0.9f, 1.0f, 0.6f, 0.55f, 9f, 0.3f),
        };

        /// <summary>윗면 · 모서리 잎 뭉치(바람): 모양 번호 · 밑동 자리 · 크기 · 돌림.</summary>
        private static readonly (int shape, Vector3 at, float scale, float yaw)[] Tufts =
        {
            // 앞 가장자리에서 1 m 뒤로 물려 둔다 — 앞(z -0.5)에 떠 있는 이름 글자를 가리지 않게
            (0, new Vector3(-4.6f, 6.1f, 0.9f), 1.1f, 10f),
            (1, new Vector3(-1.9f, 6.6f, 1.2f), 0.9f, 70f),
            (2, new Vector3(1.4f, 6.7f, 1.3f), 1.0f, 140f),
            (0, new Vector3(4.4f, 6.7f, 1.0f), 1.0f, 200f),
            (1, new Vector3(-5.7f, 4.6f, 0.9f), 0.9f, 250f),
            (2, new Vector3(5.8f, 5.3f, 1.2f), 0.9f, 300f),
            (2, new Vector3(-1.6f, 7.4f, 4.4f), 1.1f, 20f),
            (0, new Vector3(3.4f, 7.8f, 3.8f), 1.0f, 330f),
            (1, new Vector3(-5.4f, 6.3f, 3.8f), 0.9f, 120f),
        };

        /// <summary>둘레 숲 소품(충돌 끔): 프리팹 · 자리 · 돌림 · 크기 · 숙임(x, z 도). 길 쪽(-Z) 가운데 |x| &lt; 2.6은 들어가는 길이라 비움(바닥 장식만).</summary>
        private static readonly (string prefab, Vector3 at, float yaw, float scale, Vector2 tilt)[] Dressing =
        {
            // 덤불(둘레 · 윗면)
            (P("Bush"), new Vector3(-6.1f, 0f, -0.9f), 20f, 1.5f, Vector2.zero),
            (P("Bush"), new Vector3(6.3f, 0f, -0.5f), 110f, 1.7f, Vector2.zero),
            (P("Bush"), new Vector3(-6.9f, 0f, 2.6f), 200f, 1.6f, Vector2.zero),
            (P("Bush"), new Vector3(7.0f, 0f, 3.4f), 290f, 1.4f, Vector2.zero),
            (P("Bush"), new Vector3(-6.4f, 0f, 6.0f), 45f, 1.3f, Vector2.zero),
            (P("Bush"), new Vector3(6.1f, 0f, 6.8f), 150f, 1.5f, Vector2.zero),
            (P("Bush"), new Vector3(1.0f, 0f, 7.2f), 250f, 1.6f, Vector2.zero),
            (P("Bush"), new Vector3(-2.6f, 0f, 7.0f), 330f, 1.4f, Vector2.zero),
            (P("Bush"), new Vector3(-3.6f, 6.35f, 1.8f), 80f, 1.3f, Vector2.zero),
            (P("Bush"), new Vector3(3.9f, 6.85f, 2.6f), 170f, 1.5f, Vector2.zero),
            (P("Bush"), new Vector3(0.6f, 7.1f, 4.3f), 300f, 1.2f, Vector2.zero),
            // 이끼 바위
            (P("RockMossy"), new Vector3(-4.3f, 0f, -1.7f), 30f, 0.9f, Vector2.zero),
            (P("RockMossy"), new Vector3(4.7f, 0f, -2.0f), 200f, 0.7f, Vector2.zero),
            (P("RockLarge"), new Vector3(7.7f, 0f, 1.2f), 120f, 0.8f, Vector2.zero),
            // 고사리 · 풀 · 꽃
            (P("Fern"), new Vector3(-3.2f, 0f, -1.0f), 10f, 1.6f, Vector2.zero),
            (P("Fern"), new Vector3(3.3f, 0f, -0.9f), 140f, 1.5f, Vector2.zero),
            (P("Fern"), new Vector3(-5.0f, 0f, -2.5f), 260f, 1.3f, Vector2.zero),
            (P("Fern"), new Vector3(5.4f, 0f, -2.7f), 80f, 1.4f, Vector2.zero),
            (P("Fern"), new Vector3(-7.3f, 0f, 0.8f), 190f, 1.5f, Vector2.zero),
            (P("Fern"), new Vector3(7.5f, 0f, -0.6f), 320f, 1.3f, Vector2.zero),
            (P("GrassClump"), new Vector3(-2.9f, 0f, -2.6f), 0f, 1.6f, Vector2.zero),
            (P("GrassClump"), new Vector3(2.9f, 0f, -2.8f), 90f, 1.5f, Vector2.zero),
            (P("GrassClump"), new Vector3(-6.5f, 0f, -2.1f), 180f, 1.7f, Vector2.zero),
            (P("GrassClump"), new Vector3(6.7f, 0f, -1.7f), 270f, 1.6f, Vector2.zero),
            (P("GrassClump"), new Vector3(-3.9f, 0f, -3.4f), 45f, 1.4f, Vector2.zero),
            (P("GrassClump"), new Vector3(4.0f, 0f, -3.7f), 135f, 1.5f, Vector2.zero),
            (P("GrassClump"), new Vector3(-1.95f, 0f, -0.35f), 225f, 1.0f, Vector2.zero),
            (P("GrassClump"), new Vector3(2.0f, 0f, -0.3f), 315f, 1.0f, Vector2.zero),
            (P("FlowerWhite"), new Vector3(-4.7f, 0f, -0.6f), 0f, 1.4f, Vector2.zero),
            (P("FlowerYellow"), new Vector3(5.1f, 0f, -0.9f), 60f, 1.4f, Vector2.zero),
            (P("FlowerPurple"), new Vector3(-5.7f, 0f, -3.5f), 120f, 1.3f, Vector2.zero),
            (P("FlowerWhite"), new Vector3(6.0f, 0f, -3.3f), 240f, 1.2f, Vector2.zero),
            (P("MossyPebbles"), new Vector3(-2.5f, 0f, -1.7f), 30f, 1.2f, Vector2.zero),
            (P("MossyPebbles"), new Vector3(2.6f, 0f, -2.0f), 160f, 1.1f, Vector2.zero),
            (P("LeafLitter"), new Vector3(-1.1f, 0f, -0.7f), 0f, 1.2f, Vector2.zero),
            (P("LeafLitter"), new Vector3(1.2f, 0f, 0.9f), 100f, 1.0f, Vector2.zero),
            // 돌연변이 식물 · 터널 안 버섯
            (P("MutantFlower"), new Vector3(-7.1f, 0f, -1.9f), 70f, 1.0f, Vector2.zero),
            (P("TentacleVine"), new Vector3(2.75f, 0f, -0.45f), 200f, 1.1f, Vector2.zero),
            (P("MushroomCluster"), new Vector3(1.2f, 0.02f, 2.3f), 40f, 1.0f, Vector2.zero),
            (P("GlowMushroom"), new Vector3(-1.15f, 0.02f, 2.7f), 0f, 0.7f, Vector2.zero),
            // 무너진 사육장: 쓰러진 녹슨 우리
            (CagePrefabPath, new Vector3(-7.6f, -0.15f, -0.4f), 35f, 1f, new Vector2(4f, 12f)),
        };

        private static string P(string id) => ForestPropSetup.PrefabPath(id);

        // ---------- 메뉴 ----------

        [MenuItem("Tools/Game/Setup Forest Dungeon Entrance")]
        public static void Run()
        {
            ForestPropSetup.EnsureBuilt();
            if (AssetDatabase.LoadAssetAtPath<Material>(HedgeWallPath) == null || AssetDatabase.LoadAssetAtPath<GameObject>(CagePrefabPath) == null)
                FloorThemeSetup.Run(); // 수풀 벽 재질 · 우리 프리팹
            WindSetup.EnsureAsset();
            ShapePropKit.EnsureFolder(ArtFolder);

            var hedgeBase = AssetDatabase.LoadAssetAtPath<Texture2D>(ForestPropSetup.HedgeBaseColorPath);
            var hedgeNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(ForestPropSetup.HedgeNormalPath);
            Material wall = AssetDatabase.LoadAssetAtPath<Material>(HedgeWallPath);
            Material metal = AssetDatabase.LoadAssetAtPath<Material>(KennelMetalPath);
            Material tunnel = HedgeMaterial($"{ArtFolder}/Entrance_Tunnel.mat", hedgeBase, hedgeNormal, new Color(0.08f, 0.1f, 0.075f)); // 터널 안: 같은 잎을 아주 어둡게(그늘)
            WindSetup.Remove(tunnel);
            Material leaves = HedgeMaterial($"{ArtFolder}/Entrance_Leaves.mat", hedgeBase, hedgeNormal, new Color(0.8f, 0.9f, 0.72f));
            WindSetup.Apply(leaves, LeavesWind);
            Material drapes = DrapeMaterial($"{ArtFolder}/Entrance_Drapes.mat");

            Mesh body = WriteMesh($"{ArtFolder}/Entrance_Body.asset", BuildBody());
            var tuftMeshes = new Mesh[3];
            for (int i = 0; i < tuftMeshes.Length; i++) tuftMeshes[i] = WriteMesh($"{ArtFolder}/Entrance_Tuft{i}.asset", BuildTuft(i));
            Mesh drapeMesh = WriteMesh($"{ArtFolder}/Entrance_Drapes.asset", BuildDrapes());

            var root = new GameObject("ForestDungeonEntrance");
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // 화면용 — 굽기에서 뺌(충돌도 없음)

            GameObject bodyObject = MeshObject(root.transform, "Body", body, new[] { wall, tunnel, metal }, ShadowCastingMode.On);
            GameObjectUtility.SetStaticEditorFlags(bodyObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic
                | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);

            // 흔들리는 것은 정적 합치기를 끈다(오브젝트 원점이 바닥 고정 기준)
            var leafRoot = new GameObject("Leaves").transform;
            leafRoot.SetParent(root.transform, false);
            for (int i = 0; i < Tufts.Length; i++)
            {
                (int shape, Vector3 at, float scale, float yaw) = Tufts[i];
                GameObject tuft = MeshObject(leafRoot, $"Tuft{i + 1}", tuftMeshes[shape], new[] { leaves }, ShadowCastingMode.On);
                tuft.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                tuft.transform.localScale = Vector3.one * scale;
                GameObjectUtility.SetStaticEditorFlags(tuft, StaticEditorFlags.OccludeeStatic);
            }
            GameObject drapeObject = MeshObject(root.transform, "Drapes", drapeMesh, new[] { drapes }, ShadowCastingMode.On);
            GameObjectUtility.SetStaticEditorFlags(drapeObject, StaticEditorFlags.OccludeeStatic);

            var dressing = new GameObject("Dressing").transform;
            dressing.SetParent(root.transform, false);
            int placed = 0;
            foreach ((string prefabPath, Vector3 at, float yaw, float scale, Vector2 tilt) in Dressing)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    Debug.LogError($"[ForestDungeonEntranceSetup] 소품 프리팹이 없습니다: {prefabPath}");
                    continue;
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, dressing);
                instance.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(tilt.x, yaw, tilt.y));
                instance.transform.localScale = Vector3.one * scale;
                // 충돌 끔: 길 · NavMesh · 들어서는 자리를 바꾸지 않는다(입구 충돌은 WorldSetup의 상자 하나)
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                placed++;
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ForestDungeonEntranceSetup] 수풀 입구 프리팹: {PrefabPath} · 몸통 정점 {body.vertexCount} · 잎 뭉치 {Tufts.Length} · 둘레 소품 {placed}/{Dressing.Length}");
        }

        /// <summary>입구 자리(앞 = 길 쪽 +Z, 예전 바위 덩어리 앞면이 z -0.5)에 프리팹을 놓는다. 프리팹이 없으면 null.</summary>
        public static GameObject Place(Transform dungeon, float frontZ)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, dungeon);
            instance.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, frontZ), Quaternion.Euler(0f, 180f, 0f));
            return instance;
        }

        // ---------- 재질 ----------

        private static Material LoadOrCreate(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material HedgeMaterial(string path, Texture2D baseColor, Texture2D normal, Color tint)
        {
            Material material = LoadOrCreate(path);
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_MainTex", baseColor);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetColor("_BaseColor", tint);
            material.SetColor("_Color", tint);
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", 1.2f);
            if (normal != null) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.12f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>늘어진 잎: 참나무 잎 카드 텍스처(알파 잘라냄, 앞뒤 모두), 수풀 색으로 눌러 둠, 바람.</summary>
        private static Material DrapeMaterial(string path)
        {
            Material material = LoadOrCreate(path);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DrapeTexturePath);
            WindSetup.Apply(material, DrapesWind);
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", new Color(0.62f, 0.74f, 0.55f));
            material.SetFloat("_Smoothness", 0.12f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.45f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Surface", 0f);
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- 메시 ----------

        private sealed class Builder
        {
            public readonly List<Vector3> positions = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int>[] triangles;

            public Builder(int subMeshes)
            {
                triangles = new List<int>[subMeshes];
                for (int i = 0; i < subMeshes; i++) triangles[i] = new List<int>();
            }

            public int Count => positions.Count;

            public int Add(Vector3 position, Vector3 normal, Vector2 uv)
            {
                positions.Add(position);
                normals.Add(normal);
                uvs.Add(uv);
                return positions.Count - 1;
            }

            /// <summary>정점 노멀 쪽이 앞면이 되게 감는다.</summary>
            public void Triangle(int sub, int a, int b, int c)
            {
                Vector3 face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
                Vector3 normal = normals[a] + normals[b] + normals[c];
                if (Vector3.Dot(face, normal) < 0f) (b, c) = (c, b);
                List<int> list = triangles[sub];
                list.Add(a);
                list.Add(b);
                list.Add(c);
            }

            public void Quad(int sub, int a, int b, int c, int d)
            {
                Triangle(sub, a, b, c);
                Triangle(sub, a, c, d);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = triangles.Length;
                for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>몸통: 0 = 수풀(둥근 덩어리 · 아치 앞면 · 가장자리 잎 뭉치), 1 = 터널 안벽 · 바닥(어둡게), 2 = 녹슨 우리 문짝.</summary>
        private static Mesh BuildBody()
        {
            var b = new Builder(3);
            foreach (Blob blob in BodyBlobs) AddBlob(b, 0, blob);
            AddFrontSkin(b, 0);
            AddRim(b, 0); // 아치 가장자리 잎 테(앞면과 터널 안벽 이음매를 덮음)
            AddTunnel(b, 1);
            AddCageDoor(b, 2);
            return b.ToMesh("Entrance_Body");
        }

        /// <summary>잎 뭉치(바람): 밑동이 원점(0)인 작은 덩어리. 모양 번호마다 노이즈 자리가 달라 모양이 다르다.</summary>
        private static Mesh BuildTuft(int shape)
        {
            var b = new Builder(1);
            Vector3 offset = new Vector3(shape * 19.7f, shape * 7.3f, shape * 13.1f);
            // 낮게 퍼진 몸 + 작은 혹 셋(공처럼 보이지 않게 납작하고 울퉁불퉁하게)
            AddBlob(b, 0, new Blob(0f, 0.3f, 0f, 0.85f, 0.4f, 0.75f, 0.38f, shape * 25f, 0.3f), offset, perturbLocal: true);
            for (int k = 0; k < 3; k++)
            {
                float angle = (shape * 50f + k * 120f) * Mathf.Deg2Rad;
                float size = 0.3f + 0.06f * ((shape + k) % 3);
                AddBlob(b, 0, new Blob(Mathf.Cos(angle) * 0.45f, 0.5f + 0.08f * k, Mathf.Sin(angle) * 0.4f, size, size * 0.85f, size, size * 0.9f, k * 37f, 0.18f),
                    offset + new Vector3(k * 5.1f, 0f, 0f), perturbLocal: true);
            }
            return b.ToMesh($"Entrance_Tuft{shape}");
        }

        /// <summary>
        /// 둥근 상자(가운데 상자 + 반지름 r로 감쌈)를 면마다 격자로 나눠 세우고 바깥으로만 울퉁불퉁하게 민다.
        /// 노멀은 같은 식을 조금씩 움직여 잰다(면이 만나는 곳도 이어짐). UV는 면 방향으로 투영(잎 텍스처 2.5 m).
        /// </summary>
        private static void AddBlob(Builder b, int sub, Blob blob, Vector3 extraOffset = default, bool perturbLocal = false)
        {
            const float step = 0.3f;
            Quaternion rotation = Quaternion.Euler(0f, blob.yaw, 0f);
            float r = Mathf.Min(blob.round, Mathf.Min(blob.half.x, Mathf.Min(blob.half.y, blob.half.z)) * 0.95f);
            Vector3 inner = blob.half - Vector3.one * r;
            Vector3 offset = NoiseOffset + extraOffset;
            for (int axis = 0; axis < 3; axis++)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                int nu = Mathf.Clamp(Mathf.CeilToInt(blob.half[ua] * 2f / step), 4, 30);
                int nv = Mathf.Clamp(Mathf.CeilToInt(blob.half[va] * 2f / step), 4, 30);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 faceAxis = Vector3.zero;
                    faceAxis[axis] = sign;
                    Vector3 faceWorld = rotation * faceAxis;
                    int dominant = Dominant(faceWorld);
                    int start = b.Count;
                    float du = 0.35f / nu, dv = 0.35f / nv;
                    for (int j = 0; j <= nv; j++)
                    {
                        for (int i = 0; i <= nu; i++)
                        {
                            float u = -1f + 2f * i / nu, v = -1f + 2f * j / nv;
                            Vector3 p = BlobPoint(blob, rotation, inner, r, axis, sign, ua, va, u, v, offset, perturbLocal, out Vector3 dir);
                            Vector3 tu = BlobPoint(blob, rotation, inner, r, axis, sign, ua, va, u + du, v, offset, perturbLocal, out _)
                                - BlobPoint(blob, rotation, inner, r, axis, sign, ua, va, u - du, v, offset, perturbLocal, out _);
                            Vector3 tv = BlobPoint(blob, rotation, inner, r, axis, sign, ua, va, u, v + dv, offset, perturbLocal, out _)
                                - BlobPoint(blob, rotation, inner, r, axis, sign, ua, va, u, v - dv, offset, perturbLocal, out _);
                            Vector3 n = Vector3.Cross(tu, tv).normalized;
                            if (Vector3.Dot(n, dir) < 0f) n = -n;
                            if (n.sqrMagnitude < 0.5f) n = dir;
                            b.Add(p, n, ProjectUV(p, dominant));
                        }
                    }
                    for (int j = 0; j < nv; j++)
                    {
                        for (int i = 0; i < nu; i++)
                        {
                            int a = start + j * (nu + 1) + i;
                            b.Quad(sub, a, a + 1, a + nu + 2, a + nu + 1);
                        }
                    }
                }
            }
        }

        private static Vector3 BlobPoint(Blob blob, Quaternion rotation, Vector3 inner, float r, int axis, int sign, int ua, int va, float u, float v,
            Vector3 offset, bool perturbLocal, out Vector3 dirWorld)
        {
            Vector3 cube = Vector3.zero;
            cube[axis] = sign;
            cube[ua] = u;
            cube[va] = v;
            Vector3 local = Vector3.Scale(cube, blob.half);
            var core = new Vector3(Mathf.Clamp(local.x, -inner.x, inner.x), Mathf.Clamp(local.y, -inner.y, inner.y), Mathf.Clamp(local.z, -inner.z, inner.z));
            Vector3 dir = (local - core).normalized;
            Vector3 surface = core + dir * r;
            Vector3 world = blob.center + rotation * surface;
            dirWorld = rotation * dir;
            float lumps = Lumps((perturbLocal ? surface : world) + offset);
            return world + dirWorld * (lumps * blob.noise);
        }

        /// <summary>0 ~ 1 잎 덩어리 노이즈(큰 혹 + 작은 혹). 고정 식이라 매번 같다.</summary>
        /// <summary>0 ~ 1 잎 덩어리 노이즈(큰 혹 + 중간 + 잔 혹). Perlin 격자가 줄지어 보이지 않게 층마다 다르게 돌려 잰다. 고정 식이라 매번 같다.</summary>
        private static float Lumps(Vector3 p)
        {
            float big = Mathf.Clamp01((Perlin3(RotA * p * 0.55f) - 0.3f) / 0.4f);
            float mid = Mathf.Clamp01((Perlin3(RotB * p * 1.37f + new Vector3(50f, 50f, 50f)) - 0.3f) / 0.4f);
            float small = Mathf.Clamp01((Perlin3(RotC * p * 3.1f + new Vector3(20f, 80f, 40f)) - 0.3f) / 0.4f);
            return big * 0.6f + mid * 0.28f + small * 0.12f;
        }

        private static readonly Quaternion RotA = Quaternion.Euler(31f, 47f, 13f);
        private static readonly Quaternion RotB = Quaternion.Euler(-23f, 71f, 39f);
        private static readonly Quaternion RotC = Quaternion.Euler(57f, -19f, 83f);


        private static float Perlin3(Vector3 p) =>
            (Mathf.PerlinNoise(p.x + 100f, p.y + 100f) + Mathf.PerlinNoise(p.y + 200f, p.z + 100f) + Mathf.PerlinNoise(p.z + 300f, p.x + 200f)) / 3f;

        private static int Dominant(Vector3 v)
        {
            float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
            return ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2;
        }

        private static Vector2 ProjectUV(Vector3 p, int axis) => axis switch
        {
            0 => new Vector2(p.z, p.y) / Tile,
            1 => new Vector2(p.x, p.z) / Tile,
            _ => new Vector2(p.x, p.y) / Tile,
        };

        /// <summary>
        /// 아치 구멍 선(길이 비율 s 0 → 1: 왼쪽 아래 → 왼쪽 곧은 면 → 반원 → 오른쪽 아래). outward = 구멍 밖 쪽(앞면 xy).
        /// </summary>
        private static Vector2 ArchPoint(float s, float bottom, out Vector2 outward)
        {
            float r = ArchHalfWidth;
            float side = ArchSpring - bottom, arc = Mathf.PI * r;
            float d = Mathf.Clamp01(s) * (side * 2f + arc);
            if (d <= side)
            {
                outward = Vector2.left;
                return new Vector2(-r, bottom + d);
            }
            if (d <= side + arc)
            {
                float angle = Mathf.PI - (d - side) / r;
                outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                return new Vector2(0f, ArchSpring) + outward * r;
            }
            outward = Vector2.right;
            return new Vector2(r, ArchSpring - (d - side - arc));
        }

        /// <summary>앞면 바깥 테두리(왼쪽 아래 → 위 → 오른쪽 아래). 몸통 덩어리 안쪽에 숨는 크기.</summary>
        private static Vector2 FramePoint(float s)
        {
            const float x = 5.3f, top = 6.5f;
            float side = top - Bottom, across = x * 2f;
            float d = Mathf.Clamp01(s) * (side * 2f + across);
            if (d <= side) return new Vector2(-x, Bottom + d);
            if (d <= side + across) return new Vector2(-x + (d - side), top);
            return new Vector2(x, top - (d - side - across));
        }

        /// <summary>앞면: 아치 선에서 바깥 테두리까지 이은 격자. 구멍 가장자리는 터널과 맞닿고, 바깥으로 갈수록 울퉁불퉁 · 끝은 몸통 속으로 숨는다.</summary>
        private static void AddFrontSkin(Builder b, int sub)
        {
            const int ns = 80, nt = 14;
            int start = b.Count;
            for (int j = 0; j <= nt; j++)
            {
                for (int i = 0; i <= ns; i++)
                {
                    float s = i / (float)ns, t = j / (float)nt;
                    Vector3 p = SkinPoint(s, t);
                    const float e = 0.004f;
                    Vector3 ts = SkinPoint(s + e, t) - SkinPoint(s - e, t);
                    Vector3 tt = SkinPoint(s, Mathf.Min(t + 0.02f, 1f)) - SkinPoint(s, Mathf.Max(t - 0.02f, 0f));
                    Vector3 n = Vector3.Cross(ts, tt).normalized;
                    if (n.z > 0f) n = -n;
                    if (n.sqrMagnitude < 0.5f) n = Vector3.back;
                    b.Add(p, n, ProjectUV(p, 2));
                }
            }
            for (int j = 0; j < nt; j++)
            {
                for (int i = 0; i < ns; i++)
                {
                    int a = start + j * (ns + 1) + i;
                    b.Quad(sub, a, a + 1, a + ns + 2, a + ns + 1);
                }
            }
        }

        private static Vector3 SkinPoint(float s, float t)
        {
            Vector2 inner = ArchPoint(s, Bottom, out _);
            Vector2 outer = FramePoint(s);
            Vector2 xy = Vector2.Lerp(inner, outer, t);
            float ramp = Mathf.SmoothStep(0f, 1f, t / 0.18f);
            float z = SkinZ - 0.5f * Lumps(new Vector3(xy.x, xy.y, SkinZ) + NoiseOffset) * ramp + t * t * t * 0.35f;
            return new Vector3(xy.x, xy.y, z);
        }

        /// <summary>아치 가장자리 잎 테: 아치 선을 따라 타원 단면(구멍 밖 쪽 0.3 m, 반폭 0.45 × 앞뒤 0.4)을 밀고 잎 덩어리 노이즈로 부풀린 관.</summary>
        private static void AddRim(Builder b, int sub)
        {
            const int ns = 90, nr = 14;
            int start = b.Count;
            for (int i = 0; i <= ns; i++)
            {
                for (int k = 0; k <= nr; k++)
                {
                    float s = i / (float)ns, a = k / (float)nr;
                    Vector3 p = RimPoint(s, a, out Vector3 radial);
                    const float e = 0.003f;
                    Vector3 ts = RimPoint(s + e, a, out _) - RimPoint(s - e, a, out _);
                    Vector3 ta = RimPoint(s, a + 0.02f, out _) - RimPoint(s, a - 0.02f, out _);
                    Vector3 n = Vector3.Cross(ts, ta).normalized;
                    if (Vector3.Dot(n, radial) < 0f) n = -n;
                    if (n.sqrMagnitude < 0.5f) n = radial;
                    b.Add(p, n, ProjectUV(p, Dominant(radial) == 2 ? 2 : Mathf.Abs(radial.x) > Mathf.Abs(radial.y) ? 0 : 1));
                }
            }
            for (int i = 0; i < ns; i++)
            {
                for (int k = 0; k < nr; k++)
                {
                    int a = start + i * (nr + 1) + k;
                    b.Quad(sub, a, a + 1, a + nr + 2, a + nr + 1);
                }
            }
        }

        private static Vector3 RimPoint(float s, float around, out Vector3 radial)
        {
            Vector2 point = ArchPoint(Mathf.Clamp01(s), Bottom, out Vector2 outward);
            // 아래 끝(땅)으로 갈수록 가늘게
            float taper = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(Mathf.Min(s, 1f - s) / 0.12f));
            var center = new Vector3(point.x + outward.x * 0.3f, point.y + outward.y * 0.3f, -0.25f);
            float angle = around * Mathf.PI * 2f;
            var o = new Vector3(outward.x, outward.y, 0f);
            radial = (o * Mathf.Cos(angle) + Vector3.back * Mathf.Sin(angle)).normalized;
            Vector3 surface = center + (o * (Mathf.Cos(angle) * 0.5f) + Vector3.back * (Mathf.Sin(angle) * 0.42f)) * taper;
            // 잔 혹만(크게 부풀리면 구슬을 꼴 것처럼 끊겨 보임)
            return surface + radial * (0.1f * Lumps(surface * 2.2f + NoiseOffset));
        }


        /// <summary>터널 안벽(아치 선을 안쪽 끝까지 밀어낸 면, 노멀은 안쪽) + 어두운 바닥.</summary>
        private static void AddTunnel(Builder b, int sub)
        {
            const int ns = 40, nz = 6;
            const float front = SkinZ - 0.05f, back = DoorwayDepth + 0.05f;
            float length = (ArchSpring - Bottom) * 2f + Mathf.PI * ArchHalfWidth;
            int start = b.Count;
            for (int k = 0; k <= nz; k++)
            {
                float z = Mathf.Lerp(front, back, k / (float)nz);
                for (int i = 0; i <= ns; i++)
                {
                    float s = i / (float)ns;
                    Vector2 point = ArchPoint(s, Bottom, out Vector2 outward);
                    b.Add(new Vector3(point.x, point.y, z), new Vector3(-outward.x, -outward.y, 0f), new Vector2(s * length, z) / Tile);
                }
            }
            for (int k = 0; k < nz; k++)
            {
                for (int i = 0; i < ns; i++)
                {
                    int a = start + k * (ns + 1) + i;
                    b.Quad(sub, a, a + 1, a + ns + 2, a + ns + 1);
                }
            }
            const float y = 0.03f;
            float w = ArchHalfWidth;
            int f0 = b.Add(new Vector3(-w, y, front), Vector3.up, new Vector2(-w, front) / Tile);
            int f1 = b.Add(new Vector3(w, y, front), Vector3.up, new Vector2(w, front) / Tile);
            int f2 = b.Add(new Vector3(w, y, back), Vector3.up, new Vector2(w, back) / Tile);
            int f3 = b.Add(new Vector3(-w, y, back), Vector3.up, new Vector2(-w, back) / Tile);
            b.Quad(sub, f0, f1, f2, f3);
        }

        /// <summary>왼쪽 기둥 앞에 기대 둔 녹슨 우리 문짝(틀 + 창살, 하나는 빠지고 하나는 휨) + 땅에 떨어진 창살 하나.</summary>
        private static void AddCageDoor(Builder b, int sub)
        {
            var origin = new Vector3(-3.35f, 0f, -1.0f);
            Quaternion lean = Quaternion.Euler(16f, 8f, 4f); // 위가 수풀 쪽(+Z)으로 기댐
            void Bar(Vector3 center, Vector3 size, Vector3 euler) => AddBox(b, sub, origin + lean * center, lean * Quaternion.Euler(euler), size);
            const float w = 1.3f, h = 1.9f, frame = 0.06f, bar = 0.028f;
            Bar(new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(frame, h, frame), Vector3.zero);
            Bar(new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(frame, h, frame), Vector3.zero);
            Bar(new Vector3(0f, h - frame * 0.5f, 0f), new Vector3(w, frame, frame), Vector3.zero);
            Bar(new Vector3(0f, frame * 0.5f, 0f), new Vector3(w, frame, frame), Vector3.zero);
            Bar(new Vector3(0f, h * 0.5f, 0f), new Vector3(w, 0.04f, 0.04f), new Vector3(0f, 0f, 2f));
            for (int i = 0; i < 5; i++)
            {
                if (i == 3) continue; // 빠진 창살
                float x = -0.42f + i * 0.21f;
                Bar(new Vector3(x, h * 0.5f, 0f), new Vector3(bar, h - 0.08f, bar), new Vector3(0f, 0f, i == 1 ? 9f : 0f));
            }
            Bar(new Vector3(-w * 0.5f - 0.05f, h * 0.8f, 0f), new Vector3(0.1f, 0.08f, 0.05f), Vector3.zero); // 경첩
            Bar(new Vector3(-w * 0.5f - 0.05f, h * 0.2f, 0f), new Vector3(0.1f, 0.08f, 0.05f), Vector3.zero);
            AddBox(b, sub, new Vector3(-2.4f, 0.03f, -1.6f), Quaternion.Euler(0f, 62f, 90f), new Vector3(bar, 1.2f, bar)); // 떨어진 창살
        }

        private static void AddBox(Builder b, int sub, Vector3 center, Quaternion rotation, Vector3 size)
        {
            Vector3 half = size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = Vector3.zero;
                    n[axis] = sign;
                    Vector3 normal = rotation * n;
                    int start = b.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float u = k == 1 || k == 2 ? 1f : -1f, v = k >= 2 ? 1f : -1f;
                        Vector3 local = Vector3.zero;
                        local[axis] = sign * half[axis];
                        local[ua] = u * half[ua];
                        local[va] = v * half[va];
                        b.Add(center + rotation * local, normal, new Vector2((u * 0.5f + 0.5f) * size[ua], (v * 0.5f + 0.5f) * size[va]));
                    }
                    b.Quad(sub, start, start + 1, start + 2, start + 3);
                }
            }
        }

        /// <summary>늘어진 잎 카드: 아치 가장자리를 따라 아래로 늘어지고(위는 가장자리 잎 뭉치 속), 앞면 윗 가장자리에서도 늘어진다. 고정 시드.</summary>
        /// <summary>
        /// 늘어진 잎 카드: 아치 가장자리를 따라 두 줄로 늘어지고(위는 가장자리 잎 테 속), 앞면 윗 가장자리에서도 늘어진다. 고정 식.
        /// 잎 다발 텍스처의 아래 반만 써서(위는 잘린 직선 → 테 속에 숨음) 둥근 다발 모양 대신 잎 끝이 들쭉날쭉한 술처럼 보인다.
        /// </summary>
        private static Mesh BuildDrapes()
        {
            var b = new Builder(1);
            var random = new System.Random(5150);
            float R() => (float)random.NextDouble();
            // 아치 가장자리(옆 곧은 면 위쪽부터 반원까지), 두 줄
            for (int row = 0; row < 2; row++)
            {
                for (float s = 0.16f + row * 0.02f; s <= 0.841f; s += 0.04f)
                {
                    Vector2 point = ArchPoint(s, Bottom, out Vector2 outward);
                    float inset = row == 0 ? 0.32f : 0.12f; // 둘째 줄은 구멍 쪽으로 조금 더 내려옴
                    var top = new Vector3(point.x + outward.x * inset, point.y + outward.y * inset + 0.05f, -0.5f - row * 0.2f - R() * 0.1f);
                    float width = Mathf.Lerp(0.55f, 0.8f, R());
                    float height = outward.y > 0.3f ? Mathf.Lerp(0.55f, 1.0f, R()) : Mathf.Lerp(0.4f, 0.7f, R());
                    AddCard(b, top, width, height, Mathf.Lerp(-30f, 30f, R()), Mathf.Lerp(6f, 18f, R()), R() < 0.5f);
                }
            }
            // 앞면 윗 가장자리
            for (float x = -4.8f; x <= 4.81f; x += 0.6f)
            {
                var top = new Vector3(x + Mathf.Lerp(-0.15f, 0.15f, R()), 6.5f + R() * 0.3f, -0.6f - R() * 0.15f);
                AddCard(b, top, Mathf.Lerp(0.7f, 1.0f, R()), Mathf.Lerp(0.7f, 1.3f, R()), Mathf.Lerp(-20f, 20f, R()), Mathf.Lerp(8f, 20f, R()), R() < 0.5f);
            }
            return b.ToMesh("Entrance_Drapes");
        }

        // 잎 다발 텍스처에서 쓰는 칸(아래 반)
        private static readonly Rect DrapeUV = new Rect(0.06f, 0.03f, 0.88f, 0.5f);


        /// <summary>위 가운데가 top인 세운 카드(앞 = -Z), yaw로 돌리고 아래쪽이 앞으로 들리게(flare 도).</summary>
        /// <summary>위 가운데가 top인 세운 카드(앞 = -Z), yaw로 돌리고 아래쪽이 앞(-Z)으로 들리게(flare 도). mirror면 좌우 뒤집은 UV.</summary>
        private static void AddCard(Builder b, Vector3 top, float width, float height, float yaw, float flare, bool mirror)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = turn * Vector3.right * (width * 0.5f);
            Vector3 down = Quaternion.Euler(flare, yaw, 0f) * Vector3.down * height;
            Vector3 normal = Vector3.Cross(down, right).normalized;
            if (normal.z > 0f) normal = -normal;
            float u0 = mirror ? DrapeUV.xMax : DrapeUV.xMin, u1 = mirror ? DrapeUV.xMin : DrapeUV.xMax;
            int a = b.Add(top - right, normal, new Vector2(u0, DrapeUV.yMax));
            int c = b.Add(top + right, normal, new Vector2(u1, DrapeUV.yMax));
            int d = b.Add(top + right + down, normal, new Vector2(u1, DrapeUV.yMin));
            int e = b.Add(top - right + down, normal, new Vector2(u0, DrapeUV.yMin));
            b.Quad(0, a, c, d, e);
        }


        /// <summary>메시 에셋에 쓴다(있으면 내용만 바꿔 GUID 그대로).</summary>
        /// <summary>메시 에셋에 쓴다(있으면 내용만 바꿔 GUID 그대로). 메시 API로 다시 채워 열려 있는 씬에도 새 모양이 바로 보인다.</summary>
        private static Mesh WriteMesh(string path, Mesh mesh)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            existing.name = mesh.name;
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetTangents(mesh.tangents);
            existing.SetUVs(0, mesh.uv);
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }


        private static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material[] materials, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
            renderer.receiveShadows = true;
            return go;
        }
    

        /// <summary>던전 안 수풀 벽 윗면 잎 덩어리 프리팹(모양 3가지). <see cref="FloorTheme.wallTops"/>가 쓴다.</summary>
        public static string WallTopPrefabPath(int shape) => $"Assets/Game/Prefabs/World/Forest/Hedge_WallTop{shape}.prefab";
        public const int WallTopShapes = 3;

        /// <summary>
        /// 수풀 벽 윗면 잎 덩어리 프리팹을 만든다(있으면 같은 값으로 고쳐 씀 — GUID 그대로). 같은 수풀 벽 재질(ForestWall), 충돌 없음.
        /// 크기는 FloorGeometry 기준(길이 x 2.4 m · 폭 z 1.24 m), 밑동 y 0 = 벽 윗면(아래 0.3 m는 벽 속에 숨음), 위로 약 0.5 ~ 0.9 m 울퉁불퉁.
        /// </summary>
        public static GameObject[] EnsureWallTops()
        {
            Material wall = AssetDatabase.LoadAssetAtPath<Material>(HedgeWallPath);
            ShapePropKit.EnsureFolder("Assets/Game/Art/Floor/Forest/Meshes");
            var prefabs = new GameObject[WallTopShapes];
            for (int shape = 0; shape < WallTopShapes; shape++)
            {
                Mesh mesh = WriteMesh($"Assets/Game/Art/Floor/Forest/Meshes/Hedge_WallTop{shape}.asset", BuildWallTop(shape));
                var root = new GameObject($"Hedge_WallTop{shape}");
                MeshObject(root.transform, "Leaves", mesh, new[] { wall }, ShadowCastingMode.On);
                root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                prefabs[shape] = PrefabUtility.SaveAsPrefabAsset(root, WallTopPrefabPath(shape));
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            return prefabs;
        }

        /// <summary>벽 윗면 잎 덩어리: 낮고 길쓱한 몸(둥근 상자 + 바깥으로 울퉁불퉁) + 위에 작은 혹 셋. 모양 번호마다 노이즈 자리 · 혹 자리가 다르다.</summary>
        private static Mesh BuildWallTop(int shape)
        {
            var b = new Builder(1);
            Vector3 offset = new Vector3(shape * 23.3f + 5f, shape * 11.7f, shape * 17.9f);
            AddBlob(b, 0, new Blob(0f, 0.06f, 0f, 1.02f, 0.38f, 0.48f, 0.34f, 0f, 0.24f), offset, perturbLocal: true);
            float[] xs = { -0.62f + shape * 0.08f, 0.08f - shape * 0.1f, 0.7f - shape * 0.05f };
            for (int k = 0; k < xs.Length; k++)
            {
                float size = 0.3f + 0.05f * ((shape + k) % 3);
                float z = ((shape + k) % 2 == 0 ? 0.1f : -0.08f);
                AddBlob(b, 0, new Blob(xs[k], 0.38f + 0.04f * ((k + shape) % 3), z, size, size * 0.8f, size * 0.9f, size * 0.85f, k * 41f + shape * 17f, 0.16f),
                    offset + new Vector3(k * 6.3f, 0f, 2f), perturbLocal: true);
            }
            return b.ToMesh($"Hedge_WallTop{shape}");
        }
}
}
