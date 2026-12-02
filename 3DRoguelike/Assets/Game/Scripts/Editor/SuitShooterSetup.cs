using System.Collections.Generic;
using Game.Rules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// ⑤ 수트 사람형 모델(늑대 ⑤ = 프로토타입 E-06, 3-14) · 동작 · 재질 · 미래형 소총 · 총알 · 사격 적 컨트롤러 · Evolution 경비병 프리팹 한 곳.
    /// EnemySetup(Setup Test Room)이 부르고, E06BossSetup(Setup Floor)이 모델 · 컨트롤러 · 총을 같이 쓴다. 여러 번 실행해도 결과가 같다.
    /// 모델: `Art/Facility/E06/Wolf5_E06.fbx`(Mixamo 자동 리깅, mixamorig 뼈) → Humanoid(이 모델로 아바타). 동작: `Animations/E06@{이름}.fbx`(Mixamo Without Skin, 30 fps)
    /// → Humanoid · 모델 아바타 복사(Copy From Other Avatar) · 회전 · 높이는 포즈에 굽기(제자리), 표 <see cref="Clips"/>의 루프 · 앞뒤 이동 굽기.
    /// 재질: URP Lit(BaseColor · Normal · ORM에서 만든 금속/매끄러움 · 차폐 맵 — ForestPropSetup 방식) + 수트 발광(BaseColor의 밝은 청색 줄을 뽑은 마스크 × 발광 색).
    /// 총: 도형 미래형 소총(은색 + 청색 발광 줄, 총구 · 앞 손잡이 자리)을 오른손 뼈에 붙인다. 자리는 조준 동작(RifleAimingIdle) 첫 자세의 두 손으로 잰다. 왼손은 <see cref="HandGripIK"/>.
    /// 다른 ⑤ 종 모델은 <see cref="Suits"/> 표에 한 줄(모델 · 키 · 반지름 — 같은 Humanoid 동작 · 수치 · 재질 색). 2026-12-01: 늑대 · 곰 · 호랑이 · 멧돼지 · 여우, 그 밖의 종 ⑤ = 늑대 경비병.
    /// </summary>
    public static class SuitShooterSetup
    {
        internal const string Folder = "Assets/Game/Art/Facility/E06";
        internal const string ModelPath = Folder + "/Wolf5_E06.fbx";
        internal const string AnimFolder = Folder + "/Animations";
        private const string TextureFolder = Folder + "/Textures";
        private const string MaterialFolder = Folder + "/Materials";
        private const string ControllerFolder = Folder + "/Controllers";
        internal const string GuardControllerPath = ControllerFolder + "/Guard_Suit.controller";
        internal const string GuardTuningPath = "Assets/Game/Data/Enemies/GuardTuning.asset";
        internal const string GuardPrefabPath = "Assets/Game/Prefabs/Enemies/Guard_Suit.prefab";
        internal const string RiflePath = "Assets/Game/Prefabs/Weapons/Weapon_SuitRifle.prefab";
        internal const string BulletPath = "Assets/Game/Prefabs/Enemies/EnemyBullet.prefab";
        internal const string AimLineMaterialPath = Folder + "/Materials/AimLine.mat";
        internal const string SuitFolder = "Assets/Game/Art/Facility/Suits";
        internal const string GuardPrefabFolder = "Assets/Game/Prefabs/Enemies";

        /// <summary>경비병 키(m) — E-06(2.3 m)보다 작게, 사람 크기.</summary>
        internal const float GuardHeight = 1.75f;
        /// <summary>Mixamo 동작의 원래 빠르기(키 1.8 m 기준, m/s): 걷기 · 달리기 · 뒷걸음 · 옆걸음. 키에 비례해 곱한다.</summary>
        private const float NominalHeight = 1.8f, WalkNominal = 1.35f, RunNominal = 3.6f, BackNominal = 1.2f, StrafeNominal = 1.3f;
        /// <summary>죽는 동작이 끝나는 때(사라질 때까지 시간의 비율 — E 개체와 같음).</summary>
        private const float DeathFallShare = 0.7f;

        /// <summary>
        /// 동작 표: 클립 이름 · 파일(E06@{file}) · 구간(프레임, last &lt; 0이면 파일 끝까지) · 루프 · 앞뒤 이동을 포즈에 굽기(쓰러짐 · 맞음 · 일어섬) · 더하기 레이어용(첫 프레임 기준).
        /// 파일 하나에서 클립 여럿을 자를 수 있다(Reloading → 전체 + 끝부분).
        /// </summary>
        internal static readonly (string name, string file, int first, int last, bool loop, bool bakeMove, bool additive)[] Clips =
        {
            ("RifleIdle", "RifleIdle", 0, -1, true, false, false),
            ("RifleAimingIdle", "RifleAimingIdle", 0, -1, true, false, false),
            ("FiringRifle", "FiringRifle", 0, -1, true, false, false),
            ("Reloading", "Reloading", 0, -1, false, false, false),
            ("ReloadingEnd", "Reloading", ReloadEndFirstFrame, -1, false, false, false),
            ("HitReaction", "HitReaction", 0, -1, false, true, true),
            ("DeathFromTheFront", "DeathFromTheFront", 0, -1, false, true, false),
            ("RifleWalk", "RifleWalk", 0, -1, true, false, false),
            ("RifleRun", "RifleRun", 0, -1, true, false, false),
            ("BackwardsRifleWalk", "BackwardsRifleWalk", 0, -1, true, false, false),
            ("StrafeLeft", "StrafeLeft", 0, -1, true, false, false),
            ("StrafeRight", "StrafeRight", 0, -1, true, false, false),
            // 2026-11-30 감독이 더 받음: 방패 막기 · 격노 포효 · 바닥에서 일어섬(루트가 옆으로 움직여 이동도 포즈에 굽음)
            ("SwordAndShieldBlockIdle", "SwordAndShieldBlockIdle", 0, -1, true, false, false),
            ("StandingTauntBattlecry", "StandingTauntBattlecry", 0, -1, false, false, false),
            ("StandingUp", "StandingUp", 0, -1, false, true, false),
        };

        /// <summary>재장전 끝부분 시작 프레임(새 탄창을 넣고 장전하는 뒤쪽 구간, 원본 0~99) — E-06 등장 끝.</summary>
        internal const int ReloadEndFirstFrame = 60;
        internal const string UpperMaskPath = Folder + "/Controllers/UpperBody.mask";

        /// <summary>⑤ 경비병 한 종: 모델 · 텍스처 앞이름(_BaseColor/_Normal/_ORM.png) · 게임 키(m) · 몸 반지름(콜라이더 · NavMeshAgent) · 프리팹 · 컨트롤러 · 재질.</summary>
        internal readonly struct GuardModel
        {
            public GuardModel(EnemySpecies species, string model, string textures, float height, float radius, string prefab, string controller, string material)
            {
                this.species = species; this.model = model; this.textures = textures; this.height = height; this.radius = radius;
                this.prefab = prefab; this.controller = controller; this.material = material;
            }
            public readonly EnemySpecies species;
            public readonly string model, textures, prefab, controller, material;
            public readonly float height, radius;
        }

        /// <summary>
        /// ⑤ 경비병 표(2026-12-01 감독: 곰 · 호랑이 · 멧돼지 · 여우 ⑤ 수트 모델 추가 — Mixamo 자동 리깅, 같은 Humanoid 동작 E06@ · 같은 수치 GuardTuning · 같은 재질 색).
        /// 키 = 늑대 경비병 1.75 m × (모델 키 ÷ 늑대 ⑤ 1.85 m): 곰 2.035 · 호랑이 1.85 · 멧돼지 1.85 · 여우 1.758 m. 반지름은 몸 폭에 맞춘 값(정한 것 Claude).
        /// 표에 없는 종의 ⑤ 칸은 늑대 경비병(Guard_Suit)이 대신한다. 새 ⑤ 모델 = 이 표에 한 줄 + Setup Test Room.
        /// </summary>
        internal static readonly GuardModel[] Suits =
        {
            new GuardModel(EnemySpecies.Wolf, ModelPath, TextureFolder + "/Wolf5", GuardHeight, 0.35f, GuardPrefabPath, GuardControllerPath, MaterialFolder + "/Guard_Suit.mat"),
            Guard(EnemySpecies.Bear, "Bear5", 2.035f, 0.42f),
            Guard(EnemySpecies.Tiger, "Tiger5", 1.85f, 0.37f),
            Guard(EnemySpecies.Boar, "Boar5", 1.85f, 0.4f),
            Guard(EnemySpecies.Fox, "Fox5", 1.758f, 0.33f),
        };

        /// <summary>Suits 폴더의 ⑤ 모델 한 줄(모델 키 → 게임 키는 늑대 ⑤ 1.85 m = 1.75 m 비율).</summary>
        private static GuardModel Guard(EnemySpecies species, string file, float modelHeight, float radius) => new GuardModel(species,
            $"{SuitFolder}/{file}_Suit.fbx", $"{SuitFolder}/Textures/{file}", GuardHeight * modelHeight / WolfModelHeight, radius,
            $"{GuardPrefabFolder}/{file}_Guard.prefab", $"{SuitFolder}/Controllers/{file}_Guard.controller", $"{SuitFolder}/Materials/{file}_Guard.mat");

        /// <summary>늑대 ⑤ 모델 키(m) — 다른 ⑤ 모델 키의 기준.</summary>
        internal const float WolfModelHeight = 1.85f;

        /// <summary>붙인 모델에서 프리팹이 쓸 것.</summary>
        internal struct Rig
        {
            public Animator animator;
            public Transform head;
            public Transform muzzle;
            public HandGripIK grip;
            public float height;
        }

        // ---------- 경비병(사격 적) ----------

        /// <summary>경비병 수치 · 프리팹을 만들고 구성 표의 ⑤ 칸(모든 종)을 채운다. 모델 · 동작이 없으면 아무것도 바꾸지 않고 false.</summary>
        public static bool Run(EnemyRoster roster, Material warning)
        {
            if (!PrepareArt()) return false;
            EnsureFolder(SuitFolder, "Materials");
            EnsureFolder(SuitFolder, "Controllers");
            ShooterTuning tuning = LoadOrCreateTuning();
            EnemyBullet bullet = BuildBullet();
            var prefabs = new Dictionary<EnemySpecies, GameObject>();
            foreach (GuardModel g in Suits)
            {
                if (AssetImporter.GetAtPath(g.model) == null)
                {
                    Debug.LogWarning($"[SuitShooterSetup] {g.species} ⑤ 모델이 없습니다: {g.model} — 늑대 경비병이 대신");
                    continue;
                }
                GameObject built = BuildGuard(g, tuning, bullet, warning);
                if (built != null) prefabs[g.species] = built;
            }
            if (!prefabs.TryGetValue(EnemySpecies.Wolf, out GameObject wolf)) return false;
            if (roster != null)
            {
                for (int i = 0; i < roster.species.Length; i++)
                    roster.species[i].suitPrefab = prefabs.TryGetValue(roster.species[i].species, out GameObject own) ? own : wolf; // 제 ⑤ 모델이 없는 종 = 늑대 경비병
                EditorUtility.SetDirty(roster);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[SuitShooterSetup] 경비병 {prefabs.Count}종({string.Join(", ", prefabs.Keys)}) · 수치 {GuardTuningPath} · 총 {RiflePath} — 구성 표 ⑤ 칸 {roster?.species.Length ?? 0}종");
            return true;
        }

        /// <summary>모델 · 동작 가져오기 · 폴더 · 총 · 총알(보스도 부름).</summary>
        internal static bool PrepareArt()
        {
            if (AssetImporter.GetAtPath(ModelPath) == null)
            {
                Debug.LogWarning($"[SuitShooterSetup] 모델이 없습니다: {ModelPath}");
                return false;
            }
            EnsureFolder(Folder, "Materials");
            EnsureFolder(Folder, "Controllers");
            EnsureFolder("Assets/Game/Prefabs", "Weapons");
            Avatar avatar = ImportModel();
            if (avatar == null) return false;
            ImportClips(avatar);
            BuildRifle();
            BuildBullet();
            return Clip("RifleAimingIdle") != null;
        }

        private static ShooterTuning LoadOrCreateTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<ShooterTuning>(GuardTuningPath);
            if (tuning != null)
            {
                EditorUtility.SetDirty(tuning);
                return tuning;
            }
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ShooterTuning>(), GuardTuningPath); // 값은 ShooterTuning 생성자 · 필드(BALANCE 9-2)
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<ShooterTuning>(GuardTuningPath);
        }

        private static GameObject BuildGuard(GuardModel g, ShooterTuning tuning, EnemyBullet bullet, Material warning)
        {
            if (g.model != ModelPath && ImportModel(g.model) == null) return null;
            Material skin = SuitMaterial(System.IO.Path.GetFileNameWithoutExtension(g.material), new Color(0.62f, 0.6f, 0.55f), new Color(1f, 0.5f, 0.12f), 2.2f, g.textures, g.material);
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(g.prefab));
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            RuntimeAnimatorController controller = BuildController(g.controller, g.height, tuning.moveSpeed, tuning.retreatSpeed, tuning.strafeSpeed,
                tuning.reloadTime, tuning.evolvedCorpseTime * DeathFallShare);
            if (!AttachModel(body.transform, g.height, skin, controller, out Rig rig, g.model))
            {
                Object.DestroyImmediate(root);
                return null;
            }

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.height = g.height;
            capsule.radius = g.radius;
            capsule.center = new Vector3(0f, g.height * 0.5f, 0f);
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = g.radius;
            agent.height = g.height;
            agent.baseOffset = 0f;
            agent.enabled = false;
            float ring = 1.2f * g.radius / 0.35f;
            GameObject spawnWarning = TestRoomSetup.FlatMarker(root.transform, "SpawnWarning", PrimitiveType.Cylinder, Vector3.zero, new Vector3(ring, 0.005f, ring), warning);
            LineRenderer aim = BuildAimLine(root.transform, 0.03f);

            var health = root.AddComponent<Health>();
            var flash = root.AddComponent<HitFlash>();
            var shooter = root.AddComponent<Shooter>();
            var fields = new SerializedObject(shooter);
            fields.FindProperty("grade").enumValueIndex = (int)EnemyGrade.Suit;
            fields.FindProperty("health").objectReferenceValue = health;
            fields.FindProperty("flash").objectReferenceValue = flash;
            fields.FindProperty("body").objectReferenceValue = body;
            fields.FindProperty("spawnWarning").objectReferenceValue = spawnWarning;
            fields.FindProperty("animator").objectReferenceValue = rig.animator;
            fields.FindProperty("tuning").objectReferenceValue = tuning;
            fields.FindProperty("bulletPrefab").objectReferenceValue = bullet;
            fields.FindProperty("muzzle").objectReferenceValue = rig.muzzle;
            fields.FindProperty("aimLine").objectReferenceValue = aim;
            fields.FindProperty("grip").objectReferenceValue = rig.grip;
            fields.FindProperty("rigAnimator").objectReferenceValue = rig.animator;
            fields.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, g.prefab);
            Object.DestroyImmediate(root);
            return prefab;
        }

        internal static LineRenderer BuildAimLine(Transform parent, float width)
        {
            var go = new GameObject("AimLine");
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = UnlitMaterial(AimLineMaterialPath, new Color(1f, 0.12f, 0.08f, 0.85f), transparent: true);
            line.enabled = false;
            return line;
        }

        // ---------- 모델 ----------

        /// <summary>
        /// Body 아래 Model(크기 · 위치) → 모델 인스턴스(Animator · 왼손 IK) + 오른손 총. T-포즈 발바닥~머리 끝을 height(m)에 맞춘다.
        /// 총 자리는 조준 동작 첫 자세의 두 손(오른손 = 손잡이, 왼손 = 앞 손잡이)으로 잰다.
        /// </summary>
        internal static bool AttachModel(Transform body, float height, Material material, RuntimeAnimatorController controller, out Rig rig, string modelPath = null)
        {
            rig = default;
            modelPath = modelPath ?? ModelPath;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            Avatar avatar = ModelAvatar(modelPath);
            var riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePath);
            AnimationClip aim = Clip("RifleAimingIdle");
            if (model == null || avatar == null || riflePrefab == null || aim == null) return false;

            var holder = new GameObject("Model").transform;
            holder.SetParent(body, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, holder);
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.avatar = avatar;
            SkinnedMeshRenderer[] renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length == 0)
            {
                Object.DestroyImmediate(holder.gameObject);
                return false;
            }
            foreach (SkinnedMeshRenderer r in renderers)
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                r.updateWhenOffscreen = false;
            }
            (float bottom, float top) = MeasureHeight(body, renderers);
            float scale = height / Mathf.Max(0.001f, top - bottom);
            holder.localScale = Vector3.one * scale;
            holder.localPosition = new Vector3(0f, -bottom * scale, 0f);

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.updateMode = AnimatorUpdateMode.Normal;

            // 조준 자세로 두 손을 잰다
            Pose(animator, aim);
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Vector3 rightPalm = Palm(animator, rightHand, HumanBodyBones.RightMiddleProximal);
            Vector3 leftPalm = Palm(animator, leftHand, HumanBodyBones.LeftMiddleProximal);
            Vector3 forward = leftPalm - rightPalm;
            if (forward.sqrMagnitude < 1e-4f) forward = body.forward;
            forward.Normalize();
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, forward).normalized;
            if (up.sqrMagnitude < 1e-4f) up = Vector3.up;

            var rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab);
            rifle.name = "Rifle";
            float gunScale = height / NominalHeight;
            rifle.transform.localScale = Vector3.one * gunScale;
            rifle.transform.SetPositionAndRotation(rightPalm, Quaternion.LookRotation(forward, up));
            rifle.transform.SetParent(rightHand, true);
            Transform muzzle = rifle.transform.Find("Muzzle");
            Transform foregrip = rifle.transform.Find("LeftGrip");
            if (foregrip != null)
            {
                // 앞 손잡이를 조준 자세의 왼손 자리(총 줄 위)로 — 왼손 IK가 거기로 간다
                Vector3 local = rifle.transform.InverseTransformPoint(leftPalm);
                foregrip.localPosition = new Vector3(0f, Mathf.Min(local.y, -0.02f), Mathf.Max(0.15f, local.z));
            }
            var grip = instance.AddComponent<HandGripIK>();
            var gripFields = new SerializedObject(grip);
            gripFields.FindProperty("leftGrip").objectReferenceValue = foregrip;
            gripFields.ApplyModifiedPropertiesWithoutUndo();

            rig = new Rig { animator = animator, head = animator.GetBoneTransform(HumanBodyBones.Head), muzzle = muzzle, grip = grip, height = height };
            return true;
        }

        /// <summary>손바닥 가운데: 손목 뼈와 가운데 손가락 첫 마디의 가운데(없으면 손목).</summary>
        private static Vector3 Palm(Animator animator, Transform hand, HumanBodyBones finger)
        {
            Transform f = animator.GetBoneTransform(finger);
            return f != null ? Vector3.Lerp(hand.position, f.position, 0.5f) : hand.position;
        }

        /// <summary>Humanoid 클립 한 프레임(0초)으로 모델 자세를 잡는다(에디터, PlayableGraph).</summary>
        /// <summary>
        /// Humanoid 클립 한 프레임(0초)으로 모델 자세를 잡는다(에디터). SampleAnimation은 루트를 클립 자리로 옮기므로 모델 루트의 자리 · 회전을 돌려 둔다
        /// (뼈 자세는 남음 — PlayableGraph.Evaluate는 에디터에서 뼈를 움직이지 않았다, 2026-11-30).
        /// </summary>
        private static void Pose(Animator animator, AnimationClip clip)
        {
            Transform root = animator.transform;
            Vector3 position = root.localPosition;
            Quaternion rotation = root.localRotation;
            Vector3 scale = root.localScale;
            clip.SampleAnimation(animator.gameObject, 0f);
            root.localPosition = position;
            root.localRotation = rotation;
            root.localScale = scale;
        }

        private static (float bottom, float top) MeasureHeight(Transform space, SkinnedMeshRenderer[] renderers)
        {
            float bottom = float.MaxValue, top = float.MinValue;
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer r in renderers)
            {
                if (r.sharedMesh == null) continue;
                r.BakeMesh(baked, true);
                Matrix4x4 toSpace = space.worldToLocalMatrix * r.transform.localToWorldMatrix;
                foreach (Vector3 v in baked.vertices)
                {
                    float y = toSpace.MultiplyPoint3x4(v).y;
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                }
            }
            Object.DestroyImmediate(baked);
            return (bottom, top);
        }

        /// <summary>리깅 모델을 Humanoid(이 모델로 아바타)로. 동작 · 재질은 가져오지 않는다. 아바타가 사람형이 아니면 null.</summary>
        internal static Avatar ImportModel(string path = ModelPath)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return null;
            bool changed = importer.animationType != ModelImporterAnimationType.Human || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                || importer.importAnimation || importer.importCameras || importer.importLights || importer.optimizeGameObjects
                || importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.addCollider;
            if (changed)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.optimizeGameObjects = false; // 오른손 뼈에 총을 붙인다
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.addCollider = false;
                importer.SaveAndReimport();
            }
            Avatar avatar = ModelAvatar(path);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning($"[SuitShooterSetup] Humanoid 아바타를 만들지 못했습니다: {path}");
                return null;
            }
            return avatar;
        }

        internal static Avatar ModelAvatar(string path = ModelPath)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Avatar avatar) return avatar;
            }
            return null;
        }

        /// <summary>동작 FBX: Humanoid · 모델 아바타 복사 · 표의 클립(파일마다 모아서), 회전 · 높이 굽기(제자리), 표의 구간 · 루프 · 이동 굽기 · 더하기 기준.</summary>
        private static void ImportClips(Avatar avatar)
        {
            var files = new List<string>();
            foreach (var c in Clips) if (!files.Contains(c.file)) files.Add(c.file);
            foreach (string file in files)
            {
                string path = ClipPath(file);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                {
                    Debug.LogWarning($"[SuitShooterSetup] 동작 파일이 없습니다: {path}");
                    continue;
                }
                bool changed = importer.animationType != ModelImporterAnimationType.Human || importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther
                    || importer.sourceAvatar != avatar || !importer.importAnimation || importer.materialImportMode != ModelImporterMaterialImportMode.None
                    || importer.importCameras || importer.importLights;
                if (changed)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = avatar;
                    importer.importAnimation = true;
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.SaveAndReimport();
                }
                if (importer.defaultClipAnimations.Length == 0) continue;
                var wanted = new List<ModelImporterClipAnimation>();
                foreach (var entry in Clips)
                {
                    if (entry.file != file) continue;
                    ModelImporterClipAnimation clip = importer.defaultClipAnimations[0]; // 부를 때마다 새 것
                    float end = clip.lastFrame;
                    clip.name = entry.name;
                    clip.firstFrame = Mathf.Min(entry.first, end - 1f);
                    clip.lastFrame = entry.last < 0 ? end : Mathf.Min(entry.last, end);
                    clip.loopTime = entry.loop;
                    clip.loopPose = entry.loop;
                    clip.lockRootRotation = true;          // 회전: 포즈에 굽기
                    clip.keepOriginalOrientation = true;
                    clip.lockRootHeightY = true;           // 높이: 포즈에 굽기
                    clip.keepOriginalPositionY = true;
                    clip.heightFromFeet = false;
                    clip.lockRootPositionXZ = entry.bakeMove;    // 앞뒤: 쓰러짐 · 맞음 · 일어섬만 포즈에(나머지는 제자리 — 이동은 NavMesh · 코드)
                    clip.keepOriginalPositionXZ = entry.bakeMove;
                    clip.hasAdditiveReferencePose = entry.additive;
                    clip.additiveReferencePoseFrame = entry.additive ? clip.firstFrame : 0f;
                    wanted.Add(clip);
                }
                if (SameClips(importer.clipAnimations, wanted)) continue;
                importer.clipAnimations = wanted.ToArray();
                importer.SaveAndReimport();
            }
        }

        private static bool SameClips(ModelImporterClipAnimation[] now, List<ModelImporterClipAnimation> wanted)
        {
            if (now == null || now.Length != wanted.Count) return false;
            for (int i = 0; i < now.Length; i++)
            {
                ModelImporterClipAnimation a = now[i], b = wanted[i];
                if (a.name != b.name || a.firstFrame != b.firstFrame || a.lastFrame != b.lastFrame || a.loopTime != b.loopTime || a.loopPose != b.loopPose
                    || a.lockRootRotation != b.lockRootRotation || a.keepOriginalOrientation != b.keepOriginalOrientation || a.lockRootHeightY != b.lockRootHeightY
                    || a.keepOriginalPositionY != b.keepOriginalPositionY || a.heightFromFeet != b.heightFromFeet || a.lockRootPositionXZ != b.lockRootPositionXZ
                    || a.keepOriginalPositionXZ != b.keepOriginalPositionXZ || a.hasAdditiveReferencePose != b.hasAdditiveReferencePose
                    || a.additiveReferencePoseFrame != b.additiveReferencePoseFrame) return false;
            }
            return true;
        }

        private static string ClipPath(string file) => $"{AnimFolder}/E06@{file}.fbx";

        internal static AnimationClip Clip(string name)
        {
            string file = name;
            foreach (var c in Clips) if (c.name == name) file = c.file;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ClipPath(file)))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") && clip.name == name) return clip;
            }
            return null;
        }

        // ---------- 컨트롤러 ----------

        /// <summary>
        /// 사격 적 컨트롤러(<see cref="ShooterAnim"/> 이름)를 같은 에셋에 다시 만든다. Base(IK Pass): Locomotion 2D 블렌드(MoveX · MoveZ, 몸 기준 m/s) · Aim · Fire · Reload · Ready · Death.
        /// 블렌드 자리 = 게임 이동 빠르기, 클립 재생 빠르기 = 이동 빠르기 ÷ (원래 빠르기 × 키/1.8) — 발이 덜 미끄러지게. Hit 레이어: 더하기(HitReaction).
        /// </summary>
        internal static AnimatorController BuildController(string path, float height, float runSpeed, float backSpeed, float strafeSpeed, float reloadSeconds, float deathSeconds,
            float tauntSeconds = 0f, float standUpSeconds = 0f, float reloadEndSeconds = 0f)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.layers = new AnimatorControllerLayer[0];
            controller.parameters = new AnimatorControllerParameter[0];
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (sub != null && sub != controller) Object.DestroyImmediate(sub, true);
            }
            controller.AddParameter(EnemyAnim.SpeedParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(ShooterAnim.MoveXParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(ShooterAnim.MoveZParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = ShooterAnim.TempoParameter, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddLayer("Base");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true; // 왼손 IK(HandGripIK)
            controller.layers = layers;
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            float k = height / NominalHeight;
            float walk = WalkNominal * k;
            AnimatorState locomotion = controller.CreateBlendTreeInController(ShooterAnim.LocomotionState, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.FreeformCartesian2D;
            tree.blendParameter = ShooterAnim.MoveXParameter;
            tree.blendParameterY = ShooterAnim.MoveZParameter;
            tree.useAutomaticThresholds = false;
            float run = Mathf.Max(runSpeed, walk + 0.5f);
            tree.children = new[]
            {
                new ChildMotion { motion = Clip("RifleAimingIdle"), position = Vector2.zero, timeScale = 1f },
                new ChildMotion { motion = Clip("RifleWalk"), position = new Vector2(0f, walk), timeScale = 1f },
                new ChildMotion { motion = Clip("RifleRun"), position = new Vector2(0f, run), timeScale = Rate(run, RunNominal * k) },
                new ChildMotion { motion = Clip("BackwardsRifleWalk"), position = new Vector2(0f, -backSpeed), timeScale = Rate(backSpeed, BackNominal * k) },
                new ChildMotion { motion = Clip("StrafeLeft"), position = new Vector2(-strafeSpeed, 0f), timeScale = Rate(strafeSpeed, StrafeNominal * k) },
                new ChildMotion { motion = Clip("StrafeRight"), position = new Vector2(strafeSpeed, 0f), timeScale = Rate(strafeSpeed, StrafeNominal * k) },
            };
            locomotion.iKOnFeet = false;
            machine.defaultState = locomotion;

            AddState(machine, ShooterAnim.AimState, Clip("RifleAimingIdle"), 1f, false);
            AddState(machine, ShooterAnim.FireState, Clip("FiringRifle"), 1f, false);
            AnimationClip reload = Clip("Reloading");
            AddState(machine, ShooterAnim.ReloadState, reload, Fit(reload, reloadSeconds), true);
            AddState(machine, ShooterAnim.ReadyState, Clip("RifleIdle"), 1f, false);
            AnimationClip death = Clip("DeathFromTheFront");
            AddState(machine, ShooterAnim.DeathState, death, Fit(death, deathSeconds), false);
            // 2026-11-30 추가 동작: 방패 막기(루프) · 격노 포효(격노 전환 시간에 맞춤) · 일어섬 + 재장전 끝(등장 시간에 맞춤)
            AddState(machine, ShooterAnim.ShieldState, Clip("SwordAndShieldBlockIdle"), 1f, false);
            AnimationClip taunt = Clip("StandingTauntBattlecry");
            AddState(machine, ShooterAnim.TauntState, taunt, Fit(taunt, tauntSeconds), false);
            AnimationClip standUp = Clip("StandingUp");
            AddState(machine, ShooterAnim.StandUpState, standUp, Fit(standUp, standUpSeconds), false);
            AnimationClip reloadEnd = Clip("ReloadingEnd");
            AddState(machine, ShooterAnim.ReloadEndState, reloadEnd, Fit(reloadEnd, reloadEndSeconds), false);

            var hitMachine = new AnimatorStateMachine { name = ShooterAnim.HitState, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(hitMachine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = EnemyAnim.HitLayerName,
                stateMachine = hitMachine,
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Additive,
            });
            AnimatorState none = hitMachine.AddState("None");
            hitMachine.defaultState = none;
            AnimatorState hit = hitMachine.AddState(ShooterAnim.HitState);
            hit.motion = Clip("HitReaction");
            hit.speed = 1.4f; // 원본보다 짧게(움찔)
            hit.iKOnFeet = false;
            AnimatorStateTransition done = hit.AddTransition(none);
            done.hasExitTime = true;
            done.exitTime = 1f;
            done.duration = 0.12f;
            done.hasFixedDuration = true;

            // 상체 레이어(덮어쓰기 · 상체 마스크 · IK Pass): 하체는 Base의 Strafe, 상체는 조준 · 사격 — Mixamo에 옆걸음 사격 동작이 없어 섞는다. 무게 0에서 시작(코드가 켬)
            var upperMachine = new AnimatorStateMachine { name = ShooterAnim.UpperLayerName, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(upperMachine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = ShooterAnim.UpperLayerName,
                stateMachine = upperMachine,
                defaultWeight = 0f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                avatarMask = UpperBodyMask(),
                iKPass = true,
            });
            AnimatorState upperNone = upperMachine.AddState(ShooterAnim.UpperNoneState);
            upperMachine.defaultState = upperNone;
            AddState(upperMachine, ShooterAnim.UpperAimState, Clip("RifleAimingIdle"), 1f, false);
            AddState(upperMachine, ShooterAnim.UpperFireState, Clip("FiringRifle"), 1f, false);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>길이를 seconds에 맞추는 재생 빠르기(0이면 1).</summary>
        private static float Fit(AnimationClip clip, float seconds) => clip != null && seconds > 0.01f ? clip.length / seconds : 1f;

        /// <summary>상체 Avatar Mask(몸통 · 머리 · 두 팔 · 손가락 · 손 IK, 하체 · 루트 빼기). 같은 에셋을 고쳐 쓴다.</summary>
        internal static AvatarMask UpperBodyMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, UpperMaskPath);
            }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                    || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers || part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
                mask.SetHumanoidBodyPartActive(part, upper);
            }
            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static float Rate(float speed, float nominal) => Mathf.Clamp(speed / Mathf.Max(0.01f, nominal), 0.6f, 1.8f);

        private static void AddState(AnimatorStateMachine machine, string name, AnimationClip clip, float speed, bool tempo)
        {
            AnimatorState state = machine.AddState(name);
            state.motion = clip;
            state.speed = speed;
            state.iKOnFeet = false;
            state.writeDefaultValues = true;
            if (!tempo) return;
            state.speedParameter = ShooterAnim.TempoParameter;
            state.speedParameterActive = true;
        }

        // ---------- 재질 ----------

        /// <summary>
        /// 수트 재질(URP Lit): BaseColor × tint · Normal · ORM(R 차폐 · G 거칠기 · B 금속)에서 만든 금속/매끄러움 · 차폐 맵 + 발광(BaseColor의 밝은 청색 줄 마스크 × glow × strength).
        /// 같은 텍스처를 경비병 · E-06이 색만 바꿔 쓴다.
        /// </summary>
        internal static Material SuitMaterial(string name, Color tint, Color glow, float strength, string texturePrefix = null, string materialPath = null)
        {
            string prefix = texturePrefix ?? $"{TextureFolder}/Wolf5";
            Texture2D baseColor = CitySetup.ConfigureTexture(prefix + "_BaseColor.png", srgb: true, 2048, normal: false, keepAlpha: false);
            Texture2D normal = CitySetup.ConfigureTexture(prefix + "_Normal.png", srgb: false, 2048, normal: true, keepAlpha: false);
            CitySetup.ConfigureTexture(prefix + "_ORM.png", srgb: false, 256, normal: false, keepAlpha: false);
            Texture2D metallic = CitySetup.DerivedTexture(prefix + "_ORM.png", prefix + "_MetallicSmoothness.png", 2048, keepAlpha: true,
                p => new Color32(p.b, p.b, p.b, (byte)(255 - p.g)));
            Texture2D occlusion = CitySetup.DerivedTexture(prefix + "_ORM.png", prefix + "_Occlusion.png", 1024, keepAlpha: false,
                p => new Color32(p.r, p.r, p.r, 255));
            // 발광 마스크: 밝은 청색(파랑이 빨강보다 훨씬 크고 밝음) 줄만. 어두운 남색 · 회색 판 · 얼굴은 0
            Texture2D mask = CitySetup.DerivedTexture(prefix + "_BaseColor.png", prefix + "_GlowMask.png", 1024, keepAlpha: false, p =>
            {
                float cyan = Mathf.Clamp01((p.b - p.r - 110f) / 70f) * Mathf.Clamp01((p.b - 170f) / 50f) * Mathf.Clamp01((p.g - 100f) / 60f);
                byte v = (byte)Mathf.RoundToInt(cyan * 255f);
                return new Color32(v, v, v, 255);
            });

            string path = materialPath ?? $"{MaterialFolder}/{name}.mat";
            Material material = CitySetup.PropMaterial(path, baseColor, normal, metallic, occlusion);
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_EmissionMap", mask);
            material.SetColor("_EmissionColor", glow * strength);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // None이면 URP가 _EMISSION을 끈다
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LitMaterial(string path, Color color, float metallic, float smoothness, Color emission)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f)
            {
                material.SetColor("_EmissionColor", emission);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Material UnlitMaterial(string path, Color color, bool transparent)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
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

        // ---------- 총 · 총알 ----------

        /// <summary>
        /// 미래형 소총(도형, 키 1.8 m 사람 기준 길이 약 1 m): 은색 몸통 · 개머리 · 총열 덮개 + 청색 발광 줄 · 총구 고리. 원점 = 오른손 손잡이, 앞 +z, 위 +y.
        /// 자식 <c>Muzzle</c>(총구) · <c>LeftGrip</c>(앞 손잡이 — 왼손 IK). 충돌체 없음 · 그림자 없음.
        /// </summary>
        internal static GameObject BuildRifle()
        {
            Material silver = LitMaterial($"{MaterialFolder}/SuitRifle_Silver.mat", new Color(0.78f, 0.8f, 0.84f), 0.75f, 0.7f, Color.black);
            Material dark = LitMaterial($"{MaterialFolder}/SuitRifle_Dark.mat", new Color(0.12f, 0.13f, 0.16f), 0.5f, 0.5f, Color.black);
            Material glow = LitMaterial($"{MaterialFolder}/SuitRifle_Glow.mat", new Color(0.1f, 0.35f, 0.5f), 0f, 0.8f, new Color(0.3f, 0.85f, 1f) * 4f);

            var root = new GameObject("Weapon_SuitRifle");
            Box(root, "Receiver", silver, new Vector3(0f, 0.045f, 0.12f), new Vector3(0.07f, 0.11f, 0.42f));
            Box(root, "TopRail", dark, new Vector3(0f, 0.11f, 0.1f), new Vector3(0.04f, 0.02f, 0.3f));
            Box(root, "Cell", glow, new Vector3(0f, 0.128f, 0.08f), new Vector3(0.03f, 0.02f, 0.16f));
            Box(root, "Stock", silver, new Vector3(0f, 0.03f, -0.2f), new Vector3(0.05f, 0.1f, 0.24f));
            Box(root, "StockPad", dark, new Vector3(0f, 0.02f, -0.325f), new Vector3(0.055f, 0.12f, 0.02f));
            Box(root, "Shroud", silver, new Vector3(0f, 0.05f, 0.46f), new Vector3(0.065f, 0.075f, 0.28f));
            Box(root, "GlowLeft", glow, new Vector3(-0.037f, 0.05f, 0.25f), new Vector3(0.006f, 0.016f, 0.6f));
            Box(root, "GlowRight", glow, new Vector3(0.037f, 0.05f, 0.25f), new Vector3(0.006f, 0.016f, 0.6f));
            Tube(root, "Barrel", dark, new Vector3(0f, 0.05f, 0.66f), 0.035f, 0.16f);
            Tube(root, "MuzzleRing", glow, new Vector3(0f, 0.05f, 0.73f), 0.05f, 0.02f);
            Box(root, "Grip", dark, new Vector3(0f, -0.055f, 0f), new Vector3(0.035f, 0.1f, 0.05f), new Vector3(12f, 0f, 0f));
            Box(root, "Magazine", dark, new Vector3(0f, -0.07f, 0.17f), new Vector3(0.04f, 0.12f, 0.06f), new Vector3(8f, 0f, 0f));
            Box(root, "MagGlow", glow, new Vector3(0f, -0.07f, 0.201f), new Vector3(0.02f, 0.08f, 0.004f), new Vector3(8f, 0f, 0f));
            Box(root, "Foregrip", dark, new Vector3(0f, -0.035f, 0.4f), new Vector3(0.03f, 0.08f, 0.035f));
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0f, 0.05f, 0.76f);
            var leftGrip = new GameObject("LeftGrip").transform;
            leftGrip.SetParent(root.transform, false);
            leftGrip.localPosition = new Vector3(0f, -0.05f, 0.4f);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, RiflePath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        internal static EnemyBullet BuildBullet()
        {
            var existing = AssetDatabase.LoadAssetAtPath<EnemyBullet>(BulletPath);
            Material glow = LitMaterial($"{MaterialFolder}/EnemyBullet.mat", new Color(0.6f, 0.9f, 1f), 0f, 0.8f, new Color(0.4f, 0.9f, 1f) * 6f);
            var root = new GameObject("EnemyBullet");
            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.name = "Shape";
            shape.transform.SetParent(root.transform, false);
            shape.transform.localScale = new Vector3(0.12f, 0.12f, 0.5f);
            var renderer = shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = glow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            root.AddComponent<EnemyBullet>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BulletPath);
            Object.DestroyImmediate(root);
            return existing != null ? existing : prefab.GetComponent<EnemyBullet>();
        }

        private static GameObject Box(GameObject root, string name, Material material, Vector3 position, Vector3 scale, Vector3 euler = default)
        {
            return Shape(root, PrimitiveType.Cube, name, material, position, scale, euler);
        }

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
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return shape;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
