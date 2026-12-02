using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>BALANCE.md 9 · 14번과 적 데이터 에셋 값이 같은지 검사한다. 값을 바꾸면 여기도 함께 고친다.</summary>
    public class EnemyTuningTests
    {
        static T Load<T>(string name) where T : EnemyTuning
        {
            var tuning = AssetDatabase.LoadAssetAtPath<T>($"Assets/Game/Data/Enemies/{name}.asset");
            Assert.That(tuning, Is.Not.Null, name);
            return tuning;
        }

        static void AssertCommon(EnemyTuning tuning, int maxHealth, float moveSpeed, float turnSpeed)
        {
            Assert.That(tuning.maxHealth, Is.EqualTo(maxHealth));
            Assert.That(tuning.evolvedHealthMultiplier, Is.EqualTo(1.8f));
            Assert.That(tuning.moveSpeed, Is.EqualTo(moveSpeed));
            Assert.That(tuning.turnSpeed, Is.EqualTo(turnSpeed));
            Assert.That(tuning.repathInterval, Is.EqualTo(0.2f));
            Assert.That(tuning.spawnTime, Is.EqualTo(1f));
            Assert.That(tuning.extraAttackEvery, Is.EqualTo(2));
            Assert.That(tuning.hitFlashTime, Is.EqualTo(0.08f));
            Assert.That(tuning.corpseTime, Is.EqualTo(1f));
            Assert.That(tuning.HealthFor(EnemyGrade.Mutant), Is.EqualTo(maxHealth));
            Assert.That(tuning.HealthFor(EnemyGrade.Evolved), Is.EqualTo((int)System.Math.Round(maxHealth * 1.8, System.MidpointRounding.ToEven)));
        }

        /// <summary>오소리 Mutant 값은 2-4 Mutant(BALANCE 9번 예전 표) 그대로.</summary>
        [Test]
        public void BadgerTuning_MatchesBalance()
        {
            var t = Load<BadgerTuning>("BadgerTuning");
            AssertCommon(t, 30, 3f, 540f);
            Assert.That(t.windupLeanAngle, Is.EqualTo(25f));
            Assert.That(t.strikeLeanAngle, Is.EqualTo(20f));
            Assert.That(t.attackStartRange, Is.EqualTo(1.8f));
            Assert.That(t.windupTime, Is.EqualTo(1f));
            Assert.That(t.hitRange, Is.EqualTo(2.2f));
            Assert.That(t.hitAngle, Is.EqualTo(100f));
            Assert.That(t.damage, Is.EqualTo(10));
            Assert.That(t.recoverTime, Is.EqualTo(1.3f));
            Assert.That(t.comboHits, Is.EqualTo(3));
            Assert.That(t.comboInterval, Is.EqualTo(0.55f));
            Assert.That(t.comboDamage, Is.EqualTo(8));
            Assert.That(t.comboStep, Is.EqualTo(0.6f));
            Assert.That(t.comboRecoverTime, Is.EqualTo(1.6f));
        }

        [Test]
        public void BoarTuning_MatchesBalance()
        {
            var t = Load<BoarTuning>("BoarTuning");
            AssertCommon(t, 70, 2.6f, 360f);
            Assert.That(t.chargeStartRange, Is.EqualTo(12f));
            Assert.That(t.windupTime, Is.EqualTo(1.2f));
            Assert.That(t.chargeSpeed, Is.EqualTo(9f));
            Assert.That(t.chargeDistance, Is.EqualTo(15f));
            Assert.That(t.hitRadius, Is.EqualTo(1.2f));
            Assert.That(t.damage, Is.EqualTo(20));
            Assert.That(t.knockbackSpeed, Is.EqualTo(12f));
            Assert.That(t.stunTime, Is.EqualTo(2f));
            Assert.That(t.recoverTime, Is.EqualTo(1f));
            Assert.That(t.slamWindupTime, Is.EqualTo(0.5f));
            Assert.That(t.slamRadius, Is.EqualTo(3f));
            Assert.That(t.slamDamage, Is.EqualTo(15));
            Assert.That(t.slamRecoverTime, Is.EqualTo(1.2f));
        }

        [Test]
        public void HareTuning_MatchesBalance()
        {
            var t = Load<HareTuning>("HareTuning");
            AssertCommon(t, 12, 4.2f, 540f);
            Assert.That(t.leapStartRange, Is.EqualTo(5f));
            Assert.That(t.crouchTime, Is.EqualTo(1f));
            Assert.That(t.leapDistance, Is.EqualTo(6f));
            Assert.That(t.leapTime, Is.EqualTo(0.4f));
            Assert.That(t.leapHeight, Is.EqualTo(0.8f));
            Assert.That(t.hitRadius, Is.EqualTo(0.9f));
            Assert.That(t.damage, Is.EqualTo(6));
            Assert.That(t.recoverTime, Is.EqualTo(2f));
            Assert.That(t.slamCrouchTime, Is.EqualTo(0.8f));
            Assert.That(t.slamLeapDistance, Is.EqualTo(8f));
            Assert.That(t.slamLeapTime, Is.EqualTo(0.8f));
            Assert.That(t.slamLeapHeight, Is.EqualTo(3f));
            Assert.That(t.slamRadius, Is.EqualTo(2f));
            Assert.That(t.slamDamage, Is.EqualTo(10));
            Assert.That(t.slamRecoverTime, Is.EqualTo(1f));
        }

        [Test]
        public void ToadTuning_MatchesBalance()
        {
            var t = Load<ToadTuning>("ToadTuning");
            AssertCommon(t, 24, 2.2f, 540f);
            Assert.That(t.keepMin, Is.EqualTo(8f));
            Assert.That(t.keepMax, Is.EqualTo(14f));
            Assert.That(t.retreatStep, Is.EqualTo(4f));
            Assert.That(t.windupTime, Is.EqualTo(1.2f));
            Assert.That(t.flightTime, Is.EqualTo(0.9f));
            Assert.That(t.arcHeight, Is.EqualTo(3f));
            Assert.That(t.splashRadius, Is.EqualTo(1.5f));
            Assert.That(t.damage, Is.EqualTo(8));
            Assert.That(t.recoverTime, Is.EqualTo(1f));
            Assert.That(t.attackInterval, Is.EqualTo(2.5f));
            Assert.That(t.puddleRadius, Is.EqualTo(2f));
            Assert.That(t.puddleTime, Is.EqualTo(4f));
            Assert.That(t.puddleDamagePerSecond, Is.EqualTo(4));
            Assert.That(t.puddleTickInterval, Is.EqualTo(1f));
            Assert.That(t.fanShots, Is.EqualTo(3));
            Assert.That(t.fanAngle, Is.EqualTo(25f));
        }

        [Test]
        public void RaccoonDogTuning_MatchesBalance()
        {
            var t = Load<RaccoonDogTuning>("RaccoonDogTuning");
            AssertCommon(t, 14, 3f, 540f);
            Assert.That(t.HealthFor(EnemyGrade.Evolved), Is.EqualTo(25));
            Assert.That(t.attackStartRange, Is.EqualTo(1.3f));
            Assert.That(t.windupTime, Is.EqualTo(0.7f));
            Assert.That(t.hitRange, Is.EqualTo(1.6f));
            Assert.That(t.hitAngle, Is.EqualTo(90f));
            Assert.That(t.damage, Is.EqualTo(5));
            Assert.That(t.recoverTime, Is.EqualTo(0.8f));
            Assert.That(t.comboHits, Is.EqualTo(2));
            Assert.That(t.comboInterval, Is.EqualTo(0.55f));
            Assert.That(t.comboDamage, Is.EqualTo(5));
            Assert.That(t.comboStep, Is.EqualTo(0.4f));
            Assert.That(t.comboRecoverTime, Is.EqualTo(1.2f));
            Assert.That(t.comboInterval, Is.GreaterThan(0.5f), "플레이어 맞은 뒤 무적(0.5초)보다 길어야 두 번 다 맞는다");
        }

        [Test]
        public void FoxTuning_MatchesBalance()
        {
            var t = Load<FoxTuning>("FoxTuning");
            AssertCommon(t, 22, 4.4f, 540f);
            Assert.That(t.HealthFor(EnemyGrade.Evolved), Is.EqualTo(40));
            Assert.That(t.lungeStartRange, Is.EqualTo(4f));
            Assert.That(t.windupTime, Is.EqualTo(0.6f));
            Assert.That(t.lungeTime, Is.EqualTo(0.3f));
            Assert.That(t.lungeDistance, Is.EqualTo(4.5f));
            Assert.That(t.lungeOvershoot, Is.EqualTo(0.5f));
            Assert.That(t.hitRadius, Is.EqualTo(0.9f));
            Assert.That(t.damage, Is.EqualTo(9));
            Assert.That(t.retreatDistance, Is.EqualTo(3.5f));
            Assert.That(t.retreatTime, Is.EqualTo(1f));
            Assert.That(t.stalkTime, Is.EqualTo(0.8f));
            Assert.That(t.stalkSpeed, Is.EqualTo(0.55f));
            Assert.That(t.chainWindupTime, Is.EqualTo(0.35f));
            Assert.That(t.chainDamage, Is.EqualTo(7));
            Assert.That(t.lungeStartRange + t.lungeOvershoot, Is.LessThanOrEqualTo(t.lungeDistance), "웅크리기 시작 거리에서도 플레이어가 있던 곳을 지나까지 달려든다");
        }

        /// <summary>도시 적 프리팹 4개: 리깅 모델 + 컨트롤러, E 개체는 Humanoid 아바타(VARCO 사람형 자동 리깅), 컨트롤러에 코드가 넘기는 상태가 있다.</summary>
        [TestCase("RaccoonDog_Mutant", new[] { "Locomotion", "Attack", "Death" })]
        [TestCase("RaccoonDog_E", new[] { "Locomotion", "Attack", "AttackRecover", "Combo2", "ComboRecover", "Death" })]
        [TestCase("Fox_Mutant", new[] { "Locomotion", "Attack", "AttackRecover", "Death" })]
        [TestCase("Fox_E", new[] { "Locomotion", "Attack", "AttackRecover", "Combo2", "Death" })]
        public void CityEnemyPrefabs_HaveRigAndStates(string prefabName, string[] states)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>($"Assets/Game/Prefabs/Enemies/{prefabName}.prefab");
            Assert.That(prefab, Is.Not.Null, prefabName);
            var animator = prefab.GetComponentInChildren<UnityEngine.Animator>(true);
            Assert.That(animator, Is.Not.Null, "리깅 모델(없으면 임시 도형)");
            var controller = animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            Assert.That(controller, Is.Not.Null);
            var names = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToList();
            Assert.That(names, Is.SupersetOf(states));
            bool evolved = prefabName.EndsWith("_E");
            Assert.That(animator.avatar != null && animator.avatar.isHuman, Is.EqualTo(evolved), "E 개체만 Humanoid");
        }

        /// <summary>① 동물(3-12, BALANCE 9번): 기존 6종은 체력 ×0.6 · 피해 ×0.7, 새 7종은 종마다 수치 에셋(행동 = 기존 종의 수치 클래스).</summary>
        [TestCase("BadgerTuning", "오소리", 30, 18, 10, 7, 3f, 2)]
        [TestCase("BoarTuning", "멧돼지", 70, 42, 20, 14, 2.6f, 3)]
        [TestCase("HareTuning", "멧토끼", 12, 7, 6, 4, 4.2f, 1)]
        [TestCase("ToadTuning", "두꺼비", 24, 14, 8, 6, 2.2f, 2)]
        [TestCase("RaccoonDogTuning", "너구리", 14, 8, 5, 4, 3f, 1)]
        [TestCase("FoxTuning", "여우", 22, 13, 9, 6, 4.4f, 2)]
        [TestCase("WolfTuning", "늑대", 26, 16, 10, 7, 4f, 2)]
        [TestCase("LeopardCatTuning", "삵", 10, 6, 7, 5, 4.8f, 1)]
        [TestCase("MartenTuning", "담비", 8, 5, 5, 4, 5.2f, 1)]
        [TestCase("GoralTuning", "산양", 60, 36, 18, 13, 2.8f, 3)]
        [TestCase("TigerTuning", "호랑이", 150, 90, 30, 21, 3.6f, 8)]
        [TestCase("BearTuning", "반달가슴곰", 170, 102, 28, 20, 2.8f, 8)]
        [TestCase("OtterTuning", "수달", 20, 12, 7, 5, 3f, 2)]
        public void AnimalGrade_MatchesBalance(string asset, string name, int mutantHealth, int animalHealth, int mutantDamage, int animalDamage, float speed, int animalXp)
        {
            EnemyTuning t = Load<EnemyTuning>(asset);
            Assert.That(t.NameFor(EnemyGrade.Animal), Is.EqualTo(name));
            Assert.That(t.HealthFor(EnemyGrade.Mutant), Is.EqualTo(mutantHealth));
            Assert.That(t.HealthFor(EnemyGrade.Animal), Is.EqualTo(animalHealth));
            Assert.That(t.DamageFor(EnemyGrade.Mutant, mutantDamage), Is.EqualTo(mutantDamage));
            Assert.That(t.DamageFor(EnemyGrade.Evolved, mutantDamage), Is.EqualTo(mutantDamage), "E 개체는 피해 그대로(공격 하나 더)");
            Assert.That(t.DamageFor(EnemyGrade.Animal, mutantDamage), Is.EqualTo(animalDamage));
            Assert.That(t.moveSpeed, Is.EqualTo(speed));
            Assert.That(t.ExperienceFor(EnemyGrade.Animal), Is.EqualTo(animalXp));
            Assert.That(t.ExperienceFor(EnemyGrade.Animal), Is.LessThanOrEqualTo(t.ExperienceFor(EnemyGrade.Mutant)), "① ≤ ②");
            Assert.That((t.animalHealthMultiplier, t.animalDamageMultiplier), Is.EqualTo((0.6f, 0.7f)));
            Assert.That(t.HealthFor(EnemyGrade.Evolved), Is.GreaterThan(t.HealthFor(EnemyGrade.Mutant)));
        }

        /// <summary>강한 종 · 약한 종(사용자 지시 2026-11-30): 호랑이 · 곰이 가장 강하고, 삵 · 담비는 약하고 빠르다.</summary>
        [Test]
        public void AnimalTunings_TigerBearStrong_LeopardCatMartenWeakAndFast()
        {
            string[] all = { "BadgerTuning", "BoarTuning", "HareTuning", "ToadTuning", "RaccoonDogTuning", "FoxTuning", "WolfTuning", "LeopardCatTuning", "MartenTuning", "GoralTuning", "TigerTuning", "BearTuning", "OtterTuning" };
            var tunings = all.ToDictionary(n => n, n => Load<EnemyTuning>(n));
            foreach (string strong in new[] { "TigerTuning", "BearTuning" })
                foreach (string other in all.Where(n => n != "TigerTuning" && n != "BearTuning"))
                    Assert.That(tunings[strong].maxHealth, Is.GreaterThan(tunings[other].maxHealth), $"{strong} > {other}");
            foreach (string weak in new[] { "LeopardCatTuning", "MartenTuning" })
            {
                Assert.That(tunings[weak].maxHealth, Is.LessThan(tunings["HareTuning"].maxHealth), weak);
                Assert.That(tunings[weak].moveSpeed, Is.GreaterThan(tunings["HareTuning"].moveSpeed), weak);
            }
            Assert.That(Load<BadgerTuning>("WolfTuning"), Is.InstanceOf<BadgerTuning>());
            Assert.That(Load<HareTuning>("MartenTuning"), Is.InstanceOf<HareTuning>());
            Assert.That(Load<BoarTuning>("TigerTuning"), Is.InstanceOf<BoarTuning>());
            Assert.That(Load<ToadTuning>("OtterTuning"), Is.InstanceOf<ToadTuning>());
        }

        /// <summary>① 동물 프리팹 13개: Animal 폴더의 Generic 리그 + {종}_Animal 컨트롤러, 코드가 넘기는 상태가 있다. 곰 ①은 숲 보스(4.5 m)보다 훨씬 작다.</summary>
        [TestCase("Badger", new[] { "Locomotion", "Attack", "AttackRecover", "Death" })]
        [TestCase("Wolf", new[] { "Locomotion", "Attack", "AttackRecover", "Death" })]
        [TestCase("Fox", new[] { "Locomotion", "Attack", "AttackRecover", "Death" })]
        [TestCase("RaccoonDog", new[] { "Locomotion", "Attack", "Death" })]
        [TestCase("Hare", new[] { "Locomotion", "Crouch", "Leap", "Land", "Death" })]
        [TestCase("LeopardCat", new[] { "Locomotion", "Crouch", "Leap", "Land", "Death" })]
        [TestCase("Marten", new[] { "Locomotion", "Crouch", "Leap", "Land", "Death" })]
        [TestCase("Boar", new[] { "Locomotion", "ChargeWindup", "Charge", "Stun", "Death" })]
        [TestCase("Goral", new[] { "Locomotion", "ChargeWindup", "Charge", "Stun", "Death" })]
        [TestCase("Tiger", new[] { "Locomotion", "ChargeWindup", "Charge", "Stun", "Death" })]
        [TestCase("Bear", new[] { "Locomotion", "ChargeWindup", "Charge", "Stun", "Death" })]
        [TestCase("Toad", new[] { "Locomotion", "SpitWindup", "Spit", "Death" })]
        [TestCase("Otter", new[] { "Locomotion", "SpitWindup", "Spit", "Death" })]
        public void AnimalPrefabs_HaveRigControllerAndStates(string species, string[] states)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>($"Assets/Game/Prefabs/Enemies/{species}_Animal.prefab");
            Assert.That(prefab, Is.Not.Null, species);
            var animator = prefab.GetComponentInChildren<UnityEngine.Animator>(true);
            Assert.That(animator, Is.Not.Null, "리깅 모델(없으면 임시 도형)");
            var controller = animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            Assert.That(controller, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(controller), Is.EqualTo($"Assets/Game/Art/Enemies/Animation/Controllers/{species}_Animal.controller"));
            var names = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToList();
            Assert.That(names, Is.SupersetOf(states));
            Assert.That(controller.layers.Select(l => l.name), Has.Member("Hit"));
            Assert.That(animator.avatar == null || !animator.avatar.isHuman, "네 발 Generic");
            Assert.That(AssetDatabase.GetAssetPath(PrefabUtilitySource(animator.gameObject)), Does.StartWith("Assets/Game/Art/Enemies/Animal/"));
            var skinned = prefab.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>(true);
            Assert.That(skinned.sharedMaterial.name, Is.EqualTo($"{species}_Animal"));
            if (species == "Bear")
            {
                var capsule = prefab.GetComponent<UnityEngine.CapsuleCollider>();
                Assert.That(capsule.height, Is.LessThan(2.5f), "숲 보스 곰(4.5 m)과 헷갈리지 않게 작게");
            }
        }

        static UnityEngine.Object PrefabUtilitySource(UnityEngine.GameObject instance) => PrefabUtility.GetCorrespondingObjectFromOriginalSource(instance);

        /// <summary>BALANCE.md 14번. EnemyMixTests.BalanceMix와도 같아야 한다.</summary>
        [Test]
        public void EnemyRoster_MatchesBalance_AndHasAllPrefabs()
        {
            var roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>("Assets/Game/Data/EnemyRoster.asset");
            Assert.That(roster, Is.Not.Null);

            (EnemySpecies species, int slots, int min, int max, float spread)[] expected =
            {
                (EnemySpecies.Badger, 1, 1, 1, 0f),
                (EnemySpecies.Boar, 2, 1, 1, 0f),
                (EnemySpecies.Hare, 2, 3, 5, 1.5f),
                (EnemySpecies.Toad, 1, 1, 1, 0f),
                (EnemySpecies.RaccoonDog, 2, 3, 5, 1.5f),
                (EnemySpecies.Fox, 1, 1, 1, 0f),
                (EnemySpecies.Wolf, 2, 2, 3, 1.6f),
                (EnemySpecies.LeopardCat, 1, 1, 1, 0f),
                (EnemySpecies.Marten, 1, 1, 2, 1.2f),
                (EnemySpecies.Goral, 2, 1, 1, 0f),
                (EnemySpecies.Tiger, 3, 1, 1, 0f),
                (EnemySpecies.Bear, 3, 1, 1, 0f),
                (EnemySpecies.Otter, 1, 1, 1, 0f),
            };
            Assert.That(roster.species.Length, Is.EqualTo(expected.Length));
            for (int i = 0; i < expected.Length; i++)
            {
                EnemyRoster.SpeciesEntry entry = roster.species[i];
                Assert.That(entry.species, Is.EqualTo(expected[i].species));
                Assert.That(entry.slots, Is.EqualTo(expected[i].slots));
                Assert.That(entry.groupMin, Is.EqualTo(expected[i].min));
                Assert.That(entry.groupMax, Is.EqualTo(expected[i].max));
                Assert.That(entry.groupSpread, Is.EqualTo(expected[i].spread));
                Assert.That(entry.mutantPrefab, Is.Not.Null, $"{entry.species} Mutant 프리팹");
                Assert.That(entry.evolvedPrefab, Is.Not.Null, $"{entry.species} E 프리팹");
                Assert.That(entry.mutantPrefab.GetComponent<Enemy>().Grade, Is.EqualTo(EnemyGrade.Mutant));
                Assert.That(entry.evolvedPrefab.GetComponent<Enemy>().Grade, Is.EqualTo(EnemyGrade.Evolved));
                Assert.That(entry.animalPrefab, Is.Not.Null, $"{entry.species} ① 동물 프리팹");
                Assert.That(entry.animalPrefab.GetComponent<Enemy>().Grade, Is.EqualTo(EnemyGrade.Animal));
                Assert.That(entry.animalPrefab.name, Is.EqualTo($"{entry.species}_Animal"));
            }
            // 새 종의 ③는 2026-12-01부터 자기 모델(Art/Enemies/EvolvedNew) — 행동 · 수치 에셋은 대역이던 같은 행동 기존 종 ③의 것 그대로.
            // ②는 2026-11-30부터 자기 모델(Art/Enemies/MutantNew) — 리그(스킨 메시) 없는 파일은 아직 대역
            foreach ((EnemySpecies species, EnemySpecies standIn) in new[]
            {
                (EnemySpecies.Wolf, EnemySpecies.Badger), (EnemySpecies.LeopardCat, EnemySpecies.Hare), (EnemySpecies.Marten, EnemySpecies.Hare),
                (EnemySpecies.Goral, EnemySpecies.Boar), (EnemySpecies.Tiger, EnemySpecies.Boar), (EnemySpecies.Bear, EnemySpecies.Boar), (EnemySpecies.Otter, EnemySpecies.Toad),
            })
            {
                roster.TryGetEntry(species, out EnemyRoster.SpeciesEntry entry);
                roster.TryGetEntry(standIn, out EnemyRoster.SpeciesEntry stand);
                Assert.That(entry.evolvedPrefab.name, Is.EqualTo($"{species}_E"), $"{species} ③ = 자기 모델");
                Assert.That(entry.evolvedPrefab, Is.Not.SameAs(stand.evolvedPrefab));
                Enemy evolved = entry.evolvedPrefab.GetComponent<Enemy>(), standEvolved = stand.evolvedPrefab.GetComponent<Enemy>();
                Assert.That(evolved.GetType(), Is.EqualTo(standEvolved.GetType()), $"{species} ③ 행동 = {standIn} ③");
                Assert.That(new SerializedObject(evolved).FindProperty("tuning").objectReferenceValue,
                    Is.SameAs(new SerializedObject(standEvolved).FindProperty("tuning").objectReferenceValue), $"{species} ③ 수치 = {standIn} ③(공격 그대로)");
                Animator evolvedAnimator = entry.evolvedPrefab.GetComponentInChildren<Animator>(true);
                Assert.That(evolvedAnimator.avatar != null && evolvedAnimator.avatar.isValid && evolvedAnimator.avatar.isHuman, Is.True, $"{species} ③ Humanoid 아바타");
                Assert.That(evolvedAnimator.runtimeAnimatorController.name, Is.EqualTo($"{species}_E"));
                Assert.That(AssetDatabase.GetAssetPath(evolvedAnimator.avatar), Does.StartWith("Assets/Game/Art/Enemies/EvolvedNew/"));
                Assert.That(entry.animalPrefab.GetComponent<Enemy>().GetType(), Is.EqualTo(stand.mutantPrefab.GetComponent<Enemy>().GetType()), "행동 클래스가 같다");
                Assert.That(entry.mutantPrefab.GetComponent<Enemy>().GetType(), Is.EqualTo(stand.mutantPrefab.GetComponent<Enemy>().GetType()), "②도 같은 행동");
                string file = species == EnemySpecies.Bear ? "BearCommon_Mutant" : $"{species}_Mutant"; // 곰은 보스 파일과 이름이 겹치지 않게
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Art/Enemies/MutantNew/{file}.fbx");
                if (model != null && model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                {
                    Assert.That(entry.mutantPrefab.name, Is.EqualTo($"{species}_Mutant"), $"{species} ② = 자기 모델");
                    Assert.That(entry.mutantPrefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController.name, Is.EqualTo($"{species}_Mutant"));
                }
                else Assert.That(entry.mutantPrefab, Is.SameAs(stand.mutantPrefab), $"{species} ② = {standIn} ②(리그 모델 없음)");
            }

            (float evolved, (EnemySpecies, int)[] weights)[] stages =
            {
                (0.15f, EnemyMixTests.ForestRooms),
                // 도시(결정 2026-12-01): ② Mutant 13종 · ③ 제 모델 있는 종(13종 전부)에 25%
                (0.25f, EnemyMixTests.CityRooms),
                // 오염 지대(2026-11-30): ② Mutant 전부 · 섞기 0, 13종
                (0f, new[]
                {
                    (EnemySpecies.Badger, 4), (EnemySpecies.Wolf, 4), (EnemySpecies.Fox, 3), (EnemySpecies.RaccoonDog, 2), (EnemySpecies.Hare, 3),
                    (EnemySpecies.LeopardCat, 2), (EnemySpecies.Marten, 2), (EnemySpecies.Boar, 3), (EnemySpecies.Goral, 2), (EnemySpecies.Tiger, 2),
                    (EnemySpecies.Bear, 1), (EnemySpecies.Toad, 4), (EnemySpecies.Otter, 3),
                }),
                // Evolution 시설(3-14): ⑤ 수트 사격병 주로 · ③ 25%. 2026-12-01: ⑤ 모델이 있는 5종 같은 무게(늑대 · 곰 · 호랑이 · 멧돼지 · 여우)
                (0.25f, new[] { (EnemySpecies.Wolf, 2), (EnemySpecies.Bear, 2), (EnemySpecies.Tiger, 2), (EnemySpecies.Boar, 2), (EnemySpecies.Fox, 2) }),
            };
            Assert.That(roster.stages.Length, Is.EqualTo(stages.Length));
            for (int i = 0; i < stages.Length; i++)
            {
                Assert.That(roster.stages[i].evolvedChance, Is.EqualTo(stages[i].evolved));
                Assert.That(roster.stages[i].weights.Select(w => (w.species, w.weight)), Is.EqualTo(stages[i].weights));
            }
            // 숲(3-12): ① 동물 주로 · ② Mutant 15%(길 위도), 앞 방(시작 방에서 1)은 돌진 4종 없음, 길 위는 방과 같은 비중. 단계 2 · 3은 ② 주로 · ③ 섞기 · 길 위 0(그대로)
            Assert.That((roster.stages[0].mainGrade, roster.stages[0].mixGrade, roster.stages[0].roadMixChance), Is.EqualTo((EnemyGrade.Animal, EnemyGrade.Mutant, 0.15f)));
            Assert.That((roster.stages[1].mainGrade, roster.stages[1].mixGrade, roster.stages[1].roadMixChance), Is.EqualTo((EnemyGrade.Mutant, EnemyGrade.Evolved, 0.25f)), "도시 = ② 주로 · ③ 25%(길 위도)");
            Assert.That(roster.stages[1].mixSpecies, Is.EquivalentTo(EnemyMixTests.CityEvolved), "도시 ③은 제 ③ 모델이 있는 종만");
            foreach (EnemySpecies species in roster.stages[1].mixSpecies)
            {
                Assert.That(roster.TryGetEntry(species, out EnemyRoster.SpeciesEntry entry), Is.True);
                Assert.That(entry.evolvedPrefab.name, Is.EqualTo($"{species}_E"), $"{species} ③ = 제 모델(대역 아님)");
            }
            for (int i = 0; i < roster.stages.Length; i++)
                if (i != 1) Assert.That(roster.stages[i].mixSpecies == null || roster.stages[i].mixSpecies.Length == 0, $"단계 {i + 1}: 섞일 종 제한 없음(결과 그대로)");
            Assert.That((roster.stages[2].mainGrade, roster.stages[2].mixGrade, roster.stages[2].roadMixChance), Is.EqualTo((EnemyGrade.Mutant, EnemyGrade.Evolved, 0f)), "단계 3");
            Assert.That((roster.stages[3].mainGrade, roster.stages[3].mixGrade, roster.stages[3].evolvedChance, roster.stages[3].roadMixChance),
                Is.EqualTo((EnemyGrade.Suit, EnemyGrade.Evolved, 0.25f, 0.25f)), "시설 = ⑤ 주로 · ③ 25%(길 위도)");
            // ⑤ 칸: 제 ⑤ 모델이 있는 5종은 제 경비병, 나머지 종은 Evolution 경비병(늑대 ⑤) — 모두 같은 사격 행동
            foreach (EnemyRoster.SpeciesEntry entry in roster.species)
            {
                Assert.That(entry.suitPrefab, Is.Not.Null, $"{entry.species} ⑤ 프리팹");
                Assert.That(entry.suitPrefab.GetComponent<Enemy>(), Is.InstanceOf<Shooter>(), "⑤ = 사격 행동");
                Assert.That(entry.suitPrefab.GetComponent<Enemy>().Grade, Is.EqualTo(EnemyGrade.Suit));
                Assert.That(roster.PrefabFor(new EnemyKind(entry.species, EnemyGrade.Suit)), Is.SameAs(entry.suitPrefab));
            }
            // 지역 단계 배율: 숲 · 도시 1(그대로), 오염 지대 체력 ×1.3 · 피해 ×1.2, 시설 ×1.5 · ×1.3, 표보다 뒤는 마지막
            Assert.That(roster.StageScale(0), Is.EqualTo((1f, 1f)));
            Assert.That(roster.StageScale(1), Is.EqualTo((1f, 1f)));
            Assert.That(roster.StageScale(2), Is.EqualTo((1.3f, 1.2f)));
            Assert.That(roster.StageScale(3), Is.EqualTo((1.5f, 1.3f)));
            Assert.That(roster.StageScale(9), Is.EqualTo(roster.StageScale(3)));
            Assert.That(roster.StageScale(-1), Is.EqualTo(roster.StageScale(0)));
            // 시설 종 = ⑤ 수트 모델이 있는 5종(2026-12-01) — ⑤ 칸이 제 경비병(늑대 = Guard_Suit, 나머지 {종}5_Guard), ③으로 섞일 때도 제 ③ 모델
            foreach (EnemyRoster.Weight w in roster.stages[3].weights)
            {
                roster.TryGetEntry(w.species, out EnemyRoster.SpeciesEntry entry);
                Assert.That(entry.suitPrefab.name, Is.EqualTo(w.species == EnemySpecies.Wolf ? "Guard_Suit" : $"{w.species}5_Guard"), $"{w.species} ⑤ = 제 모델");
                Assert.That(entry.evolvedPrefab.name, Is.EqualTo($"{w.species}_E"), $"{w.species} ③ = 제 모델");
            }
            Assert.That(roster.stages[0].nearRoomDistance, Is.EqualTo(1));
            Assert.That(roster.stages[0].nearWeights.Select(w => (w.species, w.weight)), Is.EqualTo(EnemyMixTests.ForestNear));
            Assert.That(roster.stages[0].roadWeights.Select(w => (w.species, w.weight)), Is.EqualTo(EnemyMixTests.ForestRooms));
            // 도시 던전 앞 길 위 무리(2026-12-01): 13종, 돌진 종 · 강한 종은 방보다 적게
            Assert.That(roster.stages[1].roadWeights.Select(w => (w.species, w.weight)), Is.EqualTo(EnemyMixTests.CityRoad));
            for (int i = 1; i < stages.Length; i++)
            {
                Assert.That(roster.stages[i].nearRoomDistance, Is.EqualTo(0), $"단계 {i + 1}");
                Assert.That(roster.stages[i].nearWeights == null || roster.stages[i].nearWeights.Length == 0, $"단계 {i + 1}");
                if (i >= 2) Assert.That(roster.stages[i].roadWeights == null || roster.stages[i].roadWeights.Length == 0, $"단계 {i + 1}");
            }
            Assert.DoesNotThrow(() => roster.ToMix());
        }
    }
}
