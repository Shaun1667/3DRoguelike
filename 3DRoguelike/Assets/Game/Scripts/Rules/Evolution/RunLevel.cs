using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// 판 안 경험치 · 레벨 · 고른 진화(판마다 새로, 판이 끝나면 사라짐 — 로그라이크). <see cref="RunStats.Level"/>에 하나.
    /// 적을 쓰러뜨리면 경험치가 쌓이고(<see cref="RunStats.GainExperience"/>), 레벨이 오를 때마다 진화 하나를 고를 몫(<see cref="PendingPicks"/>)이 생긴다.
    /// 고를 노드가 하나도 없으면 그 몫은 건너뛴다(<see cref="SkipPick"/>).
    /// </summary>
    public sealed class RunLevel
    {
        readonly List<EvolutionNode> evolutions = new List<EvolutionNode>();
        readonly List<string> evolutionIds = new List<string>();

        /// <summary>판 처음부터 쌓인 경험치.</summary>
        public int Experience { get; private set; }
        /// <summary>지금 레벨(1부터).</summary>
        public int Level { get; private set; } = 1;
        /// <summary>고른 진화(고른 순서).</summary>
        public IReadOnlyList<EvolutionNode> Evolutions => evolutions;
        public IReadOnlyList<string> EvolutionIds => evolutionIds;
        /// <summary>고를 노드가 없어 건너뛴 몫.</summary>
        public int Skipped { get; private set; }
        /// <summary>아직 고르지 않은 진화 몫(레벨이 오른 수 − 고른 수 − 건너뛴 수).</summary>
        public int PendingPicks => Math.Max(0, Level - 1 - evolutions.Count - Skipped);

        public bool HasTaken(string id) => id != null && evolutionIds.Contains(id);

        /// <summary>경험치를 더하고 곡선대로 레벨을 올린다.</summary>
        /// <returns>이번에 오른 레벨 수</returns>
        internal int Add(int amount, LevelCurve curve)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (curve == null) throw new ArgumentNullException(nameof(curve));
            Experience += amount;
            int before = Level;
            Level = Math.Max(Level, curve.LevelFor(Experience));
            return Level - before;
        }

        /// <summary>진화를 고른다(규칙 검사만 — 성향 · 효과는 <see cref="RunStats.TakeEvolution"/>가 더한다).</summary>
        internal bool Take(EvolutionNode node, EvolutionTree tree, UpgradeSheet owned)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (tree == null) throw new ArgumentNullException(nameof(tree));
            if (PendingPicks <= 0) return false;
            if (!tree.Available(evolutionIds, owned).Contains(node)) return false;
            evolutions.Add(node);
            evolutionIds.Add(node.Id);
            return true;
        }

        /// <summary>고를 노드가 하나도 없을 때 몫 하나를 건너뛴다.</summary>
        /// <returns>건너뛸 몫이 있었으면 true</returns>
        public bool SkipPick()
        {
            if (PendingPicks <= 0) return false;
            Skipped++;
            return true;
        }

        /// <summary>
        /// 저장에서 되살릴 때만(<see cref="RunSaveRules"/>): 경험치 · 레벨 · 건너뛴 몫. 고른 진화는 <see cref="RestoreEvolution"/>로 순서대로.
        /// </summary>
        internal void Restore(int experience, int level, int skipped)
        {
            if (experience < 0 || level < 1 || skipped < 0) throw new ArgumentOutOfRangeException(nameof(experience), "Saved level values are out of range.");
            Experience = experience;
            Level = level;
            Skipped = skipped;
        }

        /// <summary>저장에서 되살릴 때만: 앞 노드를 먼저 골랐는지만 본다(도구는 디버그로 뺐을 수 있어 보지 않음).</summary>
        internal void RestoreEvolution(EvolutionNode node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (HasTaken(node.Id)) throw new ArgumentException($"Evolution '{node.Id}' is taken twice.");
            if (node.Requires != null && !HasTaken(node.Requires)) throw new ArgumentException($"Evolution '{node.Id}' was taken before '{node.Requires}'.");
            evolutions.Add(node);
            evolutionIds.Add(node.Id);
            if (evolutions.Count + Skipped > Level - 1) throw new ArgumentException("More evolutions than level-ups.");
        }

        /// <summary>디버그 창: 다음 레벨까지 모자란 경험치.</summary>
        public int MissingForNext(LevelCurve curve)
        {
            if (curve == null) throw new ArgumentNullException(nameof(curve));
            if (Level >= curve.MaxLevel) return 0;
            return Math.Max(0, curve.TotalFor(Level + 1) - Experience);
        }
    }
}
