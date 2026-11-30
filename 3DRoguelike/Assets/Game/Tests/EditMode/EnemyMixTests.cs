using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>적 구성(종 비중 · E 개체 비율 · 멧토끼 떼)과 방 배치. 표는 BALANCE.md 14번.</summary>
    public class EnemyMixTests
    {
        /// <summary>BALANCE.md 14번 = `Data/EnemyRoster.asset` 기본값.</summary>
        internal static EnemyMix BalanceMix()
        {
            return new EnemyMix(
                new[]
                {
                    new EnemySpeciesRule(EnemySpecies.Badger, 1, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.Boar, 2, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.Hare, 2, 3, 5, 1.5f),
                    new EnemySpeciesRule(EnemySpecies.Toad, 1, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.RaccoonDog, 2, 3, 5, 1.5f),
                    new EnemySpeciesRule(EnemySpecies.Fox, 1, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.Wolf, 2, 2, 3, 1.6f),
                    new EnemySpeciesRule(EnemySpecies.LeopardCat, 1, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.Marten, 1, 1, 2, 1.2f),
                    new EnemySpeciesRule(EnemySpecies.Goral, 2, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.Tiger, 3, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.Bear, 3, 1, 1, 0f),
                    new EnemySpeciesRule(EnemySpecies.Otter, 1, 1, 1, 0f),
                },
                new[]
                {
                    // 숲 던전 1(3-12, 결정 2026-11-30): 13종 ① 동물, ② Mutant 15%(길 위 포함). 앞 방은 돌진 4종 없음
                    new EnemyStage(ForestRooms, EnemyGrade.Animal, EnemyGrade.Mutant, 0.15f, 0.15f, ForestNear, 1, ForestRooms),
                    // 도시 던전(2026-11-27): 방은 너구리 · 여우 위주 + 멧돼지 · 두꺼비, 길 위는 너구리 · 여우만
                    new EnemyStage(new[] { (EnemySpecies.RaccoonDog, 2), (EnemySpecies.Fox, 3), (EnemySpecies.Boar, 1), (EnemySpecies.Toad, 1) }, 0.25f,
                        null, 0,
                        new[] { (EnemySpecies.RaccoonDog, 1), (EnemySpecies.Fox, 1) }),
                    new EnemyStage(new[] { (EnemySpecies.Badger, 2), (EnemySpecies.Hare, 1), (EnemySpecies.Boar, 2), (EnemySpecies.Toad, 2) }, 0.5f),
                });
        }

        internal static readonly (EnemySpecies, int)[] ForestRooms =
        {
            (EnemySpecies.Badger, 6), (EnemySpecies.Wolf, 4), (EnemySpecies.Fox, 4), (EnemySpecies.RaccoonDog, 4), (EnemySpecies.Hare, 4),
            (EnemySpecies.LeopardCat, 4), (EnemySpecies.Marten, 4), (EnemySpecies.Toad, 3), (EnemySpecies.Otter, 3),
            (EnemySpecies.Boar, 2), (EnemySpecies.Goral, 2), (EnemySpecies.Tiger, 1), (EnemySpecies.Bear, 1),
        };

        internal static readonly (EnemySpecies, int)[] ForestNear =
        {
            (EnemySpecies.Badger, 6), (EnemySpecies.Fox, 4), (EnemySpecies.RaccoonDog, 4), (EnemySpecies.Hare, 4),
            (EnemySpecies.LeopardCat, 4), (EnemySpecies.Marten, 4), (EnemySpecies.Wolf, 2), (EnemySpecies.Toad, 2), (EnemySpecies.Otter, 2),
        };

        static readonly EnemySpecies[] AllThirteen = (EnemySpecies[])Enum.GetValues(typeof(EnemySpecies));
        static readonly EnemySpecies[] Chargers = { EnemySpecies.Boar, EnemySpecies.Goral, EnemySpecies.Tiger, EnemySpecies.Bear };

        static IRandom Random(uint seed, int floor) => new RunRandom(new RunSeed(seed)).Create(RandomPurpose.Enemy, floor);

        /// <summary>방 4000개(자리 4) 분량을 뽑는다.</summary>
        static List<EnemyPick> ManyPicks(int stage, bool allowEvolved)
        {
            EnemyMix mix = BalanceMix();
            var all = new List<EnemyPick>();
            for (uint seed = 0; seed < 4000; seed++) all.AddRange(EnemyMixPlanner.Pick(mix, stage, 4, allowEvolved, Random(seed, stage)));
            return all;
        }

        static List<EnemyPick> ManyPicks(int stage, EnemyPlace place)
        {
            EnemyMix mix = BalanceMix();
            var all = new List<EnemyPick>();
            for (uint seed = 0; seed < 4000; seed++) all.AddRange(EnemyMixPlanner.Pick(mix, stage, place, 4, Random(seed, stage)));
            return all;
        }

        /// <summary>결정 2026-11-30(사용자) "숲에서는 각각 동물들 전부 출현하되 1단계 애들만 … 2단계도 간간히" — 던전 1 방 · 길 위 무리에 13종 모두, 오소리가 가장 자주.</summary>
        [TestCase(EnemyPlace.Room)]
        [TestCase(EnemyPlace.Road)]
        public void ForestStage_AllThirteenSpecies_BadgerMost(EnemyPlace place)
        {
            List<EnemyPick> picks = ManyPicks(0, place);

            Assert.That(picks.Select(p => p.Kind.Species).Distinct(), Is.EquivalentTo(AllThirteen));
            int badgers = picks.Count(p => p.Kind.Species == EnemySpecies.Badger);
            foreach (EnemySpecies other in AllThirteen.Where(s => s != EnemySpecies.Badger))
                Assert.That(badgers, Is.GreaterThan(picks.Count(p => p.Kind.Species == other)), $"오소리가 가장 자주 · {other}");
        }

        /// <summary>숲: ① 동물이 주로, ② Mutant가 약 15%(던전 방 · 길 위 모두), ③ E 개체는 없다.</summary>
        [TestCase(EnemyPlace.Room)]
        [TestCase(EnemyPlace.NearRoom)]
        [TestCase(EnemyPlace.Road)]
        public void ForestStage_AnimalsMostly_MutantAboutFifteenPercent(EnemyPlace place)
        {
            List<EnemyPick> picks = ManyPicks(0, place);
            float mutant = picks.Count(p => p.Kind.Grade == EnemyGrade.Mutant) / (float)picks.Count;

            Assert.That(picks.Any(p => p.Kind.Grade == EnemyGrade.Evolved), Is.False);
            Assert.That(picks.All(p => p.Kind.Grade == EnemyGrade.Animal || p.Kind.Grade == EnemyGrade.Mutant), Is.True);
            Assert.That(mutant, Is.EqualTo(0.15f).Within(0.03f), $"{mutant:0.000} of {picks.Count}");
        }

        /// <summary>호랑이 · 곰은 드물다(다른 어느 종보다 적게, 던전 방에서 뽑은 횟수 5% 아래).</summary>
        [Test]
        public void ForestStage_TigerAndBear_Rare()
        {
            List<EnemyPick> picks = ManyPicks(0, EnemyPlace.Room);
            foreach (EnemySpecies rare in new[] { EnemySpecies.Tiger, EnemySpecies.Bear })
            {
                int count = picks.Count(p => p.Kind.Species == rare);
                Assert.That(count, Is.GreaterThan(0), $"{rare}도 나온다");
                Assert.That(count / (float)picks.Count, Is.LessThan(0.05f), rare.ToString());
                foreach (EnemySpecies other in AllThirteen.Where(s => s != EnemySpecies.Tiger && s != EnemySpecies.Bear))
                    Assert.That(count, Is.LessThan(picks.Count(p => p.Kind.Species == other)), $"{rare} < {other}");
            }
        }

        /// <summary>숲 앞 방(시작 방에서 1): 돌진 4종(멧돼지 · 산양 · 호랑이 · 곰)은 없고 나머지 9종.</summary>
        [Test]
        public void ForestStage_NearRooms_NoChargers()
        {
            List<EnemyPick> picks = ManyPicks(0, EnemyPlace.NearRoom);

            Assert.That(picks.Select(p => p.Kind.Species).Distinct(), Is.EquivalentTo(AllThirteen.Except(Chargers)));
        }

        /// <summary>예전 생성자(E 개체 비율만) = ② 주로 · ③ 섞기 · 길 위 0 — 같은 난수면 같은 결과(도시 · 세 번째 단계 해시가 안 바뀜).</summary>
        [Test]
        public void OldStageConstructor_SameAsMutantMainEvolvedMix()
        {
            var weights = new[] { (EnemySpecies.Badger, 2), (EnemySpecies.Hare, 1), (EnemySpecies.Boar, 2), (EnemySpecies.Toad, 2) };
            var rules = BalanceMix();
            EnemyStage old = new EnemyStage(weights, 0.5f);
            EnemyStage general = new EnemyStage(weights, EnemyGrade.Mutant, EnemyGrade.Evolved, 0.5f, 0f, null, 0, null);
            Assert.That((old.MainGrade, old.MixGrade, old.MixChance, old.RoadMixChance), Is.EqualTo((EnemyGrade.Mutant, EnemyGrade.Evolved, 0.5f, 0f)));
            var specs = Enum.GetValues(typeof(EnemySpecies)).Cast<EnemySpecies>().Select(s => rules.Rule(s));
            var a = new EnemyMix(specs, new[] { old });
            var b = new EnemyMix(specs, new[] { general });
            foreach (EnemyPlace place in new[] { EnemyPlace.Room, EnemyPlace.Road })
            {
                for (uint seed = 0; seed < 100; seed++)
                {
                    Assert.That(string.Join(" ", EnemyMixPlanner.Pick(b, 0, place, 6, Random(seed, 0))),
                        Is.EqualTo(string.Join(" ", EnemyMixPlanner.Pick(a, 0, place, 6, Random(seed, 0)))), $"{place} seed {seed}");
                }
            }
        }

        [Test]
        public void GradeSteps_AnimalMutantEvolved()
        {
            Assert.That(EnemyGrades.Step(EnemyGrade.Animal), Is.EqualTo(1));
            Assert.That(EnemyGrades.Step(EnemyGrade.Mutant), Is.EqualTo(2));
            Assert.That(EnemyGrades.Step(EnemyGrade.Evolved), Is.EqualTo(3));
            Assert.That((int)EnemyGrade.Mutant, Is.EqualTo(0), "데이터에 남는 값은 바꾸지 않는다");
            Assert.That((int)EnemyGrade.Evolved, Is.EqualTo(1));
            Assert.That((int)EnemySpecies.Fox, Is.EqualTo(5));
            Assert.That((int)EnemySpecies.Otter, Is.EqualTo(12));
        }

        /// <summary>앞 방 · 길 위 비중을 따로 주지 않은 단계는 방 비중을 그대로 쓴다(같은 난수면 같은 결과).</summary>
        [Test]
        public void StageWithoutNearOrRoad_UsesRoomWeights()
        {
            EnemyMix mix = BalanceMix();
            EnemyStage stage = mix.Stage(2);

            Assert.That(stage.NearWeights, Is.SameAs(stage.Weights));
            Assert.That(stage.RoadWeights, Is.SameAs(stage.Weights));
            Assert.That(stage.RoomPlace(1), Is.EqualTo(EnemyPlace.Room));
            Assert.That(mix.Stage(0).RoomPlace(1), Is.EqualTo(EnemyPlace.NearRoom));
            Assert.That(mix.Stage(0).RoomPlace(2), Is.EqualTo(EnemyPlace.Room));
            for (uint seed = 0; seed < 50; seed++)
            {
                string room = string.Join(" ", EnemyMixPlanner.Pick(mix, 2, 5, false, Random(seed, 2)));
                string road = string.Join(" ", EnemyMixPlanner.Pick(mix, 2, EnemyPlace.Road, 5, Random(seed, 2)));
                Assert.That(road, Is.EqualTo(room), $"seed {seed}");
            }
        }

        /// <summary>던전 1 층 계획: 시작 방 바로 옆 방에는 돌진 4종(멧돼지 · 산양 · 호랑이 · 곰)이 없고, 그 뒤 방에는 나온다.</summary>
        [Test]
        public void Plan_Stage0_NearRoomsLight_FartherRoomsMixed()
        {
            EnemyMix mix = BalanceMix();
            int heavyFar = 0;
            for (uint seed = 0; seed < 200; seed++)
            {
                FloorLayout layout = FloorGeneratorTests.Generate(seed, 0);
                FloorEncounters encounters = EncounterPlanner.Plan(layout, EncounterPlannerTests.BalanceSettings(), mix, 0, Random(seed, 0));
                foreach (FloorRoom room in layout.Rooms)
                {
                    bool heavy = encounters.SpawnsFor(room.Id).Any(p => Chargers.Contains(p.Kind.Species));
                    if (room.DistanceFromStart <= 1) Assert.That(heavy, Is.False, $"seed {seed} room {room.Id}");
                    else if (heavy) heavyFar++;
                }
            }
            Assert.That(heavyFar, Is.GreaterThan(100), "먼 방에는 돌진 종이 섞인다");
        }

        /// <summary>도시 던전(단계 2) 방: 너구리 · 여우 위주, 멧돼지 · 두꺼비는 조금, 오소리 · 멧토끼는 없음(2026-11-27).</summary>
        [Test]
        public void CityStage_Rooms_CitySpeciesMost_SomeBoarAndToad()
        {
            List<EnemyPick> picks = ManyPicks(1, EnemyPlace.Room);

            Assert.That(picks.Select(p => p.Kind.Species).Distinct(),
                Is.EquivalentTo(new[] { EnemySpecies.RaccoonDog, EnemySpecies.Fox, EnemySpecies.Boar, EnemySpecies.Toad }));
            int city = picks.Count(p => p.Kind.Species == EnemySpecies.RaccoonDog || p.Kind.Species == EnemySpecies.Fox);
            Assert.That(city, Is.GreaterThan((picks.Count - city) * 2), "도시 종 위주(뽑힌 횟수, 무게 5 : 2)");
            Assert.That(picks.Any(p => p.Kind.Grade == EnemyGrade.Evolved), Is.True, "도시 던전은 E 개체도 나온다");
        }

        /// <summary>도시 길 위 무리: 너구리 · 여우 Mutant만.</summary>
        [Test]
        public void CityStage_Road_OnlyRaccoonDogAndFox_Mutant()
        {
            List<EnemyPick> picks = ManyPicks(1, EnemyPlace.Road);

            Assert.That(picks.Select(p => p.Kind.Species).Distinct(), Is.EquivalentTo(new[] { EnemySpecies.RaccoonDog, EnemySpecies.Fox }));
            Assert.That(picks.All(p => p.Kind.Grade == EnemyGrade.Mutant), Is.True);
        }

        /// <summary>너구리는 3~5마리 떼, 여우는 한 마리.</summary>
        [Test]
        public void RaccoonDogComesInPacksOfThreeToFive_FoxAlone()
        {
            List<EnemyPick> picks = ManyPicks(1, allowEvolved: true);
            var packs = picks.Where(p => p.Kind.Species == EnemySpecies.RaccoonDog).Select(p => p.GroupSize).ToList();

            Assert.That(packs.Distinct(), Is.EquivalentTo(new[] { 3, 4, 5 }));
            Assert.That(picks.Where(p => p.Kind.Species == EnemySpecies.Fox).Select(p => p.GroupSize), Is.All.EqualTo(1));
        }

        /// <summary>도시(단계 2) 표는 이번에 안 바꿈(3-12 1차): 새 종 · ① 동물이 어디에도 없다.</summary>
        [TestCase(EnemyPlace.Room)]
        [TestCase(EnemyPlace.Road)]
        public void CityStage_Unchanged_NoNewSpeciesNoAnimals(EnemyPlace place)
        {
            List<EnemyPick> picks = ManyPicks(1, place);
            Assert.That(picks.Any(p => (int)p.Kind.Species > (int)EnemySpecies.Fox), Is.False);
            Assert.That(picks.Any(p => p.Kind.Grade == EnemyGrade.Animal), Is.False);
        }

        [TestCase(2)]
        public void LaterStages_AllFourSpeciesAppear(int stage)
        {
            List<EnemyPick> picks = ManyPicks(stage, allowEvolved: true);

            Assert.That(picks.Select(p => p.Kind.Species).Distinct(),
                Is.EquivalentTo(new[] { EnemySpecies.Badger, EnemySpecies.Boar, EnemySpecies.Hare, EnemySpecies.Toad }));
        }

        [TestCase(0, 0f)]
        [TestCase(1, 0.25f)]
        [TestCase(2, 0.5f)]
        public void EvolvedShare_MatchesStage(int stage, float expected)
        {
            List<EnemyPick> picks = ManyPicks(stage, allowEvolved: true);
            float share = picks.Count(p => p.Kind.Grade == EnemyGrade.Evolved) / (float)picks.Count;

            Assert.That(share, Is.EqualTo(expected).Within(0.03f), $"{share:0.000} of {picks.Count}");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void RoadGroups_AreMutantOnly(int stage)
        {
            Assert.That(ManyPicks(stage, allowEvolved: false).Any(p => p.Kind.Grade == EnemyGrade.Evolved), Is.False);
        }

        [Test]
        public void HareComesInSwarmsOfThreeToFive_OthersAlone()
        {
            List<EnemyPick> picks = ManyPicks(2, allowEvolved: true);
            var hareSizes = picks.Where(p => p.Kind.Species == EnemySpecies.Hare).Select(p => p.GroupSize).ToList();

            Assert.That(hareSizes, Is.Not.Empty);
            Assert.That(hareSizes, Is.All.InRange(3, 5));
            Assert.That(hareSizes.Distinct(), Is.EquivalentTo(new[] { 3, 4, 5 }));
            Assert.That(picks.Where(p => p.Kind.Species != EnemySpecies.Hare).Select(p => p.GroupSize), Is.All.EqualTo(1));
        }

        [Test]
        public void SlotsAreUsedUp_BecauseBadgerAlwaysFits()
        {
            EnemyMix mix = BalanceMix();
            for (int stage = 0; stage < 3; stage++)
            {
                for (int slots = 0; slots <= 8; slots++)
                {
                    for (uint seed = 0; seed < 200; seed++)
                    {
                        List<EnemyPick> picks = EnemyMixPlanner.Pick(mix, stage, slots, true, Random(seed, stage));
                        Assert.That(picks.Sum(p => mix.Rule(p.Kind.Species).Slots), Is.EqualTo(slots), $"stage {stage} slots {slots} seed {seed}");
                    }
                }
            }
        }

        [Test]
        public void SameRandom_GivesSamePicks()
        {
            string Describe(uint seed) => string.Join(" ", EnemyMixPlanner.Pick(BalanceMix(), 2, 7, true, Random(seed, 2)));

            Assert.That(Describe(42u), Is.EqualTo(Describe(42u)));
            Assert.That(Enumerable.Range(0, 20).Select(i => Describe((uint)i)).Distinct().Count(), Is.GreaterThan(1));
        }

        [Test]
        public void SingleSpecies_DrawsNoRandom()
        {
            IRandom used = Random(7u, 0);
            List<EnemyPick> picks = EnemyMixPlanner.Pick(EnemyMix.Single(EnemySpecies.Badger), 0, 5, true, used);

            Assert.That(picks.Count, Is.EqualTo(5));
            Assert.That(picks, Is.All.Matches<EnemyPick>(p => p.Kind.Equals(new EnemyKind(EnemySpecies.Badger, EnemyGrade.Mutant)) && p.GroupSize == 1));
            // 수열을 하나도 쓰지 않았다 → 종 구성 이전의 자리 계획과 같은 수열
            Assert.That(used.NextUInt(), Is.EqualTo(Random(7u, 0).NextUInt()));
        }

        [Test]
        public void StageBeyondTable_UsesLastStage()
        {
            EnemyMix mix = BalanceMix();

            Assert.That(mix.Stage(5), Is.SameAs(mix.Stage(2)));
            Assert.That(mix.Stage(-1), Is.SameAs(mix.Stage(0)));
        }

        [Test]
        public void GroupOffsets_RingAroundCenter()
        {
            Assert.That(EnemyMixPlanner.GroupOffsets(1, 1.5f, 0f), Is.EqualTo(new[] { (0f, 0f) }));
            foreach ((float x, float z) in EnemyMixPlanner.GroupOffsets(4, 1.5f, 0.3f))
            {
                Assert.That(Math.Sqrt(x * x + z * z), Is.EqualTo(1.5).Within(0.0001));
            }
        }

        [Test]
        public void Plan_WithMix_GroupsShareKind_SlotsInRange_InsideRoom()
        {
            EnemyMix mix = BalanceMix();
            int evolvedGroups = 0, groups = 0;
            for (uint seed = 0; seed < 200; seed++)
            {
                FloorLayout layout = FloorGeneratorTests.Generate(seed, 2);
                FloorEncounters encounters = EncounterPlanner.Plan(layout, EncounterPlannerTests.BalanceSettings(), mix, 2, Random(seed, 2));
                foreach (FloorRoom room in layout.Rooms)
                {
                    IReadOnlyList<SpawnPoint> points = encounters.SpawnsFor(room.Id);
                    if (room.Kind == RoomKind.Start || room.Kind == RoomKind.Treasure)
                    {
                        Assert.That(points.Count, Is.EqualTo(0));
                        continue;
                    }
                    var byGroup = points.GroupBy(p => p.Group).ToList();
                    int slots = 0;
                    foreach (IGrouping<int, SpawnPoint> group in byGroup)
                    {
                        Assert.That(group.Select(p => p.Kind).Distinct().Count(), Is.EqualTo(1), "한 떼는 같은 종 · 모습");
                        EnemyKind kind = group.First().Kind;
                        EnemySpeciesRule rule = mix.Rule(kind.Species);
                        Assert.That(group.Count(), Is.InRange(rule.GroupMin, rule.GroupMax));
                        slots += rule.Slots;
                        groups++;
                        if (kind.Grade == EnemyGrade.Evolved) evolvedGroups++;
                    }
                    int extra = room.Width * room.Height - 1;
                    Assert.That(slots, Is.InRange(2 + extra, 4 + extra), $"room {room.Id}");

                    (float centerX, float centerZ) = FloorSpace.RoomCenter(layout, 24f, room);
                    foreach (SpawnPoint point in points)
                    {
                        Assert.That(Math.Abs(point.X - centerX), Is.LessThanOrEqualTo(room.Width * 12f - 4f + 0.001f));
                        Assert.That(Math.Abs(point.Z - centerZ), Is.LessThanOrEqualTo(room.Height * 12f - 4f + 0.001f));
                    }
                }
            }
            Assert.That(evolvedGroups / (float)groups, Is.EqualTo(0.5f).Within(0.05f), "던전 3은 E 개체 약 50%");
        }

        [Test]
        public void Settings_RejectBadValues()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemySpeciesRule(EnemySpecies.Hare, 0, 3, 5, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemySpeciesRule(EnemySpecies.Hare, 2, 5, 3, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStage(new[] { (EnemySpecies.Badger, 1) }, 1.5f));
            Assert.Throws<ArgumentException>(() => new EnemyStage(new[] { (EnemySpecies.Badger, 0) }, 0f));
            Assert.Throws<ArgumentException>(() => new EnemyMix(
                new[] { new EnemySpeciesRule(EnemySpecies.Badger, 1, 1, 1, 0f) },
                new[] { new EnemyStage(new[] { (EnemySpecies.Toad, 1) }, 0f) }));
            Assert.Throws<ArgumentException>(() => new EnemyMix(new[] { new EnemySpeciesRule(EnemySpecies.Badger, 1, 1, 1, 0f) }, new EnemyStage[0]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStage(new[] { (EnemySpecies.Badger, 1) }, 0f, null, -1, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStage(new[] { (EnemySpecies.Badger, 1) }, EnemyGrade.Animal, EnemyGrade.Mutant, 0.1f, 1.2f, null, 0, null));
            Assert.Throws<ArgumentException>(() => new EnemyStage(new[] { (EnemySpecies.Badger, 1) }, 0f, new[] { (EnemySpecies.Badger, 0) }, 1, null));
            Assert.Throws<ArgumentException>(() => new EnemyMix(
                new[] { new EnemySpeciesRule(EnemySpecies.Badger, 1, 1, 1, 0f) },
                new[] { new EnemyStage(new[] { (EnemySpecies.Badger, 1) }, 0f, null, 0, new[] { (EnemySpecies.Toad, 1) }) }), "길 위 비중의 종도 규칙이 있어야");
        }
    }
}
