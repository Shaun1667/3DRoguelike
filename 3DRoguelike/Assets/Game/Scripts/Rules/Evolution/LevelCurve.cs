using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// 판 안 레벨 곡선: 레벨 L에서 L+1로 오르는 데 드는 경험치 표(<see cref="CostTo"/>). 표가 끝나면 마지막 값에 <see cref="ExtraPerLevel"/>씩 더한다.
    /// 경험치는 판 처음부터 쌓인 합계로 센다. 값은 BALANCE 18번, 데이터는 Data/EvolutionTree.asset.
    /// </summary>
    public sealed class LevelCurve
    {
        readonly int[] costs;

        /// <param name="costs">costs[0] = 레벨 1 → 2, costs[1] = 2 → 3 …(모두 1 이상)</param>
        /// <param name="extraPerLevel">표 뒤로 레벨마다 더 드는 양(0 이상)</param>
        /// <param name="maxLevel">더 오르지 않는 레벨(2 이상)</param>
        public LevelCurve(IReadOnlyList<int> costs, int extraPerLevel, int maxLevel)
        {
            if (costs == null) throw new ArgumentNullException(nameof(costs));
            if (costs.Count == 0) throw new ArgumentException("Level curve needs at least one cost.", nameof(costs));
            if (extraPerLevel < 0) throw new ArgumentOutOfRangeException(nameof(extraPerLevel));
            if (maxLevel < 2) throw new ArgumentOutOfRangeException(nameof(maxLevel));
            this.costs = new int[costs.Count];
            for (int i = 0; i < costs.Count; i++)
            {
                if (costs[i] < 1) throw new ArgumentOutOfRangeException(nameof(costs), "Every level cost must be at least 1.");
                this.costs[i] = costs[i];
            }
            ExtraPerLevel = extraPerLevel;
            MaxLevel = maxLevel;
        }

        public int ExtraPerLevel { get; }
        public int MaxLevel { get; }
        public IReadOnlyList<int> Costs => costs;

        /// <summary>level - 1에서 level로 오르는 데 드는 경험치(level ≥ 2).</summary>
        public int CostTo(int level)
        {
            if (level < 2) throw new ArgumentOutOfRangeException(nameof(level));
            int i = level - 2;
            if (i < costs.Length) return costs[i];
            return costs[costs.Length - 1] + (i - costs.Length + 1) * ExtraPerLevel;
        }

        /// <summary>레벨 1에서 그 레벨이 되기까지의 경험치 합(레벨 1 = 0).</summary>
        public int TotalFor(int level)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
            int sum = 0;
            for (int l = 2; l <= level; l++) sum += CostTo(l);
            return sum;
        }

        /// <summary>쌓인 경험치로 닿는 레벨(최대 <see cref="MaxLevel"/>).</summary>
        public int LevelFor(int experience)
        {
            if (experience < 0) throw new ArgumentOutOfRangeException(nameof(experience));
            int level = 1, need = 0;
            while (level < MaxLevel)
            {
                need += CostTo(level + 1);
                if (experience < need) break;
                level++;
            }
            return level;
        }
    }
}
