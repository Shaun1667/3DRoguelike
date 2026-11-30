using UnityEngine;

namespace Game
{
    /// <summary>
    /// 사람형 사격 적 수치(3-14, BALANCE 9-2, `Data/Enemies/GuardTuning.asset` = Evolution 경비병). 행동은 <see cref="Shooter"/>.
    /// 거리 유지(가까우면 뒷걸음 · 사이면 옆걸음) → 조준선 예고 → 연사(투사체, 구르기로 피함) → 탄창이 비면 재장전(빈틈).
    /// 다른 ⑤ 수트 종도 이 수치 클래스로 에셋을 하나씩 만든다(새 종 = 에셋 + SuitShooterSetup.Suits 한 줄).
    /// 정한 것(Claude, 확인 필요, 2026-11-30): 아래 값 전부. 지역 배율(시설 체력 ×1.5 · 피해 ×1.3)은 구성 표 단계에서 곱해진다.
    /// 재장전 시간을 바꾸면 Setup Test Room을 다시 실행한다(재장전 동작 빠르기를 굽는다).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Enemy Tuning (Shooter)", fileName = "ShooterTuning")]
    public sealed class ShooterTuning : EnemyTuning
    {
        public ShooterTuning()
        {
            displayName = "Evolution 경비병";
            evolvedDisplayName = "Evolution 경비병";
            maxHealth = 40;
            moveSpeed = 3.2f;
            turnSpeed = 360f;
            experience = 6;
            evolvedExperience = 6;
            spawnTime = 1f;
            evolvedCorpseTime = 2.6f;
        }

        [Header("거리 유지")]
        [Tooltip("이보다 가까우면 뒷걸음질(m)")]
        [Min(0f)] public float keepMin = 8f;
        [Tooltip("이보다 멀거나 쏠 길이 막혔으면 다가감(m) — 달리기 moveSpeed")]
        [Min(0f)] public float keepMax = 14f;
        [Tooltip("뒷걸음 빠르기(m/s)")]
        [Min(0.1f)] public float retreatSpeed = 1.8f;
        [Tooltip("옆걸음 빠르기(m/s)")]
        [Min(0.1f)] public float strafeSpeed = 1.8f;
        [Tooltip("옆걸음 한 번 길이(초) — 끝나면 반대쪽")]
        [Min(0.1f)] public float strafeTime = 1.4f;
        [Tooltip("뒷걸음 · 옆걸음 한 번에 찍는 거리(m)")]
        [Min(0.5f)] public float stepDistance = 2.5f;

        [Header("사격")]
        [Tooltip("조준선 예고(초) — 이때 정한 방향으로 쏜다")]
        [Min(0.05f)] public float aimTime = 0.5f;
        [Tooltip("한 번에 쏘는 발 수(연사)")]
        [Min(1)] public int burstShots = 3;
        [Tooltip("연사 간격(초)")]
        [Min(0.02f)] public float shotInterval = 0.15f;
        [Tooltip("연사 뒤 다음 조준까지(초)")]
        [Min(0f)] public float burstCooldown = 1.4f;
        [Tooltip("연사 뒤 멈춰 서 있는 시간(초)")]
        [Min(0f)] public float burstRecover = 0.3f;
        [Tooltip("탄창(발) — 비면 재장전")]
        [Min(1)] public int magazine = 9;
        [Tooltip("재장전(초) — 쏘지 않고 서 있는 빈틈")]
        [Min(0.1f)] public float reloadTime = 2.2f;
        [Min(0)] public int bulletDamage = 5;
        [Tooltip("총알 빠르기(m/s)")]
        [Min(1f)] public float bulletSpeed = 18f;
        [Tooltip("총알 사거리(m)")]
        [Min(1f)] public float bulletRange = 30f;
        [Tooltip("맞는 반지름(m, 플레이어 몸 가운데까지)")]
        [Min(0.05f)] public float bulletHitRadius = 0.45f;
        [Tooltip("발마다 퍼짐(도, 좌우) — 연사 가운데 발이 조준선")]
        [Min(0f)] public float burstSpread = 2.5f;
        [Tooltip("플레이어 발밑에서 몸 가운데까지(m)")]
        [Min(0f)] public float targetCenterHeight = 0.9f;
        public string attackName = "소총 연사";
    }
}
