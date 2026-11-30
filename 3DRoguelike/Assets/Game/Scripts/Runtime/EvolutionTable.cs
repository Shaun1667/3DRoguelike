using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 판 안 진화 표: 레벨 곡선 + 레벨업 선택지 수 + 진화 트리 노드. 새 노드 = 표 한 줄(id · 이름 · 설명 · 갈래 · 성향 양 · 효과 · 앞 노드 · 필요한 도구).
    /// 효과 구조는 보상 표(<see cref="RewardTable"/>)와 같다(<see cref="StatEffect"/>). 규칙은 <see cref="LevelCurve"/> · <see cref="EvolutionTree"/> · <see cref="RunLevel"/>.
    /// 판 밖 성장 트리(<see cref="MetaTreeTable"/>, 영구 재화)와 다르다 — 이것은 판이 끝나면 사라진다. 값은 BALANCE 18번.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Evolution Tree")]
    public sealed class EvolutionTable : ScriptableObject
    {
        [Serializable]
        public struct Node
        {
            [Tooltip("바꾸지 않는 이름표(판 저장에 쓴다)")]
            public string id;
            public string displayName;
            [TextArea] public string description;
            [Tooltip("갈래 = 오르는 성향(Beast 야수의 진화 · Human 인간의 진화)")]
            public Tendency branch;
            [Tooltip("고르면 갈래 성향이 이만큼 오른다")]
            [Min(0)] public int amount;
            [Tooltip("능력치 강화(보상 표와 같은 구조, 퍼센트)")]
            public StatEffect[] effects;
            [Tooltip("먼저 골라야 하는 노드 id. 비면 뿌리")]
            public string requires;
            [Tooltip("이 도구를 가져야 선택지에 나옴(권총 노드)")]
            public RewardUnlock requiresUnlock;
            [Tooltip("기술이 아직 없어 선택지에 내지 않음")]
            public bool comingLater;
        }

        [Header("레벨 곡선 (경험치: 적 튜닝 · 보스 튜닝의 experience)")]
        [Tooltip("레벨 1→2, 2→3 … 에 드는 경험치")]
        public int[] levelCosts = { 10, 15, 20, 25, 30, 35, 40, 45, 50, 55 };
        [Tooltip("표 뒤로 레벨마다 더 드는 양")]
        [Min(0)] public int extraPerLevel = 5;
        [Tooltip("더 오르지 않는 레벨")]
        [Min(2)] public int maxLevel = 30;
        [Tooltip("레벨업 때 보여 줄 진화 카드 수")]
        [Min(1)] public int choices = 3;

        [Header("진화 노드 (표 순서 = 트리 화면 순서)")]
        public Node[] nodes =
        {
            // Beast — 야수의 진화
            new Node { id = "evo_beast_muscle", displayName = "근육 발달", description = "앞발에 힘이 붙는다", branch = Tendency.Beast, amount = 1,
                       effects = new[] { new StatEffect(UpgradeStat.MeleeDamage, 10f) } },
            new Node { id = "evo_beast_claw", displayName = "갈고리 발톱", description = "발톱이 굽어 깊게 파고든다", branch = Tendency.Beast, amount = 1, requires = "evo_beast_muscle",
                       effects = new[] { new StatEffect(UpgradeStat.MeleeDamage, 15f) } },
            new Node { id = "evo_beast_rend", displayName = "찢어발기기", description = "한 번 할퀴면 살점이 떨어진다", branch = Tendency.Beast, amount = 2, requires = "evo_beast_claw",
                       effects = new[] { new StatEffect(UpgradeStat.MeleeDamage, 20f) } },
            new Node { id = "evo_beast_legs", displayName = "질긴 뒷다리", description = "땅을 박차는 힘이 세진다", branch = Tendency.Beast, amount = 1,
                       effects = new[] { new StatEffect(UpgradeStat.MoveSpeed, 5f) } },
            new Node { id = "evo_beast_spring", displayName = "도약 근육", description = "몸을 날리는 거리가 늘어난다", branch = Tendency.Beast, amount = 1, requires = "evo_beast_legs",
                       effects = new[] { new StatEffect(UpgradeStat.MoveSpeed, 5f), new StatEffect(UpgradeStat.RollSpeed, 10f) } },
            new Node { id = "evo_beast_evade", displayName = "야생의 회피", description = "본능이 먼저 몸을 굴린다", branch = Tendency.Beast, amount = 2, requires = "evo_beast_spring",
                       effects = new[] { new StatEffect(UpgradeStat.RollSpeed, 15f), new StatEffect(UpgradeStat.RollRecovery, 20f) } },
            new Node { id = "evo_beast_cells", displayName = "재생 세포", description = "싸움이 끝나면 상처가 조금 아문다", branch = Tendency.Beast, amount = 1,
                       effects = new[] { new StatEffect(UpgradeStat.HealOnRoomClear, 5f) } },
            new Node { id = "evo_beast_scar", displayName = "흉터 조직", description = "상처가 더 빨리 닫힌다", branch = Tendency.Beast, amount = 1, requires = "evo_beast_cells",
                       effects = new[] { new StatEffect(UpgradeStat.HealOnRoomClear, 10f) } },

            // Human — 인간의 진화
            new Node { id = "evo_human_trigger", displayName = "방아쇠 감각", description = "손가락이 총을 기억한다", branch = Tendency.Human, amount = 1, requiresUnlock = RewardUnlock.Pistol,
                       effects = new[] { new StatEffect(UpgradeStat.PistolDamage, 10f) } },
            new Node { id = "evo_human_stance", displayName = "사격 자세", description = "두 발로 서서 흔들림 없이 쏜다", branch = Tendency.Human, amount = 1, requires = "evo_human_trigger",
                       effects = new[] { new StatEffect(UpgradeStat.PistolDamage, 15f) } },
            new Node { id = "evo_human_vital", displayName = "급소 사격", description = "어디를 쏴야 쓰러지는지 안다", branch = Tendency.Human, amount = 2, requires = "evo_human_stance",
                       effects = new[] { new StatEffect(UpgradeStat.PistolDamage, 20f) } },
            new Node { id = "evo_human_bandolier", displayName = "탄띠", description = "탄을 몸에 두르고 다닌다", branch = Tendency.Human, amount = 1, requiresUnlock = RewardUnlock.Pistol,
                       effects = new[] { new StatEffect(UpgradeStat.PistolMagazine, 15f) } },
            new Node { id = "evo_human_drill", displayName = "조준 훈련", description = "눈과 손이 같이 움직인다", branch = Tendency.Human, amount = 1, requires = "evo_human_trigger",
                       effects = new[] { new StatEffect(UpgradeStat.AimTransition, 15f), new StatEffect(UpgradeStat.AimMoveSpeed, 15f) } },
            new Node { id = "evo_human_knife", displayName = "칼 다루기", description = "맨손 대신 날을 쥐는 법을 익힌다", branch = Tendency.Human, amount = 1,
                       effects = new[] { new StatEffect(UpgradeStat.MeleeDamage, 10f) } },
            new Node { id = "evo_human_axe", displayName = "도끼 휘두르기", description = "무게를 실어 내려친다", branch = Tendency.Human, amount = 1, requires = "evo_human_knife",
                       effects = new[] { new StatEffect(UpgradeStat.MeleeDamage, 15f) } },
            new Node { id = "evo_human_firstaid", displayName = "응급 처치", description = "싸움이 끝나면 상처를 동여맨다", branch = Tendency.Human, amount = 1,
                       effects = new[] { new StatEffect(UpgradeStat.HealOnRoomClear, 5f) } },
        };

        public LevelCurve ToCurve() => new LevelCurve(levelCosts, extraPerLevel, maxLevel);

        public EvolutionTree ToTree()
        {
            var list = new List<EvolutionNode>(nodes.Length);
            foreach (Node n in nodes)
                list.Add(new EvolutionNode(n.id, n.displayName, n.description, n.branch, n.amount, n.effects, n.requires, n.requiresUnlock, n.comingLater));
            return new EvolutionTree(list);
        }
    }
}
