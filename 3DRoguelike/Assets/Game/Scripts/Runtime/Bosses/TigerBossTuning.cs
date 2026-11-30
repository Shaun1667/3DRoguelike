using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 변이 호랑이 보스 수치(BALANCE 15-3, `Data/Bosses/TigerBossTuning.asset`, 오염 지대 던전 — 오염된 정수장). 공통 칸은 <see cref="BossTuning"/>, 패턴은 <see cref="TigerBoss"/>.
    /// 빠르고 날랜 맹수형: 연속 돌진(예고 길 · 벽에 박으면 기절) · 옆으로 돌아 덮치기(예고 원 · 착지 충격) · 앞발 연속 할퀴기(부채꼴) · 오염 포효(둘레 원 + 독 웅덩이).
    /// 강화(격노) = 오염 포효 한 번(격노 세기) + 예고 · 빈틈이 짧아지고(tempo) 돌진이 빨라짐 · 돌진 3번 · 할퀴기 3번 · 덮치기 원 넓어짐 · 웅덩이 늘어남.
    /// 거리는 모델 길이(<see cref="BossTuning.modelScale"/> = 앞뒤 길이 m) 기준. 동작 재생 빠르기는 TigerBossSetup이 이 시간들로 굽는다 — 시간을 바꾸면 Setup Floor를 다시 실행한다.
    /// 정한 것(Claude, 확인 필요, 2026-11-30): 아래 값 전부(체력 650만 감독 제안).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Boss Tuning (Tiger)", fileName = "TigerBossTuning")]
    public sealed class TigerBossTuning : BossTuning
    {
        public override BossPattern[] Patterns => BossPatternSets.Tiger;

        public TigerBossTuning()
        {
            // 공통 칸의 호랑이 값(새 에셋을 만들 때만 쓰인다 — 에셋 값이 우선)
            displayName = "변이 호랑이";
            enragedLabel = "격노";
            maxHealth = 650;
            experience = 60; // 곰 40 · 까치 50보다 많게
            introTime = 2.5f;
            fightDelay = 0.8f;
            turnSpeed = 120f;
            idleTime = new Vector2(1.1f, 1.8f);
            enragedIdleTime = new Vector2(0.6f, 1.0f);
            enrageHealthRatio = 0.5f;
            bodyRadius = 2.0f;
            contactDamage = 12;
            contactName = "몸통 부딪치기";
            modelScale = 6f;
            corpseTime = 4f;
        }

        [Header("움직임")]
        [Tooltip("대기 중 플레이어가 이보다 멀면 걸어서 다가간다(m, 몸 가운데끼리)")]
        [Min(0f)] public float idleWalkDistance = 8f;
        [Min(0.1f)] public float walkSpeed = 1.6f;
        [Tooltip("할퀴기 전 다가가기 · 덮치기 전 옆으로 돌기 빠르기(m/s)")]
        [Min(0.1f)] public float runSpeed = 7f;
        [Tooltip("달리면서 도는 각도(도/초)")]
        [Min(0f)] public float runTurnSpeed = 260f;
        [Tooltip("몸통 피해 높이(m) — 플레이어 발이 이보다 높으면 몸통에 안 맞음")]
        [Min(0f)] public float contactHeight = 2.6f;
        [Tooltip("몸통에 부딪히면 바깥으로 밀려나는 빠르기(m/s)")]
        [Min(0f)] public float contactPush = 9f;
        [Tooltip("강화 뒤 빠르기 배율: 예고 · 빈틈 시간은 이것으로 나누고 돌진 빠르기에는 곱한다")]
        [Min(1f)] public float enragedTempo = 1.25f;

        [Header("패턴 1: 연속 돌진")]
        [Tooltip("첫 돌진 예고(웅크리며 바닥에 돌진 길) 시간(초)")]
        [Min(0.05f)] public float chargeWindup = 0.8f;
        [Tooltip("두 번째부터 다시 겨누는 예고 시간(초)")]
        [Min(0.05f)] public float chargeRewindup = 0.6f;
        [Min(0.1f)] public float chargeSpeed = 13f;
        [Tooltip("한 번 돌진 거리(m) — 플레이어를 지나치게 짧게. 그 전에 벽(경기장 끝)에 닿으면 박고 기절, 남은 돌진 없음")]
        [Min(0f)] public float chargeDistance = 14f;
        [Tooltip("예고 길 폭(m)")]
        [Min(0.1f)] public float chargeLaneWidth = 3.0f;
        [Tooltip("돌진 횟수(강화 전 · 뒤)")]
        [Min(1)] public int charges = 2;
        [Min(1)] public int enragedCharges = 3;
        [Min(0)] public int chargeDamage = 25;
        [Tooltip("맞으면 옆으로 밀려나는 빠르기(m/s)")]
        [Min(0f)] public float chargePush = 11f;
        [Tooltip("벽에 박은 뒤 기절(초)")]
        [Min(0f)] public float stunTime = 2.2f;
        [Tooltip("마지막 돌진 뒤 빈틈(초)")]
        [Min(0f)] public float chargeRecover = 0.6f;
        [Min(0f)] public float wallShake = 0.9f;
        public string chargeName = "돌진";

        [Header("패턴 2: 옆으로 돌아 덮치기")]
        [Tooltip("플레이어 옆(조준선에서 이 각도) 자리로 달려 돈다(도)")]
        [Range(0f, 120f)] public float flankAngle = 75f;
        [Tooltip("돌아 들어갈 자리: 플레이어에서 이 거리(m)")]
        [Min(0f)] public float flankDistance = 8f;
        [Tooltip("돌아 들어가는 최대 시간(초)")]
        [Min(0f)] public float flankTime = 1.2f;
        [Tooltip("웅크리는 예고(덮칠 자리에 바닥 원) 시간(초)")]
        [Min(0.05f)] public float pounceWindup = 0.8f;
        [Tooltip("공중 시간(초)")]
        [Min(0.05f)] public float pounceAirTime = 0.5f;
        [Tooltip("덮치기 클립(Pounce, 원래 빠르기 초): 웅크림 끝(24프레임) · 착지(39) · 끝(57). 뛰는 높이는 클립 루트에 들어 있어 게임은 수평만 옮긴다")]
        [Min(0.01f)] public float pounceCrouchClip = 0.8f;
        [Min(0.01f)] public float pounceLandClip = 1.3f;
        [Min(0.01f)] public float pounceClipLength = 1.9f;
        [Tooltip("가장 멀리 덮치는 거리(m)")]
        [Min(0f)] public float pounceMaxDistance = 14f;
        [Tooltip("착지 원 반지름(m)")]
        [Min(0.1f)] public float pounceRadius = 3.4f;
        [Tooltip("강화 뒤 원 반지름 배율")]
        [Min(1f)] public float enragedPounceRadiusMultiplier = 1.25f;
        [Min(0)] public int pounceDamage = 30;
        [Tooltip("맞으면 원 가운데에서 바깥으로 밀려나는 빠르기(m/s)")]
        [Min(0f)] public float pouncePush = 16f;
        [Tooltip("플레이어 발이 바닥에서 이만큼 넘게 떠 있으면(점프) 맞지 않음(m)")]
        [Min(0f)] public float pounceJumpClearance = 0.4f;
        [Tooltip("착지 뒤 빈틈(초)")]
        [Min(0f)] public float pounceRecover = 0.9f;
        [Min(0f)] public float pounceShake = 0.7f;
        public string pounceName = "덮치기";

        [Header("패턴 3: 앞발 연속 할퀴기")]
        [Tooltip("이 거리 안이면 할퀴기 시작(m, 몸 가운데끼리)")]
        [Min(0f)] public float clawStartRange = 5f;
        [Tooltip("다가가는 최대 시간(초)")]
        [Min(0f)] public float clawApproachTime = 1.8f;
        [Tooltip("첫 할퀴기 예고(바닥 부채꼴) 시간(초)")]
        [Min(0.05f)] public float clawWindup = 0.75f;
        [Tooltip("두 번째부터 예고(다시 겨눔) 시간(초)")]
        [Min(0.05f)] public float clawChainWindup = 0.7f;
        [Tooltip("할퀴기 횟수(강화 전 · 뒤)")]
        [Min(1)] public int claws = 2;
        [Min(1)] public int enragedClaws = 3;
        [Tooltip("부채꼴 반지름(m, 몸 가운데부터)")]
        [Min(0.1f)] public float clawRadius = 5f;
        [Tooltip("부채꼴 전체 각도(도)")]
        [Range(10f, 360f)] public float clawAngle = 100f;
        [Tooltip("할퀼 때마다 앞으로 내딛는 거리(m)")]
        [Min(0f)] public float clawStep = 1.2f;
        [Tooltip("할퀴기 클립(Claw_R · Claw_L)에서 앞발이 닿는 순간(초, 원래 빠르기 — 10프레임) = 예고 끝")]
        [Min(0.01f)] public float clawHitClip = 10f / 30f;
        [Min(0)] public int clawDamage = 15;
        [Min(0f)] public float clawPush = 5f;
        [Tooltip("마지막 할퀴기 뒤 빈틈(초)")]
        [Min(0f)] public float clawRecover = 0.8f;
        public string clawName = "앞발 할퀴기";

        [Header("패턴 4: 오염 포효 (격노 전환도 이것 한 번)")]
        [Tooltip("예고(호랑이 둘레 바닥 원 · 고개를 숙임) 시간(초) — 끝에 일어서며 포효")]
        [Min(0.05f)] public float roarWindup = 1.2f;
        [Tooltip("피해 원 반지름(m, 몸 가운데부터)")]
        [Min(0.1f)] public float roarRadius = 6.5f;
        [Min(1f)] public float enragedRoarRadiusMultiplier = 1.2f;
        [Tooltip("포효 클립(Roar, 원래 빠르기 초): 포효 시작(21프레임) = 피해 순간 · 클립 길이(57)")]
        [Min(0.01f)] public float roarHitClip = 0.7f;
        [Min(0.01f)] public float roarClipLength = 1.9f;
        [Min(0)] public int roarDamage = 15;
        [Min(0f)] public float roarPush = 12f;
        [Tooltip("포효 뒤 빈틈(초)")]
        [Min(0f)] public float roarRecover = 1.0f;
        [Min(0f)] public float roarShake = 0.6f;
        public string roarName = "오염 포효";
        [Tooltip("포효 때 둘레에 남기는 독 웅덩이 수(강화 전 · 뒤) — 두꺼비 독 웅덩이를 쓴다")]
        [Min(0)] public int puddles = 5;
        [Min(0)] public int enragedPuddles = 8;
        [Tooltip("웅덩이 자리: 호랑이 가운데에서 이 거리(m) 둘레에 고르게")]
        [Min(0f)] public float puddleRing = 7.5f;
        [Min(0.1f)] public float puddleRadius = 2f;
        [Tooltip("웅덩이가 남는 시간(초)")]
        [Min(0.1f)] public float puddleTime = 6f;
        [Tooltip("웅덩이 안에서 간격마다 피해")]
        [Min(0)] public int puddleDamage = 5;
        [Min(0.1f)] public float puddleInterval = 1f;
        public string puddleName = "오염 웅덩이";
        [Tooltip("독 웅덩이 프리팹(두꺼비 것 — EnemySetup이 만든다)")]
        public PoisonPuddle puddlePrefab;

        [Header("등장 (피해 없음)")]
        [Tooltip("등장 포효 길이(초): 고개를 숙였다가 일어서며 포효")]
        [Min(0f)] public float entranceTime = 2f;
        [Tooltip("등장 포효 흔들림: 길이 = y − x(초), 시작은 포효 클립의 포효 순간")]
        public Vector2 entranceShakeWindow = new Vector2(0.8f, 1.6f);
        [Min(0f)] public float entranceShake = 0.35f;
        public bool roarOnEntrance = true;
    }
}
