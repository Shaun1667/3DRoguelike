using System.Collections;
using Game.Rules;
using Unity.Cinemachine;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 변이 호랑이 보스(오염 지대 던전 — 오염된 정수장). 빠르고 날랜 맹수형(<see cref="BossPatternSets.Tiger"/>):
    ///  1. 연속 돌진 — 예고 길 뒤 짧고 빠르게 곧장, 다시 겨눠 또 한 번(격노: 3번). 벽에 박으면 기절하고 남은 돌진 없음(때릴 틈).
    ///  2. 옆으로 돌아 덮치기 — 플레이어 옆으로 달려 돈 뒤 웅크리며 덮칠 자리에 원 예고 → 뛰어 착지: 원 안이면 피해 + 크게 밀림(점프로도 피함, 격노: 원 넓어짐).
    ///  3. 앞발 연속 할퀴기 — 다가와 앞 부채꼴 예고 뒤 할큄, 매번 다시 겨눠 2번(격노: 3번).
    ///  4. 오염 포효 — 둘레 원 예고 뒤 포효: 원 안이면 피해 + 밀림, 둘레에 독 웅덩이(두꺼비 것)를 남김(격노: 원 넓어지고 웅덩이 늘어남).
    /// 등장: 이름 표시 + 포효(피해 없음) + 화면 흔들림. 격노(체력 50% 이하): 오염 포효 한 번(격노 세기) 뒤 예고 · 빈틈이 짧아지고 돌진이 빨라짐.
    /// 예고는 시작할 때 방향 · 자리를 고정한다. 수치는 <see cref="TigerBossTuning"/>.
    /// 동작(그레이박스, 2026-11-30): 호랑이 ② 클립(Idle · Walk · Run · ChargeWindup · Charge · Stun · Hit · Death)을 재생 빠르기와 조합으로 쓴다 —
    /// 할퀴기 · 덮치기 · 포효 전용 동작이 생기면 TigerBossSetup의 상태 표만 바꾼다(상태 이름은 아래 상수).
    /// </summary>
    public sealed class TigerBoss : Boss
    {
        public const string LocomotionState = "Locomotion";
        public const string ChargeWindupState = "ChargeWindup";
        public const string ChargeState = "Charge";
        public const string StunState = "Stun";
        /// <summary>덮치기 한 벌(Pounce 클립: 웅크림 → 공중 → 착지 → 일어남). 구간마다 재생 빠르기를 Tempo로 맞춘다.</summary>
        public const string PounceState = "Pounce";
        /// <summary>오른발 · 왼발 할퀴기 한 번(예고 끝 = 닿는 프레임 10). 연속이면 번갈아.</summary>
        public const string ClawState = "ClawR";
        public const string ClawLeftState = "ClawL";
        /// <summary>포효 한 벌(Roar 클립: 일어섬 → 포효 21 → 앞발 내려찍기 46). 예고 · 빈틈에 맞춰 Tempo로.</summary>
        public const string RoarState = "Roar";
        public const string DeathState = "Death";
        public const string HitState = "Hit";
        public const string SpeedParameter = "Speed";
        public const string TempoParameter = "Tempo";
        public const int HitLayer = 1;

        private static readonly int LocomotionId = Animator.StringToHash(LocomotionState);
        private static readonly int ChargeWindupId = Animator.StringToHash(ChargeWindupState);
        private static readonly int ChargeId = Animator.StringToHash(ChargeState);
        private static readonly int StunId = Animator.StringToHash(StunState);
        private static readonly int PounceId = Animator.StringToHash(PounceState);
        private static readonly int ClawId = Animator.StringToHash(ClawState);
        private static readonly int ClawLeftId = Animator.StringToHash(ClawLeftState);
        private static readonly int RoarId = Animator.StringToHash(RoarState);
        private static readonly int DeathId = Animator.StringToHash(DeathState);
        private static readonly int HitId = Animator.StringToHash(HitState);
        private static readonly int SpeedId = Animator.StringToHash(SpeedParameter);
        private static readonly int TempoId = Animator.StringToHash(TempoParameter);

        private const int FanSegments = 24;
        /// <summary>할퀴기 예고 높이(바닥 위, m) — 독 웅덩이(0.01) · 다른 예고(0.02)와 같은 높이에서 깜빡이며 겹쳐 보이지 않게.</summary>
        private const float ClawWarningLift = 0.035f;
        /// <summary>연속 할퀴기 보이는 순서: 예고는 꼭짓점에서 퍼져 나오고(ClawGrowTime), 할킨 뒤 잠깐 밝게 번쩍(ClawFlashTime) 사라진 다음에야 다음 예고가 나온다.
        /// 판정 · 시간(예고 · 사이 0.1초 · 빈틈)은 그대로 — 번쩍은 그 사이 시간 안에서만.</summary>
        private const float ClawGrowTime = 0.15f, ClawFlashTime = 0.07f, ClawChainGap = 0.1f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock clawBlock;

        [SerializeField] private TigerBossTuning tuning;
        [Tooltip("돌진 길 예고(1 × 1 상자)")]
        [SerializeField] private GameObject laneWarning;
        [Tooltip("덮치기 착지 예고(원)")]
        [SerializeField] private GameObject pounceWarning;
        [Tooltip("할퀴기 예고(부채꼴 — 메시는 실행 때 수치로)")]
        [SerializeField] private GameObject clawWarning;
        [Tooltip("오염 포효 예고(둘레 원)")]
        [SerializeField] private GameObject roarWarning;
        [Tooltip("머리 뼈(카메라 · 확인용). 비면 몸")]
        [SerializeField] private Transform head;

        private Mesh fanMesh;
        private PlayerController playerController;
        private bool playerControllerLooked;
        private int flankSide = 1;

        public override BossTuning Tuning => tuning;
        public TigerBossTuning TigerTuning => tuning;
        public GameObject LaneWarning => laneWarning;
        public GameObject PounceWarning => pounceWarning;
        public GameObject ClawWarning => clawWarning;
        public GameObject RoarWarning => roarWarning;
        public override Transform Head => head != null ? head : transform;
        protected override float ContactHeight => tuning.contactHeight;

        /// <summary>확인용 횟수.</summary>
        public int WallHits { get; private set; }
        public int Charges { get; private set; }
        public int ChargeHits { get; private set; }
        public int PounceHits { get; private set; }
        public int ClawSwings { get; private set; }
        public int ClawHits { get; private set; }
        public int Roars { get; private set; }
        public int RoarHits { get; private set; }
        public int PuddlesLeft { get; private set; }
        public bool LastAttackCaughtPlayer { get; private set; }

        private float Tempo => IsEnraged ? tuning.enragedTempo : 1f;

        protected override void Awake()
        {
            base.Awake();
            foreach (GameObject warning in new[] { laneWarning, pounceWarning, clawWarning, roarWarning }) warning.transform.SetParent(transform.parent, true);
            fanMesh = BuildFan(tuning.clawAngle);
            clawWarning.GetComponent<MeshFilter>().sharedMesh = fanMesh;
            HideWarnings();
            SetFloat(TempoId, 1f);
        }

        private void OnDestroy()
        {
            if (laneWarning != null) Destroy(laneWarning);
            if (pounceWarning != null) Destroy(pounceWarning);
            if (clawWarning != null) Destroy(clawWarning);
            if (roarWarning != null) Destroy(roarWarning);
            if (fanMesh != null) Destroy(fanMesh);
        }

        public override void ResetAnimation()
        {
            SetFloat(SpeedId, 0f);
            SetFloat(TempoId, 1f);
            Play(LocomotionId, 0f);
        }

        // ---------- 대기 · 등장 · 격노 ----------

        protected override void IdleTick()
        {
            FacePlayer(tuning.turnSpeed);
            float speed = 0f;
            if (DistanceToPlayer > tuning.idleWalkDistance)
            {
                speed = tuning.walkSpeed;
                MoveForward(speed);
            }
            SetFloat(SpeedId, speed);
            Bump();
        }

        protected override IEnumerator Entrance() => tuning.roarOnEntrance ? EntranceRoar() : null;

        /// <summary>격노 전환 = 오염 포효 한 번(격노 세기). 패턴 순서(난수)에는 들어가지 않는다.</summary>
        protected override IEnumerator EnragePause()
        {
            SetFloat(TempoId, Tempo);
            return ToxicRoar("격노 포효");
        }

        /// <summary>제자리에서 고개를 숙였다가 일어서며 포효(피해 없음) + 화면 흔들림.</summary>
        /// <summary>제자리에서 포효 클립 한 벌(일어서며 포효, 피해 없음) + 포효 순간부터 화면 흔들림.</summary>
        private IEnumerator EntranceRoar()
        {
            Step = "포효";
            Roars++;
            SetFloat(SpeedId, 0f);
            float rate = tuning.roarClipLength / Mathf.Max(0.01f, tuning.entranceTime);
            SetFloat(TempoId, rate);
            Play(RoarId, 0.15f);
            float shakeAt = tuning.roarHitClip / rate;
            bool shaken = false;
            for (float t = 0f; t < tuning.entranceTime; t += Time.deltaTime)
            {
                if (!shaken && t >= shakeAt)
                {
                    shaken = true;
                    Shake(tuning.entranceShake, tuning.entranceShakeWindow.y - tuning.entranceShakeWindow.x, CinemachineImpulseDefinition.ImpulseShapes.Rumble);
                }
                yield return null;
            }
            ResetTempo();
            Play(LocomotionId, 0.25f);
        }

        protected override IEnumerator RunPattern(BossPattern pattern)
        {
            SetFloat(TempoId, Tempo);
            switch (pattern)
            {
                case BossPattern.Pounce: return Pounce();
                case BossPattern.ClawFlurry: return ClawFlurry();
                case BossPattern.ToxicRoar: return ToxicRoar("오염 포효 예고");
                default: return ChargeVolley();
            }
        }

        // ---------- 패턴 1: 연속 돌진 ----------

        private IEnumerator ChargeVolley()
        {
            int count = IsEnraged ? tuning.enragedCharges : tuning.charges;
            bool caughtAny = false;
            for (int i = 0; i < count; i++)
            {
                Vector3 start = Flat(transform.position);
                Vector3 direction = DirectionToPlayer();
                float length = DistanceToArenaEdge(start, direction, tuning.chargeDistance);
                if (length < tuning.bodyRadius * 2f)
                {
                    // 플레이어가 벽 쪽에 붙어 갈 길이 없으면 방 가운데 쪽으로
                    Vector3 toCenter = Flat(ArenaCenter - start);
                    if (toCenter.sqrMagnitude > 0.01f)
                    {
                        direction = toCenter.normalized;
                        length = DistanceToArenaEdge(start, direction, tuning.chargeDistance);
                    }
                }
                bool reachesWall = length < tuning.chargeDistance - 0.01f;
                Vector3 end = start + direction * length;

                // 예고: 웅크리며 돌진 길 — 이 뒤로 방향은 바뀌지 않는다
                Step = i == 0 ? "돌진 예고" : $"돌진 예고 {i + 1}";
                transform.rotation = Quaternion.LookRotation(direction);
                float laneLength = Mathf.Max(0.1f, length + tuning.bodyRadius);
                laneWarning.transform.SetPositionAndRotation(
                    new Vector3(start.x + direction.x * laneLength * 0.5f, GroundY + 0.02f, start.z + direction.z * laneLength * 0.5f), Quaternion.LookRotation(direction));
                laneWarning.transform.localScale = new Vector3(tuning.chargeLaneWidth, laneWarning.transform.localScale.y, laneLength);
                laneWarning.SetActive(true);
                SetFloat(SpeedId, 0f);
                float windup = (i == 0 ? tuning.chargeWindup : tuning.chargeRewindup) / Tempo;
                Play(ChargeWindupId, 0.1f);
                SetTempoFor(tuning.chargeWindup, i == 0 ? tuning.chargeWindup : tuning.chargeRewindup);
                yield return Still(windup, contact: true);
                laneWarning.SetActive(false);

                Step = "돌진";
                Charges++;
                ResetTempo();
                Play(ChargeId, 0.06f);
                float speed = tuning.chargeSpeed * Tempo;
                bool hit = false;
                while (Flat(end - transform.position).magnitude > 0.01f)
                {
                    Vector3 next = Vector3.MoveTowards(Flat(transform.position), end, speed * Time.deltaTime);
                    transform.position = new Vector3(next.x, GroundY, next.z);
                    if (!hit && Player != null && !Player.IsDead && Flat(Player.transform.position - transform.position).magnitude <= tuning.bodyRadius * 1.15f)
                    {
                        caughtAny = true;
                        if (Player.transform.position.y <= transform.position.y + ContactHeight && Damage(tuning.chargeDamage, tuning.chargeName))
                        {
                            hit = true;
                            ChargeHits++;
                            Vector3 side = Vector3.Cross(Vector3.up, direction);
                            if (Vector3.Dot(side, Player.transform.position - transform.position) < 0f) side = -side;
                            Push((direction + side).normalized * tuning.chargePush);
                        }
                    }
                    yield return null;
                }

                if (reachesWall)
                {
                    // 벽에 박음 → 기절, 남은 돌진 없음
                    Step = "기절";
                    WallHits++;
                    Shake(tuning.wallShake, 0.4f, CinemachineImpulseDefinition.ImpulseShapes.Bump);
                    Play(StunId, 0.1f);
                    LastAttackCaughtPlayer = caughtAny;
                    yield return Still(tuning.stunTime, contact: false);
                    Play(LocomotionId, 0.3f);
                    yield break;
                }
            }
            LastAttackCaughtPlayer = caughtAny;
            Step = "빈틈";
            Play(LocomotionId, 0.2f);
            yield return Still(tuning.chargeRecover / Tempo, contact: true);
        }

        // ---------- 패턴 2: 옆으로 돌아 덮치기 ----------

        private IEnumerator Pounce()
        {
            // 플레이어 옆 자리(경기장 안이 더 넓은 쪽, 같으면 번갈아)로 달려 돈다 — 예고 전이라 피해는 몸통만
            Step = "옆으로 돌기";
            Vector3 flank = FlankPoint();
            Play(LocomotionId, 0.2f);
            for (float t = 0f; t < tuning.flankTime; t += Time.deltaTime)
            {
                Vector3 to = Flat(flank - transform.position);
                if (to.magnitude < 0.5f) break;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized), tuning.runTurnSpeed * Time.deltaTime);
                MoveForward(tuning.runSpeed);
                SetFloat(SpeedId, tuning.runSpeed);
                Bump();
                yield return null;
            }
            SetFloat(SpeedId, 0f);

            // 예고: 플레이어를 보고 웅크림 + 덮칠 자리(지금 플레이어 자리)에 원 — 이 뒤로 자리는 바뀌지 않는다.
            // 웅크리는 동안은 몸통으로 밀지 않는다(밀리면 원 밖으로 나가 제자리에 서 있어도 안 맞았다 — 2026-11-30).
            Step = "웅크림";
            Vector3 start = Flat(transform.position);
            Vector3 target = Player != null ? Flat(Player.transform.position) : start + Flat(transform.forward) * 4f;
            Vector3 offset = target - start;
            if (offset.magnitude > tuning.pounceMaxDistance) target = start + offset.normalized * tuning.pounceMaxDistance;
            target = ClampToArena(new Vector3(target.x, GroundY, target.z));
            Vector3 direction = Flat(target - start).sqrMagnitude > 0.01f ? Flat(target - start).normalized : Flat(transform.forward).normalized;
            transform.rotation = Quaternion.LookRotation(direction);
            float radius = tuning.pounceRadius * (IsEnraged ? tuning.enragedPounceRadiusMultiplier : 1f);
            pounceWarning.transform.position = new Vector3(target.x, GroundY + 0.02f, target.z);
            pounceWarning.transform.localScale = new Vector3(radius * 2f, pounceWarning.transform.localScale.y, radius * 2f);
            pounceWarning.SetActive(true);
            float windup = tuning.pounceWindup / Tempo;
            SetClipRate(tuning.pounceCrouchClip, windup);
            Play(PounceId, 0.1f);
            yield return Still(windup, contact: false);

            // 뛰어 덮침: 높이는 클립 루트에 들어 있어 몸은 수평으로만 옮긴다(공중에서는 몸통 피해 없음)
            Step = "덮치기";
            float air = tuning.pounceAirTime / Tempo;
            SetClipRate(tuning.pounceLandClip - tuning.pounceCrouchClip, air);
            for (float t = 0f; t < air; t += Time.deltaTime)
            {
                Vector3 p = Vector3.Lerp(start, Flat(target), Mathf.Clamp01(t / air));
                transform.position = new Vector3(p.x, GroundY, p.z);
                yield return null;
            }
            transform.position = new Vector3(target.x, GroundY, target.z);
            pounceWarning.SetActive(false);

            // 원 안 + 땅에 있으면 맞는다. 점프(발이 떠 있음) · 구르기 무적(Damage가 거름) · 원 밖이면 피한다
            bool inside = false;
            if (Player != null && !Player.IsDead)
            {
                Vector3 p = Player.transform.position;
                Vector3 away = Flat(p) - Flat(target);
                inside = away.magnitude <= radius;
                bool grounded = p.y <= GroundY + tuning.pounceJumpClearance;
                if (inside && grounded && Damage(tuning.pounceDamage, tuning.pounceName))
                {
                    PounceHits++;
                    Push((away.sqrMagnitude > 0.01f ? away.normalized : direction) * tuning.pouncePush);
                }
            }
            LastAttackCaughtPlayer = inside;
            Shake(tuning.pounceShake, 0.35f, CinemachineImpulseDefinition.ImpulseShapes.Bump);
            NotifySlammed(inside);
            Step = "빈틈";
            float recover = tuning.pounceRecover / Tempo;
            SetClipRate(tuning.pounceClipLength - tuning.pounceLandClip, recover);
            yield return Still(recover, contact: true);
            ResetTempo();
            Play(LocomotionId, 0.2f);
        }

        /// <summary>플레이어 옆 자리: 플레이어에서 호랑이 쪽 방향을 flankAngle만큼 돌린 쪽으로 flankDistance. 경기장 안쪽으로 덜 잘리는 쪽, 같으면 번갈아.</summary>
        private Vector3 FlankPoint()
        {
            if (Player == null) return transform.position;
            Vector3 player = Flat(Player.transform.position);
            Vector3 back = Flat(transform.position) - player;
            back = back.sqrMagnitude > 0.01f ? back.normalized : -Flat(transform.forward).normalized;
            Vector3 left = player + Quaternion.Euler(0f, -tuning.flankAngle, 0f) * back * tuning.flankDistance;
            Vector3 right = player + Quaternion.Euler(0f, tuning.flankAngle, 0f) * back * tuning.flankDistance;
            float cutLeft = (left - ClampToArena(new Vector3(left.x, 0f, left.z))).magnitude;
            float cutRight = (right - ClampToArena(new Vector3(right.x, 0f, right.z))).magnitude;
            int side;
            if (Mathf.Abs(cutLeft - cutRight) > 0.5f) side = cutLeft < cutRight ? -1 : 1;
            else
            {
                side = flankSide;
                flankSide = -flankSide;
            }
            Vector3 chosen = side < 0 ? left : right;
            return ClampToArena(new Vector3(chosen.x, GroundY, chosen.z));
        }

        // ---------- 패턴 3: 앞발 연속 할퀴기 ----------

        private IEnumerator ClawFlurry()
        {
            Step = "다가감";
            Play(LocomotionId, 0.2f);
            for (float t = 0f; t < tuning.clawApproachTime && DistanceToPlayer > tuning.clawStartRange; t += Time.deltaTime)
            {
                FacePlayer(tuning.runTurnSpeed);
                MoveForward(tuning.runSpeed);
                SetFloat(SpeedId, tuning.runSpeed);
                Bump();
                yield return null;
            }
            SetFloat(SpeedId, 0f);

            int count = IsEnraged ? tuning.enragedClaws : tuning.claws;
            bool caughtAny = false;
            for (int i = 0; i < count; i++)
            {
                // 예고: 앞 부채꼴 — 매번 다시 겨눈다, 예고가 나온 뒤에는 방향 고정
                Step = i == 0 ? "할퀴기 예고" : $"할퀴기 예고 {i + 1}";
                Vector3 direction = DirectionToPlayer();
                transform.rotation = Quaternion.LookRotation(direction);
                float windupBase = i == 0 ? tuning.clawWindup : tuning.clawChainWindup;
                float windup = windupBase / Tempo;
                // 할퀼 때 앞으로 내딛는 자리에서 부채꼴이 나온다
                float step = Mathf.Min(tuning.clawStep, DistanceToArenaEdge(Flat(transform.position), direction, tuning.clawStep));
                Vector3 origin = Flat(transform.position) + direction * step;
                clawWarning.transform.SetPositionAndRotation(new Vector3(origin.x, GroundY + ClawWarningLift, origin.z), Quaternion.LookRotation(direction));
                ShowClawWarning(0f, false);
                Play(i % 2 == 0 ? ClawId : ClawLeftId, 0.08f); // 오른발 · 왼발 번갈아
                SetTempoFor(tuning.clawWindup, windupBase);
                Vector3 from = Flat(transform.position);
                for (float t = 0f; t < windup; t += Time.deltaTime)
                {
                    ShowClawWarning(t, false);
                    // 예고 끝 1/3 동안 앞으로 내딛는다
                    float s = Mathf.InverseLerp(windup * 0.67f, windup, t);
                    Vector3 p = Vector3.Lerp(from, origin, s);
                    transform.position = new Vector3(p.x, GroundY, p.z);
                    Bump();
                    yield return null;
                }
                transform.position = new Vector3(origin.x, GroundY, origin.z);
                ShowClawWarning(ClawGrowTime, true); // 할킨 자리 번쩍 — 아래 사이 시간 안에 사라짐

                Step = "할큄";
                ClawSwings++;
                ResetTempo();
                if (Player != null && !Player.IsDead)
                {
                    Vector3 offset = Flat(Player.transform.position) - origin;
                    bool inside = BossShapes.InFan(offset.x, offset.z, direction.x, direction.z, tuning.clawRadius, tuning.clawAngle, tuning.bodyRadius * 0.6f);
                    caughtAny |= inside;
                    if (inside && Damage(tuning.clawDamage, tuning.clawName))
                    {
                        ClawHits++;
                        Push(direction * tuning.clawPush);
                    }
                }
                if (i < count - 1)
                {
                    SetFloat(SpeedId, 0f);
                    for (float t = 0f; t < ClawChainGap; t += Time.deltaTime)
                    {
                        if (t >= ClawFlashTime) clawWarning.SetActive(false);
                        yield return null;
                    }
                    clawWarning.SetActive(false); // 다음 예고 전에 꼭 사라지게(겹치지 않음)
                }
            }
            LastAttackCaughtPlayer = caughtAny;
            Step = "빈틈";
            Play(LocomotionId, 0.25f);
            SetFloat(SpeedId, 0f);
            float recover = tuning.clawRecover / Tempo;
            for (float t = 0f; t < recover; t += Time.deltaTime)
            {
                if (t >= ClawFlashTime) clawWarning.SetActive(false);
                Bump();
                yield return null;
            }
            clawWarning.SetActive(false);
        }

        // ---------- 패턴 4: 오염 포효 ----------

        /// <summary>
        /// 고개를 숙이며 둘레 원 예고 → 일어서며 포효: 원 안이면 피해 + 바깥으로 밀림, 둘레에 독 웅덩이를 고르게 남긴다(첫 웅덩이는 플레이어 쪽).
        /// 원 밖으로 나가거나 맞는 순간 구르기 무적이면 피한다(소리라 점프로는 못 피함). 격노 전환(예고 이름 '격노 포효')도 이것.
        /// </summary>
        private IEnumerator ToxicRoar(string label)
        {
            float radius = tuning.roarRadius * (IsEnraged ? tuning.enragedRoarRadiusMultiplier : 1f);
            Vector3 center = Flat(transform.position);
            Step = label;
            Roars++;
            SetFloat(SpeedId, 0f);
            roarWarning.transform.position = new Vector3(center.x, GroundY + 0.02f, center.z);
            roarWarning.transform.localScale = new Vector3(radius * 2f, roarWarning.transform.localScale.y, radius * 2f);
            roarWarning.SetActive(true);
            // 포효 클립의 포효 순간(21프레임)이 예고 끝에 오게
            float windup = tuning.roarWindup / Tempo;
            SetClipRate(tuning.roarHitClip, windup);
            Play(RoarId, 0.15f);
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                FacePlayer(tuning.turnSpeed);
                Bump();
                yield return null;
            }
            roarWarning.SetActive(false);

            Step = "포효";
            bool inside = false;
            if (Player != null && !Player.IsDead)
            {
                Vector3 away = Flat(Player.transform.position) - center;
                inside = away.magnitude <= radius;
                if (inside && Damage(tuning.roarDamage, tuning.roarName))
                {
                    RoarHits++;
                    Push((away.sqrMagnitude > 0.01f ? away.normalized : transform.forward) * tuning.roarPush);
                }
            }
            LastAttackCaughtPlayer = inside;
            LeavePuddles(center, IsEnraged ? tuning.enragedPuddles : tuning.puddles);
            Shake(tuning.roarShake, 0.8f / Tempo, CinemachineImpulseDefinition.ImpulseShapes.Rumble);
            NotifySlammed(inside);
            Step = "빈틈";
            float recover = tuning.roarRecover / Tempo;
            SetClipRate(tuning.roarClipLength - tuning.roarHitClip, recover); // 포효 → 앞발 내려찍기 → 끝이 빈틈 동안
            yield return Still(recover, contact: true);
            ResetTempo();
            Play(LocomotionId, 0.25f);
        }

        /// <summary>둘레에 독 웅덩이(두꺼비 것)를 고르게 놓는다. 난수 없음 — 첫 자리는 플레이어 쪽, 경기장 밖은 안으로 당긴다.</summary>
        private void LeavePuddles(Vector3 center, int count)
        {
            if (tuning.puddlePrefab == null || count <= 0 || Player == null) return;
            Vector3 toPlayer = DirectionToPlayer();
            float first = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, first + 360f * i / count, 0f);
                Vector3 spot = ClampToArena(center + turn * Vector3.forward * tuning.puddleRing);
                PoisonPuddle puddle = Instantiate(tuning.puddlePrefab, new Vector3(spot.x, GroundY + 0.01f, spot.z), Quaternion.identity, transform.parent);
                puddle.Begin(Player, tuning.puddleRadius, tuning.puddleTime, tuning.puddleDamage, tuning.puddleInterval, $"{tuning.displayName}의 {tuning.puddleName}");
                PuddlesLeft++;
            }
        }

        // ---------- 맞음 · 쓰러짐 · 멈춤 ----------

        protected override void OnHurt()
        {
            Animator animator = Animator;
            if (animator == null || !animator.isActiveAndEnabled || animator.layerCount <= HitLayer) return;
            animator.Play(HitId, HitLayer, 0f);
        }

        protected override void OnStopped()
        {
            HideWarnings();
            SetFloat(SpeedId, 0f);
        }

        protected override IEnumerator FallDown()
        {
            SetFloat(SpeedId, 0f);
            SetFloat(TempoId, 1f);
            Play(DeathId, 0.15f);
            Vector3 position = transform.position;
            transform.position = new Vector3(position.x, GroundY, position.z);
            yield return new WaitForSeconds(tuning.corpseTime);
            Destroy(gameObject);
        }

        // ---------- 도움 ----------

        private IEnumerator Still(float duration, bool contact)
        {
            SetFloat(SpeedId, 0f);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (contact) Bump();
                yield return null;
            }
        }

        private void Bump()
        {
            if (!Contact(tuning.contactDamage, tuning.bodyRadius, tuning.contactName)) return;
            Vector3 away = Flat(Player.transform.position - transform.position);
            Push((away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward) * tuning.contactPush);
        }

        private void MoveForward(float speed)
        {
            Vector3 next = ClampToArena(transform.position + Flat(transform.forward).normalized * (speed * Time.deltaTime));
            transform.position = new Vector3(next.x, GroundY, next.z);
        }

        private void Push(Vector3 velocity)
        {
            if (!playerControllerLooked)
            {
                playerControllerLooked = true;
                playerController = Player != null ? Player.GetComponent<PlayerController>() : null;
            }
            if (playerController != null) playerController.Push(velocity);
        }

        /// <summary>
        /// 예고 상태(같은 클립을 여러 예고 시간에 쓰는 상태)의 재생 빠르기를 맞춘다: 컨트롤러에 구운 빠르기는 base 시간 기준이라,
        /// 다른 시간(두 번째 돌진 · 연속 할퀴기)이면 Tempo 파라미터로 줄이거나 늘린다.
        /// </summary>
        /// <summary>
        /// 같은 클립을 다른 예고 시간에 쓰는 상태(두 번째 돌진 · 연속 할퀴기): 컨트롤러에 구운 빠르기는 baked초 기준이라
        /// requested초(격노 배율 빼기 전)에 끝나도록 Tempo 파라미터를 바꾼다. 다음 상태 전에 <see cref="ResetTempo"/>.
        /// </summary>
        /// <summary>
        /// 같은 클립을 다른 예고 시간에 쓰는 상태(두 번째 돌진 · 연속 할퀴기): 컨트롤러에 구운 빠르기는 baked초 기준이라
        /// requested초(격노 배율 빼기 전)에 끝나도록 Tempo 파라미터를 바꾼다. 다음 상태 전에 <see cref="ResetTempo"/>.
        /// </summary>
        private void SetTempoFor(float bakedSeconds, float requestedSeconds)
        {
            SetFloat(TempoId, Tempo * bakedSeconds / Mathf.Max(0.01f, requestedSeconds));
        }

        /// <summary>재생 빠르기 1로 구운 상태(덮치기 · 포효)의 한 구간: 클립 clipSeconds만큼을 게임 seconds(격노 배율 나눈 뒤) 동안 튼다.</summary>
        private void SetClipRate(float clipSeconds, float seconds)
        {
            SetFloat(TempoId, clipSeconds / Mathf.Max(0.01f, seconds));
        }

        private void ResetTempo() => SetFloat(TempoId, Tempo);

        /// <summary>컨트롤러가 그 상태를 구운 기준 시간(돌진 · 할퀴기 예고는 첫 예고 시간, 포효는 포효 예고 시간).</summary>


        private void Play(int state, float fade)
        {
            Animator animator = Animator;
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }

        private void SetFloat(int id, float value)
        {
            Animator animator = Animator;
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.SetFloat(id, value);
        }

        private void HideWarnings()
        {
            if (laneWarning != null) laneWarning.SetActive(false);
            if (pounceWarning != null) pounceWarning.SetActive(false);
            if (clawWarning != null) clawWarning.SetActive(false);
            if (roarWarning != null) roarWarning.SetActive(false);
        }

        private static Mesh BuildFan(float angle)
        {
            var vertices = new Vector3[FanSegments + 2];
            var triangles = new int[FanSegments * 3];
            vertices[0] = Vector3.zero;
            float half = angle * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= FanSegments; i++)
            {
                float a = -half + 2f * half * i / FanSegments;
                vertices[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            }
            for (int i = 0; i < FanSegments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            var mesh = new Mesh { name = "TigerClawFan", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    

        /// <summary>
        /// 할퀴기 예고 보이기: elapsed(예고가 나온 뒤 초)에 따라 꼭짓점에서 clawRadius까지 퍼진다(새 예고가 앞의 것과 구별되게).
        /// struck이면 다 퍼진 크기로 밝게(할킨 순간). 크기 · 자리는 판정(부채꼴 clawRadius · clawAngle)과 같다 — 퍼지는 동안만 작다.
        /// </summary>
        private void ShowClawWarning(float elapsed, bool struck)
        {
            float grow = Mathf.SmoothStep(0.3f, 1f, Mathf.Clamp01(elapsed / ClawGrowTime));
            float radius = tuning.clawRadius * (struck ? 1f : grow);
            clawWarning.transform.localScale = new Vector3(radius, 1f, radius);
            var r = clawWarning.GetComponent<MeshRenderer>();
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId))
            {
                if (clawBlock == null) clawBlock = new MaterialPropertyBlock();
                Color c = r.sharedMaterial.GetColor(BaseColorId);
                if (struck) c = new Color(Mathf.Lerp(c.r, 1f, 0.6f), Mathf.Lerp(c.g, 1f, 0.6f), Mathf.Lerp(c.b, 1f, 0.6f), Mathf.Max(c.a, 0.85f));
                clawBlock.SetColor(BaseColorId, c);
                r.SetPropertyBlock(clawBlock);
            }
            if (!clawWarning.activeSelf) clawWarning.SetActive(true);
        }
}
}
