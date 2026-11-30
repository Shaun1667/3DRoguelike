using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// 변이 호랑이 보스(오염 지대 던전 — 오염된 정수장) 프리팹 · 수치 에셋 · 컨트롤러(BossSetup이 부른다, Setup Floor). 여러 번 실행해도 결과가 같다.
    /// 수치 에셋은 없을 때만 만들고 값을 덮어쓰지 않는다(프리팹 · 웅덩이 연결만 고친다). 던전 연결은 `WorldTuning.dungeons[2].boss`(데이터).
    /// 모델: 호랑이 ②(`Art/Enemies/MutantNew/Tiger_Mutant.fbx`, Blender 리그 Generic, 앞 -Y) + 동작 `Tiger_Mutant@{클립}.fbx`(② 적과 같은 파일 · 가져오기 설정 — EnemyAnimationSetup),
    /// 재질은 ② 적과 같은 `Models/Materials/Tiger_Mutant.mat`. 크기 · 피벗은 대기 동작 첫 프레임 자세로 잰다(앞뒤 길이 = modelScale). 모델이 없으면 임시 도형.
    /// 동작: 호랑이 보스 전용 클립(2026-11-30 감독 Blender — Claw_R · Claw_L · Pounce · Roar · Stun_Wall) + ② 클립(이동 · 돌진 · 맞음 · 죽음), 표는 <see cref="States"/>.
    /// </summary>
    public static class TigerBossSetup
    {
        internal const string TuningPath = "Assets/Game/Data/Bosses/TigerBossTuning.asset";
        internal const string PrefabPath = "Assets/Game/Prefabs/Bosses/Boss_Tiger.prefab";
        internal const string ControllerPath = "Assets/Game/Art/Bosses/Tiger/Tiger_Boss.controller";
        private const string ArtFolder = "Assets/Game/Art/Bosses/Tiger";
        private const string ModelPath = EnemyAnimationSetup.MutantNewFolder + "/Tiger_Mutant.fbx";
        private const string ClipPrefix = EnemyAnimationSetup.MutantNewFolder + "/Tiger_Mutant@";
        private const string MaterialPath = "Assets/Game/Art/Enemies/Models/Materials/Tiger_Mutant.mat";
        private const string PuddlePrefabPath = "Assets/Game/Prefabs/Enemies/PoisonPuddle.prefab";

        /// <summary>발이 안 미끄러지는 빠르기(m/s, 원본 크기 — 감독이 Blender에서 잰 호랑이 ② 값). 모델 배율을 곱한다.</summary>
        private const float WalkFoot = 1.25f, RunFoot = 3.6f, ChargeFoot = 12f;
        private const float ShakeVelocity = 0.5f;

        /// <summary>
        /// 상태 표: 상태 이름 ← 클립, 재생 빠르기를 정하는 시간(초, 0이면 1 — 덮치기 · 포효는 구간마다 TigerBoss가 Tempo로 맞춤),
        /// 맞는 순간(초, 원래 빠르기 — 있으면 그 순간이 예고 끝, 없으면 클립 끝), 격노 배율(Tempo) 적용, 끝나면 Locomotion으로.
        /// </summary>
        private static (string state, string clip, float seconds, float hit, bool tempo, bool exit)[] States(TigerBossTuning t) => new[]
        {
            (TigerBoss.ChargeWindupState, "ChargeWindup", t.chargeWindup, 0f, true, false),
            (TigerBoss.StunState, "Stun_Wall", 0f, 0f, false, false),
            (TigerBoss.PounceState, "Pounce", 0f, 0f, true, false),
            (TigerBoss.ClawState, "Claw_R", t.clawWindup, t.clawHitClip, true, true),
            (TigerBoss.ClawLeftState, "Claw_L", t.clawWindup, t.clawHitClip, true, true),
            (TigerBoss.RoarState, "Roar", 0f, 0f, true, false),
            (TigerBoss.DeathState, "Death", 0f, 0f, false, false),
        };

        public static TigerBossTuning Run(Material warning)
        {
            if (!AssetDatabase.IsValidFolder(ArtFolder)) AssetDatabase.CreateFolder("Assets/Game/Art/Bosses", "Tiger");
            TigerBossTuning tuning = LoadOrCreateTuning();
            EnemyAnimationSetup.ImportMutantNewClips();
            tuning.puddlePrefab = AssetDatabase.LoadAssetAtPath<PoisonPuddle>(PuddlePrefabPath);
            tuning.prefab = BuildPrefab(tuning, warning);
            EditorUtility.SetDirty(tuning);
            AssetDatabase.SaveAssets();
            return tuning;
        }

        private static TigerBossTuning LoadOrCreateTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<TigerBossTuning>(TuningPath);
            if (tuning != null) return tuning;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<TigerBossTuning>(), TuningPath); // 값은 TigerBossTuning 생성자(BALANCE 15-3)
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<TigerBossTuning>(TuningPath);
        }

        private static Boss BuildPrefab(TigerBossTuning tuning, Material warning)
        {
            var root = new GameObject("Boss_Tiger");
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);

            if (!TryAttachModel(body.transform, tuning, out Animator animator, out Transform head, out Vector3 size))
            {
                size = BuildShape(body.transform, tuning.modelScale);
            }

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.radius = Mathf.Max(0.3f, Mathf.Min(size.x, size.y) * 0.5f);
            capsule.height = Mathf.Max(capsule.radius * 2f, size.z * 0.8f); // 꼬리는 빼고
            capsule.center = new Vector3(0f, capsule.radius, size.z * 0.05f);
            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;

            var health = root.AddComponent<Health>();
            var flash = root.AddComponent<HitFlash>();
            GameObject lane = TestRoomSetup.FlatMarker(root.transform, "LaneWarning", PrimitiveType.Cube, Vector3.zero, new Vector3(1f, 0.005f, 1f), warning);
            GameObject pounce = TestRoomSetup.FlatMarker(root.transform, "PounceWarning", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1f, 0.005f, 1f), warning);
            GameObject roar = TestRoomSetup.FlatMarker(root.transform, "RoarWarning", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1f, 0.004f, 1f), warning);
            var claw = new GameObject("ClawWarning");
            claw.transform.SetParent(root.transform, false);
            claw.AddComponent<MeshFilter>();
            var clawRenderer = claw.AddComponent<MeshRenderer>();
            clawRenderer.sharedMaterial = warning;
            clawRenderer.shadowCastingMode = ShadowCastingMode.Off;
            clawRenderer.receiveShadows = false;

            var impulse = root.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseChannel = Boss.ShakeChannel;
            impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulse.ImpulseDefinition.ImpulseDuration = 0.3f;
            impulse.DefaultVelocity = Vector3.down * ShakeVelocity;

            var boss = root.AddComponent<TigerBoss>();
            var fields = new SerializedObject(boss);
            fields.FindProperty("tuning").objectReferenceValue = tuning;
            fields.FindProperty("health").objectReferenceValue = health;
            fields.FindProperty("flash").objectReferenceValue = flash;
            fields.FindProperty("body").objectReferenceValue = body;
            fields.FindProperty("animator").objectReferenceValue = animator;
            fields.FindProperty("impulse").objectReferenceValue = impulse;
            fields.FindProperty("laneWarning").objectReferenceValue = lane;
            fields.FindProperty("pounceWarning").objectReferenceValue = pounce;
            fields.FindProperty("clawWarning").objectReferenceValue = claw;
            fields.FindProperty("roarWarning").objectReferenceValue = roar;
            fields.FindProperty("head").objectReferenceValue = head;
            fields.ApplyModifiedPropertiesWithoutUndo();

            bool rigged = animator != null;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[TigerBossSetup] {PrefabPath}: 크기 {size.x:0.00} × {size.y:0.00} × {size.z:0.00} m(폭 × 높이 × 길이) · 모델 {(rigged ? "호랑이 ② 리그" : "임시 도형")}");
            return prefab.GetComponent<Boss>();
        }

        /// <summary>Body 아래 Model(크기 · 위치 보정) → 모델 인스턴스(Animator). 대기 동작 첫 프레임 자세로 앞뒤 길이를 modelScale(m)에 맞추고 바닥 가운데를 발밑 피벗에.</summary>
        private static bool TryAttachModel(Transform body, TigerBossTuning tuning, out Animator animator, out Transform head, out Vector3 size)
        {
            animator = null;
            head = null;
            size = Vector3.zero;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            AnimationClip idle = Clip("Idle");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (model == null || idle == null || material == null || model.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
            {
                Debug.LogWarning($"[TigerBossSetup] 호랑이 ② 모델 · 대기 동작 · 재질 중 없는 것이 있어 임시 도형을 씁니다(Setup Test Room으로 ② 적을 먼저 만든다): {ModelPath}");
                return false;
            }

            var holder = new GameObject("Model").transform;
            holder.SetParent(body, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, holder);
            idle.SampleAnimation(instance, 0f);
            SkinnedMeshRenderer[] renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var points = new List<Vector3>();
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer r in renderers)
            {
                if (r.sharedMesh == null) continue;
                r.BakeMesh(baked, true);
                Matrix4x4 toBody = body.worldToLocalMatrix * r.transform.localToWorldMatrix;
                foreach (Vector3 v in baked.vertices) points.Add(toBody.MultiplyPoint3x4(v));
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                r.updateWhenOffscreen = false;
            }
            Object.DestroyImmediate(baked);
            if (points.Count == 0)
            {
                Object.DestroyImmediate(holder.gameObject);
                return false;
            }
            Vector3 min = points[0], max = points[0];
            foreach (Vector3 p in points)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Vector3 center = (min + max) * 0.5f;
            float scale = tuning.modelScale / Mathf.Max(0.001f, max.z - min.z);
            holder.localScale = Vector3.one * scale;
            holder.localPosition = new Vector3(-center.x * scale, -min.y * scale, -center.z * scale);
            size = (max - min) * scale;

            animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                if (asset is Avatar avatar && avatar.isValid) animator.avatar = avatar;
            }
            animator.runtimeAnimatorController = BuildController(tuning, scale);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head") head = t;
            }
            return true;
        }

        /// <summary>임시 도형 호랑이: 주황 몸통 · 머리 · 꼬리. 앞은 +z. 크기를 돌려준다.</summary>
        private static Vector3 BuildShape(Transform parent, float length)
        {
            Material orange = TestRoomSetup.LoadOrCreateLit($"{ArtFolder}/Tiger_Orange.mat", new Color(0.85f, 0.45f, 0.12f));
            float height = length * 0.42f;
            Shape(PrimitiveType.Capsule, "Torso", parent, new Vector3(0f, height * 0.6f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(height * 0.7f, length * 0.32f, height * 0.7f), orange);
            Shape(PrimitiveType.Sphere, "Head", parent, new Vector3(0f, height * 0.8f, length * 0.33f), Quaternion.identity, Vector3.one * height * 0.5f, orange);
            Shape(PrimitiveType.Cube, "Tail", parent, new Vector3(0f, height * 0.6f, -length * 0.4f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.2f, 0.2f, length * 0.3f), orange);
            return new Vector3(height * 0.7f, height, length);
        }

        private static void Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localRotation = rotation;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
        }

        internal static AnimationClip Clip(string name)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath($"{ClipPrefix}{name}.fbx"))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") && clip.name == name) return clip;
            }
            return null;
        }

        /// <summary>
        /// 컨트롤러를 같은 에셋에 다시 만든다. Base: Locomotion(대기 ↔ 걷기 ↔ 달리기, Speed m/s) + 상태 표 + Charge. Hit 레이어: 더하기.
        /// 걷기 · 달리기 · 돌진 재생 빠르기 = 이동 빠르기 ÷ (발 빠르기 × 모델 배율). 예고 상태 = 클립 길이 ÷ 예고 시간. 격노 배율은 Tempo 파라미터.
        /// </summary>
        private static RuntimeAnimatorController BuildController(TigerBossTuning tuning, float scale)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.layers = new AnimatorControllerLayer[0];
            controller.parameters = new AnimatorControllerParameter[0];
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (sub != null && sub != controller) Object.DestroyImmediate(sub, true);
            }
            controller.AddParameter(TigerBoss.SpeedParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = TigerBoss.TempoParameter, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddLayer("Base");
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            float walkRate = tuning.walkSpeed / (WalkFoot * scale);
            float runRate = tuning.runSpeed / (RunFoot * scale);
            AnimatorState locomotion = controller.CreateBlendTreeInController(TigerBoss.LocomotionState, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = TigerBoss.SpeedParameter;
            tree.useAutomaticThresholds = false;
            tree.children = new[]
            {
                new ChildMotion { motion = Clip("Idle"), threshold = 0f, timeScale = 1f },
                new ChildMotion { motion = Clip("Walk"), threshold = tuning.walkSpeed, timeScale = walkRate },
                new ChildMotion { motion = Clip("Run"), threshold = tuning.runSpeed, timeScale = runRate },
            };
            locomotion.iKOnFeet = false;
            machine.defaultState = locomotion;

            var report = new System.Text.StringBuilder($"모델 배율 ×{scale:0.00} · 걷기 ×{walkRate:0.00} · 달리기 ×{runRate:0.00}");
            float chargeRate = tuning.chargeSpeed / (ChargeFoot * scale);
            AddState(machine, locomotion, TigerBoss.ChargeState, Clip("Charge"), chargeRate, true, false, report);
            foreach ((string state, string clipName, float seconds, float hitClip, bool tempo, bool exit) in States(tuning))
            {
                AnimationClip clip = Clip(clipName);
                if (clip == null) Debug.LogWarning($"[TigerBossSetup] {state}: 클립 {clipName}이 없습니다");
                float speed = clip != null && seconds > 0.01f ? (hitClip > 0f ? hitClip : clip.length) / seconds : 1f;
                AddState(machine, locomotion, state, clip, speed, tempo, exit, report);
            }

            var hitMachine = new AnimatorStateMachine { name = TigerBoss.HitState, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(hitMachine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = TigerBoss.HitState,
                stateMachine = hitMachine,
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Additive,
            });
            AnimatorState none = hitMachine.AddState("None");
            hitMachine.defaultState = none;
            AnimatorState hit = hitMachine.AddState(TigerBoss.HitState);
            hit.motion = Clip("Hit");
            hit.iKOnFeet = false;
            AnimatorStateTransition done = hit.AddTransition(none);
            done.hasExitTime = true;
            done.exitTime = 1f;
            done.duration = 0.12f;
            done.hasFixedDuration = true;

            EditorUtility.SetDirty(controller);
            Debug.Log($"[TigerBossSetup] 컨트롤러 {ControllerPath}: {report}");
            return controller;
        }

        private static void AddState(AnimatorStateMachine machine, AnimatorState locomotion, string name, AnimationClip clip, float speed, bool tempo, bool exit, System.Text.StringBuilder report)
        {
            AnimatorState state = machine.AddState(name);
            state.motion = clip;
            state.speed = speed;
            state.iKOnFeet = false;
            if (tempo)
            {
                state.speedParameter = TigerBoss.TempoParameter;
                state.speedParameterActive = true;
            }
            if (exit)
            {
                AnimatorStateTransition back = state.AddTransition(locomotion);
                back.hasExitTime = true;
                back.exitTime = 1f;
                back.duration = 0.2f;
                back.hasFixedDuration = true;
            }
            report.Append($" · {name}({(clip != null ? clip.name : "없음")}) ×{speed:0.00}");
        }
    }
}
