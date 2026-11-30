using System;
using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Beast 평타 단계(3-11): 단계 판정(평타 가속 → 범위 강화 → 돌진 할퀴기 → Q 고속화, Beast 이상), 쌓이는 효과, HUD 글자, 돌진 조건 · 거리,
    /// 고속화 흐름(부드럽게 내려갔다 돌아옴 · 멈춤) · 재사용 대기, 표 검사, Human 총 단계와 함께, 판 저장으로 다시 계산 · 디버그 Beast 빼기 · 판 끝 초기화, 표 값(BALANCE 20번).
    /// </summary>
    public class BeastMeleeTests
    {
        static readonly RunSeed Seed = new RunSeed(0xBEA57u);

        static BeastStageSpec[] Stages(int a = 3, int b = 6, int c = 9, int d = 12) => new[]
        {
            new BeastStageSpec { stage = BeastStage.Swift, displayName = "평타 가속", beastRequired = a, unlockMessage = "평타 가속" },
            new BeastStageSpec { stage = BeastStage.Reach, displayName = "범위 강화", beastRequired = b, unlockMessage = "평타 범위 강화" },
            new BeastStageSpec { stage = BeastStage.Dash, displayName = "돌진 할퀴기", beastRequired = c },
            new BeastStageSpec { stage = BeastStage.Haste, displayName = "고속화", beastRequired = d, unlockMessage = "고속화 열림 — Q" },
        };

        static MeleeSwiftSpec Swift() => new MeleeSwiftSpec { attackSpeed = 1.4f };
        static MeleeReachSpec Reach() => new MeleeReachSpec { rangeMultiplier = 1.3f, angleBonus = 40f, effectScaleMultiplier = 1.35f };

        static MeleeDashSpec Dash() => new MeleeDashSpec
        {
            triggerRange = 7f, coneAngle = 70f, maxDistance = 6f, overshoot = 1.5f, speed = 24f, sweepRadius = 0.9f, damageMultiplier = 1f, recovery = 0.3f,
        };

        static HasteSpec Haste() => new HasteSpec { displayName = "고속화", duration = 5f, worldScale = 0.35f, cooldown = 20f, fadeIn = 0.2f, fadeOut = 0.6f };

        static BeastMeleeLadder Ladder() => new BeastMeleeLadder(Stages(), Swift(), Reach(), Dash(), Haste());

        static List<RewardDefinition> Rewards() => new List<RewardDefinition>
        {
            new RewardDefinition("beast_strength", "근력", "", Tendency.Beast, 1, RewardRarity.Common, new[] { new StatEffect(UpgradeStat.MeleeDamage, 20f) }),
            new RewardDefinition("beast_rare", "희귀", "", Tendency.Beast, 2, RewardRarity.Rare, new[] { new StatEffect(UpgradeStat.MeleeDamage, 40f) }),
            new RewardDefinition("human_pistol", "권총 손질", "", Tendency.Human, 1, RewardRarity.Common, new[] { new StatEffect(UpgradeStat.PistolDamage, 20f) }),
            new RewardDefinition("weapon_pistol", "권총", "", Tendency.Human, 0, RewardRarity.Common, unlock: RewardUnlock.Pistol, guaranteeFromDungeon: 0),
        };

        [Test]
        public void Stage_FollowsBeast_AtOrAboveEachValue()
        {
            BeastMeleeLadder ladder = Ladder();
            var expect = new Dictionary<int, int> { { 0, 0 }, { 2, 0 }, { 3, 1 }, { 5, 1 }, { 6, 2 }, { 8, 2 }, { 9, 3 }, { 11, 3 }, { 12, 4 }, { 99, 4 } };
            foreach (KeyValuePair<int, int> pair in expect)
                Assert.That(ladder.StageFor(pair.Key), Is.EqualTo(pair.Value), $"Beast {pair.Key}");
            Assert.That(BeastMeleeLadder.IndexOf(BeastStage.Dash), Is.EqualTo(2));
            Assert.That(BeastMeleeLadder.IndexOf(BeastStage.None), Is.EqualTo(-1));
        }

        [Test]
        public void Effects_StackFromEarlierStages()
        {
            BeastMeleeLadder ladder = Ladder();
            Assert.That((ladder.AttackSpeed(0), ladder.RangeMultiplier(0), ladder.Angle(0, 110f), ladder.EffectScale(0)), Is.EqualTo((1f, 1f, 110f, 1f)), "맨손");
            Assert.That((ladder.AttackSpeed(1), ladder.RangeMultiplier(1), ladder.Angle(1, 110f)), Is.EqualTo((1.4f, 1f, 110f)), "1 속도만");
            Assert.That((ladder.AttackSpeed(2), ladder.RangeMultiplier(2), ladder.Angle(2, 110f), ladder.EffectScale(2)), Is.EqualTo((1.4f, 1.3f, 150f, 1.35f)), "2 = 속도 + 범위");
            Assert.That(BeastMeleeLadder.Has(2, BeastStage.Dash), Is.False);
            Assert.That(BeastMeleeLadder.Has(3, BeastStage.Dash) && BeastMeleeLadder.Has(3, BeastStage.Swift), Is.True, "3 = 앞 단계 그대로 + 돌진");
            Assert.That(BeastMeleeLadder.Has(3, BeastStage.Haste), Is.False);
            Assert.That(BeastMeleeLadder.Has(4, BeastStage.Haste), Is.True);
            Assert.That(BeastMeleeLadder.Has(4, BeastStage.None), Is.False);
            Assert.That(ladder.Angle(4, 340f), Is.EqualTo(360f), "각도는 360을 넘지 않음");
        }

        [Test]
        public void SwiftStage_RaisesHitsPerSecond()
        {
            // 잠금 0.75초(BALANCE 2) ÷ 1.4 → 초당 1.33 → 1.87회
            BeastMeleeLadder ladder = Ladder();
            float before = 1f / 0.75f;
            float after = 1f / (0.75f / ladder.AttackSpeed(1));
            Assert.That(after / before, Is.EqualTo(1.4f).Within(1e-4f));
            Assert.That(0.35f / ladder.AttackSpeed(1), Is.EqualTo(0.25f).Within(1e-4f), "명중 시점 0.35 → 0.25초");
        }

        [Test]
        public void Describe_ShowsCurrentAndBeastToNext()
        {
            BeastMeleeLadder ladder = Ladder();
            Assert.That(ladder.Describe(0, 0), Is.EqualTo("맨손 평타 · 평타 가속까지 Beast 3"));
            Assert.That(ladder.Describe(1, 3), Is.EqualTo("평타 가속 · 범위 강화까지 Beast 3"));
            Assert.That(ladder.Describe(2, 7), Is.EqualTo("범위 강화 · 돌진 할퀴기까지 Beast 2"));
            Assert.That(ladder.Describe(3, 10), Is.EqualTo("돌진 할퀴기 · 고속화까지 Beast 2"));
            Assert.That(ladder.Describe(4, 12), Is.EqualTo("돌진 할퀴기 · Q 고속화"));
            Assert.That(ladder.TryNext(4, 20, out _, out _), Is.False, "다 열림");
            Assert.That(ladder.TryNext(2, 7, out string next, out int left), Is.True);
            Assert.That((next, left), Is.EqualTo(("돌진 할퀴기", 2)));
            Assert.That(ladder[2].Message, Is.EqualTo("돌진 할퀴기 열림"), "알림이 비면 '이름 열림'");
            Assert.That(ladder[3].Message, Is.EqualTo("고속화 열림 — Q"));
        }

        [Test]
        public void Dash_ConditionAndDistance()
        {
            MeleeDashSpec dash = Dash();
            float reach = 2.2f * 1.3f; // 3단계 = 범위 강화 포함 2.86 m
            Assert.That(dash.ShouldDash(2f, reach), Is.False, "평타 사거리 안이면 평타");
            Assert.That(dash.ShouldDash(3f, reach), Is.True);
            Assert.That(dash.ShouldDash(7f, reach), Is.True);
            Assert.That(dash.ShouldDash(7.1f, reach), Is.False, "너무 멀면 평타(헛손질)");
            Assert.That(dash.DistanceFor(3f), Is.EqualTo(4.5f), "적 뒤로 1.5 m 지나감");
            Assert.That(dash.DistanceFor(6.5f), Is.EqualTo(6f), "최대 6 m");
            Assert.That(dash.DurationFor(6f), Is.EqualTo(0.25f).Within(1e-5f), "24 m/s");
        }

        [Test]
        public void HasteClock_FadesDownHoldsAndComesBackSmoothly()
        {
            var clock = new HasteClock();
            HasteSpec haste = Haste();
            Assert.That(clock.WorldScale(0), Is.EqualTo(1f), "안 쓰면 1");
            clock.Start(10, haste);
            Assert.That(clock.IsActive(10), Is.True);
            Assert.That(clock.WorldScale(10), Is.EqualTo(1f).Within(1e-4f), "처음은 1에서");
            float mid = clock.WorldScale(10.1);
            Assert.That(mid, Is.LessThan(1f).And.GreaterThan(0.35f), "fadeIn 중간");
            Assert.That(clock.WorldScale(10.2), Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(clock.WorldScale(12.5), Is.EqualTo(0.35f).Within(1e-4f), "유지");
            Assert.That(clock.EffectWeight(12.5), Is.EqualTo(1f).Within(1e-4f));
            float closing = clock.WorldScale(14.7);
            Assert.That(closing, Is.GreaterThan(0.35f).And.LessThan(1f), "fadeOut 중");
            Assert.That(clock.WorldScale(14.99), Is.GreaterThan(closing), "끝으로 갈수록 1에 가까움");
            Assert.That(clock.Remaining(13), Is.EqualTo(2f).Within(1e-4f));
            Assert.That(clock.IsActive(15), Is.False);
            Assert.That(clock.WorldScale(15), Is.EqualTo(1f), "끝나면 1");

            clock.Start(20, haste);
            clock.Stop();
            Assert.That((clock.IsActive(21), clock.WorldScale(21), clock.EffectWeight(21)), Is.EqualTo((false, 1f, 0f)), "막히면 바로 1");
        }

        [Test]
        public void HasteCooldown_CountsFromUse()
        {
            var cooldown = new SkillCooldown();
            HasteSpec haste = Haste();
            Assert.That(cooldown.TryUse(0, haste.cooldown), Is.True);
            Assert.That(cooldown.TryUse(5, haste.cooldown), Is.False, "끝나도(5초) 아직 대기");
            Assert.That(cooldown.Remaining(5), Is.EqualTo(15f).Within(1e-4f));
            Assert.That(cooldown.TryUse(20, haste.cooldown), Is.True);
        }

        [Test]
        public void Ladder_RejectsBadTables()
        {
            Assert.That(() => new BeastMeleeLadder(new BeastStageSpec[0], Swift(), Reach(), Dash(), Haste()), Throws.ArgumentException);
            BeastStageSpec[] swapped = Stages();
            (swapped[0], swapped[1]) = (swapped[1], swapped[0]);
            Assert.That(() => new BeastMeleeLadder(swapped, Swift(), Reach(), Dash(), Haste()), Throws.ArgumentException, "순서 = 속도 · 범위 · 돌진 · 고속화");
            Assert.That(() => new BeastMeleeLadder(Stages(3, 3, 9, 12), Swift(), Reach(), Dash(), Haste()), Throws.ArgumentException, "단계마다 더 많이");
            Assert.That(() => new BeastMeleeLadder(Stages(0), Swift(), Reach(), Dash(), Haste()), Throws.InstanceOf<ArgumentOutOfRangeException>(), "Beast 1 이상");
            Assert.That(() => new BeastMeleeLadder(Stages(), new MeleeSwiftSpec { attackSpeed = 0.8f }, Reach(), Dash(), Haste()), Throws.InstanceOf<ArgumentOutOfRangeException>());
            MeleeDashSpec noSpeed = Dash(); noSpeed.speed = 0f;
            Assert.That(() => new BeastMeleeLadder(Stages(), Swift(), Reach(), noSpeed, Haste()), Throws.InstanceOf<ArgumentOutOfRangeException>());
            HasteSpec full = Haste(); full.worldScale = 1f;
            Assert.That(() => new BeastMeleeLadder(Stages(), Swift(), Reach(), Dash(), full), Throws.InstanceOf<ArgumentOutOfRangeException>(), "느려져야 함");
            HasteSpec shortCooldown = Haste(); shortCooldown.cooldown = 3f;
            Assert.That(() => new BeastMeleeLadder(Stages(), Swift(), Reach(), Dash(), shortCooldown), Throws.InstanceOf<ArgumentOutOfRangeException>(), "대기 ≥ 지속");
            HasteSpec longFades = Haste(); longFades.fadeIn = 3f; longFades.fadeOut = 3f;
            Assert.That(() => new BeastMeleeLadder(Stages(), Swift(), Reach(), Dash(), longFades), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void RewardsAndEvolutions_RaiseBeast_MeleeUpgradesStillMultiply()
        {
            BeastMeleeLadder ladder = Ladder();
            var stats = new RunStats(Seed, 0);
            stats.TakeReward(Rewards()[0]);
            stats.TakeReward(Rewards()[1]); // Beast 3
            Assert.That(ladder.StageFor(stats.Beast), Is.EqualTo(1), "보상 +1 · 희귀 +2 = 평타 가속");
            var tree = new EvolutionTree(new[] { new EvolutionNode("b", "B", "", Tendency.Beast, 2, new[] { new StatEffect(UpgradeStat.MeleeDamage, 10f) }) });
            stats.GainExperience(10, new LevelCurve(new[] { 10 }, 0, 5));
            Assert.That(stats.TakeEvolution(tree.Nodes[0], tree), Is.True);
            stats.TakeReward(Rewards()[0]); // 6
            Assert.That(ladder.StageFor(stats.Beast), Is.EqualTo(2), "진화 +2 · 보상 +1 = 범위 강화");
            Assert.That(stats.Upgrades.ScaleInt(UpgradeStat.MeleeDamage, 10), Is.EqualTo(19), "근접 피해 +20 +40 +10 +20 = 190% — 단계와 상관없이 곱해짐");
        }

        [Test]
        public void BothLadders_OpenTogether_WhenBeastAndHumanAreHigh()
        {
            BeastMeleeLadder beast = Ladder();
            HumanWeaponLadder human = LoadHumanLadder();
            var stats = new RunStats(Seed, 0);
            stats.TakeReward(Rewards()[3]);
            for (int i = 0; i < 6; i++) stats.TakeReward(Rewards()[1]); // Beast 12
            for (int i = 0; i < 12; i++) stats.TakeReward(Rewards()[2]); // Human 12
            Assert.That(BeastMeleeLadder.Has(beast.StageFor(stats.Beast), BeastStage.Haste), Is.True, "Q 고속화");
            Assert.That(human.MissileUnlocked(stats.Human, stats.Upgrades.Has(RewardUnlock.Pistol)), Is.True, "E 미사일 포");
        }

        [Test]
        public void RunSave_RecomputesStage_WithoutNewFormat_AndDebugBeastIsNotSaved()
        {
            BeastMeleeLadder ladder = Ladder();
            var session = new RunSession(Seed, 2);
            for (int i = 0; i < 3; i++) session.Stats.TakeReward(Rewards()[1]); // Beast 6
            session.Stats.TakeReward(Rewards()[0]); // 7
            session.Stats.DebugAddBeast(5); // 12 — 디버그는 저장에 안 남음
            session.Stats.DebugAddHuman(4);
            Assert.That(ladder.StageFor(session.Stats.Beast), Is.EqualTo(4));
            RunSaveData data = RunSaveRules.Capture(session, 3f);
            Assert.That((data.beast, data.human), Is.EqualTo((7, 0)), "디버그 Beast +5 · Human +4는 빼고 담음");
            Assert.That(data.version, Is.EqualTo(3), "형식 그대로 — 단계는 성향에서 다시 계산");
            RunSaveData read = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(data));
            Assert.That(RunSaveRules.TryRestore(read, Rewards(), 2, false, out RunSession back, out _, out string error), Is.True, error);
            Assert.That(back.Stats.Beast, Is.EqualTo(7));
            Assert.That(ladder.StageFor(back.Stats.Beast), Is.EqualTo(2), "이어 하기 = 범위 강화(디버그로 연 고속화는 빠짐)");

            Assert.That(session.Stats.Die("테스트", 1f), Is.True);
            session.Stats.DebugAddBeast(3);
            Assert.That(session.Stats.Beast, Is.EqualTo(12), "판이 끝나면 디버그도 안 쌓임");
            var next = new RunSession(Seed, 2);
            Assert.That(ladder.StageFor(next.Stats.Beast), Is.EqualTo(0), "새 판 = 맨손 평타 · Beast 0");
        }

        static HumanWeaponLadder LoadHumanLadder()
        {
            var table = AssetDatabase.LoadAssetAtPath<HumanWeaponTable>("Assets/Game/Data/HumanWeapons.asset");
            Assert.That(table, Is.Not.Null);
            return table.ToLadder();
        }

        [Test]
        public void BeastMeleeAsset_MatchesBalance()
        {
            var table = AssetDatabase.LoadAssetAtPath<BeastMeleeTable>("Assets/Game/Data/BeastMelee.asset");
            Assert.That(table, Is.Not.Null, "Tools/Game/Setup Weapons");
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/Game/Data/PlayerTuning.asset");
            Assert.That(tuning.beastMelee, Is.SameAs(table), "PlayerTuning.beastMelee");
            Assert.That(table.stages.Length, Is.EqualTo(4));
            Assert.That((table.stages[0].stage, table.stages[0].displayName, table.stages[0].beastRequired), Is.EqualTo((BeastStage.Swift, "평타 가속", 3)));
            Assert.That((table.stages[1].stage, table.stages[1].displayName, table.stages[1].beastRequired), Is.EqualTo((BeastStage.Reach, "범위 강화", 6)));
            Assert.That((table.stages[2].stage, table.stages[2].displayName, table.stages[2].beastRequired), Is.EqualTo((BeastStage.Dash, "돌진 할퀴기", 9)));
            Assert.That((table.stages[3].stage, table.stages[3].displayName, table.stages[3].beastRequired), Is.EqualTo((BeastStage.Haste, "고속화", 12)));
            Assert.That(table.stages[3].Message, Is.EqualTo("고속화 열림 — Q"));
            Assert.That(table.swift.attackSpeed, Is.EqualTo(1.4f));
            Assert.That((table.reach.rangeMultiplier, table.reach.angleBonus, table.reach.effectScaleMultiplier), Is.EqualTo((1.3f, 40f, 1.35f)));
            MeleeDashSpec dash = table.dash;
            Assert.That((dash.triggerRange, dash.coneAngle, dash.maxDistance, dash.overshoot, dash.speed, dash.sweepRadius, dash.damageMultiplier, dash.recovery),
                        Is.EqualTo((7f, 70f, 6f, 1.5f, 24f, 0.9f, 1f, 0.3f)));
            HasteSpec haste = table.haste;
            Assert.That((haste.displayName, haste.duration, haste.worldScale, haste.cooldown, haste.fadeIn, haste.fadeOut), Is.EqualTo(("고속화", 5f, 0.35f, 20f, 0.2f, 0.6f)));
            Assert.That(() => table.ToLadder(), Throws.Nothing);
            // 판 중후반: Human 총 단계(4 · 8 · 12)와 대칭으로 마지막 스킬은 같은 12
            var human = AssetDatabase.LoadAssetAtPath<HumanWeaponTable>("Assets/Game/Data/HumanWeapons.asset");
            Assert.That(table.stages[3].beastRequired, Is.EqualTo(human.missile.humanRequired), "Q 고속화 = E 미사일 포와 같은 12");
        }
    }
}
