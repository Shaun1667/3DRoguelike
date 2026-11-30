using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>변이 호랑이 보스(오염 지대 던전 — 2026-11-30): 수치 = BALANCE 15-3 · 패턴 목록 · 프리팹(크기 · 상태 · 예고) · 예고를 피할 수 있는지 · 던전 연결.</summary>
    public class TigerBossTests
    {
        const string TuningPath = "Assets/Game/Data/Bosses/TigerBossTuning.asset";
        const string BearTuningPath = "Assets/Game/Data/Bosses/BearBossTuning.asset";

        static TigerBossTuning Tuning => AssetDatabase.LoadAssetAtPath<TigerBossTuning>(TuningPath);

        [Test]
        public void TigerTuning_MatchesBalance()
        {
            TigerBossTuning t = Tuning;
            Assert.That(t, Is.Not.Null, "Setup Floor 실행");
            Assert.That(t.displayName, Is.EqualTo("변이 호랑이"));
            Assert.That(t.enragedLabel, Is.EqualTo("격노"));
            Assert.That(t.maxHealth, Is.EqualTo(650));
            Assert.That(t.maxHealth, Is.GreaterThan(AssetDatabase.LoadAssetAtPath<BossTuning>(BearTuningPath).maxHealth), "곰보다 높게");
            Assert.That(t.experience, Is.EqualTo(60));
            Assert.That(t.enrageHealthRatio, Is.EqualTo(0.5f));
            Assert.That(t.modelScale, Is.EqualTo(6f), "길이 6 m(곰 4.5 m보다 큼)");
            Assert.That(t.bodyRadius, Is.EqualTo(2f));
            Assert.That(t.contactDamage, Is.EqualTo(12));
            Assert.That((t.chargeWindup, t.chargeRewindup, t.chargeSpeed, t.chargeDistance, t.charges, t.enragedCharges, t.chargeDamage, t.stunTime),
                Is.EqualTo((0.8f, 0.6f, 13f, 14f, 2, 3, 25, 2.2f)));
            Assert.That((t.flankAngle, t.flankDistance, t.pounceWindup, t.pounceAirTime, t.pounceRadius, t.pounceDamage, t.pouncePush),
                Is.EqualTo((75f, 8f, 0.8f, 0.5f, 3.4f, 30, 16f)));
            Assert.That((t.clawWindup, t.clawChainWindup, t.claws, t.enragedClaws, t.clawRadius, t.clawAngle, t.clawDamage),
                Is.EqualTo((0.75f, 0.7f, 2, 3, 5f, 100f, 15)));
            Assert.That((t.roarWindup, t.roarRadius, t.roarDamage, t.puddles, t.enragedPuddles, t.puddleRadius, t.puddleTime, t.puddleDamage),
                Is.EqualTo((1.2f, 6.5f, 15, 5, 8, 2f, 6f, 5)));
            Assert.That(t.enragedTempo, Is.EqualTo(1.25f));
            Assert.That(t.Patterns, Is.EqualTo(new[] { BossPattern.TigerCharge, BossPattern.Pounce, BossPattern.ClawFlurry, BossPattern.ToxicRoar }));
            Assert.That(t.intro, Is.Null, "긴 연출 없음 — 곰처럼 이름 + 포효 + 흔들림");
            Assert.That(t.roarOnEntrance, Is.True);
            Assert.That(t.puddlePrefab, Is.Not.Null, "두꺼비 독 웅덩이 재사용");
        }

        [Test]
        public void TigerPatterns_OwnSet_NeverTwiceInARow_AllAppear()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                var planner = new BossPatternPlanner(Tuning.ToPatternSettings(), BossPatternSets.Tiger, new RunRandom(new RunSeed(seed)).Create(RandomPurpose.Boss, 2));
                var order = new List<BossPattern>();
                for (int i = 0; i < 30; i++)
                {
                    if (i == 9) planner.UpdateHealth(300, 650);
                    order.Add(planner.Next().Pattern);
                }
                for (int i = 1; i < order.Count; i++) Assert.That(order[i], Is.Not.EqualTo(order[i - 1]), $"시드 {seed} 차례 {i}");
                foreach (BossPattern pattern in BossPatternSets.Tiger) Assert.That(order, Does.Contain(pattern), $"시드 {seed}");
            }
            Assert.That(BossPatternSets.Tiger.Intersect(BossPatternSets.Bear), Is.Empty, "곰과 패턴을 같이 쓰지 않는다");
            Assert.That(BossPatternSets.Tiger.Intersect(BossPatternSets.Magpie), Is.Empty);
        }

        [Test]
        public void TigerFixedSeed_GivesFixedOrder()
        {
            // 이 값이 바뀌면 같은 시드의 호랑이 패턴 순서가 바뀐 것이다(시드 9TNJ-W2Z5 · 오염 지대 던전 = 순서 2)
            RunSeed.TryParse("9TNJ-W2Z5", out RunSeed seed);
            var planner = new BossPatternPlanner(Tuning.ToPatternSettings(), Tuning.Patterns, new RunRandom(seed).Create(RandomPurpose.Boss, 2));
            var order = Enumerable.Range(0, 6).Select(_ => planner.Next().Pattern).ToArray();
            Assert.That(order, Is.EqualTo(FixedOrder));
        }

        static readonly BossPattern[] FixedOrder =
        {
            BossPattern.ToxicRoar, BossPattern.TigerCharge, BossPattern.ClawFlurry, BossPattern.Pounce, BossPattern.ClawFlurry, BossPattern.Pounce,
        };

        [Test]
        public void TigerPrefab_BigRigWithStatesWarningsAndShake()
        {
            TigerBossTuning t = Tuning;
            Assert.That(t.prefab, Is.InstanceOf<TigerBoss>());
            var tiger = (TigerBoss)t.prefab;
            Assert.That(tiger.Tuning, Is.SameAs(t));
            Assert.That(tiger.Head, Is.Not.SameAs(tiger.transform), "머리 뼈");
            Assert.That(tiger.LaneWarning, Is.Not.Null);
            Assert.That(tiger.PounceWarning, Is.Not.Null);
            Assert.That(tiger.ClawWarning.GetComponent<MeshFilter>(), Is.Not.Null);
            Assert.That(tiger.RoarWarning, Is.Not.Null);
            Assert.That(tiger.GetComponents<Component>().Any(c => c != null && c.GetType().Name == "CinemachineImpulseSource"), Is.True, "화면 흔들기");

            Vector3 size = RenderedSize(tiger.gameObject);
            Assert.That(size.z, Is.EqualTo(t.modelScale).Within(t.modelScale * 0.1f), "앞뒤 길이 = modelScale");
            Assert.That(size.z, Is.GreaterThan(AssetDatabase.LoadAssetAtPath<BossTuning>(BearTuningPath).modelScale), "곰 보스보다 길다");
            Assert.That(size.y, Is.GreaterThan(1.85f * 1.4f), "고라니보다 훨씬 큼");

            var controller = tiger.GetComponentInChildren<Animator>(true).runtimeAnimatorController as AnimatorController;
            Assert.That(controller, Is.Not.Null);
            ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
            foreach (string name in new[] { TigerBoss.LocomotionState, TigerBoss.ChargeWindupState, TigerBoss.ChargeState, TigerBoss.StunState, TigerBoss.PounceState,
                         TigerBoss.ClawState, TigerBoss.ClawLeftState, TigerBoss.RoarState, TigerBoss.DeathState })
            {
                Assert.That(states.Any(s => s.state.name == name && s.state.motion != null), Is.True, name);
            }
            Assert.That(controller.parameters.First(p => p.name == TigerBoss.TempoParameter).defaultFloat, Is.EqualTo(1f));
            Assert.That(controller.layers[TigerBoss.HitLayer].blendingMode, Is.EqualTo(AnimatorLayerBlendingMode.Additive));
            AnimatorState windup = states.First(s => s.state.name == TigerBoss.ChargeWindupState).state;
            Assert.That(((AnimationClip)windup.motion).length / windup.speed, Is.EqualTo(t.chargeWindup).Within(1e-3f), "예고 동작이 예고 시간에 끝남");
            // 전용 동작(2026-11-30): 할퀴기 맞는 프레임 10 = 예고 끝, 덮치기 · 포효 · 벽 기절은 전용 클립
            foreach (string claw in new[] { TigerBoss.ClawState, TigerBoss.ClawLeftState })
            {
                AnimatorState state = states.First(s => s.state.name == claw).state;
                Assert.That(t.clawHitClip / state.speed, Is.EqualTo(t.clawWindup).Within(1e-3f), $"{claw}: 맞는 순간 = 예고 끝");
            }
            Assert.That(states.First(s => s.state.name == TigerBoss.ClawState).state.motion.name, Is.EqualTo("Claw_R"));
            Assert.That(states.First(s => s.state.name == TigerBoss.ClawLeftState).state.motion.name, Is.EqualTo("Claw_L"));
            Assert.That(states.First(s => s.state.name == TigerBoss.PounceState).state.motion.name, Is.EqualTo("Pounce"));
            Assert.That(states.First(s => s.state.name == TigerBoss.RoarState).state.motion.name, Is.EqualTo("Roar"));
            var stun = (AnimationClip)states.First(s => s.state.name == TigerBoss.StunState).state.motion;
            Assert.That(stun.name, Is.EqualTo("Stun_Wall"));
            Assert.That(stun.isLooping, Is.True, "벽 기절 루프");
            Assert.That(t.pounceLandClip - t.pounceCrouchClip, Is.EqualTo(t.pounceAirTime).Within(0.01f), "덮치기 공중 구간 = 공중 시간(원래 빠르기)");
        }

        [Test]
        public void TigerTelegraphs_CanBeDodged()
        {
            TigerBossTuning t = Tuning;
            var player = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/Game/Data/PlayerTuning.asset");
            float tempo = t.enragedTempo;
            float sprint = player.moveSpeed * player.sprintMultiplier;
            float[] telegraphs = { t.chargeWindup / tempo, t.chargeRewindup / tempo, t.pounceWindup / tempo, t.clawWindup / tempo, t.clawChainWindup / tempo, t.roarWindup / tempo };
            foreach (float telegraph in telegraphs) Assert.That(telegraph, Is.GreaterThanOrEqualTo(0.48f), "예고를 보고 구를 시간(격노)");
            Assert.That(sprint * (t.pounceWindup + t.pounceAirTime) / tempo, Is.GreaterThan(t.pounceRadius * t.enragedPounceRadiusMultiplier), "덮치기 원 가운데에서 달려 나감(격노)");
            Assert.That(sprint * t.chargeRewindup / tempo, Is.GreaterThan(t.chargeLaneWidth * 0.5f + t.bodyRadius * 0.15f), "두 번째 돌진 길에서 옆으로 비킴(격노)");
            Assert.That(sprint * t.roarWindup / tempo, Is.GreaterThan(t.roarRadius * t.enragedRoarRadiusMultiplier - t.bodyRadius), "몸에 붙어 있어도 포효 원 밖으로(격노)");
            Assert.That(t.puddleRing - t.puddleRadius, Is.GreaterThan(t.bodyRadius), "웅덩이는 호랑이 몸 밖 — 붙어 때릴 자리는 남음");
        }

        [Test]
        public void PollutedDungeon_HasTigerBoss_FacilityHasE06()
        {
            var world = AssetDatabase.LoadAssetAtPath<WorldTuning>("Assets/Game/Data/WorldTuning.asset");
            Assert.That(world.dungeons[2].boss, Is.SameAs(Tuning), "오염된 정수장 = 변이 호랑이");
            Assert.That(world.dungeons[2].boss.intro, Is.Null, "짧은 등장");
            Assert.That(world.dungeons[3].boss, Is.InstanceOf<E06BossTuning>(), "시설 보스 = 프로토타입 E-06(3-14)");
        }

        static Vector3 RenderedSize(GameObject prefab)
        {
            GameObject probe = Object.Instantiate(prefab);
            var baked = new Mesh();
            try
            {
                bool first = true;
                Bounds bounds = default;
                foreach (SkinnedMeshRenderer r in probe.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    r.BakeMesh(baked, true);
                    Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                    foreach (Vector3 v in baked.vertices)
                    {
                        Vector3 p = toWorld.MultiplyPoint3x4(v);
                        if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                        else bounds.Encapsulate(p);
                    }
                }
                Assert.That(first, Is.False, "리그 모델");
                return bounds.size;
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(probe);
            }
        }
    }
}
