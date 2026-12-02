using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 숲 적 구성 표(`Data/EnemyRoster.asset`, BALANCE.md 14번): 종마다 프리팹(Mutant · E 개체) · 떼 크기 · 차지하는 자리,
    /// 단계(던전 순서)마다 종 비중 · E 개체 비율. 결정 2026-11-16(사용자): 단계별로 늘리기 — 던전 1까지 오소리 위주 + 멧토끼 떼, 던전 2부터 멧돼지 · 두꺼비.
    /// 결정 2026-11-25(사용자): 던전 1 방에도 멧돼지 · 두꺼비(시작 방 바로 옆 앞 방 · 길 위 무리는 오소리 · 멧토끼 그대로).
    /// 길 위 무리는 그 앞 던전의 단계를 쓰되 Mutant만(roadWeights가 있으면 그 비중). 새 종 = species에 한 줄 + 단계마다 무게. 프리팹 칸은 `Tools/Game/Setup Test Room`이 채운다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Enemy Roster")]
    public sealed class EnemyRoster : ScriptableObject
    {
        [Serializable]
        public struct SpeciesEntry
        {
            public EnemySpecies species;
            [Tooltip("② Mutant. 새 종(② 모델 없음)은 같은 행동 기존 종의 ②로 대신한다(EnemySetup)")]
            public GameObject mutantPrefab;
            [Tooltip("③ E 개체. 새 종은 같은 행동 기존 종의 ③")]
            public GameObject evolvedPrefab;
            [Tooltip("① 동물(3-12). 비면 ②")]
            public GameObject animalPrefab;
            [Tooltip("⑤ 수트 사격병(3-14). 비면 ②. 제 ⑤ 모델이 있는 종(늑대 · 곰 · 호랑이 · 멧돼지 · 여우)은 제 경비병, 그 밖의 종은 Evolution 경비병(늑대 ⑤)이 대신한다(SuitShooterSetup.Suits)")]
            public GameObject suitPrefab;
            [Tooltip("한 번 뽑히면 방 적 수(자리)에서 이만큼 쓴다")]
            [Min(1)] public int slots;
            [Tooltip("한 번 뽑히면 나오는 마릿수(떼) 최소 · 최대")]
            [Min(1)] public int groupMin;
            [Min(1)] public int groupMax;
            [Tooltip("떼가 둘러서는 반지름(m)")]
            [Min(0f)] public float groupSpread;
        }

        [Serializable]
        public struct Weight
        {
            public EnemySpecies species;
            [Min(0)] public int weight;
        }

        [Serializable]
        public struct Stage
        {
            public string name;
            [Tooltip("주로 나오는 모습(숲 = ① Animal, 도시 = ② Mutant)")]
            public EnemyGrade mainGrade;
            [Tooltip("간간히 섞이는 모습(숲 = ② Mutant, 도시 = ③ Evolved)")]
            public EnemyGrade mixGrade;
            [Tooltip("던전 방에서 한 번 뽑을 때 mixGrade일 확률(떼는 다 같이). 예전 이름 evolvedChance")]
            [Range(0f, 1f)] public float evolvedChance;
            [Tooltip("길 위 무리에서 mixGrade일 확률(도시 = 0: 길 위는 Mutant만)")]
            [Range(0f, 1f)] public float roadMixChance;
            [Tooltip("던전 방 비중(앞 방 · 길 위 비중이 비면 이것)")]
            public Weight[] weights;
            [Tooltip("시작 방에서 이 거리(문 수) 이하인 방은 nearWeights. 0이면 없음 — 첫 방이 너무 세지 않게")]
            [Min(0)] public int nearRoomDistance;
            [Tooltip("앞 방 비중. 비면 weights")]
            public Weight[] nearWeights;
            [Tooltip("이 던전 앞 길 위 무리 비중(E 개체 없음). 비면 weights")]
            public Weight[] roadWeights;
            [Tooltip("이 단계(던전 방 · 그 앞 길 위 무리) 적 체력 배율. 0이면 1(숲 · 도시 그대로)")]
            [Min(0f)] public float healthScale;
            [Tooltip("이 단계 적이 주는 피해 배율. 0이면 1")]
            [Min(0f)] public float damageScale;
            [Tooltip("mixGrade로 섞일 수 있는 종. 비면 모든 종. 도시 = 제 ③ E 모델이 있는 종만(2026-12-01부터 13종 전부) — 그 밖의 종은 섞기 난수를 뽑지 않는다")]
            public EnemySpecies[] mixSpecies;
        }

        public SpeciesEntry[] species =
        {
            new SpeciesEntry { species = EnemySpecies.Badger, slots = 1, groupMin = 1, groupMax = 1 },
            new SpeciesEntry { species = EnemySpecies.Boar, slots = 2, groupMin = 1, groupMax = 1 },
            new SpeciesEntry { species = EnemySpecies.Hare, slots = 2, groupMin = 3, groupMax = 5, groupSpread = 1.5f },
            new SpeciesEntry { species = EnemySpecies.Toad, slots = 1, groupMin = 1, groupMax = 1 },
            // 도시(2026-11-27): 너구리 떼 3~5(멧토끼와 같은 방식) · 여우 한 마리
            new SpeciesEntry { species = EnemySpecies.RaccoonDog, slots = 2, groupMin = 3, groupMax = 5, groupSpread = 1.5f },
            new SpeciesEntry { species = EnemySpecies.Fox, slots = 1, groupMin = 1, groupMax = 1 },
            // 3-12 ① 동물 새 종(2026-11-30, 정한 것 Claude · 확인 필요): 늑대 무리 2~3 · 담비 1~2, 호랑이 · 곰은 자리 3(강함)
            new SpeciesEntry { species = EnemySpecies.Wolf, slots = 2, groupMin = 2, groupMax = 3, groupSpread = 1.6f },
            new SpeciesEntry { species = EnemySpecies.LeopardCat, slots = 1, groupMin = 1, groupMax = 1 },
            new SpeciesEntry { species = EnemySpecies.Marten, slots = 1, groupMin = 1, groupMax = 2, groupSpread = 1.2f },
            new SpeciesEntry { species = EnemySpecies.Goral, slots = 2, groupMin = 1, groupMax = 1 },
            new SpeciesEntry { species = EnemySpecies.Tiger, slots = 3, groupMin = 1, groupMax = 1 },
            new SpeciesEntry { species = EnemySpecies.Bear, slots = 3, groupMin = 1, groupMax = 1 },
            new SpeciesEntry { species = EnemySpecies.Otter, slots = 1, groupMin = 1, groupMax = 1 },
        };

        [Tooltip("던전 순서대로(0 = 숲 던전 1). 표보다 뒤 던전은 마지막 단계")]
        public Stage[] stages =
        {
            new Stage
            {
                // 결정 2026-11-30(사용자) "숲에서는 각각 동물들 전부 출현하되 1단계 애들만 나오게 하고 2단계도 간간히 나오게 해줘"
                // — 13종 ① 동물, ② 약 15%(길 위 포함). 비중 · 앞 방 · 호랑이 · 곰 드물게는 정한 것(Claude, 확인 필요)
                name = "숲 던전 1 (+ 그 앞 길)", mainGrade = EnemyGrade.Animal, mixGrade = EnemyGrade.Mutant, evolvedChance = 0.15f, roadMixChance = 0.15f,
                weights = new[]
                {
                    W(EnemySpecies.Badger, 6), W(EnemySpecies.Wolf, 4), W(EnemySpecies.Fox, 4), W(EnemySpecies.RaccoonDog, 4), W(EnemySpecies.Hare, 4),
                    W(EnemySpecies.LeopardCat, 4), W(EnemySpecies.Marten, 4), W(EnemySpecies.Toad, 3), W(EnemySpecies.Otter, 3),
                    W(EnemySpecies.Boar, 2), W(EnemySpecies.Goral, 2), W(EnemySpecies.Tiger, 1), W(EnemySpecies.Bear, 1),
                },
                nearRoomDistance = 1,
                nearWeights = new[]
                {
                    W(EnemySpecies.Badger, 6), W(EnemySpecies.Fox, 4), W(EnemySpecies.RaccoonDog, 4), W(EnemySpecies.Hare, 4),
                    W(EnemySpecies.LeopardCat, 4), W(EnemySpecies.Marten, 4), W(EnemySpecies.Wolf, 2), W(EnemySpecies.Toad, 2), W(EnemySpecies.Otter, 2),
                },
                roadWeights = new[]
                {
                    W(EnemySpecies.Badger, 6), W(EnemySpecies.Wolf, 4), W(EnemySpecies.Fox, 4), W(EnemySpecies.RaccoonDog, 4), W(EnemySpecies.Hare, 4),
                    W(EnemySpecies.LeopardCat, 4), W(EnemySpecies.Marten, 4), W(EnemySpecies.Toad, 3), W(EnemySpecies.Otter, 3),
                    W(EnemySpecies.Boar, 2), W(EnemySpecies.Goral, 2), W(EnemySpecies.Tiger, 1), W(EnemySpecies.Bear, 1),
                },
            },
            new Stage
            {
                // 결정 2026-12-01(사용자) "도시에서는 2단계 애들이 전부 나오되 간간히 3단계 애들도 나오게" — 13종 ② Mutant, ③ E는 제 ③ 모델이 있는 종만(mixSpecies — 2026-12-01 새 7종 ③ 모델로 13종 전부)
                // 뽑을 때 25%(길 위 포함) → 전체 ③ 약 15%(숲 ②과 비슷하게). 비중 · 비율은 정한 것(Claude, 확인 필요) — 도시 종(너구리 · 여우) 위주, 호랑이 · 곰 드물게
                name = "도시 던전 (+ 그 앞 길) — ② Mutant 전부 · ③ 간간히", mainGrade = EnemyGrade.Mutant, mixGrade = EnemyGrade.Evolved, evolvedChance = 0.25f, roadMixChance = 0.25f,
                weights = new[]
                {
                    W(EnemySpecies.RaccoonDog, 5), W(EnemySpecies.Fox, 6), W(EnemySpecies.Badger, 3), W(EnemySpecies.Wolf, 2), W(EnemySpecies.Hare, 3),
                    W(EnemySpecies.LeopardCat, 3), W(EnemySpecies.Marten, 3), W(EnemySpecies.Toad, 3), W(EnemySpecies.Otter, 3),
                    W(EnemySpecies.Boar, 2), W(EnemySpecies.Goral, 2), W(EnemySpecies.Tiger, 1), W(EnemySpecies.Bear, 1),
                },
                roadWeights = new[]
                {
                    W(EnemySpecies.RaccoonDog, 5), W(EnemySpecies.Fox, 6), W(EnemySpecies.Badger, 2), W(EnemySpecies.Wolf, 2), W(EnemySpecies.Hare, 2),
                    W(EnemySpecies.LeopardCat, 3), W(EnemySpecies.Marten, 3), W(EnemySpecies.Toad, 2), W(EnemySpecies.Otter, 2),
                    W(EnemySpecies.Boar, 1), W(EnemySpecies.Goral, 1), W(EnemySpecies.Tiger, 1), W(EnemySpecies.Bear, 1),
                },
                mixSpecies = (EnemySpecies[])CityEvolvedSpecies.Clone(),
            },
            new Stage
            {
                // 결정 2026-11-30(사용자) "오염지대 에서는 Mutant 개체들이 나오게" — ② 변이 전부 · 섞기 0. 비중 · 배율(체력 ×1.3 · 피해 ×1.2)은 정한 것(Claude, 확인 필요)
                name = "오염 지대 던전 (+ 그 앞 길) — ② Mutant 전부", mainGrade = EnemyGrade.Mutant, mixGrade = EnemyGrade.Evolved, evolvedChance = 0f,
                weights = new[]
                {
                    W(EnemySpecies.Badger, 4), W(EnemySpecies.Wolf, 4), W(EnemySpecies.Fox, 3), W(EnemySpecies.RaccoonDog, 2), W(EnemySpecies.Hare, 3),
                    W(EnemySpecies.LeopardCat, 2), W(EnemySpecies.Marten, 2), W(EnemySpecies.Boar, 3), W(EnemySpecies.Goral, 2), W(EnemySpecies.Tiger, 2),
                    W(EnemySpecies.Bear, 1), W(EnemySpecies.Toad, 4), W(EnemySpecies.Otter, 3),
                },
                healthScale = 1.3f, damageScale = 1.2f,
            },
            new Stage
            {
                // Evolution 시설(3-14, 2026-11-30): ⑤ 수트 사격병 주로 + ③ E 개체 25%(길 위도).
                // 2026-12-01(감독 결정): ⑤ 수트 모델이 있는 5종(늑대 · 곰 · 호랑이 · 멧돼지 · 여우) 같은 무게, 수치는 늑대 경비병 그대로(GuardTuning). ③ 25% 섞기 규칙 그대로
                name = "Evolution 시설 던전 (+ 그 앞 길) — ⑤ 수트 사격병 주로 · ③ 간간히", mainGrade = EnemyGrade.Suit, mixGrade = EnemyGrade.Evolved, evolvedChance = 0.25f, roadMixChance = 0.25f,
                weights = new[] { W(EnemySpecies.Wolf, 2), W(EnemySpecies.Bear, 2), W(EnemySpecies.Tiger, 2), W(EnemySpecies.Boar, 2), W(EnemySpecies.Fox, 2) },
                healthScale = 1.5f, damageScale = 1.3f,
            },
        };

        private static Weight W(EnemySpecies kind, int weight) => new Weight { species = kind, weight = weight };

        /// <summary>제 ③ E 모델이 있는 종 = 13종 전부(2026-12-01 새 7종 ③ 모델 EvolvedNew를 넣음 — 그 전에는 기존 6종만).</summary>
        public static readonly EnemySpecies[] CityEvolvedSpecies =
        {
            EnemySpecies.Badger, EnemySpecies.Boar, EnemySpecies.Hare, EnemySpecies.Toad, EnemySpecies.RaccoonDog, EnemySpecies.Fox,
            EnemySpecies.Wolf, EnemySpecies.LeopardCat, EnemySpecies.Marten, EnemySpecies.Goral, EnemySpecies.Tiger, EnemySpecies.Bear, EnemySpecies.Otter,
        };

        /// <summary>
        /// 단계(던전 순서)의 체력 · 피해 배율(0 = 1). 표보다 뒤 단계는 마지막 단계(<see cref="EnemyMix.Stage"/>와 같은 규칙).
        /// 내보낸 뒤 <see cref="Enemy.ApplyStageScale"/>로 건다 — 구성 난수는 쓰지 않아 같은 시드면 같은 적.
        /// </summary>
        public (float health, float damage) StageScale(int stage)
        {
            if (stages == null || stages.Length == 0) return (1f, 1f);
            Stage s = stages[Mathf.Clamp(stage, 0, stages.Length - 1)];
            return (s.healthScale > 0f ? s.healthScale : 1f, s.damageScale > 0f ? s.damageScale : 1f);
        }

        public EnemyMix ToMix()
        {
            var rules = new List<EnemySpeciesRule>(species.Length);
            foreach (SpeciesEntry entry in species)
            {
                rules.Add(new EnemySpeciesRule(entry.species, entry.slots, entry.groupMin, entry.groupMax, entry.groupSpread));
            }
            var tables = new List<EnemyStage>(stages.Length);
            foreach (Stage stage in stages)
            {
                tables.Add(new EnemyStage(Pairs(stage.weights), stage.mainGrade, stage.mixGrade, stage.evolvedChance, stage.roadMixChance,
                    Pairs(stage.nearWeights), stage.nearRoomDistance, Pairs(stage.roadWeights),
                    stage.mixSpecies != null && stage.mixSpecies.Length > 0 ? stage.mixSpecies : null));
            }
            return new EnemyMix(rules, tables);
        }

        /// <summary>표의 무게 줄. 비었으면 null(던전 방 비중을 씀).</summary>
        private static List<(EnemySpecies, int)> Pairs(Weight[] weights)
        {
            if (weights == null || weights.Length == 0) return null;
            var pairs = new List<(EnemySpecies, int)>(weights.Length);
            foreach (Weight weight in weights) pairs.Add((weight.species, weight.weight));
            return pairs;
        }

        public bool TryGetEntry(EnemySpecies kind, out SpeciesEntry entry)
        {
            foreach (SpeciesEntry candidate in species)
            {
                if (candidate.species != kind) continue;
                entry = candidate;
                return true;
            }
            entry = default;
            return false;
        }

        public GameObject PrefabFor(EnemyKind kind)
        {
            if (!TryGetEntry(kind.Species, out SpeciesEntry entry)) return null;
            GameObject prefab = kind.Grade == EnemyGrade.Evolved ? entry.evolvedPrefab
                : kind.Grade == EnemyGrade.Animal ? entry.animalPrefab
                : kind.Grade == EnemyGrade.Suit ? entry.suitPrefab
                : entry.mutantPrefab;
            return prefab != null ? prefab : entry.mutantPrefab;
        }

        /// <summary>한 마리를 내보낸다. 프리팹이 없으면 null(경고).</summary>
        public Enemy Spawn(EnemyKind kind, Vector3 position, Quaternion rotation, Transform parent)
        {
            GameObject prefab = PrefabFor(kind);
            if (prefab == null)
            {
                Debug.LogWarning($"[EnemyRoster] {kind} 프리팹이 없습니다. Tools/Game/Setup Test Room을 다시 실행하세요.");
                return null;
            }
            GameObject instance = Instantiate(prefab, position, rotation, parent);
            instance.name = $"{kind.Species}_{GradeLabel(kind.Grade)}";
            return instance.GetComponent<Enemy>();
        }

        /// <summary>프리팹 · 인스턴스 이름의 모습 글(① Animal · ② Mutant · ③ E).</summary>
        public static string GradeLabel(EnemyGrade grade) => grade == EnemyGrade.Evolved ? "E" : grade == EnemyGrade.Animal ? "Animal" : grade == EnemyGrade.Suit ? "Suit" : "Mutant";

        /// <summary>떼 하나를 가운데 둘레에 내보낸다(길 위 무리 · 디버그 소환). 모두 가운데의 플레이어 쪽을 본다.</summary>
        public List<Enemy> SpawnGroup(EnemyKind kind, int size, Vector3 center, Quaternion rotation, Transform parent)
        {
            float spread = TryGetEntry(kind.Species, out SpeciesEntry entry) ? entry.groupSpread : 0f;
            var spawned = new List<Enemy>(size);
            foreach ((float x, float z) in EnemyMixPlanner.GroupOffsets(Mathf.Max(1, size), spread, 0f))
            {
                Enemy enemy = Spawn(kind, center + new Vector3(x, 0f, z), rotation, parent);
                if (enemy != null) spawned.Add(enemy);
            }
            return spawned;
        }
    }
}
