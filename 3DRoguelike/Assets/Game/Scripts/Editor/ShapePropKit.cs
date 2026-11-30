using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// 단순 도형을 합친 그레이박스 소품 · 재질 · 지형 레이어를 만드는 도움(오염 지대 · Evolution 시설 Setup이 쓴다).
    /// 도형 합치기는 <see cref="FloorThemeSetup.WriteMesh"/>와 같은 방식(재질마다 하위 메시, 있으면 내용만 바꿔 GUID 그대로) — 여러 번 실행해도 같다.
    /// 프리팹 = 루트 BoxCollider(바닥 자리 · 충돌, 바닥 가운데 피벗, 정면 -Z) + Model(메시).
    /// </summary>
    internal static class ShapePropKit
    {
        public static FloorThemeSetup.Part Cube(float x, float y, float z, float sx, float sy, float sz, int material = 0, float yaw = 0f, float pitch = 0f, float roll = 0f) =>
            new FloorThemeSetup.Part(PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(pitch, yaw, roll), new Vector3(sx, sy, sz), material);

        /// <summary>세운 원기둥: 지름 d · 높이 h(Unity 원기둥은 높이 2라 y 배율 = h/2).</summary>
        public static FloorThemeSetup.Part Cylinder(float x, float y, float z, float d, float h, int material = 0) =>
            new FloorThemeSetup.Part(PrimitiveType.Cylinder, new Vector3(x, y, z), Vector3.zero, new Vector3(d, h * 0.5f, d), material);

        /// <summary>눕힌 원기둥(x축을 따라): 지름 d · 길이 l.</summary>
        public static FloorThemeSetup.Part PipeX(float x, float y, float z, float d, float l, int material = 0) =>
            new FloorThemeSetup.Part(PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(0f, 0f, 90f), new Vector3(d, l * 0.5f, d), material);

        /// <summary>눕힌 원기둥(z축을 따라).</summary>
        public static FloorThemeSetup.Part PipeZ(float x, float y, float z, float d, float l, int material = 0) =>
            new FloorThemeSetup.Part(PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(90f, 0f, 0f), new Vector3(d, l * 0.5f, d), material);

        public static FloorThemeSetup.Part Sphere(float x, float y, float z, float sx, float sy, float sz, int material = 0) =>
            new FloorThemeSetup.Part(PrimitiveType.Sphere, new Vector3(x, y, z), Vector3.zero, new Vector3(sx, sy, sz), material);

        /// <summary>URP Lit 단색(텍스처를 주면 곱함). emission 알파가 0보다 크면 발광(RealtimeEmissive — None이면 URP가 _EMISSION을 끈다).</summary>
        public static Material Lit(string path, Color color, float metallic, float smoothness, Color emission = default, Texture2D texture = null)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Glossiness", smoothness);
            if (emission.a > 0f)
            {
                material.SetColor("_EmissionColor", new Color(emission.r, emission.g, emission.b, 1f));
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// 도형 소품 프리팹. box = 루트 BoxCollider(바닥 가운데 피벗 기준 크기, 가운데 높이 = 절반) — 배치 · 던전 장식이 바닥 자리로 읽고 충돌도 맡는다.
        /// collide가 false면 상자는 꺼 둔다(바닥 자리만).
        /// </summary>
        public static GameObject SaveProp(string prefabPath, string meshPath, string name, Material[] materials, Vector3 box, FloorThemeSetup.Part[] parts,
            bool collide = true, Vector3 boxCenterOffset = default)
        {
            // 쓰는 재질만 남긴다: 빈 하위 메시는 합칠 때 빠져 뒤 재질이 한 칸씩 밀린다(탱크가 경고색으로 보이던 문제)
            var used = new System.Collections.Generic.SortedSet<int>();
            foreach (FloorThemeSetup.Part part in parts) used.Add(part.material);
            var remap = new System.Collections.Generic.Dictionary<int, int>();
            var compact = new Material[used.Count];
            foreach (int index in used)
            {
                remap[index] = remap.Count;
                compact[remap[index]] = materials[index];
            }
            var remapped = new FloorThemeSetup.Part[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                remapped[i] = parts[i];
                remapped[i].material = remap[parts[i].material];
            }
            parts = remapped;
            materials = compact;
            Mesh mesh = FloorThemeSetup.WriteMesh(meshPath, name, parts, materials.Length);
            var root = new GameObject(name);
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, box.y * 0.5f, 0f) + boxCenterOffset;
            collider.size = box;
            collider.enabled = collide;
            const StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic
                | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        /// <summary>지형 레이어(색조 = diffuseRemapMax). 매번 모든 값을 덮어쓴다. 매끄러움은 상수(하늘이 비치지 않게).</summary>
        public static TerrainLayer TintedLayer(string path, Texture2D texture, float tile, float smoothness, Color tint)
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = texture;
            layer.normalMapTexture = null;
            layer.maskMapTexture = null;
            layer.tileSize = new Vector2(tile, tile);
            layer.tileOffset = Vector2.zero;
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
            layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
            layer.smoothness = smoothness;
            layer.metallic = 0f;
            layer.specular = Color.black;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        /// <summary>텍스처가 없는 레이어용 4×4 단색 텍스처. 매번 색을 다시 칠한다.</summary>
        public static Texture2D SolidTexture(string path, Color color)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(texture, path);
            }
            var pixels = new Color[texture.width * texture.height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            texture.SetPixels(pixels);
            texture.Apply();
            EditorUtility.SetDirty(texture);
            return texture;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        public static FloorTheme.Prop ThemeProp(string prefabPath, float weight, Game.Rules.DressingPlace place, float scale, float yawOffset, float yawJitter)
        {
            return new FloorTheme.Prop
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath),
                weight = weight,
                place = place,
                scale = scale,
                yawOffset = yawOffset,
                yawJitter = yawJitter,
            };
        }
    }
}
