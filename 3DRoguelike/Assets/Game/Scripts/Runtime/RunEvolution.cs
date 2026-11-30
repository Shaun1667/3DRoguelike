using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 판 안 경험치 · 레벨 · 진화를 부르는 곳(판 밖 <see cref="MetaRun"/>과 따로). 표는 <see cref="EvolutionTable"/>(WorldTuning.evolution),
    /// 규칙은 <see cref="RunLevel"/> · <see cref="EvolutionTree"/> · <see cref="EvolutionPlanner"/>, 상태는 판 기록(<see cref="RunStats.Level"/>) — 판이 끝나면 사라진다.
    /// 흐름: 적 처치 = <see cref="Gain"/>(바로 경험치 · 레벨) → 싸움이 끝나면 <see cref="EvolutionHud"/>가 고를 몫만큼 선택 화면 → <see cref="Take"/>.
    /// </summary>
    public static class RunEvolution
    {
        private static EvolutionTable table;

        /// <summary>경험치 · 레벨 · 진화가 바뀐 뒤(HUD가 다시 그린다). 인자 = 바뀐 판 기록.</summary>
        public static event Action<RunStats> Changed;
        /// <summary>레벨이 올랐을 때(오른 수).</summary>
        public static event Action<RunStats, int> LeveledUp;

        public static LevelCurve Curve { get; private set; }
        public static EvolutionTree Tree { get; private set; }
        public static int Choices { get; private set; } = 3;
        public static bool Ready => Tree != null && Curve != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            table = null;
            Curve = null;
            Tree = null;
            Choices = 3;
            Changed = null;
            LeveledUp = null;
        }

        /// <summary>월드 · 층 진행자가 부른다. 표가 없으면 경험치 · 레벨 없이 지금 그대로.</summary>
        public static void Use(EvolutionTable evolutionTable)
        {
            if (evolutionTable == null)
            {
                if (table == null) Debug.LogWarning("[RunEvolution] 진화 표가 없습니다(WorldTuning.evolution) — 경험치 · 레벨 없이 진행");
                return;
            }
            if (table == evolutionTable && Tree != null) return;
            table = evolutionTable;
            Curve = evolutionTable.ToCurve();
            Tree = evolutionTable.ToTree();
            Choices = Mathf.Max(1, evolutionTable.choices);
        }

        /// <summary>적을 쓰러뜨렸다: 경험치를 더한다(판이 진행 중일 때만).</summary>
        /// <returns>오른 레벨 수</returns>
        public static int Gain(RunStats stats, int experience, string source)
        {
            if (!Ready || stats == null || experience <= 0) return 0;
            int gained = stats.GainExperience(experience, Curve);
            if (gained > 0)
            {
                Debug.Log($"[RunEvolution] 레벨 업 → {stats.Level.Level} (경험치 {stats.Level.Experience}, {source} +{experience}) · 고를 진화 {stats.Level.PendingPicks}");
                LeveledUp?.Invoke(stats, gained);
            }
            Changed?.Invoke(stats);
            return gained;
        }

        /// <summary>지금 고를 진화 선택지. 난수는 진화 용도 · 층 번호 자리 = 이번에 고르는 몫의 레벨(같은 시드 · 같은 고른 것이면 같은 선택지).</summary>
        public static List<EvolutionNode> Offer(RunStats stats)
        {
            if (!Ready || stats == null) return new List<EvolutionNode>();
            RunLevel level = stats.Level;
            int forLevel = 2 + level.Evolutions.Count + level.Skipped;
            IRandom random = new RunRandom(stats.Seed).Create(RandomPurpose.Evolution, forLevel);
            return EvolutionPlanner.Offer(Tree, level.EvolutionIds, stats.Upgrades, Choices, random);
        }

        /// <summary>진화를 고른다(성향 · 강화 합계에 반영).</summary>
        public static bool Take(RunStats stats, EvolutionNode node)
        {
            if (!Ready || stats == null || node == null) return false;
            if (!stats.TakeEvolution(node, Tree)) return false;
            Debug.Log($"[RunEvolution] 진화 '{node.Name}'({node.Branch} +{node.Amount}) → Beast {stats.Beast} · Human {stats.Human} · 남은 몫 {stats.Level.PendingPicks}");
            Changed?.Invoke(stats);
            return true;
        }

        /// <summary>고를 노드가 없을 때 몫 하나를 건너뛴다.</summary>
        public static bool Skip(RunStats stats)
        {
            if (stats == null || !stats.Level.SkipPick()) return false;
            Debug.Log("[RunEvolution] 고를 진화가 없어 몫 하나를 건너뜀");
            Changed?.Invoke(stats);
            return true;
        }

        /// <summary>디버그 창: 다음 레벨까지 모자란 경험치를 더한다.</summary>
        public static int DebugLevelUp(RunStats stats)
        {
            if (!Ready || stats == null) return 0;
            int missing = stats.Level.MissingForNext(Curve);
            return missing > 0 ? Gain(stats, missing, "디버그") : 0;
        }

        /// <summary>HUD 막대: 이번 레벨 안에서 얼마나 찼나(지금 · 다음까지). 최대 레벨이면 need 0.</summary>
        public static void Progress(RunLevel level, out int into, out int need)
        {
            into = 0;
            need = 0;
            if (!Ready || level == null) return;
            if (level.Level >= Curve.MaxLevel) return;
            into = Mathf.Max(0, level.Experience - Curve.TotalFor(level.Level));
            need = Curve.CostTo(level.Level + 1);
        }
    }
}
