using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// 맨몸 근접. 좌우 번갈아 할퀴고, 손이 가장 앞으로 뻗는 순간 앞쪽 부채꼴 안의 대상을 한 번씩 때린다.
    /// 공격 동작 동안은 움직일 수 없다.
    /// Beast 평타 단계(3-11): Beast 성향이 오르면 평타 가속(동작 · 명중 · 잠금이 빨라짐) → 범위 강화(사거리 · 각도 · 이펙트) →
    /// 돌진 할퀴기(먼 적에게 평타를 누르면 돌진해 지나간 길의 적을 모두 때림) → Q 고속화(<see cref="PlayerHaste"/>, 이 컴포넌트가 붙인다).
    /// 규칙은 <see cref="BeastMeleeLadder"/>, 표는 <see cref="BeastMeleeTable"/>(PlayerTuning.beastMelee). 단계는 Beast에서 매 프레임 다시 계산하고 바뀐 때만 알린다.
    /// 근접 피해 강화(근력 · 진화)는 평타 · 돌진 모두에 곱해진다. 시간은 <see cref="PlayerTime"/>(고속화 중에도 원래 빠르기).
    /// </summary>
    public sealed class PlayerMelee : MonoBehaviour
    {
        private static readonly int AttackId = Animator.StringToHash("Attack");
        private static readonly int AttackLeftId = Animator.StringToHash("AttackLeft");

        private const float HitOriginHeight = 1f;
        private const int MaxOverlaps = 32;
        /// <summary>돌진 중 한 프레임에 계획한 거리의 이만큼도 못 가면 막힌 것(벽).</summary>
        private const float BlockedRatio = 0.35f;
        /// <summary>벽 · 낭떠러지 앞에서 남기는 거리(m).</summary>
        private const float WallMargin = 0.35f;

        [SerializeField] private PlayerTuning tuning;
        [SerializeField] private Animator animator;
        [SerializeField] private PlayerGun gun;
        [SerializeField] private PlayerRoll roll;

        private readonly Collider[] overlaps = new Collider[MaxOverlaps];
        private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();
        private readonly List<Collider> ignoredColliders = new List<Collider>();
        private readonly RaycastHit[] wallHits = new RaycastHit[MaxOverlaps];
        private InputAction attackAction;
        private PlayerUpgrades upgrades;
        private CharacterController body;
        private bool nextIsLeft;
        private bool hitIsLeft;
        private bool hitPending;
        private float hitTime;
        private float lockEndTime;
        private BeastMeleeLadder ladder;
        private BeastMeleeTable table;
        private int debugStage = -1;
        private UpgradeSheet boundSheet;

        // 돌진(3단계)
        private bool dashing;
        private Vector3 dashDirection;
        private float dashLeft;
        private float dashSpeed;
        private float dashEndTime;
        private Vector3 dashLast;
        private Vector3 dashStart;
        private int dashStartFrame;

        /// <summary>근접이 대상을 때린 순간(돌진도).</summary>
        public event Action<IDamageable> Hit;

        /// <summary>Beast 평타 단계가 바뀐 순간(열린 단계 수, 알림을 띄울까). 판을 이어받을 때는 알림 없이.</summary>
        public event Action<int, bool> StageChanged;

        /// <summary>돌진을 시작한 순간(갈 거리).</summary>
        public event Action<float> DashStarted;

        public bool IsAttacking => PlayerTime.Now < lockEndTime || dashing;
        public bool IsDashing => dashing;
        /// <summary>돌진 속도(이동은 <see cref="PlayerController"/>가 이 속도를 더해 한다 — 벽 충돌은 CharacterController).</summary>
        public Vector3 DashVelocity => dashing ? dashDirection * Mathf.Min(dashSpeed, dashLeft / Mathf.Max(PlayerTime.Delta, 1e-4f)) : Vector3.zero;

        /// <summary>평타 단계 규칙(표가 없으면 null — 단계 없음).</summary>
        public BeastMeleeLadder Ladder => ladder;
        public BeastMeleeTable Table => table;
        /// <summary>열린 단계 수(0 = 맨손 평타, 4 = 고속화까지).</summary>
        public int Stage { get; private set; }
        public PlayerUpgrades Upgrades => upgrades;
        public Animator Animator => animator;
        /// <summary>Q 고속화가 열렸나.</summary>
        public bool HasteUnlocked => ladder != null && BeastMeleeLadder.Has(Stage, BeastStage.Haste);
        public bool DashUnlocked => ladder != null && BeastMeleeLadder.Has(Stage, BeastStage.Dash);
        /// <summary>공격 빠르기 배율(평타 가속).</summary>
        public float AttackSpeed => ladder != null ? ladder.AttackSpeed(Stage) : 1f;
        /// <summary>판정 반경(범위 강화 반영).</summary>
        public float Range => tuning.meleeRange * (ladder != null ? ladder.RangeMultiplier(Stage) : 1f);
        /// <summary>부채꼴 전체 각도(범위 강화 반영).</summary>
        public float Angle => ladder != null ? ladder.Angle(Stage, tuning.meleeAngle) : tuning.meleeAngle;
        /// <summary>다음 공격까지(초, 플레이어 시간).</summary>
        public float LockTime => tuning.meleeLockTime / AttackSpeed;
        public float HitDelay => tuning.meleeHitDelay / AttackSpeed;
        /// <summary>플레이어 동작 재생 빠르기(공격 중이면 평타 가속 배율). 애니메이터 speed는 <see cref="PlayerHaste"/>가 고속화 보정과 곱해 넣는다.</summary>
        public float AnimationRate => IsAttacking ? AttackSpeed : 1f;
        /// <summary>HUD 한 줄: "평타 가속 · 범위 강화까지 Beast 3". 표가 없으면 빈 글자.</summary>
        public string StageText => ladder != null ? ladder.Describe(Stage, upgrades.Beast) : "";

        /// <summary>디버그: 열린 단계 수를 정한다(-1 = Beast대로). 저장되지 않는다.</summary>
        public int DebugStage
        {
            get => debugStage;
            set
            {
                debugStage = ladder == null ? -1 : Mathf.Clamp(value, -1, ladder.Count);
                RefreshStage(announce: true);
            }
        }

        private void Awake()
        {
            attackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
            upgrades = GetComponent<PlayerUpgrades>();
            body = GetComponent<CharacterController>();
            table = tuning.beastMelee;
            if (table != null && table.stages != null && table.stages.Length > 0) ladder = table.ToLadder();
            upgrades.Changed += OnUpgradesChanged;
            boundSheet = upgrades.Sheet;
            RefreshStage(announce: false);
            if (GetComponent<PlayerHaste>() == null) gameObject.AddComponent<PlayerHaste>(); // Q 스킬 + 플레이어 시계(프리팹을 다시 만들지 않아도)
        }

        private void OnDestroy()
        {
            if (upgrades != null) upgrades.Changed -= OnUpgradesChanged;
        }

        /// <summary>강화(근력)를 반영한 한 대 피해.</summary>
        public int Damage => upgrades.ScaleInt(UpgradeStat.MeleeDamage, tuning.meleeDamage);

        /// <summary>돌진 한 대 피해(근접 강화 × 돌진 배율).</summary>
        public int DashDamage => Mathf.Max(1, Mathf.RoundToInt(Damage * (ladder != null ? ladder.Dash.damageMultiplier : 1f)));

        private void OnUpgradesChanged()
        {
            bool rebound = upgrades.Sheet != boundSheet; // 다른 판 합계(씬을 옮김 · 이어 하기)면 조용히
            boundSheet = upgrades.Sheet;
            RefreshStage(announce: !rebound);
        }

        /// <summary>Beast로 단계를 다시 정한다. 바뀌었을 때만 알린다.</summary>
        public void RefreshStage(bool announce)
        {
            if (ladder == null || upgrades == null) return;
            int stage = debugStage >= 0 ? debugStage : ladder.StageFor(upgrades.Beast);
            if (stage == Stage) return;
            int before = Stage;
            Stage = stage;
            bool opened = announce && stage > before;
            if (opened) Debug.Log($"[PlayerMelee] {ladder[stage - 1].Message} (Beast {upgrades.Beast})");
            StageChanged?.Invoke(stage, opened);
        }

        private void OnDisable()
        {
            hitPending = false; // 조작이 막히면(죽음 · 층 클리어 · 보스 등장 연출) 걸려 있던 한 대는 버린다
            EndDash();
        }

        private void Update()
        {
            RefreshStage(announce: true); // Beast는 보상 · 진화가 올린다 — 바뀐 때만 무언가 한다
            if (attackAction.WasPressedThisFrame() && !gun.IsAiming) TryAttack();

            if (hitPending && PlayerTime.Now >= hitTime)
            {
                hitPending = false;
                SpawnEffect(hitIsLeft, 1f);
                ApplyHit();
            }
        }

        private void LateUpdate()
        {
            if (dashing) StepDash();
        }

        public bool TryAttack()
        {
            if (IsAttacking || roll.IsRolling) return false;

            if (DashUnlocked && TryFindDashTarget(out Vector3 toTarget, out float distance) && StartDash(toTarget, distance)) return true;

            StartSwing();
            return true;
        }

        private void StartSwing()
        {
            float now = PlayerTime.Now;
            lockEndTime = now + LockTime;
            hitTime = now + HitDelay;
            hitPending = true;
            hitIsLeft = nextIsLeft;
            PlaySwing();
        }

        private void PlaySwing()
        {
            animator.SetBool(AttackLeftId, nextIsLeft);
            animator.SetTrigger(AttackId);
            nextIsLeft = !nextIsLeft;
        }

        private void SpawnEffect(bool left, float extraScale)
        {
            if (tuning.meleeEffect == null) return;
            float range = ladder != null ? ladder.EffectScale(Stage) : 1f;
            // 범위 강화면 이펙트도 앞으로 · 크게
            Vector3 offset = tuning.meleeEffectOffset;
            offset.z *= range;
            Vector3 at = transform.TransformPoint(offset);
            GameObject fx = Instantiate(tuning.meleeEffect, at, transform.rotation);
            // 왼손이면 좌우를 뒤집어 반대 방향으로 긋는다
            float s = tuning.meleeEffectScale * range * extraScale;
            fx.transform.localScale = new Vector3(left ? -s : s, s, s);
        }

        private void ApplyHit()
        {
            hitThisSwing.Clear();
            Vector3 origin = transform.position + Vector3.up * HitOriginHeight;
            float halfAngle = Angle * 0.5f;
            int count = Physics.OverlapSphereNonAlloc(origin, Range, overlaps, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = overlaps[i];
                if (other.transform.IsChildOf(transform)) continue;

                Vector3 toOther = other.bounds.center - transform.position;
                toOther.y = 0f;
                if (Vector3.Angle(transform.forward, toOther) > halfAngle) continue;

                var target = other.GetComponentInParent<IDamageable>();
                if (target == null || !hitThisSwing.Add(target)) continue;

                target.TakeDamage(Damage);
                Hit?.Invoke(target);
            }
        }

        // ---------- 돌진 할퀴기 (3단계) ----------

        /// <summary>앞쪽 원뿔 안 가장 가까운 대상이 평타 사거리 밖 · 돌진 거리 안이면 true. 가장 가까운 대상이 사거리 안이면 평타.</summary>
        private bool TryFindDashTarget(out Vector3 direction, out float distance)
        {
            direction = transform.forward;
            distance = 0f;
            MeleeDashSpec dash = ladder.Dash;
            Vector3 origin = transform.position + Vector3.up * HitOriginHeight;
            int count = Physics.OverlapSphereNonAlloc(origin, dash.triggerRange, overlaps, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Vector3 nearestDirection = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider other = overlaps[i];
                if (other.transform.IsChildOf(transform) || other.GetComponentInParent<IDamageable>() == null || IsDead(other)) continue;
                Vector3 to = other.bounds.center - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude < 0.0001f || Vector3.Angle(transform.forward, to) > dash.coneAngle * 0.5f) continue;
                Vector3 closest = other.ClosestPoint(origin) - origin;
                closest.y = 0f;
                float d = closest.magnitude;
                if (d < nearest)
                {
                    nearest = d;
                    nearestDirection = to.normalized;
                }
            }
            if (nearest == float.MaxValue || !dash.ShouldDash(nearest, Range)) return false;
            direction = nearestDirection;
            distance = nearest;
            return true;
        }

        private static bool IsDead(Collider other)
        {
            var health = other.GetComponentInParent<Health>();
            return health != null && health.IsDead;
        }

        /// <returns>돌진을 시작했으면 true. 바로 앞이 벽 · 낭떠러지라 못 가면 false(그냥 평타).</returns>
        private bool StartDash(Vector3 direction, float targetDistance)
        {
            MeleeDashSpec dash = ladder.Dash;
            float planned = dash.DistanceFor(targetDistance);
            float distance = ClampToWorld(direction, planned);
            if (distance < 0.5f) return false;
            dashing = true;
            dashDirection = direction;
            dashLeft = distance;
            dashSpeed = dash.speed;
            dashStart = dashLast = transform.position;
            dashStartFrame = Time.frameCount;
            float now = PlayerTime.Now;
            dashEndTime = now + dash.DurationFor(distance) + 0.25f; // 안전 장치(못 가고 멈춰 있으면)
            lockEndTime = now + dash.DurationFor(distance) + dash.recovery;
            hitThisSwing.Clear();
            IgnoreEnemiesOnPath(distance);
            hitIsLeft = nextIsLeft;
            PlaySwing();
            SpawnEffect(hitIsLeft, table != null ? table.dashEffectScale : 1f);
            Debug.Log($"[PlayerMelee] 돌진 {distance:0.0} m (적 {targetDistance:0.0} m, 계획 {planned:0.0} m)");
            DashStarted?.Invoke(distance);
            return true;
        }

        /// <summary>
        /// 갈 거리를 벽(맞을 수 없는 충돌체) · NavMesh 끝(낭떠러지 · 벽)에서 멈추게 줄인다. 적(맞을 수 있는 것)은 뚫고 지나간다.
        /// </summary>
        private float ClampToWorld(Vector3 direction, float distance)
        {
            float radius = body != null ? body.radius : 0.4f;
            float height = body != null ? body.height : 1.8f;
            Vector3 bottom = transform.position + Vector3.up * (radius + 0.25f); // 발밑 턱(계단)은 넘게 조금 띄움
            Vector3 top = transform.position + Vector3.up * Mathf.Max(radius + 0.3f, height - radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius * 0.9f, direction, wallHits, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float allowed = distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = wallHits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<IDamageable>() != null) continue;
                if (hit.distance <= 0f) continue; // 이미 닿아 있는 바닥 등
                allowed = Mathf.Min(allowed, hit.distance - WallMargin);
            }
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit start, 1.5f, NavMesh.AllAreas))
            {
                Vector3 end = start.position + direction * allowed;
                if (NavMesh.Raycast(start.position, end, out NavMeshHit edge, NavMesh.AllAreas))
                    allowed = Mathf.Min(allowed, Vector3.Distance(start.position, edge.position) - WallMargin);
            }
            return Mathf.Max(0f, allowed);
        }

        /// <summary>지나갈 길의 맞을 수 있는 대상과는 몸이 부딪치지 않게(뚫고 지나감). 끝나면 되돌린다.</summary>
        private void IgnoreEnemiesOnPath(float distance)
        {
            RestoreCollisions();
            if (body == null) return;
            float r = ladder.Dash.sweepRadius + 0.5f;
            Vector3 a = transform.position + Vector3.up * HitOriginHeight;
            Vector3 b = a + dashDirection * distance;
            int count = Physics.OverlapCapsuleNonAlloc(a, b, r, overlaps, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = overlaps[i];
                if (other == body || other.transform.IsChildOf(transform) || other.GetComponentInParent<IDamageable>() == null) continue;
                Physics.IgnoreCollision(body, other, true);
                ignoredColliders.Add(other);
            }
        }

        private void RestoreCollisions()
        {
            foreach (Collider other in ignoredColliders)
            {
                if (other != null && body != null) Physics.IgnoreCollision(body, other, false);
            }
            ignoredColliders.Clear();
        }

        /// <summary>PlayerController가 옮긴 뒤: 지나간 길(지난 자리 → 지금)을 캡슐로 쓸어 처음 닿은 대상을 한 번씩 때리고, 다 갔거나 막혔으면 멈춘다.</summary>
        private void StepDash()
        {
            Vector3 now = transform.position;
            Vector3 moved = now - dashLast;
            moved.y = 0f;
            float step = moved.magnitude;
            SweepHits(dashLast, now);
            float expected = Mathf.Min(dashSpeed * PlayerTime.Delta, dashLeft);
            dashLeft -= step;
            // 시작한 프레임은 이동이 먼저 끝났을 수 있어(스크립트 순서) 막힘으로 보지 않는다
            bool blocked = Time.frameCount != dashStartFrame && expected > 0.05f && step < expected * BlockedRatio;
            dashLast = now;
            if (dashLeft <= 0.02f || blocked || PlayerTime.Now >= dashEndTime)
            {
                if (blocked) Debug.Log($"[PlayerMelee] 돌진이 막혀 멈춤 ({Vector3.Distance(dashStart, now):0.0} m)");
                EndDash();
            }
        }

        private void SweepHits(Vector3 from, Vector3 to)
        {
            float r = ladder.Dash.sweepRadius;
            Vector3 a = from + Vector3.up * HitOriginHeight;
            Vector3 b = to + Vector3.up * HitOriginHeight;
            int count = Physics.OverlapCapsuleNonAlloc(a, b, r, overlaps, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = overlaps[i];
                if (other.transform.IsChildOf(transform) || IsDead(other)) continue;
                var target = other.GetComponentInParent<IDamageable>();
                if (target == null || !hitThisSwing.Add(target)) continue;
                target.TakeDamage(DashDamage);
                Hit?.Invoke(target);
            }
        }

        private void EndDash()
        {
            if (!dashing) return;
            dashing = false;
            dashLeft = 0f;
            RestoreCollisions();
            // 막혀 일찍 멈춰도 남은 잠금은 recovery만큼
            lockEndTime = Mathf.Min(lockEndTime, PlayerTime.Now + (ladder != null ? ladder.Dash.recovery : 0f));
        }

        /// <summary>이번 평타 · 돌진으로 맞힌 수(확인용).</summary>
        public int LastSwingHits => hitThisSwing.Count;

        /// <summary>돌진으로 실제 간 거리(확인용, 돌진 중이면 지금까지).</summary>
        public float LastDashDistance => Vector3.Distance(dashStart, dashing ? transform.position : dashLast);
    }
}