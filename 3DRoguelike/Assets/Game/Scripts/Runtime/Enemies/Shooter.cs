using UnityEngine;
using UnityEngine.AI;

namespace Game
{
    /// <summary>
    /// 사람형 사격 적(3-14 — Evolution 시설 ⑤ 수트 사격병 공통, E-06 보스도 같은 총알 · 동작을 씀). 수치는 <see cref="ShooterTuning"/>.
    ///  1. 거리 유지: keepMax보다 멀거나 쏠 길이 막혔으면 다가가고(달리기), keepMin보다 가까우면 뒷걸음, 사이면 옆걸음(번갈아). 늘 플레이어를 본다.
    ///  2. 조준 예고: 총구에서 빨간 조준선(aimTime). 이때 겨눈 자리로 쏜다 — 예고가 나온 뒤에는 바뀌지 않는다.
    ///  3. 연사: burstShots발(투사체 <see cref="EnemyBullet"/>, 구르기 무적이면 지나감), 발마다 조금 퍼짐.
    ///  4. 탄창이 비면 재장전(reloadTime) — 쏘지 않고 서 있는 빈틈.
    /// 맞음 · 죽음 · 경험치 · 지역 배율은 <see cref="Enemy"/> 그대로(맞음 = 더하기 레이어 HitReaction, 죽음 = DeathFromTheFront).
    /// 시간은 모두 Time.time · deltaTime이라 Q 고속화(timeScale) 때 같이 느려진다.
    /// </summary>
    public sealed class Shooter : Enemy
    {
        public enum State
        {
            Positioning,
            Aiming,
            Firing,
            Recovering,
            Reloading,
        }

        [SerializeField] private ShooterTuning tuning;
        [SerializeField] private EnemyBullet bulletPrefab;
        [Tooltip("총구(총 모델 끝 — 오른손 뼈 아래)")]
        [SerializeField] private Transform muzzle;
        [Tooltip("조준선 예고(월드 좌표 선 두 점)")]
        [SerializeField] private LineRenderer aimLine;
        [Tooltip("왼손 IK(없으면 동작 그대로)")]
        [SerializeField] private HandGripIK grip;
        [Tooltip("리깅 모델 Animator(2D 이동 블렌드 MoveX · MoveZ). Enemy의 animator와 같은 것")]
        [SerializeField] private Animator rigAnimator;

        private State state;
        private float nextBurstTime;
        private float strafeEndTime;
        private int strafeSide = 1;
        private int ammo;
        private int shotsLeft;
        private int shotIndex;
        private float nextShotTime;
        private Vector3 aimPoint;

        public override EnemyTuning Tuning => tuning;
        public ShooterTuning ShooterTuning => tuning;
        protected override float StoppingDistance => 0.3f;

        public State Current => state;
        public int Ammo => ammo;
        public Transform Muzzle => muzzle;
        public LineRenderer AimLine => aimLine;
        public HandGripIK Grip => grip;
        /// <summary>확인용 셈.</summary>
        public int Bursts { get; private set; }
        public int ShotsFired { get; private set; }
        public int Reloads { get; private set; }
        public int Retreats { get; private set; }
        public int Strafes { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            Health.Died += () =>
            {
                if (grip != null) grip.Weight = 0f; // 쓰러질 때 왼손을 총에서 떼다
                ShooterAnim.SetUpper(rigAnimator, 0);
            };
        }

        protected override void HideWarnings()
        {
            if (aimLine != null) aimLine.enabled = false;
        }

        protected override void OnAppear()
        {
            Agent.updateRotation = false; // 늘 플레이어를 본다(뒷걸음 · 옆걸음)
            ammo = tuning.magazine;
            state = State.Positioning;
            nextBurstTime = Time.time + tuning.aimTime + 0.4f; // 나타나자마자 쏘지 않게
            strafeEndTime = Time.time + tuning.strafeTime;
            if (grip != null) grip.Weight = 1f;
        }

        protected override void Tick()
        {
            switch (state)
            {
                case State.Positioning:
                    Position();
                    break;
                case State.Aiming:
                    if (PlayerIsSafe || Player == null || Player.IsDead)
                    {
                        CancelAttack();
                        break;
                    }
                    FaceToward(aimPoint - transform.position, tuning.turnSpeed);
                    KeepStrafing();
                    DrawAimLine();
                    if (TimerDone) BeginFiring();
                    break;
                case State.Firing:
                    FaceToward(aimPoint - transform.position, tuning.turnSpeed);
                    KeepStrafing();
                    if (Time.time >= nextShotTime) FireOne();
                    break;
                case State.Recovering:
                    if (TimerDone)
                    {
                        PlayLocomotion();
                        state = State.Positioning;
                    }
                    break;
                case State.Reloading:
                    if (TimerDone)
                    {
                        ammo = tuning.magazine;
                        if (grip != null) grip.Weight = 1f;
                        PlayLocomotion();
                        state = State.Positioning;
                        nextBurstTime = Mathf.Max(nextBurstTime, Time.time + 0.3f);
                    }
                    break;
            }
            UpdateMoveBlend();
        }

        private void LateUpdate()
        {
            if (state == State.Aiming && aimLine != null && aimLine.enabled) DrawAimLine();
        }

        /// <summary>거리 유지 → 쏠 수 있으면 조준.</summary>
        private void Position()
        {
            if (!CanAct)
            {
                WaitForPlayer();
                return;
            }
            Vector3 offset = ToPlayer;
            float distance = offset.magnitude;
            FaceToward(offset, tuning.turnSpeed);
            if (ammo <= 0)
            {
                BeginReload();
                return;
            }
            bool clear = ClearLineToPlayer();
            if (distance > tuning.keepMax || !clear)
            {
                Agent.speed = tuning.moveSpeed;
                ChasePlayer();
                return;
            }
            Vector3 away = distance > 0.001f ? -offset / distance : -transform.forward;
            if (distance < tuning.keepMin)
            {
                Agent.speed = tuning.retreatSpeed;
                if (!StepTo(transform.position + away * tuning.stepDistance)) Strafe(away);
                else Retreats++;
            }
            else Strafe(away);

            if (Time.time >= nextBurstTime) BeginAim();
        }

        private void Strafe(Vector3 away)
        {
            Agent.speed = tuning.strafeSpeed;
            if (Time.time >= strafeEndTime)
            {
                strafeSide = -strafeSide;
                strafeEndTime = Time.time + tuning.strafeTime;
                Strafes++;
            }
            Vector3 side = Vector3.Cross(Vector3.up, -away) * strafeSide;
            if (!StepTo(transform.position + side * tuning.stepDistance))
            {
                // 그쪽이 막혔으면 반대로
                strafeSide = -strafeSide;
                strafeEndTime = Time.time + tuning.strafeTime;
                StepTo(transform.position - side * tuning.stepDistance);
            }
        }

        private bool StepTo(Vector3 wanted)
        {
            if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1.0f, NavMesh.AllAreas)) return false;
            if (NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas)) return false;
            MoveTo(hit.position);
            return true;
        }

        /// <summary>
        /// 조준 · 사격 중 옆걸음(3-14 후속): 거리 띠 안이면 하체는 옆걸음을 이어가고 상체 레이어가 조준 · 사격을 덮는다.
        /// 띠 밖(너무 가깝거나 멀면)이면 멈춰 선다. 겨눈 자리(aimPoint)는 그대로.
        /// </summary>
        private void KeepStrafing()
        {
            if (Player == null || !Agent.isOnNavMesh) return;
            Vector3 offset = ToPlayer;
            float distance = offset.magnitude;
            if (distance < tuning.keepMin || distance > tuning.keepMax)
            {
                StopMoving();
                return;
            }
            Strafe(distance > 0.001f ? -offset / distance : -transform.forward);
        }

        private void BeginAim()
        {
            aimPoint = Player.transform.position;
            state = State.Aiming;
            StartTimer(tuning.aimTime);
            PlayLocomotion(); // 하체: 이동(옆걸음 · 서 있음)
            ShooterAnim.SetUpper(rigAnimator, ShooterAnim.UpperAim); // 상체: 조준
            if (aimLine != null)
            {
                aimLine.enabled = true;
                DrawAimLine();
            }
        }

        private void DrawAimLine()
        {
            if (aimLine == null || muzzle == null) return;
            Vector3 from = muzzle.position;
            Vector3 target = aimPoint + Vector3.up * tuning.targetCenterHeight;
            Vector3 direction = (target - from).normalized;
            float length = tuning.bulletRange;
            if (Physics.Raycast(from, direction, out RaycastHit hit, length, Physics.AllLayers, QueryTriggerInteraction.Ignore)
                && !(hit.collider is CharacterController) && hit.collider.GetComponentInParent<Health>() == null) length = hit.distance;
            aimLine.SetPosition(0, from);
            aimLine.SetPosition(1, from + direction * length);
        }

        private void BeginFiring()
        {
            HideWarnings();
            state = State.Firing;
            shotsLeft = Mathf.Min(tuning.burstShots, ammo);
            shotIndex = 0;
            nextShotTime = Time.time;
            Bursts++;
            ShooterAnim.SetUpper(rigAnimator, ShooterAnim.UpperFire);
        }

        private void FireOne()
        {
            if (shotsLeft <= 0 || bulletPrefab == null || muzzle == null)
            {
                EndBurst();
                return;
            }
            int count = Mathf.Min(tuning.burstShots, tuning.magazine);
            float angle = count <= 1 ? 0f : (shotIndex - (count - 1) * 0.5f) * tuning.burstSpread;
            Vector3 from = muzzle.position;
            Vector3 target = aimPoint + Vector3.up * tuning.targetCenterHeight;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * (target - from);
            EnemyBullet bullet = Instantiate(bulletPrefab, from, Quaternion.LookRotation(direction));
            bullet.Launch(new EnemyBullet.Shot
            {
                from = from,
                direction = direction,
                speed = tuning.bulletSpeed,
                range = tuning.bulletRange,
                target = Player,
                damage = GradeDamage(tuning.bulletDamage),
                hitRadius = tuning.bulletHitRadius,
                targetCenterHeight = tuning.targetCenterHeight,
                source = $"{DisplayName}의 {tuning.attackName}",
            });
            ShotsFired++;
            ammo--;
            shotsLeft--;
            shotIndex++;
            nextShotTime = Time.time + tuning.shotInterval;
            if (shotsLeft <= 0) EndBurst();
        }

        private void EndBurst()
        {
            ShooterAnim.SetUpper(rigAnimator, 0);
            StopMoving();
            nextBurstTime = Time.time + tuning.burstRecover + tuning.burstCooldown;
            if (ammo <= 0)
            {
                BeginReload();
                return;
            }
            state = State.Recovering;
            StartTimer(tuning.burstRecover);
        }

        private void BeginReload()
        {
            StopMoving();
            ShooterAnim.SetUpper(rigAnimator, 0);
            HideWarnings();
            state = State.Reloading;
            Reloads++;
            StartTimer(tuning.reloadTime);
            if (grip != null) grip.Weight = 0f; // 왼손이 탄창으로 간다
            PlayAnimation(ShooterAnim.Reload, 0.1f);
        }

        private void CancelAttack()
        {
            ShooterAnim.SetUpper(rigAnimator, 0);
            HideWarnings();
            PlayLocomotion();
            state = State.Positioning;
            nextBurstTime = Time.time + tuning.burstCooldown;
        }

        private void FaceToward(Vector3 direction, float degreesPerSecond)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), degreesPerSecond * Time.deltaTime);
        }

        /// <summary>이동 블렌드: 몸 기준 빠르기(앞 = MoveZ, 오른쪽 = MoveX).</summary>
        private void UpdateMoveBlend()
        {
            if (rigAnimator == null || !rigAnimator.isActiveAndEnabled) return;
            Vector3 local = Agent.enabled ? transform.InverseTransformDirection(Agent.velocity) : Vector3.zero;
            rigAnimator.SetFloat(ShooterAnim.MoveX, local.x, 0.12f, Time.deltaTime);
            rigAnimator.SetFloat(ShooterAnim.MoveZ, local.z, 0.12f, Time.deltaTime);
        }
    }
}
