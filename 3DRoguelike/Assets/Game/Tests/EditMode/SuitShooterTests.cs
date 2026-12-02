using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// 3-14 ⑤ 수트 사격병(Evolution 경비병) · 프로토타입 E-06 보스: 모델 · 동작 가져오기(Humanoid · 아바타 복사 · 루프) · 사격 적 수치 · 프리팹(총 · 총구 · 왼손 IK · 조준선) ·
    /// 컨트롤러 · E-06 수치(BALANCE 15-4) · 격노 전용 패턴(레이저 격자) · 예고를 피할 수 있는지 · 시설 구성 표 · 던전 연결.
    /// </summary>
    public class SuitShooterTests
    {
        const string ModelPath = "Assets/Game/Art/Facility/E06/Wolf5_E06.fbx";
        const string GuardTuningPath = "Assets/Game/Data/Enemies/GuardTuning.asset";
        const string GuardPrefabPath = "Assets/Game/Prefabs/Enemies/Guard_Suit.prefab";
        const string E06TuningPath = "Assets/Game/Data/Bosses/E06BossTuning.asset";
        const string TigerTuningPath = "Assets/Game/Data/Bosses/TigerBossTuning.asset";

        static ShooterTuning Guard => AssetDatabase.LoadAssetAtPath<ShooterTuning>(GuardTuningPath);
        static E06BossTuning E06 => AssetDatabase.LoadAssetAtPath<E06BossTuning>(E06TuningPath);

        static readonly string[] Loops = { "RifleIdle", "RifleAimingIdle", "FiringRifle", "RifleWalk", "RifleRun", "BackwardsRifleWalk", "StrafeLeft", "StrafeRight", "SwordAndShieldBlockIdle" };
        static readonly string[] Once = { "Reloading", "HitReaction", "DeathFromTheFront", "StandingTauntBattlecry", "StandingUp" };

        [Test]
        public void Model_IsHumanoid_AndClipsCopyItsAvatar()
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            Assert.That(model.animationType, Is.EqualTo(ModelImporterAnimationType.Human));
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
            Assert.That(avatar.isHuman && avatar.isValid, Is.True, "mixamorig 뼈 → Humanoid 아바타");
            foreach (string name in Loops.Concat(Once))
            {
                string path = $"Assets/Game/Art/Facility/E06/Animations/E06@{name}.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer, Is.Not.Null, path);
                Assert.That(importer.animationType, Is.EqualTo(ModelImporterAnimationType.Human), name);
                Assert.That(importer.avatarSetup, Is.EqualTo(ModelImporterAvatarSetup.CopyFromOther), name);
                Assert.That(importer.sourceAvatar, Is.SameAs(avatar), $"{name}: 모델 아바타 복사");
                ModelImporterClipAnimation clip = importer.clipAnimations.Single(c => c.name == name);
                Assert.That(clip.loopTime, Is.EqualTo(Loops.Contains(name)), $"{name} 루프");
                Assert.That(clip.lockRootRotation && clip.lockRootHeightY, Is.True, $"{name}: 회전 · 높이 Bake Into Pose");
            }
            // 일어서기는 루트가 옆으로 움직여 이동도 포즈에, 재장전은 전체 + 끝부분 두 클립
            var standUp = (ModelImporter)AssetImporter.GetAtPath("Assets/Game/Art/Facility/E06/Animations/E06@StandingUp.fbx");
            Assert.That(standUp.clipAnimations.Single().lockRootPositionXZ, Is.True, "StandingUp XZ Bake Into Pose");
            var reload = (ModelImporter)AssetImporter.GetAtPath("Assets/Game/Art/Facility/E06/Animations/E06@Reloading.fbx");
            Assert.That(reload.clipAnimations.Select(c => c.name), Is.EquivalentTo(new[] { "Reloading", "ReloadingEnd" }));
        }

        [Test]
        public void GuardTuning_MatchesBalance()
        {
            ShooterTuning t = Guard;
            Assert.That(t, Is.Not.Null, "Setup Test Room 실행");
            Assert.That(t.displayName, Is.EqualTo("Evolution 경비병"));
            Assert.That((t.maxHealth, t.moveSpeed, t.experience), Is.EqualTo((40, 3.2f, 6)));
            Assert.That((t.keepMin, t.keepMax, t.retreatSpeed, t.strafeSpeed, t.strafeTime), Is.EqualTo((8f, 14f, 1.8f, 1.8f, 1.4f)));
            Assert.That((t.aimTime, t.burstShots, t.shotInterval, t.burstCooldown, t.magazine, t.reloadTime), Is.EqualTo((0.5f, 3, 0.15f, 1.4f, 9, 2.2f)));
            Assert.That((t.bulletDamage, t.bulletSpeed, t.bulletRange, t.bulletHitRadius, t.burstSpread), Is.EqualTo((5, 18f, 30f, 0.45f, 2.5f)));
            Assert.That(t.magazine % t.burstShots, Is.EqualTo(0), "탄창 = 연사 3번");
        }

        [Test]
        public void GuardPrefab_ShooterWithRifleMuzzleGripAndAimLine()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var shooter = prefab.GetComponent<Shooter>();
            Assert.That(shooter, Is.Not.Null);
            Assert.That(shooter.Grade, Is.EqualTo(EnemyGrade.Suit));
            Assert.That(shooter.Tuning, Is.SameAs(Guard));
            Assert.That(shooter.Muzzle, Is.Not.Null);
            Assert.That(shooter.Muzzle.parent.name, Is.EqualTo("Rifle"));
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            Assert.That(animator.avatar.isHuman, Is.True);
            Assert.That(shooter.Muzzle.parent.parent, Is.SameAs(FindBone(animator, "mixamorig:RightHand")), "총은 오른손 뼈에");
            Assert.That(shooter.Grip, Is.Not.Null);
            Assert.That(shooter.Grip.LeftGrip, Is.Not.Null, "왼손 IK 목표 = 총 앞 손잡이");
            Assert.That(shooter.AimLine, Is.Not.Null);
            Assert.That(shooter.AimLine.enabled, Is.False);
            Assert.That(prefab.GetComponent<UnityEngine.AI.NavMeshAgent>(), Is.Not.Null);
            Assert.That(EnemyBulletPrefab(), Is.Not.Null);
            // 수트 발광(진하게 · URP가 끄지 않게)
            Material skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial;
            Assert.That(skin.IsKeywordEnabled("_EMISSION"), Is.True);
            Assert.That(skin.globalIlluminationFlags, Is.EqualTo(MaterialGlobalIlluminationFlags.RealtimeEmissive));
            Assert.That(skin.GetTexture("_OcclusionMap"), Is.Not.Null, "ORM 차폐 파생 맵");
            Assert.That(skin.GetTexture("_MetallicGlossMap"), Is.Not.Null, "ORM 금속/매끄러움 파생 맵");
        }

        static GameObject EnemyBulletPrefab() => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/EnemyBullet.prefab");

        static Transform FindBone(Animator animator, string name) => animator.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        [Test]
        public void GuardController_StatesBlendHitLayerAndIK()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefabPath);
            var controller = (AnimatorController)prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            Assert.That(controller.layers[0].iKPass, Is.True, "왼손 IK");
            ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
            foreach (string name in new[] { ShooterAnim.LocomotionState, ShooterAnim.AimState, ShooterAnim.FireState, ShooterAnim.ReloadState, ShooterAnim.ReadyState, ShooterAnim.DeathState })
                Assert.That(states.Any(s => s.state.name == name && s.state.motion != null), Is.True, name);
            var tree = (BlendTree)states.First(s => s.state.name == ShooterAnim.LocomotionState).state.motion;
            Assert.That(tree.blendType, Is.EqualTo(BlendTreeType.FreeformCartesian2D));
            Assert.That(tree.children.Select(c => c.motion.name), Is.EquivalentTo(new[] { "RifleAimingIdle", "RifleWalk", "RifleRun", "BackwardsRifleWalk", "StrafeLeft", "StrafeRight" }));
            ChildMotion back = tree.children.First(c => c.motion.name == "BackwardsRifleWalk");
            Assert.That(back.position, Is.EqualTo(new Vector2(0f, -Guard.retreatSpeed)), "뒷걸음 = 뒤 빠르기");
            Assert.That(tree.children.First(c => c.motion.name == "StrafeLeft").position.x, Is.EqualTo(-Guard.strafeSpeed));
            AnimatorState reload = states.First(s => s.state.name == ShooterAnim.ReloadState).state;
            Assert.That(((AnimationClip)reload.motion).length / reload.speed, Is.EqualTo(Guard.reloadTime).Within(1e-3f), "재장전 동작 = 재장전 시간");
            Assert.That(controller.layers[EnemyAnim.HitLayer].blendingMode, Is.EqualTo(AnimatorLayerBlendingMode.Additive));
            Assert.That(controller.layers[EnemyAnim.HitLayer].stateMachine.states.Any(s => s.state.name == EnemyAnim.HitState && s.state.motion.name == "HitReaction"), Is.True);
            Assert.That(controller.parameters.Select(p => p.name), Is.SupersetOf(new[] { EnemyAnim.SpeedParameter, ShooterAnim.MoveXParameter, ShooterAnim.MoveZParameter, ShooterAnim.TempoParameter }));
        }

        [Test]
        public void GuardAttacks_CanBeDodged()
        {
            ShooterTuning t = Guard;
            var player = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/Game/Data/PlayerTuning.asset");
            // 가장 가까운 거리(keepMin)에서도 조준선을 보고 총알이 오기 전에 몸 폭만큼 비킬 수 있다
            float flight = t.keepMin / t.bulletSpeed;
            Assert.That(player.moveSpeed * (t.aimTime + flight), Is.GreaterThan(t.bulletHitRadius * 2f), "걸어서 비킴");
            Assert.That(player.rollDuration * player.rollInvulnerableRatio, Is.GreaterThan(t.shotInterval * (t.burstShots - 1)), "구르기 무적 동안 연사가 다 지나감");
            Assert.That(t.reloadTime, Is.GreaterThanOrEqualTo(2f), "재장전 = 때릴 틈");
        }

        // ---------- ⑤ 수트 새 4종(2026-12-01): 곰 · 호랑이 · 멧돼지 · 여우 ----------

        /// <summary>종 · 모델 파일 앞이름 · 모델 키(m, 늑대 ⑤ 1.85 기준) · 몸 반지름.</summary>
        static readonly (EnemySpecies species, string file, float modelHeight, float radius)[] NewSuits =
        {
            (EnemySpecies.Bear, "Bear5", 2.035f, 0.42f), (EnemySpecies.Tiger, "Tiger5", 1.85f, 0.37f),
            (EnemySpecies.Boar, "Boar5", 1.85f, 0.4f), (EnemySpecies.Fox, "Fox5", 1.758f, 0.33f),
        };

        static string SuitModelPath(string file) => $"Assets/Game/Art/Facility/Suits/{file}_Suit.fbx";
        static GameObject SuitGuardPrefab(string file) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Prefabs/Enemies/{file}_Guard.prefab");

        [Test]
        public void NewSuitModels_HumanoidLikeWolf()
        {
            var wolf = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            string[] wolfBones = wolf.humanDescription.human.Select(h => h.humanName).OrderBy(n => n).ToArray();
            foreach (var s in NewSuits)
            {
                string path = SuitModelPath(s.file);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer, Is.Not.Null, path);
                Assert.That((importer.animationType, importer.avatarSetup, importer.materialImportMode, importer.importAnimation, importer.optimizeGameObjects),
                    Is.EqualTo((ModelImporterAnimationType.Human, ModelImporterAvatarSetup.CreateFromThisModel, ModelImporterMaterialImportMode.None, false, false)), s.file);
                Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().Single();
                Assert.That(avatar.isHuman && avatar.isValid, Is.True, $"{s.file} Humanoid 아바타");
                Assert.That(importer.humanDescription.human.Select(h => h.humanName).OrderBy(n => n), Is.EqualTo(wolfBones), $"{s.file}: 늑대 ⑤와 같은 매핑(2 Chain Fingers)");
            }
            // 여우는 Blender에서 다시 내보낸 파일 — Hips 위에 Armature 노드가 하나 더 있어도 Hips가 매핑됨
            var fox = AssetDatabase.LoadAssetAtPath<GameObject>(SuitModelPath("Fox5"));
            Assert.That(fox.transform.Find("Armature/mixamorig:Hips"), Is.Not.Null);
            Assert.That(((ModelImporter)AssetImporter.GetAtPath(SuitModelPath("Fox5"))).humanDescription.human.Single(h => h.humanName == "Hips").boneName, Is.EqualTo("mixamorig:Hips"));
        }

        [Test]
        public void NewSuitGuards_SameShooterRifleAndControllerAsWolfGuard()
        {
            var wolfPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefabPath);
            var wolfController = (AnimatorController)wolfPrefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            float wolfHeight = wolfPrefab.GetComponent<CapsuleCollider>().height;
            BlendTree Tree(AnimatorController c) => (BlendTree)c.layers[0].stateMachine.states.First(st => st.state.name == ShooterAnim.LocomotionState).state.motion;
            foreach (var s in NewSuits)
            {
                GameObject prefab = SuitGuardPrefab(s.file);
                Assert.That(prefab, Is.Not.Null, $"{s.file}_Guard");
                var shooter = prefab.GetComponent<Shooter>();
                Assert.That(shooter.Grade, Is.EqualTo(EnemyGrade.Suit));
                Assert.That(shooter.Tuning, Is.SameAs(Guard), "수치 = 늑대 경비병 그대로");
                Animator animator = prefab.GetComponentInChildren<Animator>(true);
                Assert.That(animator.avatar.isHuman && animator.avatar.isValid, Is.True);
                Assert.That(AssetDatabase.GetAssetPath(animator.avatar), Is.EqualTo(SuitModelPath(s.file)), "제 모델 아바타");
                Assert.That(shooter.Muzzle.parent.name, Is.EqualTo("Rifle"));
                Assert.That(shooter.Muzzle.parent.parent, Is.SameAs(FindBone(animator, "mixamorig:RightHand")), "총은 오른손 뼈에");
                Assert.That(shooter.Grip, Is.Not.Null);
                Assert.That(shooter.Grip.LeftGrip, Is.Not.Null);
                Assert.That(shooter.AimLine.enabled, Is.False);

                float height = wolfHeight * s.modelHeight / 1.85f;
                var capsule = prefab.GetComponent<CapsuleCollider>();
                var agent = prefab.GetComponent<UnityEngine.AI.NavMeshAgent>();
                Assert.That((capsule.height, capsule.radius), Is.EqualTo((height, s.radius)).Using<(float, float)>((a, b) => Mathf.Abs(a.Item1 - b.Item1) < 1e-3f && Mathf.Abs(a.Item2 - b.Item2) < 1e-4f ? 0 : 1));
                Assert.That((agent.height, agent.radius), Is.EqualTo((capsule.height, capsule.radius)), "NavMeshAgent = 콜라이더");
                Assert.That(RenderedHeight(prefab), Is.EqualTo(height).Within(0.25f), $"{s.file} 키(자세에 따라 조금 낮음)");
                Assert.That(shooter.Muzzle.parent.lossyScale.x, Is.EqualTo(height / 1.8f).Within(1e-3f), "총 크기 = 키 비례");

                // 컨트롤러: 같은 클립(E06@ 리타게팅) · 같은 블렌드 자리 · 상체 레이어, 재생 빠르기만 키에 맞춤
                var controller = (AnimatorController)animator.runtimeAnimatorController;
                Assert.That(controller.name, Is.EqualTo($"{s.file}_Guard"));
                Assert.That(Tree(controller).children.Select(c => c.motion), Is.EqualTo(Tree(wolfController).children.Select(c => c.motion)), "같은 E06@ 클립");
                Assert.That(Tree(controller).children.Where(c => c.motion.name != "RifleWalk").Select(c => c.position),
                    Is.EqualTo(Tree(wolfController).children.Where(c => c.motion.name != "RifleWalk").Select(c => c.position)), "달리기 · 뒷걸음 · 옆걸음 자리 = 같은 수치");
                Assert.That(Tree(controller).children.Single(c => c.motion.name == "RifleWalk").position.y, Is.EqualTo(1.35f * height / 1.8f).Within(1e-3f), "걷기 자리 = 키 비례(발 미끄러짐)");
                Assert.That(controller.layers.Select(l => (l.name, l.blendingMode, l.avatarMask, l.iKPass)), Is.EqualTo(wolfController.layers.Select(l => (l.name, l.blendingMode, l.avatarMask, l.iKPass))));
                Assert.That(controller.layers[0].stateMachine.states.Select(st => (st.state.name, st.state.motion)),
                    Is.EquivalentTo(wolfController.layers[0].stateMachine.states.Where(st => st.state.name != ShooterAnim.LocomotionState).Select(st => (st.state.name, st.state.motion))
                        .Concat(controller.layers[0].stateMachine.states.Where(st => st.state.name == ShooterAnim.LocomotionState).Select(st => (st.state.name, st.state.motion)))));

                // 재질: 늑대 경비병과 같은 방식(제 BaseColor · Normal · ORM 파생 맵 + 수트 줄 발광)
                Material skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial;
                Assert.That(skin.name, Is.EqualTo($"{s.file}_Guard"));
                Assert.That(skin.GetTexture("_BaseMap").name, Is.EqualTo($"{s.file}_BaseColor"));
                Assert.That(skin.GetTexture("_MetallicGlossMap").name, Is.EqualTo($"{s.file}_MetallicSmoothness"));
                Assert.That(skin.GetTexture("_OcclusionMap").name, Is.EqualTo($"{s.file}_Occlusion"));
                Assert.That(skin.GetTexture("_EmissionMap").name, Is.EqualTo($"{s.file}_GlowMask"));
                Assert.That(skin.IsKeywordEnabled("_EMISSION") && skin.globalIlluminationFlags == MaterialGlobalIlluminationFlags.RealtimeEmissive, Is.True);
            }
            Assert.That(SuitGuardPrefab("Bear5").GetComponent<CapsuleCollider>().height, Is.GreaterThan(wolfHeight), "곰이 가장 큼");
            Assert.That(SuitGuardPrefab("Fox5").GetComponent<CapsuleCollider>().height, Is.LessThan(wolfHeight), "여우는 작음");
        }

        [Test]
        public void Facility_FiveSuitSpecies_EqualWeights_OwnGuards_AllAppear()
        {
            var roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>("Assets/Game/Data/EnemyRoster.asset");
            EnemyRoster.Stage facility = roster.stages[3];
            EnemySpecies[] five = { EnemySpecies.Wolf, EnemySpecies.Bear, EnemySpecies.Tiger, EnemySpecies.Boar, EnemySpecies.Fox };
            Assert.That(facility.weights.Select(w => w.species), Is.EquivalentTo(five), "시설 = ⑤ 모델이 있는 5종");
            Assert.That(facility.weights.Select(w => w.weight).Distinct().Count(), Is.EqualTo(1), "같은 무게");
            Assert.That((facility.evolvedChance, facility.roadMixChance), Is.EqualTo((0.25f, 0.25f)), "③ 25% 섞기 그대로");
            var guards = new HashSet<GameObject>();
            foreach (EnemySpecies species in five)
            {
                GameObject prefab = roster.PrefabFor(new EnemyKind(species, EnemyGrade.Suit));
                Assert.That(prefab.GetComponent<Shooter>().Tuning, Is.SameAs(Guard), $"{species}: 종별 수치 없음");
                guards.Add(prefab);
            }
            Assert.That(guards.Count, Is.EqualTo(5), "종마다 제 경비병");
            var wolfGuard = AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefabPath);
            foreach (EnemyRoster.SpeciesEntry entry in roster.species)
                if (!five.Contains(entry.species)) Assert.That(entry.suitPrefab, Is.SameAs(wolfGuard), $"{entry.species} ⑤ = 늑대 경비병(디버그 소환)");

            // 여러 시드의 시설 던전 · 길 위 무리에 5종 ⑤가 모두 나오고, ③은 이 5종만 섞임
            EnemyMix mix = roster.ToMix();
            var seen = new HashSet<EnemyKind>();
            for (uint seed = 1; seed <= 60; seed++)
            {
                IRandom random = new RunRandom(new RunSeed(seed)).Create(RandomPurpose.Enemy, 3);
                foreach (EnemyPick pick in EnemyMixPlanner.Pick(mix, 3, EnemyPlace.Room, 8, random)) seen.Add(pick.Kind);
                foreach (EnemyPick pick in EnemyMixPlanner.Pick(mix, 3, EnemyPlace.Road, 4, random)) seen.Add(pick.Kind);
            }
            foreach (EnemySpecies species in five) Assert.That(seen, Does.Contain(new EnemyKind(species, EnemyGrade.Suit)), $"{species} ⑤");
            Assert.That(seen.Select(k => k.Species).Distinct(), Is.EquivalentTo(five));
            Assert.That(seen.Where(k => k.Grade != EnemyGrade.Suit).Select(k => k.Grade).Distinct(), Is.EqualTo(new[] { EnemyGrade.Evolved }));
        }

        // ---------- E-06 ----------

        [Test]
        public void E06Tuning_MatchesBalance()
        {
            E06BossTuning t = E06;
            Assert.That(t, Is.Not.Null, "Setup Floor 실행");
            Assert.That((t.displayName, t.enragedLabel), Is.EqualTo(("프로토타입 E-06", "과부하")));
            Assert.That(t.maxHealth, Is.EqualTo(800));
            Assert.That(t.maxHealth, Is.GreaterThan(AssetDatabase.LoadAssetAtPath<BossTuning>(TigerTuningPath).maxHealth), "호랑이 650보다 높게");
            Assert.That((t.experience, t.enrageHealthRatio, t.modelScale, t.bodyRadius, t.contactDamage), Is.EqualTo((70, 0.5f, 2.3f, 0.8f, 8)));
            Assert.That((t.beamAimTime, t.beamReaimTime, t.beams, t.enragedBeams, t.beamWidth, t.beamTime, t.beamDamage), Is.EqualTo((1.0f, 0.7f, 1, 2, 1.4f, 0.5f, 30)));
            Assert.That((t.bursts, t.enragedBursts, t.burstAimTime, t.burstShots, t.shotInterval, t.bulletDamage, t.bulletSpeed, t.strafeSpeed),
                Is.EqualTo((3, 4, 0.45f, 3, 0.12f, 8, 20f, 3.0f)));
            Assert.That((t.shieldTime, t.enragedShieldTime, t.shieldArc, t.shieldTurnSpeed, t.shieldShotInterval), Is.EqualTo((4f, 5f, 140f, 55f, 1.0f)));
            Assert.That((t.gridSpacing, t.gridLineWidth, t.gridWarnTime, t.gridActiveTime, t.gridWaves, t.gridDamage), Is.EqualTo((3.2f, 1.0f, 1.2f, 0.4f, 2, 20)));
            Assert.That((t.entranceTime, t.entranceStandTime, t.entranceReloadTime, t.enrageTauntTime, t.enragedTempo), Is.EqualTo((2.5f, 1.7f, 0.8f, 2.0f, 1.2f)));
            Assert.That(t.entranceStandTime + t.entranceReloadTime, Is.EqualTo(t.entranceTime).Within(1e-4f), "등장 = 일어섬 + 장전 끝");
            Assert.That((t.beamChargeLean, t.beamRecoilAngle, t.beamRecoilPush, t.beamRecoilTime), Is.EqualTo((10f, 16f, 0.5f, 0.35f)));
            Assert.That(t.Patterns, Is.EqualTo(new[] { BossPattern.LaserCannon, BossPattern.RifleStrafe, BossPattern.EnergyShield, BossPattern.LaserGrid }));
            Assert.That(t.EnragedOnlyPatterns, Is.EqualTo(new[] { BossPattern.LaserGrid }));
            Assert.That(t.intro, Is.Null, "긴 연출 없음 — 이름 + 장전 + 흔들림");
        }

        [Test]
        public void E06Patterns_GridOnlyAfterEnrage_NeverTwice_AllAppear()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                var planner = new BossPatternPlanner(E06.ToPatternSettings(), E06.Patterns, E06.EnragedOnlyPatterns, new RunRandom(new RunSeed(seed)).Create(RandomPurpose.Boss, 3));
                var order = new List<BossPattern>();
                for (int i = 0; i < 30; i++)
                {
                    if (i == 9) planner.UpdateHealth(390, 800);
                    BossPattern p = planner.Next().Pattern;
                    if (i < 9) Assert.That(p, Is.Not.EqualTo(BossPattern.LaserGrid), $"시드 {seed}: 격노 전에는 격자 없음");
                    order.Add(p);
                }
                for (int i = 1; i < order.Count; i++) Assert.That(order[i], Is.Not.EqualTo(order[i - 1]), $"시드 {seed} 차례 {i}");
                foreach (BossPattern pattern in BossPatternSets.E06) Assert.That(order, Does.Contain(pattern), $"시드 {seed}");
            }
            Assert.That(BossPatternSets.E06.Intersect(BossPatternSets.Tiger.Concat(BossPatternSets.Bear).Concat(BossPatternSets.Magpie)), Is.Empty);
        }

        /// <summary>격노 전용이 없으면 예전 규칙(직전을 뛴 번호)과 같은 결과 — 까치 · 곰 · 호랑이 시드 결과가 바뀌지 않는다.</summary>
        [Test]
        public void Planner_WithoutEnragedOnly_SameAsBefore()
        {
            foreach (BossPattern[] set in new[] { BossPatternSets.Magpie, BossPatternSets.Bear, BossPatternSets.Tiger })
            {
                for (uint seed = 1; seed <= 50; seed++)
                {
                    var settings = new BossPatternSettings(1f, 2f, 0.5f, 1f, 0.5f);
                    var planner = new BossPatternPlanner(settings, set, new RunRandom(new RunSeed(seed)).Create(RandomPurpose.Boss, 1));
                    IRandom random = new RunRandom(new RunSeed(seed)).Create(RandomPurpose.Boss, 1);
                    int last = -1;
                    for (int i = 0; i < 20; i++)
                    {
                        random.NextFloat();
                        int pick;
                        if (last < 0) pick = random.Next(set.Length);
                        else
                        {
                            pick = random.Next(set.Length - 1);
                            if (pick >= last) pick++;
                        }
                        last = pick;
                        Assert.That(planner.Next().Pattern, Is.EqualTo(set[pick]), $"시드 {seed} 차례 {i}");
                    }
                }
            }
            Assert.Throws<System.ArgumentException>(() => new BossPatternPlanner(new BossPatternSettings(1f, 2f, 0.5f, 1f, 0.5f),
                BossPatternSets.Tiger, new[] { BossPattern.LaserGrid }, new Pcg32(1, 1)), "목록 밖의 격노 전용");
        }

        [Test]
        public void E06FixedSeed_GivesFixedOrder()
        {
            // 이 값이 바뀌면 같은 시드의 E-06 패턴 순서가 바뀐 것이다(시드 9TNJ-W2Z5 · 시설 던전 = 순서 3, 다섯째 차례 앞에서 격노)
            RunSeed.TryParse("9TNJ-W2Z5", out RunSeed seed);
            var planner = new BossPatternPlanner(E06.ToPatternSettings(), E06.Patterns, E06.EnragedOnlyPatterns, new RunRandom(seed).Create(RandomPurpose.Boss, 3));
            var order = new List<BossPattern>();
            for (int i = 0; i < 8; i++)
            {
                if (i == 4) planner.UpdateHealth(390, 800);
                order.Add(planner.Next().Pattern);
            }
            Assert.That(order, Is.EqualTo(new[]
            {
                BossPattern.RifleStrafe, BossPattern.LaserCannon, BossPattern.RifleStrafe, BossPattern.EnergyShield,
                BossPattern.RifleStrafe, BossPattern.LaserGrid, BossPattern.RifleStrafe, BossPattern.EnergyShield,
            }));
        }

        [Test]
        public void E06Prefab_SuitRifleShieldBeamAndSize()
        {
            E06BossTuning t = E06;
            Assert.That(t.prefab, Is.InstanceOf<E06Boss>());
            var boss = (E06Boss)t.prefab;
            Assert.That(boss.Tuning, Is.SameAs(t));
            Assert.That(boss.Head, Is.Not.SameAs(boss.transform), "머리 뼈(Humanoid)");
            Assert.That(boss.Muzzle, Is.Not.Null);
            Assert.That(boss.Grip.LeftGrip, Is.Not.Null);
            Assert.That(boss.Shield.activeSelf, Is.False);
            Assert.That(boss.Shield.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(1), "방패 앞판 충돌체 — 총알 선이 멈춤");
            Assert.That(boss.Beam.activeSelf, Is.False);
            Assert.That(boss.AimLine.enabled, Is.False);
            Assert.That(boss.GetComponents<Component>().Any(c => c != null && c.GetType().Name == "CinemachineImpulseSource"), Is.True, "화면 흔들기");
            float height = RenderedHeight(boss.gameObject);
            Assert.That(height, Is.EqualTo(t.modelScale).Within(0.25f), "키 약 2.3 m(자세에 따라 조금 낮음)");
            Assert.That(height, Is.GreaterThan(AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefabPath).GetComponent<CapsuleCollider>().height), "경비병보다 큼");
            Material skin = boss.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial;
            Assert.That(skin.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(3f), "수트 발광 진하게");
            var controller = (AnimatorController)boss.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
            AnimatorState State(string name) => states.First(s => s.state.name == name).state;
            float Seconds(AnimatorState s) => ((AnimationClip)s.motion).length / s.speed;
            Assert.That(State(ShooterAnim.StandUpState).motion.name, Is.EqualTo("StandingUp"));
            Assert.That(Seconds(State(ShooterAnim.StandUpState)), Is.EqualTo(t.entranceStandTime).Within(1e-3f), "일어섬 = 등장 앞부분 시간");
            Assert.That(State(ShooterAnim.ReloadEndState).motion.name, Is.EqualTo("ReloadingEnd"));
            Assert.That(Seconds(State(ShooterAnim.ReloadEndState)), Is.EqualTo(t.entranceReloadTime).Within(1e-3f), "장전 끝 = 등장 뒷부분 시간");
            Assert.That(State(ShooterAnim.TauntState).motion.name, Is.EqualTo("StandingTauntBattlecry"));
            Assert.That(Seconds(State(ShooterAnim.TauntState)), Is.EqualTo(t.enrageTauntTime).Within(1e-3f), "격노 포효 = 격노 전환 시간");
            Assert.That(State(ShooterAnim.ShieldState).motion.name, Is.EqualTo("SwordAndShieldBlockIdle"));
            AnimatorControllerLayer upper = controller.layers[ShooterAnim.UpperLayer];
            Assert.That((upper.name, upper.blendingMode, upper.defaultWeight, upper.iKPass), Is.EqualTo((ShooterAnim.UpperLayerName, AnimatorLayerBlendingMode.Override, 0f, true)));
            Assert.That(upper.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm) && upper.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body), Is.True, "상체");
            Assert.That(upper.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg) || upper.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root), Is.False, "하체 · 루트는 옆걸음 그대로");
            Assert.That(upper.stateMachine.states.Select(s => s.state.name), Is.SupersetOf(new[] { ShooterAnim.UpperAimState, ShooterAnim.UpperFireState }));
            Assert.That(upper.stateMachine.states.First(s => s.state.name == ShooterAnim.UpperFireState).state.motion.name, Is.EqualTo("FiringRifle"));
        }

        [Test]
        public void E06Telegraphs_CanBeDodged()
        {
            E06BossTuning t = E06;
            var player = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/Game/Data/PlayerTuning.asset");
            float tempo = t.enragedTempo;
            foreach (float telegraph in new[] { t.beamAimTime / tempo, t.beamReaimTime / tempo, t.burstAimTime / tempo, t.gridWarnTime / tempo })
                Assert.That(telegraph, Is.GreaterThanOrEqualTo(0.35f), "예고를 보고 비킬 시간(격노)");
            Assert.That(player.moveSpeed * t.beamReaimTime / tempo, Is.GreaterThan(t.beamWidth * 0.5f + 0.3f), "빔 폭 반만큼 걸어서 비킴(격노 두 번째)");
            Assert.That(t.gridSpacing - t.gridLineWidth, Is.GreaterThan(1.5f), "격자 줄 사이에 설 자리");
            Assert.That(player.moveSpeed * t.gridWarnTime / tempo, Is.GreaterThan(t.gridSpacing * 0.5f), "줄 위에서 줄 사이로 걸어감");
            Assert.That(t.shieldArc, Is.LessThan(180f), "방패 옆 · 뒤는 열림");
            Assert.That(t.shieldTurnSpeed, Is.LessThan(player.moveSpeed * player.sprintMultiplier / 6f * Mathf.Rad2Deg), "6 m 거리에서 달려 돌면 방패보다 빠름");
        }

        static float RenderedHeight(GameObject prefab)
        {
            GameObject probe = Object.Instantiate(prefab);
            var baked = new Mesh();
            try
            {
                float min = float.MaxValue, max = float.MinValue;
                foreach (SkinnedMeshRenderer r in probe.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    r.BakeMesh(baked, true);
                    foreach (Vector3 v in baked.vertices)
                    {
                        float y = r.transform.localToWorldMatrix.MultiplyPoint3x4(v).y;
                        min = Mathf.Min(min, y);
                        max = Mathf.Max(max, y);
                    }
                }
                return max - min;
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(probe);
            }
        }
    }
}
