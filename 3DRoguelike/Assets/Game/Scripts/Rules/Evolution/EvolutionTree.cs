using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// 판 안 진화 트리의 노드 하나 = 표 한 줄: id · 이름 · 설명 · 갈래(Beast/Human) · 성향 양 · 효과 · 앞 노드 · 필요한 도구.
    /// 효과 · 성향은 보상과 같은 구조(<see cref="StatEffect"/>, 갈래 성향이 <see cref="Amount"/>만큼 오름 — 핵심 설계 규칙 4: 고른 것으로만).
    /// 판 밖 성장 트리(<see cref="MetaNode"/>, 영구 재화로 삼)와는 다르다 — 이것은 레벨이 오를 때 고르고 판이 끝나면 사라진다.
    /// </summary>
    public sealed class EvolutionNode
    {
        public EvolutionNode(string id, string name, string description, Tendency branch, int amount, IReadOnlyList<StatEffect> effects = null,
                             string requires = null, RewardUnlock requiresUnlock = RewardUnlock.None, bool comingLater = false)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Evolution node id is required.", nameof(id));
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Id = id;
            Name = string.IsNullOrEmpty(name) ? id : name;
            Description = description ?? "";
            Branch = branch;
            Amount = amount;
            Effects = effects == null ? (IReadOnlyList<StatEffect>)Array.Empty<StatEffect>() : new List<StatEffect>(effects).AsReadOnly();
            Requires = string.IsNullOrEmpty(requires) ? null : requires;
            RequiresUnlock = requiresUnlock;
            ComingLater = comingLater;
        }

        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>갈래 = 오르는 성향(Beast 야수의 진화 · Human 인간의 진화).</summary>
        public Tendency Branch { get; }
        /// <summary>고르면 갈래 성향이 이만큼 오른다.</summary>
        public int Amount { get; }
        public IReadOnlyList<StatEffect> Effects { get; }
        /// <summary>먼저 골라야 하는 노드 id. 없으면 null(뿌리).</summary>
        public string Requires { get; }
        /// <summary>이 도구를 가져야 선택지에 나온다(권총 노드). None이면 언제나.</summary>
        public RewardUnlock RequiresUnlock { get; }
        /// <summary>기술이 아직 없어 선택지에 내지 않는 노드(보상 표의 comingLater와 같은 뜻).</summary>
        public bool ComingLater { get; }
    }

    /// <summary>진화 트리 전체. id가 겹치거나 앞 노드가 없거나 고리가 있으면 만들 때 막는다.</summary>
    public sealed class EvolutionTree
    {
        readonly List<EvolutionNode> nodes = new List<EvolutionNode>();
        readonly Dictionary<string, EvolutionNode> byId = new Dictionary<string, EvolutionNode>();

        public EvolutionTree(IEnumerable<EvolutionNode> nodes)
        {
            if (nodes == null) throw new ArgumentNullException(nameof(nodes));
            foreach (EvolutionNode node in nodes)
            {
                if (node == null) throw new ArgumentException("Null evolution node.", nameof(nodes));
                if (byId.ContainsKey(node.Id)) throw new ArgumentException($"Evolution node id '{node.Id}' is used twice.", nameof(nodes));
                byId.Add(node.Id, node);
                this.nodes.Add(node);
            }
            foreach (EvolutionNode node in this.nodes)
            {
                if (node.Requires != null && !byId.ContainsKey(node.Requires))
                    throw new ArgumentException($"Evolution node '{node.Id}' requires unknown node '{node.Requires}'.", nameof(nodes));
                var seen = new HashSet<string> { node.Id };
                for (string step = node.Requires; step != null; step = byId[step].Requires)
                {
                    if (!seen.Add(step)) throw new ArgumentException($"Evolution node '{node.Id}' has a requirement loop.", nameof(nodes));
                }
            }
        }

        /// <summary>표 순서.</summary>
        public IReadOnlyList<EvolutionNode> Nodes => nodes;
        public int Count => nodes.Count;

        public bool TryGet(string id, out EvolutionNode node)
        {
            node = null;
            return id != null && byId.TryGetValue(id, out node);
        }

        /// <summary>몇 단계인가(뿌리 = 1).</summary>
        public int Depth(EvolutionNode node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            int depth = 1;
            for (string step = node.Requires; step != null; step = byId[step].Requires) depth++;
            return depth;
        }

        /// <summary>이 노드를 앞 노드로 두는 노드들(표 순서) — 고르면 열리는 것.</summary>
        public List<EvolutionNode> Children(string id)
        {
            var list = new List<EvolutionNode>();
            foreach (EvolutionNode node in nodes) if (node.Requires == id) list.Add(node);
            return list;
        }

        /// <summary>
        /// 지금 고를 수 있는 노드(표 순서): 아직 안 골랐고, 앞 노드를 골랐고, 필요한 도구를 가졌고, 준비 중이 아닌 것.
        /// </summary>
        /// <param name="owned">가진 도구(판의 강화 합계). null이면 도구 없음.</param>
        public List<EvolutionNode> Available(IEnumerable<string> taken, UpgradeSheet owned)
        {
            var have = new HashSet<string>(taken ?? Array.Empty<string>());
            var list = new List<EvolutionNode>();
            foreach (EvolutionNode node in nodes)
            {
                if (have.Contains(node.Id) || node.ComingLater) continue;
                if (node.Requires != null && !have.Contains(node.Requires)) continue;
                if (node.RequiresUnlock != RewardUnlock.None && (owned == null || !owned.Has(node.RequiresUnlock))) continue;
                list.Add(node);
            }
            return list;
        }
    }

    /// <summary>
    /// 레벨이 오르면 보여 줄 진화 선택지를 고른다. 난수는 진화 용도(<see cref="RandomPurpose.Evolution"/>, 층 번호 자리 = 오른 레벨) —
    /// 맵 · 적 · 보상 난수와 따로라 그것들의 결과가 바뀌지 않는다. 같은 시드 · 같은 레벨 · 같은 고른 노드면 같은 선택지(이어 해도 같음).
    /// 두 갈래 모두 고를 노드가 있으면 첫 장은 Beast, 둘째 장은 Human에서 하나씩 뽑고(방향을 고를 수 있게), 남은 자리는 나머지에서 뽑는다.
    /// </summary>
    public static class EvolutionPlanner
    {
        public static List<EvolutionNode> Offer(EvolutionTree tree, IEnumerable<string> taken, UpgradeSheet owned, int choices, IRandom random)
        {
            if (tree == null) throw new ArgumentNullException(nameof(tree));
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (choices < 1) throw new ArgumentOutOfRangeException(nameof(choices));
            List<EvolutionNode> pool = tree.Available(taken, owned);
            var picked = new List<EvolutionNode>(choices);
            foreach (Tendency branch in new[] { Tendency.Beast, Tendency.Human })
            {
                if (picked.Count >= choices) break;
                var side = pool.FindAll(n => n.Branch == branch);
                if (side.Count == 0) continue;
                EvolutionNode node = side[random.Next(side.Count)];
                picked.Add(node);
                pool.Remove(node);
            }
            while (picked.Count < choices && pool.Count > 0)
            {
                int i = random.Next(pool.Count);
                picked.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return picked;
        }
    }
}
