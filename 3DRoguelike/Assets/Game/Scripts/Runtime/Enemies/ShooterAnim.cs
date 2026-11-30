using UnityEngine;

namespace Game
{
    /// <summary>
    /// 사람형 사격 적(⑤ 수트 사격병 · E-06 보스) 애니메이터의 상태 · 파라미터 이름 한 곳(3-14). 컨트롤러는 <c>SuitShooterSetup.BuildController</c>가 이 이름으로 만든다.
    /// 공통 이름(Locomotion · Death · Hit 레이어)은 <see cref="EnemyAnim"/>과 같아 <see cref="Enemy"/>의 맞음 · 죽음이 그대로 쓴다.
    /// 동작(Mixamo, Art/Facility/E06/Animations/E06@{이름}.fbx): Locomotion = 2D 블렌드(MoveX · MoveZ, 몸 기준 m/s — 대기 · 걷기 · 달리기 · 뒷걸음 · 옆걸음),
    /// Aim = RifleAimingIdle, Fire = FiringRifle, Reload = Reloading, Ready = RifleIdle(방패 자세 대역), Death = DeathFromTheFront, Hit 레이어(더하기) = HitReaction.
    /// 새 ⑤ 종 모델도 같은 Humanoid 동작을 입혀 이 컨트롤러 구조를 쓴다.
    /// </summary>
    public static class ShooterAnim
    {
        public const string MoveXParameter = "MoveX";
        public const string MoveZParameter = "MoveZ";
        /// <summary>재생 빠르기 배율(재장전을 수치 시간에 맞춤 · 보스 격노).</summary>
        public const string TempoParameter = "Tempo";

        public const string LocomotionState = EnemyAnim.LocomotionState;
        public const string AimState = "Aim";
        public const string FireState = "Fire";
        public const string ReloadState = "Reload";
        /// <summary>총을 내려 든 자세(RifleIdle) — 보스 방패 · 차지 자세 대역(전용 동작이 생기면 표만 바꿈).</summary>
        public const string ReadyState = "Ready";
        public const string DeathState = EnemyAnim.DeathState;
        public const string HitState = EnemyAnim.HitState;
        /// <summary>방패 막기 자세(SwordAndShieldBlockIdle, 루프) — E-06 에너지 방패.</summary>
        public const string ShieldState = "Shield";
        /// <summary>가슴을 펴고 포효(StandingTauntBattlecry) — E-06 격노 전환, 길이는 격노 전환 시간에 맞춰 구움.</summary>
        public const string TauntState = "Taunt";
        /// <summary>바닥에서 일어섬(StandingUp) — E-06 등장 앞부분.</summary>
        public const string StandUpState = "StandUp";
        /// <summary>재장전 끝부분(Reloading 뒤쪽 구간) — E-06 등장 뒷부분.</summary>
        public const string ReloadEndState = "ReloadEnd";

        /// <summary>상체 레이어(덮어쓰기, 상체 Avatar Mask): 옆걸음하며 쏘기 — 하체는 Base의 Locomotion(Strafe), 상체는 조준 · 사격. 무게는 코드가 0/1로.</summary>
        public const int UpperLayer = 2;
        public const string UpperLayerName = "Upper";
        public const string UpperNoneState = "UpperNone";
        public const string UpperAimState = "UpperAim";
        public const string UpperFireState = "UpperFire";

        public static readonly int MoveX = Animator.StringToHash(MoveXParameter);
        public static readonly int MoveZ = Animator.StringToHash(MoveZParameter);
        public static readonly int Tempo = Animator.StringToHash(TempoParameter);
        public static readonly int Locomotion = Animator.StringToHash(LocomotionState);
        public static readonly int Aim = Animator.StringToHash(AimState);
        public static readonly int Fire = Animator.StringToHash(FireState);
        public static readonly int Reload = Animator.StringToHash(ReloadState);
        public static readonly int Ready = Animator.StringToHash(ReadyState);
        public static readonly int Death = Animator.StringToHash(DeathState);
        public static readonly int Hit = Animator.StringToHash(HitState);
        public static readonly int Shield = Animator.StringToHash(ShieldState);
        public static readonly int Taunt = Animator.StringToHash(TauntState);
        public static readonly int StandUp = Animator.StringToHash(StandUpState);
        public static readonly int ReloadEnd = Animator.StringToHash(ReloadEndState);
        public static readonly int UpperNone = Animator.StringToHash(UpperNoneState);
        public static readonly int UpperAim = Animator.StringToHash(UpperAimState);
        public static readonly int UpperFire = Animator.StringToHash(UpperFireState);

        /// <summary>상체 레이어를 켜고 그 상태로(없는 컨트롤러면 건너뜀). state = 0이면 끈다.</summary>
        public static void SetUpper(Animator animator, int state)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null || animator.layerCount <= UpperLayer) return;
            if (state == 0)
            {
                animator.SetLayerWeight(UpperLayer, 0f);
                return;
            }
            animator.SetLayerWeight(UpperLayer, 1f);
            animator.CrossFadeInFixedTime(state, 0.08f, UpperLayer, 0f);
        }
    }
}
