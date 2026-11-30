using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// 프로토타입 E-06 보스(Evolution 시설 던전 — 연구동, 3-14) 수치 에셋 · 컨트롤러 · 프리팹(BossSetup이 부른다, Setup Floor). 여러 번 실행해도 결과가 같다.
    /// 수치 에셋은 없을 때만 만들고 값을 덮어쓰지 않는다(프리팹 연결만 고친다). 던전 연결은 `WorldTuning.dungeons[3].boss`(데이터).
    /// 모델 · 동작 · 총은 경비병과 같은 것(<see cref="SuitShooterSetup"/>): 늑대 ⑤ 수트를 키 modelScale(2.3 m)로, 흰 수트 + 진한 청색 발광.
    /// 방패(앞 반투명 판 + 충돌체 — 총알 선이 여기서 멈춤) · 레이저포 빔(상자) · 조준선. 모델이 없으면 프리팹을 만들지 않는다(경고).
    /// </summary>
    public static class E06BossSetup
    {
        internal const string TuningPath = "Assets/Game/Data/Bosses/E06BossTuning.asset";
        internal const string PrefabPath = "Assets/Game/Prefabs/Bosses/Boss_E06.prefab";
        internal const string ControllerPath = SuitShooterSetup.Folder + "/Controllers/E06_Boss.controller";
        private const float ShakeVelocity = 0.4f;

        public static E06BossTuning Run(Material warning)
        {
            E06BossTuning tuning = LoadOrCreateTuning();
            if (!SuitShooterSetup.PrepareArt())
            {
                Debug.LogWarning("[E06BossSetup] ⑤ 수트 모델 · 동작이 없어 E-06 프리팹을 만들지 않았습니다.");
                return tuning;
            }
            Boss boss = BuildPrefab(tuning, warning);
            if (boss != null) tuning.prefab = boss;
            EditorUtility.SetDirty(tuning);
            AssetDatabase.SaveAssets();
            return tuning;
        }

        private static E06BossTuning LoadOrCreateTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<E06BossTuning>(TuningPath);
            if (tuning != null) return tuning;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<E06BossTuning>(), TuningPath); // 값은 E06BossTuning 생성자 · 필드(BALANCE 15-4)
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<E06BossTuning>(TuningPath);
        }

        private static Boss BuildPrefab(E06BossTuning tuning, Material warning)
        {
            float height = tuning.modelScale;
            Material skin = SuitShooterSetup.SuitMaterial("E06_Suit", Color.white, new Color(0.3f, 0.85f, 1f), 6f);
            var controller = SuitShooterSetup.BuildController(ControllerPath, height, tuning.strafeSpeed + 0.5f, tuning.walkSpeed, tuning.strafeSpeed,
                tuning.entranceTime, 0f, tuning.enrageTauntTime, tuning.entranceStandTime, tuning.entranceReloadTime);

            var root = new GameObject("Boss_E06");
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            if (!SuitShooterSetup.AttachModel(body.transform, height, skin, controller, out SuitShooterSetup.Rig rig))
            {
                Object.DestroyImmediate(root);
                Debug.LogWarning("[E06BossSetup] 모델을 붙이지 못했습니다.");
                return null;
            }

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = 0.5f;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;

            var health = root.AddComponent<Health>();
            var flash = root.AddComponent<HitFlash>();
            LineRenderer aim = SuitShooterSetup.BuildAimLine(root.transform, 0.05f);
            Material laser = SuitShooterSetup.UnlitMaterial(SuitShooterSetup.Folder + "/Materials/E06_Laser.mat", new Color(0.55f, 0.95f, 1f, 0.9f), transparent: true);
            Material shieldMaterial = SuitShooterSetup.UnlitMaterial(SuitShooterSetup.Folder + "/Materials/E06_Shield.mat", new Color(0.3f, 0.8f, 1f, 0.35f), transparent: true);

            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.name = "Beam";
            beam.transform.SetParent(root.transform, false);
            var beamRenderer = beam.GetComponent<MeshRenderer>();
            beamRenderer.sharedMaterial = laser;
            beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
            beamRenderer.receiveShadows = false;
            beam.SetActive(false);

            // 방패: 몸 앞 반원에 가까운 판 세 장(가운데 + 양옆 비스듬히), 충돌체는 가운데 판 — 총알 선이 여기서 멈추고 피해는 E06Boss가 막는다
            var shield = new GameObject("Shield");
            shield.transform.SetParent(root.transform, false);
            float shieldHeight = height * 1.0f, front = 0.95f;
            for (int i = -1; i <= 1; i++)
            {
                GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (i != 0) Object.DestroyImmediate(plate.GetComponent<Collider>());
                plate.name = i == 0 ? "PlateFront" : (i < 0 ? "PlateLeft" : "PlateRight");
                plate.transform.SetParent(shield.transform, false);
                Quaternion turn = Quaternion.Euler(0f, i * 45f, 0f);
                plate.transform.localRotation = turn;
                plate.transform.localPosition = turn * new Vector3(0f, shieldHeight * 0.5f, front);
                plate.transform.localScale = new Vector3(i == 0 ? 1.3f : 0.9f, shieldHeight, 0.06f);
                var r = plate.GetComponent<MeshRenderer>();
                r.sharedMaterial = shieldMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            shield.SetActive(false);

            var impulse = root.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseChannel = Boss.ShakeChannel;
            impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulse.ImpulseDefinition.ImpulseDuration = 0.3f;
            impulse.DefaultVelocity = Vector3.down * ShakeVelocity;

            var boss = root.AddComponent<E06Boss>();
            var fields = new SerializedObject(boss);
            fields.FindProperty("tuning").objectReferenceValue = tuning;
            fields.FindProperty("health").objectReferenceValue = health;
            fields.FindProperty("flash").objectReferenceValue = flash;
            fields.FindProperty("body").objectReferenceValue = body;
            fields.FindProperty("animator").objectReferenceValue = rig.animator;
            fields.FindProperty("impulse").objectReferenceValue = impulse;
            fields.FindProperty("bulletPrefab").objectReferenceValue = SuitShooterSetup.BuildBullet();
            fields.FindProperty("muzzle").objectReferenceValue = rig.muzzle;
            fields.FindProperty("aimLine").objectReferenceValue = aim;
            fields.FindProperty("beam").objectReferenceValue = beam;
            fields.FindProperty("shield").objectReferenceValue = shield;
            fields.FindProperty("grip").objectReferenceValue = rig.grip;
            fields.FindProperty("gridWarningMaterial").objectReferenceValue = warning;
            fields.FindProperty("laserMaterial").objectReferenceValue = laser;
            fields.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[E06BossSetup] {PrefabPath}: 키 {height:0.00} m · 컨트롤러 {ControllerPath}");
            return prefab.GetComponent<Boss>();
        }
    }
}
