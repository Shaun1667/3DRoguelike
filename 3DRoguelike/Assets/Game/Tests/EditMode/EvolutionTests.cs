using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// 판 안 경험치 · 레벨 · 진화 트리: 곡선, 레벨업 몫, 트리 검사 · 열림, 선택지(두 갈래 · 같은 시드 같음 · 다른 난수 그대로),
    /// 고르면 성향 · 강화, 판이 끝나면 안 쌓임, 판 저장 형식 3 왕복 · 형식 2 읽기 · 잘못된 저장 거절, 표 값(BALANCE 18번).
    /// </summary>
    public class EvolutionTests
    {
        static readonly RunSeed Seed = new RunSeed(0xC0FFEEu);

        static LevelCurve Curve() => new LevelCurve(new[] { 10, 15, 20 }, 5, 10);

        static EvolutionTree Tree() => new EvolutionTree(new[]
        {
            new EvolutionNode("b1", "B1", "", Tendency.Beast, 1, new[] { new StatEffect(UpgradeStat.MeleeDamage, 10f) }),
            new EvolutionNode("b2", "B2", "", Tendency.Beast, 2, new[] { new StatEffect(UpgradeStat.MeleeDamage, 15f) }, requires: "b1"),
            new EvolutionNode("b3", "B3", "", Tendency.Beast, 1, new[] { new StatEffect(UpgradeStat.MoveSpeed, 5f) }),
            new EvolutionNode("h1", "H1", "", Tendency.Human, 1, new[] { new StatEffect(UpgradeStat.PistolDamage, 10f) }, requiresUnlock: RewardUnlock.Pistol),
            new EvolutionNode("h2", "H2", "", Tendency.Human, 1, new[] { new StatEffect(UpgradeStat.HealOnRoomClear, 5f) }),
            new EvolutionNode("x", "X", "", Tendency.Human, 1, comingLater: true),
        });

        static List<RewardDefinition> Rewards() => new List<RewardDefinition>
        {
            new RewardDefinition("c0", "C0", "", Tendency.Beast, 1, RewardRarity.Common, new[] { new StatEffect(UpgradeStat.MeleeDamage, 20f) }),
            new RewardDefinition("weapon_pistol", "권총", "", Tendency.Human, 0, RewardRarity.Common, unlock: RewardUnlock.Pistol, guaranteeFromDungeon: 0),
        };

        [Test]
        public void Curve_CostsTotalsAndLevels()
        {
            LevelCurve curve = Curve();
            Assert.That(new[] { curve.CostTo(2), curve.CostTo(3), curve.CostTo(4), curve.CostTo(5), curve.CostTo(6) }, Is.EqualTo(new[] { 10, 15, 20, 25, 30 }), "표 뒤로 +5씩");
            Assert.That(curve.TotalFor(1), Is.EqualTo(0));
            Assert.That(curve.TotalFor(4), Is.EqualTo(45));
            Assert.That(curve.LevelFor(0), Is.EqualTo(1));
            Assert.That(curve.LevelFor(9), Is.EqualTo(1));
            Assert.That(curve.LevelFor(10), Is.EqualTo(2));
            Assert.That(curve.LevelFor(44), Is.EqualTo(3));
            Assert.That(curve.LevelFor(45), Is.EqualTo(4));
            Assert.That(curve.LevelFor(100000), Is.EqualTo(10), "최대 레벨");
            Assert.That(() => new LevelCurve(new int[0], 0, 5), Throws.ArgumentException);
            Assert.That(() => new LevelCurve(new[] { 0 }, 0, 5), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void GainExperience_LevelsUpAndOwesPicks_OnlyWhilePlaying()
        {
            var stats = new RunStats(Seed, 0);
            Assert.That(stats.GainExperience(9, Curve()), Is.EqualTo(0));
            Assert.That(stats.Level.Level, Is.EqualTo(1));
            Assert.That(stats.GainExperience(40, Curve()), Is.EqualTo(3), "한 번에 여러 레벨(49 → 레벨 4)");
            Assert.That(stats.Level.Experience, Is.EqualTo(49));
            Assert.That(stats.Level.PendingPicks, Is.EqualTo(3));
            Assert.That(stats.Level.MissingForNext(Curve()), Is.EqualTo(70 - 49));

            stats.Die("곰", 1f);
            Assert.That(stats.GainExperience(100, Curve()), Is.EqualTo(0), "판이 끝나면 쌓이지 않음");
            Assert.That(stats.Level.Experience, Is.EqualTo(49));
        }

        [Test]
        public void NewRun_StartsAtLevelOne()
        {
            var session = new RunSession(Seed, 2);
            Assert.That(session.Stats.Level.Level, Is.EqualTo(1));
            Assert.That(session.Stats.Level.Experience, Is.EqualTo(0));
            Assert.That(session.Stats.Level.Evolutions, Is.Empty, "판마다 새로 — 죽고 재생하면 처음부터");
        }

        [Test]
        public void Tree_RejectsDuplicatesUnknownRequirementsAndLoops()
        {
            Assert.That(() => new EvolutionTree(new[] { new EvolutionNode("a", "", "", Tendency.Beast, 1), new EvolutionNode("a", "", "", Tendency.Beast, 1) }), Throws.ArgumentException);
            Assert.That(() => new EvolutionTree(new[] { new EvolutionNode("a", "", "", Tendency.Beast, 1, requires: "zz") }), Throws.ArgumentException);
            Assert.That(() => new EvolutionTree(new[]
            {
                new EvolutionNode("a", "", "", Tendency.Beast, 1, requires: "b"),
                new EvolutionNode("b", "", "", Tendency.Beast, 1, requires: "a"),
            }), Throws.ArgumentException);
            EvolutionTree tree = Tree();
            tree.TryGet("b2", out EvolutionNode b2);
            Assert.That(tree.Depth(b2), Is.EqualTo(2));
            Assert.That(tree.Children("b1").Select(n => n.Id), Is.EqualTo(new[] { "b2" }));
        }

        [Test]
        public void Available_FollowsRequirementsUnlocksAndComingLater()
        {
            EvolutionTree tree = Tree();
            var sheet = new UpgradeSheet();
            Assert.That(tree.Available(new string[0], sheet).Select(n => n.Id), Is.EqualTo(new[] { "b1", "b3", "h2" }), "앞 노드 · 권총 · 준비 중");
            sheet.SetUnlocked(RewardUnlock.Pistol, true);
            Assert.That(tree.Available(new[] { "b1" }, sheet).Select(n => n.Id), Is.EqualTo(new[] { "b2", "b3", "h1", "h2" }), "b1을 고르면 b2가 열림");
        }

        [Test]
        public void Offer_OnePerBranchFirst_NoDuplicates_SameSeedSameOffer()
        {
            EvolutionTree tree = Tree();
            var sheet = new UpgradeSheet();
            sheet.SetUnlocked(RewardUnlock.Pistol, true);
            for (int level = 2; level < 30; level++)
            {
                List<EvolutionNode> a = EvolutionPlanner.Offer(tree, new string[0], sheet, 3, new RunRandom(Seed).Create(RandomPurpose.Evolution, level));
                List<EvolutionNode> b = EvolutionPlanner.Offer(tree, new string[0], sheet, 3, new RunRandom(Seed).Create(RandomPurpose.Evolution, level));
                Assert.That(a.Select(n => n.Id), Is.EqualTo(b.Select(n => n.Id)), "같은 시드 · 레벨 = 같은 선택지");
                Assert.That(a.Count, Is.EqualTo(3));
                Assert.That(a.Select(n => n.Id).Distinct().Count(), Is.EqualTo(3));
                Assert.That(a[0].Branch, Is.EqualTo(Tendency.Beast));
                Assert.That(a[1].Branch, Is.EqualTo(Tendency.Human), "두 갈래 하나씩 먼저");
            }
            // 한 갈래만 남으면 그 갈래에서만, 모자라면 있는 만큼
            List<EvolutionNode> few = EvolutionPlanner.Offer(tree, new[] { "b1", "b2", "b3" }, new UpgradeSheet(), 3, new RunRandom(Seed).Create(RandomPurpose.Evolution, 5));
            Assert.That(few.Select(n => n.Id), Is.EqualTo(new[] { "h2" }));
            Assert.That(EvolutionPlanner.Offer(tree, new[] { "b1", "b2", "b3", "h2" }, new UpgradeSheet(), 3, new RunRandom(Seed).Create(RandomPurpose.Evolution, 6)), Is.Empty);
        }

        [Test]
        public void EvolutionRandom_IsItsOwnPurpose()
        {
            // 진화 난수는 따로 — 같은 판에서 맵 · 보상 · 적 수열이 진화를 고른 것과 무관하게 같다
            var run = new RunRandom(Seed);
            uint map = run.Create(RandomPurpose.Map, 0).NextUInt();
            uint reward = run.Create(RandomPurpose.Reward, 0).NextUInt();
            IRandom evolution = run.Create(RandomPurpose.Evolution, 2);
            for (int i = 0; i < 100; i++) evolution.NextUInt();
            Assert.That(run.Create(RandomPurpose.Map, 0).NextUInt(), Is.EqualTo(map));
            Assert.That(run.Create(RandomPurpose.Reward, 0).NextUInt(), Is.EqualTo(reward));
            Assert.That(run.Create(RandomPurpose.Evolution, 2).NextUInt(), Is.Not.EqualTo(map));
        }

        [Test]
        public void TakeEvolution_RaisesTendencyAndUpgrades_NeedsPickAndOpenNode()
        {
            EvolutionTree tree = Tree();
            tree.TryGet("b1", out EvolutionNode b1);
            tree.TryGet("b2", out EvolutionNode b2);
            tree.TryGet("h2", out EvolutionNode h2);
            var stats = new RunStats(Seed, 0);
            Assert.That(stats.TakeEvolution(b1, tree), Is.False, "레벨업 몫이 없음");
            stats.GainExperience(45, Curve()); // 레벨 4, 몫 3
            Assert.That(stats.TakeEvolution(b2, tree), Is.False, "앞 노드를 안 고름");
            Assert.That(stats.TakeEvolution(b1, tree), Is.True);
            Assert.That(stats.TakeEvolution(b1, tree), Is.False, "같은 노드 두 번 안 됨");
            Assert.That(stats.TakeEvolution(b2, tree), Is.True, "이제 열림");
            Assert.That(stats.TakeEvolution(h2, tree), Is.True);
            Assert.That(stats.Level.PendingPicks, Is.EqualTo(0));
            Assert.That(stats.Beast, Is.EqualTo(3));
            Assert.That(stats.Human, Is.EqualTo(1));
            Assert.That(stats.Upgrades.Bonus(UpgradeStat.MeleeDamage), Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(stats.Upgrades.Bonus(UpgradeStat.HealOnRoomClear), Is.EqualTo(0.05f).Within(1e-5f));
            Assert.That(stats.RewardsTaken, Is.Empty, "진화는 보상 기록과 따로");

            stats.GainExperience(25, Curve()); // 70 → 레벨 5
            Assert.That(stats.Level.PendingPicks, Is.EqualTo(1));
            Assert.That(stats.Level.SkipPick(), Is.True);
            Assert.That(stats.Level.PendingPicks, Is.EqualTo(0));
            Assert.That(stats.Level.SkipPick(), Is.False);
        }

        static RunSession LeveledSession(EvolutionTree tree)
        {
            var session = new RunSession(Seed, 2);
            session.Stats.TakeReward(Rewards()[0]);
            session.Stats.TakeReward(Rewards()[1]);
            session.Stats.GainExperience(50, Curve()); // 레벨 4
            tree.TryGet("b1", out EvolutionNode b1);
            tree.TryGet("b2", out EvolutionNode b2);
            Assert.That(session.Stats.TakeEvolution(b1, tree), Is.True);
            Assert.That(session.Stats.TakeEvolution(b2, tree), Is.True);
            return session;
        }

        [Test]
        public void RunSave_Format3_RoundTripKeepsLevelAndEvolutions()
        {
            EvolutionTree tree = Tree();
            RunSession session = LeveledSession(tree);
            RunSaveData data = RunSaveRules.Capture(session, 4f);
            Assert.That(data.version, Is.EqualTo(3));
            Assert.That((data.experience, data.level, data.evolutionsSkipped), Is.EqualTo((50, 4, 0)));
            Assert.That(data.evolutions, Is.EqualTo(new[] { "b1", "b2" }));

            RunSaveData read = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(data));
            Assert.That(RunSaveRules.TryRestore(read, Rewards(), 2, false, out RunSession back, out _, out string error, null, tree), Is.True, error);
            Assert.That(JsonUtility.ToJson(RunSaveRules.Capture(back, 4f)), Is.EqualTo(JsonUtility.ToJson(data)), "왕복 = 같은 글자");
            Assert.That(back.Stats.Level.Level, Is.EqualTo(4));
            Assert.That(back.Stats.Level.PendingPicks, Is.EqualTo(1), "못 고른 몫도 이어짐");
            Assert.That(back.Stats.Beast, Is.EqualTo(1 + 1 + 2));
            Assert.That(back.Stats.Upgrades.Bonus(UpgradeStat.MeleeDamage), Is.EqualTo(0.45f).Within(1e-5f), "보상 20 + 진화 10 + 15");

            Assert.That(RunSaveRules.TryRestore(JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(data)), Rewards(), 2, false, out _, out _, out string noTree), Is.False, "진화 표 없이 진화가 있는 저장");
            Assert.That(noTree, Does.Contain("b1"));
        }

        [Test]
        public void RunSave_ReadsFormat2_AsLevelOne()
        {
            var session = new RunSession(Seed, 2);
            session.Stats.TakeReward(Rewards()[0]);
            string json = JsonUtility.ToJson(RunSaveRules.Capture(session, 1f));
            // 형식 2 파일: 레벨 칸이 없다
            string v2 = json.Replace($"\"version\":{RunSaveRules.FormatVersion}", "\"version\":2");
            int cut = v2.IndexOf(",\"experience\"", StringComparison.Ordinal);
            Assert.That(cut, Is.GreaterThan(0));
            v2 = v2.Substring(0, cut) + "}";
            Assert.That(v2, Does.Contain("\"version\":2").And.Not.Contain("experience").And.Not.Contain("evolutions"));
            RunSaveData read = JsonUtility.FromJson<RunSaveData>(v2);
            read.level = 0; // 칸이 없던 파일이 어떤 기본값으로 읽혀도 형식 2는 레벨 칸을 보지 않는다
            Assert.That(RunSaveRules.TryRestore(read, Rewards(), 2, false, out RunSession back, out _, out string error, null, Tree()), Is.True, error);
            Assert.That(back.Stats.Level.Level, Is.EqualTo(1));
            Assert.That(back.Stats.Level.Experience, Is.EqualTo(0));
            Assert.That(back.Stats.Beast, Is.EqualTo(1));
            Assert.That(RunSaveRules.Capture(back, 1f).version, Is.EqualTo(3), "다시 저장하면 형식 3");
        }

        [Test]
        public void RunSave_RejectsBadLevelData()
        {
            EvolutionTree tree = Tree();
            RunSaveData Good() => RunSaveRules.Capture(LeveledSession(tree), 2f);
            void Rejected(Action<RunSaveData> breakIt, string why)
            {
                RunSaveData data = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(Good()));
                breakIt(data);
                Assert.That(RunSaveRules.TryRestore(data, Rewards(), 2, false, out RunSession session, out _, out string error, null, tree), Is.False, why);
                Assert.That(session, Is.Null);
                Assert.That(error, Is.Not.Empty);
            }
            Rejected(d => d.evolutions = new[] { "b2", "b1" }, "앞 노드보다 먼저 고름");
            Rejected(d => d.evolutions = new[] { "b1", "b1" }, "같은 진화 두 번");
            Rejected(d => d.evolutions = new[] { "nope" }, "모르는 진화");
            Rejected(d => d.level = 2, "레벨업보다 진화가 많음");
            Rejected(d => d.level = 0, "레벨 0");
            Rejected(d => d.experience = -1, "경험치 음수");
            Rejected(d => d.beast = 1, "성향이 보상 + 진화와 다름");
        }

        [Test]
        public void EvolutionAsset_MatchesBalance()
        {
            var asset = AssetDatabase.LoadAssetAtPath<EvolutionTable>("Assets/Game/Data/EvolutionTree.asset");
            Assert.That(asset, Is.Not.Null);
            LevelCurve curve = asset.ToCurve();
            Assert.That(curve.Costs, Is.EqualTo(new[] { 10, 15, 20, 25, 30, 35, 40, 45, 50, 55 }));
            Assert.That((curve.ExtraPerLevel, curve.MaxLevel, asset.choices), Is.EqualTo((5, 30, 3)));
            Assert.That(curve.TotalFor(11), Is.EqualTo(325));

            EvolutionTree tree = asset.ToTree();
            Assert.That(tree.Count, Is.EqualTo(16));
            Assert.That(tree.Nodes.Count(n => n.Branch == Tendency.Beast), Is.EqualTo(8));
            Assert.That(tree.Nodes.Count(n => n.Branch == Tendency.Human), Is.EqualTo(8));
            foreach (EvolutionNode node in tree.Nodes)
            {
                int depth = tree.Depth(node);
                Assert.That(node.Amount, Is.EqualTo(depth >= 3 ? 2 : 1), $"{node.Id}: 1 · 2단계 +1, 3단계 +2");
                Assert.That(node.Effects.Count, Is.GreaterThan(0), node.Id);
                Assert.That(node.Effects.Max(e => e.percent), Is.LessThanOrEqualTo(20f), $"{node.Id}: 보상(일반 +20%)보다 크지 않게");
                Assert.That(node.Id, Does.StartWith("evo_"), "성장 트리(meta_) · 보상 id와 겹치지 않게");
            }
            // 권총 전에도 두 갈래 모두 고를 것이 있다(첫 레벨업은 숲 길 위 맨몸일 때)
            var bare = new UpgradeSheet();
            Assert.That(tree.Available(new string[0], bare).Any(n => n.Branch == Tendency.Human), Is.True);
            Assert.That(tree.Available(new string[0], bare).Any(n => n.RequiresUnlock == RewardUnlock.Pistol), Is.False);

            var world = AssetDatabase.LoadAssetAtPath<WorldTuning>("Assets/Game/Data/WorldTuning.asset");
            Assert.That(world.evolution, Is.SameAs(asset), "WorldTuning이 진화 표를 잇는다");
        }

        [Test]
        public void EnemyAndBossExperience_MatchesBalance()
        {
            void Expect(string path, int mutant, int evolved)
            {
                var tuning = AssetDatabase.LoadAssetAtPath<EnemyTuning>(path);
                Assert.That(tuning, Is.Not.Null, path);
                Assert.That((tuning.ExperienceFor(EnemyGrade.Mutant), tuning.ExperienceFor(EnemyGrade.Evolved)), Is.EqualTo((mutant, evolved)), path);
            }
            Expect("Assets/Game/Data/Enemies/BadgerTuning.asset", 2, 4);
            Expect("Assets/Game/Data/Enemies/BoarTuning.asset", 4, 7);
            Expect("Assets/Game/Data/Enemies/HareTuning.asset", 1, 2);
            Expect("Assets/Game/Data/Enemies/ToadTuning.asset", 3, 5);
            Expect("Assets/Game/Data/Enemies/RaccoonDogTuning.asset", 1, 2);
            Expect("Assets/Game/Data/Enemies/FoxTuning.asset", 2, 4);
            Assert.That(AssetDatabase.LoadAssetAtPath<BossTuning>("Assets/Game/Data/Bosses/BearBossTuning.asset").experience, Is.EqualTo(40));
            Assert.That(AssetDatabase.LoadAssetAtPath<BossTuning>("Assets/Game/Data/Bosses/MagpieBossTuning.asset").experience, Is.EqualTo(50));
        }
    }
}
