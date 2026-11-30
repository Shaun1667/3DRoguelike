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
        /// <summary>방패 앞판까지 몸 가운데에서(m). 방패 자세로 앞을 겨눈 총구가 약 1.5 m 앞이라 그보다 앞에.</summary>
        internal const float ShieldFront = 1.75f;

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

            // 빔: 뿌리(총구) 아래 조각들 — 둥글게 가늘어지는 총구 끝 · 원통 · 둥근 먼 끝 · 밝은 심 · 총구 섬광(E06BeamParts가 길이에 맞춰 놓는다)
            Material beamCore = SuitShooterSetup.UnlitMaterial(SuitShooterSetup.Folder + "/Materials/E06_LaserCore.mat", new Color(0.92f, 1f, 1f, 1f), transparent: false);
            var beam = new GameObject("Beam");
            beam.transform.SetParent(root.transform, false);
            BeamPart(beam.transform, E06BeamParts.Inner, PrimitiveType.Cylinder, beamCore);
            BeamPart(beam.transform, E06BeamParts.Flash, PrimitiveType.Sphere, beamCore);
            BeamPart(beam.transform, E06BeamParts.Core, PrimitiveType.Cylinder, laser);
            Mesh cap = WriteCapMesh(SuitShooterSetup.Folder + "/Meshes/E06_BeamCap.asset");
            BeamPart(beam.transform, E06BeamParts.Taper, PrimitiveType.Sphere, laser).sharedMesh = cap;
            BeamPart(beam.transform, E06BeamParts.End, PrimitiveType.Sphere, laser).sharedMesh = cap;
            E06BeamParts.Layout(beam.transform, 10f, tuning.beamWidth);
            beam.SetActive(false);

            // 방패: 몸 앞 팔각형 반쪽 판 세 장(가운데 + 양옆 45°, 이음 없이 맞닿음), 충돌체는 가운데 판 — 총알 선이 여기서 멈추고 피해는 E06Boss가 막는다.
            // 앞판은 오른팔로 앞을 겨눈 총구(몸 앞 약 1.5 m)보다 앞(ShieldFront)에 — 총구가 판을 뚫고 나오지 않게. 보스 자신의 총알은 판을 지나간다(EnemyBullet은 Health 아래 충돌체를 무시).
            var shield = new GameObject("Shield");
            shield.transform.SetParent(root.transform, false);
            float shieldHeight = height * 1.0f, front = ShieldFront;
            float plateWidth = 2f * front * Mathf.Tan(22.5f * Mathf.Deg2Rad);
            for (int i = -1; i <= 1; i++)
            {
                GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (i != 0) Object.DestroyImmediate(plate.GetComponent<Collider>());
                plate.name = i == 0 ? "PlateFront" : (i < 0 ? "PlateLeft" : "PlateRight");
                plate.transform.SetParent(shield.transform, false);
                Quaternion turn = Quaternion.Euler(0f, i * 45f, 0f);
                plate.transform.localRotation = turn;
                plate.transform.localPosition = turn * new Vector3(0f, shieldHeight * 0.5f, front);
                plate.transform.localScale = new Vector3(plateWidth, shieldHeight, 0.06f);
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
    

        private static MeshFilter BeamPart(Transform beam, string name, PrimitiveType shape, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(beam, false);
            var r = part.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return part.GetComponent<MeshFilter>();
        }


        /// <summary>빔 반구 뚜껑 메시 에셋(있으면 내용만 다시 써 GUID를 지킨다 — 여러 번 실행해도 같은 결과).</summary>
        private static Mesh WriteCapMesh(string path)
        {
            string folder = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'), System.IO.Path.GetFileName(folder));
            Mesh built = E06BeamParts.BuildCapMesh();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                AssetDatabase.CreateAsset(built, path);
                return built;
            }
            mesh.Clear();
            mesh.SetVertices(built.vertices);
            mesh.SetNormals(built.normals);
            mesh.SetUVs(0, built.uv);
            mesh.SetTriangles(built.triangles, 0);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(built);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
}
}
