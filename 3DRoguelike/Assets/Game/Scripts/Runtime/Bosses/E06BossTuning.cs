using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 프로토타입 E-06 보스 수치(BALANCE 15-4, `Data/Bosses/E06BossTuning.asset`, Evolution 시설 던전 — 연구동). 공통 칸은 <see cref="BossTuning"/>, 패턴은 <see cref="E06Boss"/>.
    /// 늑대 ⑤ 미래형 수트 + 레이저포 · 소총 · 에너지 방패(결정 2026-11-30 사용자 "시설의 보스는 수트입은 프로토타입 E-06으로 해줘", 모델 "늑대로 해줘").
    /// 패턴: 레이저포 차지 빔 · 소총 연사 + 옆걸음 · 에너지 방패 · (격노부터) 바닥 레이저 격자. 격노 전환 = 레이저 격자 한 번.
    /// 정한 것(Claude, 확인 필요, 2026-11-30): 아래 값 전부(체력 800은 감독 제안). 키 = modelScale(m).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Boss Tuning (E-06)", fileName = "E06BossTuning")]
    public sealed class E06BossTuning : BossTuning
    {
        public override BossPattern[] Patterns => BossPatternSets.E06;
        public override BossPattern[] EnragedOnlyPatterns => BossPatternSets.E06EnragedOnly;

        public E06BossTuning()
        {
            displayName = "프로토타입 E-06";
            enragedLabel = "과부하";
            maxHealth = 800;
            experience = 70; // 호랑이 60보다 많게(마지막 보스)
            introTime = 2.5f;
            fightDelay = 0.8f;
            turnSpeed = 200f;
            idleTime = new Vector2(1.0f, 1.6f);
            enragedIdleTime = new Vector2(0.6f, 1.0f);
            enrageHealthRatio = 0.5f;
            bodyRadius = 0.8f;
            contactDamage = 8;
            contactName = "몸통 밀치기";
            modelScale = 2.3f;
            corpseTime = 4f;
        }

        [Header("움직임")]
        [Tooltip("대기 중 이 거리(m) 안쪽으로 오면 물러나고, 바깥이면 다가간다")]
        public Vector2 keepDistance = new Vector2(6f, 12f);
        [Min(0.1f)] public float walkSpeed = 2.2f;
        [Tooltip("옆걸음(소총 연사) 빠르기(m/s)")]
        [Min(0.1f)] public float strafeSpeed = 3.0f;
        [Min(0f)] public float contactHeight = 2.0f;
        [Min(0f)] public float contactPush = 7f;
        [Tooltip("격노 뒤 빠르기 배율: 예고 · 빈틈은 나누고 동작은 빨라진다")]
        [Min(1f)] public float enragedTempo = 1.2f;
        [Tooltip("플레이어 발밑에서 몸 가운데까지(m) — 조준 높이")]
        [Min(0f)] public float targetCenterHeight = 0.9f;

        [Header("패턴 1: 레이저포 차지 빔")]
        [Tooltip("조준선 예고(초) — 이때 방향이 정해짐. 격노는 tempo로 나눔")]
        [Min(0.05f)] public float beamAimTime = 1.0f;
        [Tooltip("격노 때 두 번째 빔 예고(초, 다시 겨눔)")]
        [Min(0.05f)] public float beamReaimTime = 0.7f;
        [Tooltip("빔 수(격노 전 · 뒤)")]
        [Min(1)] public int beams = 1;
        [Min(1)] public int enragedBeams = 2;
        [Tooltip("빔 폭(m)")]
        [Min(0.1f)] public float beamWidth = 1.4f;
        [Tooltip("빔이 켜져 있는 시간(초) — 맞히는 것은 한 번")]
        [Min(0.05f)] public float beamTime = 0.5f;
        [Tooltip("빔 최대 길이(m) — 벽 · 엄폐물에서 멈춤")]
        [Min(1f)] public float beamRange = 40f;
        [Min(0)] public int beamDamage = 30;
        [Min(0f)] public float beamPush = 8f;
        [Tooltip("빔 뒤 빈틈(초)")]
        [Min(0f)] public float beamRecover = 1.0f;
        [Min(0f)] public float beamShake = 0.5f;
        public string beamName = "레이저포";
        [Tooltip("차지 동안 상체를 뒤로 젖히는 각도(도, 예고 끝에 최대)")]
        [Range(0f, 30f)] public float beamChargeLean = 10f;
        [Tooltip("발사 반동: 상체가 뒤로 튀는 각도(도) · 몸이 뒤로 밀리는 거리(m) · 돌아오는 시간(초)")]
        [Range(0f, 40f)] public float beamRecoilAngle = 16f;
        [Min(0f)] public float beamRecoilPush = 0.5f;
        [Min(0.05f)] public float beamRecoilTime = 0.35f;

        [Header("패턴 2: 소총 연사 + 옆걸음")]
        [Tooltip("연사 횟수(격노 전 · 뒤)")]
        [Min(1)] public int bursts = 3;
        [Min(1)] public int enragedBursts = 4;
        [Tooltip("연사마다 조준선 예고(초)")]
        [Min(0.05f)] public float burstAimTime = 0.45f;
        [Min(1)] public int burstShots = 3;
        [Min(0.02f)] public float shotInterval = 0.12f;
        [Tooltip("연사 사이(초, 옆걸음 계속)")]
        [Min(0f)] public float burstGap = 0.35f;
        [Min(0)] public int bulletDamage = 8;
        [Min(1f)] public float bulletSpeed = 20f;
        [Min(1f)] public float bulletRange = 35f;
        [Min(0.05f)] public float bulletHitRadius = 0.45f;
        [Tooltip("발마다 퍼짐(도)")]
        [Min(0f)] public float burstSpread = 3f;
        [Tooltip("연사가 끝난 뒤 빈틈(초)")]
        [Min(0f)] public float strafeRecover = 0.6f;
        public string rifleName = "소총 연사";

        [Header("패턴 3: 에너지 방패")]
        [Tooltip("방패 유지(초, 격노 전 · 뒤)")]
        [Min(0.1f)] public float shieldTime = 4f;
        [Min(0.1f)] public float enragedShieldTime = 5f;
        [Tooltip("방패가 막는 앞쪽 각도(전체, 도) — 플레이어가 이 안에 있으면 총 · 근접 피해 없음")]
        [Range(10f, 360f)] public float shieldArc = 140f;
        [Tooltip("방패를 든 동안 도는 빠르기(도/초) — 느려서 옆 · 뒤로 돌아갈 수 있음")]
        [Min(0f)] public float shieldTurnSpeed = 55f; // 6 m에서 달려 도는 플레이어(6.4 m/s ≈ 61°/초)보다 느리게
        [Tooltip("방패를 든 동안 단발 간격(초)")]
        [Min(0.1f)] public float shieldShotInterval = 1.0f;
        [Tooltip("방패를 내린 뒤 빈틈(초)")]
        [Min(0f)] public float shieldRecover = 0.9f;
        public string shieldShotName = "방패 사격";

        [Header("패턴 4: 바닥 레이저 격자 (격노부터 · 격노 전환도 이것 한 번)")]
        [Tooltip("줄 간격(m) — 줄 사이가 피할 자리")]
        [Min(1f)] public float gridSpacing = 3.2f;
        [Tooltip("줄 폭(m)")]
        [Min(0.1f)] public float gridLineWidth = 1.0f;
        [Tooltip("줄 예고(초)")]
        [Min(0.05f)] public float gridWarnTime = 1.2f;
        [Tooltip("켜져 있는 시간(초) — 맞히는 것은 한 번")]
        [Min(0.05f)] public float gridActiveTime = 0.4f;
        [Tooltip("물결 수(가로 · 세로 번갈아)")]
        [Min(1)] public int gridWaves = 2;
        [Min(0)] public int gridDamage = 20;
        [Tooltip("플레이어 발이 이만큼 넘게 떠 있으면(점프) 안 맞음(m)")]
        [Min(0f)] public float gridJumpClearance = 0.4f;
        [Min(0f)] public float gridRecover = 0.8f;
        public string gridName = "레이저 격자";

        [Header("격노 전환 (과부하)")]
        [Tooltip("가슴을 펴고 포효(StandingTauntBattlecry) 길이(초) — 동작 빠르기를 이 시간에 맞춰 구움, 끝나면 레이저 격자. 바꾸면 Setup Floor")]
        [Min(0.1f)] public float enrageTauntTime = 2.0f;
        [Min(0f)] public float enrageShake = 0.4f;

        [Header("등장 (피해 없음)")]
        [Tooltip("등장 전체(초) = 바닥에서 일어섬(StandingUp) + 총 장전 끝(Reloading 뒤쪽). 두 값의 합")]
        [Min(0f)] public float entranceTime = 2.5f;
        [Tooltip("일어서는 시간(초) — 원본 1.67초")]
        [Min(0.1f)] public float entranceStandTime = 1.7f;
        [Tooltip("장전 끝 시간(초) — 원본 구간 약 1.3초를 빠르게")]
        [Min(0.1f)] public float entranceReloadTime = 0.8f;
        [Tooltip("장전 끝 흔들림 세기")]
        [Min(0f)] public float entranceShake = 0.35f;
    }
}
