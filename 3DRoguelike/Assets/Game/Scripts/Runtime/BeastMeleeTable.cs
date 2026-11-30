using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Beast 평타 단계 표(3-11): 평타 가속 → 범위 강화 → 돌진 할퀴기 → Q 고속화. Human 총 단계 표(<see cref="HumanWeaponTable"/>)와 짝.
    /// 규칙은 <see cref="BeastMeleeLadder"/> · <see cref="HasteClock"/>, 쓰는 곳은 <see cref="PlayerMelee"/>(평타 · 돌진) · <see cref="PlayerHaste"/>(Q).
    /// 값은 BALANCE 20번. 에셋은 <c>BeastMeleeSetup</c>(Setup Weapons가 부름)이 없을 때만 만들고 PlayerTuning.beastMelee에 잇는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Beast Melee")]
    public sealed class BeastMeleeTable : ScriptableObject
    {
        [Header("단계 (표 순서 = 열리는 순서, Beast 이상이면 열림)")]
        public BeastStageSpec[] stages =
        {
            new BeastStageSpec { stage = BeastStage.Swift, displayName = "평타 가속", beastRequired = 3, unlockMessage = "평타 가속" },
            new BeastStageSpec { stage = BeastStage.Reach, displayName = "범위 강화", beastRequired = 6, unlockMessage = "평타 범위 강화" },
            new BeastStageSpec { stage = BeastStage.Dash, displayName = "돌진 할퀴기", beastRequired = 9, unlockMessage = "돌진 할퀴기 열림 — 먼 적에게 평타" },
            new BeastStageSpec { stage = BeastStage.Haste, displayName = "고속화", beastRequired = 12, unlockMessage = "고속화 열림 — Q" },
        };

        [Header("1 평타 가속")]
        public MeleeSwiftSpec swift = new MeleeSwiftSpec { attackSpeed = 1.4f };

        [Header("2 범위 강화")]
        public MeleeReachSpec reach = new MeleeReachSpec { rangeMultiplier = 1.3f, angleBonus = 40f, effectScaleMultiplier = 1.35f };

        [Header("3 돌진 할퀴기")]
        public MeleeDashSpec dash = new MeleeDashSpec
        {
            triggerRange = 7f, coneAngle = 70f, maxDistance = 6f, overshoot = 1.5f, speed = 24f, sweepRadius = 0.9f, damageMultiplier = 1f, recovery = 0.3f,
        };

        [Header("4 Q 고속화")]
        public HasteSpec haste = new HasteSpec { displayName = "고속화", duration = 5f, worldScale = 0.35f, cooldown = 20f, fadeIn = 0.2f, fadeOut = 0.6f };

        [Header("고속화 연출")]
        [Tooltip("화면 전체에 덮는 색(알파 = 가장 셀 때 진하기). 화면 위 UI 한 장이라 후처리(Volume)가 없어도 보인다")]
        public Color hasteTint = new Color(0.55f, 0.75f, 1f, 0.1f);
        [Tooltip("가장자리 비네트 색(알파 = 가장 셀 때 가장자리 진하기)")]
        public Color hasteVignette = new Color(0.05f, 0.1f, 0.2f, 0.55f);
        [Tooltip("돌진 할퀴기 이펙트 크기 배율(평타 이펙트 기준)")]
        [Min(0.1f)] public float dashEffectScale = 1.3f;

        public BeastMeleeLadder ToLadder() => new BeastMeleeLadder(stages, swift, reach, dash, haste);
    }
}
