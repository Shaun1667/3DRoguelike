using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// Human 총 단계(3-10)의 모습: 회색 도형 돌격소총 · 레이저포 · 미사일 프리팹, 머티리얼, 표 <c>Data/HumanWeapons.asset</c>을 만들고
    /// PlayerTuning.humanWeapons에 잇는다. 여러 번 실행해도 결과가 같다. 표의 수치는 없을 때만 넣고 덮어쓰지 않는다(모델 · 머티리얼 칸만 채움).
    /// 프로젝트에 총 모델이 없어(Art · 까치 보스전 쪽 모두) 권총처럼 단순 도형을 합쳤다. 자리는 오른손 손목 기준(z = 조준 방향, y = 위), 권총 도형과 같은 줄(x = -0.04).
    /// 플레이어 프리팹은 다시 만들지 않는다 — <see cref="PlayerGun"/>이 Play 때 권총 자리 아래에 모델을 붙인다.
    /// </summary>
    public static class WeaponSetup
    {
        public const string TablePath = "Assets/Game/Data/HumanWeapons.asset";
        private const string TuningPath = "Assets/Game/Data/PlayerTuning.asset";
        private const string ArtFolder = "Assets/Game/Art/Weapons";
        private const string PrefabFolder = "Assets/Game/Prefabs/Weapons";
        public const string RiflePath = PrefabFolder + "/Weapon_Rifle.prefab";
        public const string LaserPath = PrefabFolder + "/Weapon_Laser.prefab";
        public const string MissilePath = PrefabFolder + "/Weapon_Missile.prefab";

        [MenuItem("Tools/Game/Setup Weapons")]
        public static void Run()
        {
            EnsureFolder("Assets/Game/Art", "Weapons");
            EnsureFolder("Assets/Game/Prefabs", "Weapons");
            Material metal = Lit("Weapon_Metal", new Color(0.18f, 0.19f, 0.2f), 0.6f, 0.45f);
            Material furniture = Lit("Weapon_Furniture", new Color(0.32f, 0.27f, 0.2f), 0f, 0.25f);
            Material plate = Lit("Weapon_LaserPlate", new Color(0.78f, 0.8f, 0.84f), 0.3f, 0.6f);
            Material glow = Unlit("Weapon_Glow", new Color(0.35f, 0.95f, 1f), transparent: false);
            Material shell = Lit("Weapon_MissileShell", new Color(0.72f, 0.74f, 0.7f), 0.2f, 0.4f);
            Material flame = Unlit("Weapon_MissileFlame", new Color(1f, 0.6f, 0.2f), transparent: false);
            Material explosion = Unlit("Weapon_Explosion", new Color(1f, 0.55f, 0.15f, 0.55f), transparent: true);
            Material warning = Unlit("Weapon_MissileWarning", new Color(1f, 0.2f, 0.15f, 0.35f), transparent: true);

            GameObject rifle = BuildRifle(metal, furniture);
            GameObject laser = BuildLaser(plate, metal, glow);
            GameObject missile = BuildMissile(shell, metal, flame);

            HumanWeaponTable table = AssetDatabase.LoadAssetAtPath<HumanWeaponTable>(TablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<HumanWeaponTable>();
                AssetDatabase.CreateAsset(table, TablePath);
            }
            for (int i = 0; i < table.weapons.Length; i++)
            {
                switch (table.weapons[i].spec.weapon)
                {
                    case Rules.HumanWeapon.Rifle: table.weapons[i].model = rifle; break;
                    case Rules.HumanWeapon.Laser: table.weapons[i].model = laser; break;
                }
            }
            table.missileModel = missile;
            table.explosionMaterial = explosion;
            table.warningMaterial = warning;
            EditorUtility.SetDirty(table);

            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            if (tuning != null && tuning.humanWeapons != table)
            {
                tuning.humanWeapons = table;
                EditorUtility.SetDirty(tuning);
            }
            AssetDatabase.SaveAssets();
            BeastMeleeSetup.Ensure(); // 짝이 되는 Beast 평타 단계 표(3-11)
            Debug.Log($"[WeaponSetup] 총 단계 표 {TablePath} · 모델 {RiflePath} · {LaserPath} · {MissilePath}");
        }

        private static GameObject BuildRifle(Material metal, Material furniture)
        {
            var root = new GameObject("Weapon_Rifle");
            Box(root, "Receiver", metal, new Vector3(-0.04f, 0.095f, 0.2f), new Vector3(0.05f, 0.075f, 0.34f));
            Box(root, "Handguard", furniture, new Vector3(-0.04f, 0.09f, 0.42f), new Vector3(0.046f, 0.052f, 0.16f));
            Box(root, "Barrel", metal, new Vector3(-0.04f, 0.105f, 0.53f), new Vector3(0.022f, 0.022f, 0.2f));
            Box(root, "FrontSight", metal, new Vector3(-0.04f, 0.13f, 0.6f), new Vector3(0.01f, 0.035f, 0.012f));
            Box(root, "RearSight", metal, new Vector3(-0.04f, 0.145f, 0.12f), new Vector3(0.026f, 0.02f, 0.05f));
            Box(root, "Magazine", metal, new Vector3(-0.04f, 0.0f, 0.25f), new Vector3(0.034f, 0.13f, 0.055f), new Vector3(14f, 0f, 0f));
            Box(root, "Grip", furniture, new Vector3(-0.04f, 0.012f, 0.125f), new Vector3(0.036f, 0.11f, 0.055f), new Vector3(12f, 0f, 0f));
            Box(root, "Stock", furniture, new Vector3(-0.04f, 0.075f, -0.06f), new Vector3(0.04f, 0.075f, 0.2f));
            return Save(root, RiflePath);
        }

        private static GameObject BuildLaser(Material plate, Material metal, Material glow)
        {
            var root = new GameObject("Weapon_Laser");
            Box(root, "Body", plate, new Vector3(-0.04f, 0.1f, 0.22f), new Vector3(0.075f, 0.09f, 0.38f));
            Box(root, "Cell", glow, new Vector3(-0.04f, 0.162f, 0.18f), new Vector3(0.036f, 0.036f, 0.16f));
            Tube(root, "Barrel", metal, new Vector3(-0.04f, 0.1f, 0.52f), 0.05f, 0.26f);
            Tube(root, "Ring1", glow, new Vector3(-0.04f, 0.1f, 0.44f), 0.066f, 0.012f);
            Tube(root, "Ring2", glow, new Vector3(-0.04f, 0.1f, 0.52f), 0.066f, 0.012f);
            Tube(root, "Ring3", glow, new Vector3(-0.04f, 0.1f, 0.6f), 0.066f, 0.012f);
            Tube(root, "Emitter", glow, new Vector3(-0.04f, 0.1f, 0.655f), 0.03f, 0.01f);
            Box(root, "Grip", metal, new Vector3(-0.04f, 0.012f, 0.125f), new Vector3(0.036f, 0.11f, 0.055f), new Vector3(12f, 0f, 0f));
            Box(root, "Stock", plate, new Vector3(-0.04f, 0.085f, -0.02f), new Vector3(0.05f, 0.07f, 0.12f));
            return Save(root, LaserPath);
        }

        /// <summary>앞 = +z, 길이 약 0.7 m.</summary>
        private static GameObject BuildMissile(Material shell, Material metal, Material flame)
        {
            var root = new GameObject("Weapon_Missile");
            Tube(root, "Body", shell, Vector3.zero, 0.14f, 0.55f);
            GameObject nose = Shape(root, PrimitiveType.Sphere, "Nose", metal, new Vector3(0f, 0f, 0.27f), new Vector3(0.14f, 0.14f, 0.2f), Vector3.zero);
            nose.transform.localScale = new Vector3(0.14f, 0.14f, 0.22f);
            Box(root, "FinTop", metal, new Vector3(0f, 0.09f, -0.22f), new Vector3(0.01f, 0.08f, 0.12f));
            Box(root, "FinBottom", metal, new Vector3(0f, -0.09f, -0.22f), new Vector3(0.01f, 0.08f, 0.12f));
            Box(root, "FinLeft", metal, new Vector3(-0.09f, 0f, -0.22f), new Vector3(0.08f, 0.01f, 0.12f));
            Box(root, "FinRight", metal, new Vector3(0.09f, 0f, -0.22f), new Vector3(0.08f, 0.01f, 0.12f));
            Shape(root, PrimitiveType.Sphere, "Flame", flame, new Vector3(0f, 0f, -0.32f), new Vector3(0.11f, 0.11f, 0.2f), Vector3.zero);
            return Save(root, MissilePath);
        }

        private static GameObject Box(GameObject root, string name, Material material, Vector3 position, Vector3 scale, Vector3 euler = default)
        {
            return Shape(root, PrimitiveType.Cube, name, material, position, scale, euler);
        }

        /// <summary>z축으로 누운 원기둥(지름 · 길이).</summary>
        private static GameObject Tube(GameObject root, string name, Material material, Vector3 position, float diameter, float length)
        {
            return Shape(root, PrimitiveType.Cylinder, name, material, position, new Vector3(diameter, length * 0.5f, diameter), new Vector3(90f, 0f, 0f));
        }

        private static GameObject Shape(GameObject root, PrimitiveType type, string name, Material material, Vector3 position, Vector3 scale, Vector3 euler)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.name = name;
            shape.transform.SetParent(root.transform, false);
            shape.transform.localPosition = position;
            shape.transform.localRotation = Quaternion.Euler(euler);
            shape.transform.localScale = scale;
            var renderer = shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; // 손에 든 작은 총 · 날아가는 미사일: 그림자 없이
            return shape;
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Material Lit(string name, Color color, float metallic, float smoothness)
        {
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Unlit(string name, Color color, bool transparent)
        {
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            material.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            material.renderQueue = transparent ? (int)RenderQueue.Transparent : -1;
            if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreate(string name, string shader)
        {
            string path = $"{ArtFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
