using System;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 플레이어가 읽는 판 안 강화. 값은 규칙 <see cref="UpgradeSheet"/> 한 곳에서 오고, 층에서는 <see cref="FloorRun"/>이
    /// 판 기록의 강화 합계를 넘긴다. 시험 방처럼 판이 없으면 빈 합계(배율 1)를 쓴다.
    /// </summary>
    public sealed class PlayerUpgrades : MonoBehaviour
    {
        private UpgradeSheet sheet = new UpgradeSheet();

        /// <summary>강화가 바뀌었거나 다른 합계로 바뀐 순간.</summary>
        public event Action Changed;

        public UpgradeSheet Sheet => sheet;

        public float Scale(UpgradeStat stat) => sheet.Scale(stat);
        public float Bonus(UpgradeStat stat) => sheet.Bonus(stat);
        public int ScaleInt(UpgradeStat stat, int baseValue) => sheet.ScaleInt(stat, baseValue);

        /// <summary>그 도구(권총 등)를 가졌는가. 판이 없는 시험 방에서는 모두 가진 것으로 본다(조작 시험용).</summary>
        public bool Has(RewardUnlock unlock) => !inRun || sheet.Has(unlock);

        /// <summary>판의 강화 합계를 쓰는 중인가(층 · 월드). false면 시험 방.</summary>
        public bool InRun => inRun;

        private bool inRun;

        private Func<int> humanSource;
        private Func<int> beastSource;

        /// <summary>판의 Beast 성향(평타 단계를 정함, <see cref="BeastMeleeLadder"/>). 판이 없으면 0.</summary>
        public int Beast => beastSource != null ? beastSource() : 0;

        /// <summary>판의 Human 성향(총 단계를 정함, <see cref="HumanWeaponLadder"/>). 판이 없으면 0.</summary>
        public int Human => humanSource != null ? humanSource() : 0;

        /// <summary>이 판의 강화 합계를 쓴다. human = 판 성향을 읽는 곳(총 단계).</summary>
        public void Use(UpgradeSheet runSheet, Func<int> human = null, Func<int> beast = null)
        {
            if (runSheet == null) throw new ArgumentNullException(nameof(runSheet));
            humanSource = human;
            beastSource = beast;
            sheet.Changed -= OnSheetChanged;
            sheet = runSheet;
            inRun = true;
            sheet.Changed += OnSheetChanged;
            Changed?.Invoke();
        }

        private void Awake()
        {
            // FloorRun.Awake가 먼저 Use를 불렀을 수 있어 한 번만 구독되게 뺐다가 넣는다
            sheet.Changed -= OnSheetChanged;
            sheet.Changed += OnSheetChanged;
        }

        private void OnDestroy()
        {
            sheet.Changed -= OnSheetChanged;
        }

        private void OnSheetChanged() => Changed?.Invoke();
    }
}
