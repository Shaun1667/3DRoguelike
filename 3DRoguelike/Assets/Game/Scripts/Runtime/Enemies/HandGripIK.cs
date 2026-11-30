using UnityEngine;

namespace Game
{
    /// <summary>
    /// 사람형(Humanoid) 적의 왼손을 총 앞 손잡이에 붙인다(3-14). Animator와 같은 오브젝트에 두고, 그 레이어에 IK Pass가 켜져 있어야 한다(SuitShooterSetup).
    /// 오른손은 총을 쥔 뼈(총이 오른손 뼈 아래에 붙음), 왼손만 IK. 재장전 · 죽음처럼 왼손이 총을 놓는 동작에서는 <see cref="Weight"/>를 0으로 내린다.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class HandGripIK : MonoBehaviour
    {
        [Tooltip("왼손이 잡을 곳(총 앞 손잡이). 앞 = 손바닥이 향할 쪽은 따지지 않고 자리만 맞춘다")]
        [SerializeField] private Transform leftGrip;
        [Tooltip("손을 붙였다 떼는 빠르기(1/초)")]
        [SerializeField] private float blendSpeed = 8f;

        private Animator animator;
        private float weight;

        /// <summary>목표 무게(0 = 동작 그대로, 1 = 손잡이에 붙음).</summary>
        public float Weight { get; set; } = 1f;
        public Transform LeftGrip => leftGrip;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            weight = Weight;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            // IK Pass가 켜진 레이어마다 불린다(Base · 상체 덮어쓰기 레이어) — 나중 레이어가 팔을 덮어도 왼손이 손잡이에 남게 매번 건다
            if (leftGrip == null || animator == null) return;
            if (layerIndex == 0) weight = Mathf.MoveTowards(weight, Weight, blendSpeed * Time.deltaTime);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, weight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            if (weight > 0f) animator.SetIKPosition(AvatarIKGoal.LeftHand, leftGrip.position);
        }
    }
}
