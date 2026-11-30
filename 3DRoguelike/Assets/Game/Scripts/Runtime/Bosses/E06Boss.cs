using System.Collections;
using System.Collections.Generic;
using Game.Rules;
using Unity.Cinemachine;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 프로토타입 E-06 보스(Evolution 시설 던전 — 연구동, 3-14). 늑대 ⑤ 미래형 수트 + 레이저포 · 소총 · 에너지 방패(<see cref="BossPatternSets.E06"/>):
    ///  1. 레이저포 차지 빔 — 조준선 예고(방향 고정) 뒤 굵은 직선 빔. 벽 · 엄폐물에서 멈춤, 옆으로 비키거나 구르기로 피함(격노: 다시 겨눠 2번).
    ///  2. 소총 연사 + 옆걸음 — 옆으로 걸으며 연사마다 조준선 예고 → 3발(투사체 <see cref="EnemyBullet"/>, 구르기로 피함).
    ///  3. 에너지 방패 — 앞쪽 방패가 정면에서 오는 총 · 근접 피해를 막음(플레이어가 앞 shieldArc 안에 있으면 피해 없음). 천천히 돌며 앞으로 단발, 뒤 · 옆은 열림.
    ///  4. 바닥 레이저 격자(격노부터) — 줄 예고 뒤 켜짐, 가로 → 세로. 줄 사이에 서거나 점프 · 구르기로 피함. 격노 전환도 이것 한 번.
    /// 등장: 이름 + 일어서며 총 장전(Reloading 동작) + 흔들림, 피해 없음. NavMesh 없이 방 안에서 스스로 움직인다(Boss 공통).
    /// 동작은 사격병과 같은 Humanoid 클립(<see cref="ShooterAnim"/>), 방패 · 차지 자세는 RifleIdle · RifleAimingIdle 대역.
    /// </summary>
    public sealed class E06Boss : Boss
    {
        [SerializeField] private E06BossTuning tuning;
        [SerializeField] private EnemyBullet bulletPrefab;
        [Tooltip("총구(오른손 총 끝)")]
        [SerializeField] private Transform muzzle;
        [Tooltip("조준선 예고(빨간 선)")]
        [SerializeField] private LineRenderer aimLine;
        [Tooltip("레이저포 빔(뿌리 = 총구, 조각은 E06BeamParts — 원통 · 둥근 끝 · 섬광)")]
        [SerializeField] private GameObject beam;
        [Tooltip("에너지 방패(앞, 충돌체 — 총알 선이 여기서 멈춤)")]
        [SerializeField] private GameObject shield;
        [Tooltip("왼손 IK")]
        [SerializeField] private HandGripIK grip;
        [Tooltip("격자 줄 예고 · 켜진 줄 재질")]
        [SerializeField] private Material gridWarningMaterial;
        [SerializeField] private Material laserMaterial;

        private readonly List<GameObject> gridLines = new List<GameObject>();
        private PlayerController playerController;
        private bool playerControllerLooked;
        private Vector3 lastPosition;
        private bool shieldUp;
        private int strafeSide = 1;
        /// <summary>상체를 뒤로 젖히는 각도(도) — 레이저포 차지 · 반동. 동작 위에 LateUpdate에서 척추 뼈에 더한다.</summary>
        private float lean;
        private Transform spine;
        /// <summary>방패 동안 오른팔을 들어 총구를 앞(플레이어 가슴 높이)으로 — 0..1, LateUpdate에서 위팔 뼈를 돌린다(방패 자세 클립은 칼 · 방패용이라 총이 아래를 향함).</summary>
        private float armAim;
        private Transform rightUpperArm;
        /// <summary>조준선 · 빔 끝점(월드). 시작점은 LateUpdate에서 늘 총구(<see cref="muzzle"/>) — 젖힘 · 반동에도 따라간다.</summary>
        private Vector3 aimEnd;
        private bool aimFromMuzzle;
        private Vector3 beamEnd;
        private const float ArmBlendTime = 0.2f;

        public override BossTuning Tuning => tuning;
        public E06BossTuning E06Tuning => tuning;
        protected override float ContactHeight => tuning.contactHeight;
        public GameObject Shield => shield;
        public GameObject Beam => beam;
        public LineRenderer AimLine => aimLine;
        public Transform Muzzle => muzzle;
        public HandGripIK Grip => grip;
        public bool ShieldUp => shieldUp;

        /// <summary>확인용 셈.</summary>
        public int BeamsFired { get; private set; }
        public int BeamHits { get; private set; }
        public float LastBeamLength { get; private set; }
        public int Bursts { get; private set; }
        public int BulletsFired { get; private set; }
        public int ShieldRaises { get; private set; }
        public int ShieldBlocks { get; private set; }
        public int GridWaves { get; private set; }
        public int GridHits { get; private set; }
        public int Entrances { get; private set; }
        public int Taunts { get; private set; }
        public int Recoils { get; private set; }
        /// <summary>지금 상체 젖힘 각도(도, 확인용).</summary>
        public float Lean => lean;
        /// <summary>방패 오른팔 들기 무게(0..1, 확인용).</summary>
        public float ArmAim => armAim;
        /// <summary>빔 끝점(월드, 확인용). 빔 상자는 총구 → 이 점.</summary>
        public Vector3 BeamEnd => beamEnd;

        private float Tempo => IsEnraged ? tuning.enragedTempo : 1f;

        protected override void Awake()
        {
            base.Awake();
            Health.DamageBlocked = BlockedByShield;
            if (beam != null) beam.SetActive(false);
            if (shield != null) shield.SetActive(false);
            if (aimLine != null) aimLine.enabled = false;
            lastPosition = transform.position;
        }

        private void OnDestroy()
        {
            foreach (GameObject line in gridLines) if (line != null) Destroy(line);
        }

        /// <summary>방패: 플레이어가 앞 shieldArc 안이면 피해를 막는다(총 · 근접 모두 — 플레이어 자리로 본다). 뒤 · 옆은 열림.</summary>
        private bool BlockedByShield()
        {
            if (!shieldUp) return false;
            Transform player = Player != null ? Player.transform : (GameObject.FindWithTag("Player")?.transform);
            if (player == null) return false;
            Vector3 to = Flat(player.position - transform.position);
            if (to.sqrMagnitude < 0.0001f) return true;
            bool blocked = Vector3.Angle(Flat(transform.forward), to) <= tuning.shieldArc * 0.5f;
            if (blocked) ShieldBlocks++;
            return blocked;
        }

        public override void ResetAnimation()
        {
            SetFloat(ShooterAnim.Tempo, 1f);
            SetFloat(ShooterAnim.MoveX, 0f);
            SetFloat(ShooterAnim.MoveZ, 0f);
            Play(ShooterAnim.Locomotion, 0f);
        }

        private void LateUpdate()
        {
            // 이동 블렌드: 지난 프레임부터 몸 기준 빠르기
            if (Time.deltaTime > 0f)
            {
                Vector3 velocity = (transform.position - lastPosition) / Time.deltaTime;
                Vector3 local = transform.InverseTransformDirection(Flat(velocity));
                Animator a = Animator;
                if (a != null && a.isActiveAndEnabled && a.runtimeAnimatorController != null)
                {
                    a.SetFloat(ShooterAnim.MoveX, local.x, 0.1f, Time.deltaTime);
                    a.SetFloat(ShooterAnim.MoveZ, local.z, 0.1f, Time.deltaTime);
                }
            }
            lastPosition = transform.position;

            // 레이저포 차지 · 반동: 동작이 잡은 자세 위에 척추를 몸 오른쪽 축으로 뒤로 돌린다
            if (Mathf.Abs(lean) > 0.01f)
            {
                if (spine == null && Animator != null && Animator.isHuman) spine = Animator.GetBoneTransform(HumanBodyBones.Spine);
                if (spine != null) spine.rotation = Quaternion.AngleAxis(-lean, transform.right) * spine.rotation;
            }

            // 방패: 오른팔을 들어 총구를 조준 방향으로(왼팔 막기 자세는 그대로)
            armAim = Mathf.MoveTowards(armAim, shieldUp ? 1f : 0f, Time.deltaTime / ArmBlendTime);
            if (armAim > 0.001f) AimRightArm(ShieldAimPoint(), armAim);

            // 조준선 · 빔: 시작점은 지금 자세의 총구
            if (muzzle != null)
            {
                if (aimFromMuzzle && aimLine != null && aimLine.enabled)
                {
                    aimLine.SetPosition(0, muzzle.position);
                    aimLine.SetPosition(1, aimEnd);
                }
                if (beam != null && beam.activeSelf) PlaceBeam(muzzle.position, beamEnd);
            }
        }

        /// <summary>방패 중 겨누는 곳: 몸 앞쪽(방패가 향한 방향)으로 플레이어 거리만큼, 플레이어 가슴 높이.</summary>
        private Vector3 ShieldAimPoint()
        {
            Vector3 forward = Flat(transform.forward).normalized;
            float distance = Mathf.Clamp(DistanceToPlayer, 3f, 20f);
            Vector3 p = transform.position + forward * distance;
            return new Vector3(p.x, GroundY + tuning.targetCenterHeight, p.z);
        }

        /// <summary>
        /// 오른 위팔(어깨 관절)을 돌려 총 축(총구 앞)이 target을 향하게 한다. 어깨를 돌리면 총구 자리도 움직이므로 세 번 되풀이,
        /// 마지막에 총 축을 둘레로 돌려 총 윗면이 위를 보게. weight로 동작 자세와 섞는다.
        /// </summary>
        private void AimRightArm(Vector3 target, float weight)
        {
            if (muzzle == null) return;
            if (rightUpperArm == null && Animator != null && Animator.isHuman) rightUpperArm = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (rightUpperArm == null) return;
            Quaternion original = rightUpperArm.rotation;
            for (int i = 0; i < 3; i++)
            {
                Vector3 want = target - muzzle.position;
                if (want.sqrMagnitude < 0.01f) break;
                rightUpperArm.rotation = Quaternion.FromToRotation(muzzle.forward, want) * rightUpperArm.rotation;
                Vector3 axis = want.normalized;
                Vector3 up = Vector3.ProjectOnPlane(muzzle.up, axis);
                Vector3 worldUp = Vector3.ProjectOnPlane(Vector3.up, axis);
                if (up.sqrMagnitude > 1e-4f && worldUp.sqrMagnitude > 1e-4f)
                    rightUpperArm.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(up, worldUp, axis), axis) * rightUpperArm.rotation;
            }
            if (weight < 0.999f) rightUpperArm.rotation = Quaternion.Slerp(original, rightUpperArm.rotation, weight);
        }

        /// <summary>빔 상자(길이 z)를 from → to로 놓는다.</summary>
        /// <summary>
        /// 빔을 from(총구) → to로 놓는다. 빔 뿌리는 총구에 놓이고, 조각(<see cref="E06BeamParts"/>)이 있으면 총구 쪽은 둥글게 가늘어지는 끝 · 섬광,
        /// 가운데는 원통(가로 폭 = beamWidth — 판정 폭과 같음), 먼 끝은 둥근 마개. 조각이 없는 옛 프리팹은 상자 하나를 늘인다.
        /// </summary>
        private void PlaceBeam(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.01f) return;
            Quaternion look = Quaternion.LookRotation(d / length);
            Transform core = beam.transform.Find(E06BeamParts.Core);
            if (core == null)
            {
                beam.transform.SetPositionAndRotation(from + d * 0.5f, look);
                beam.transform.localScale = new Vector3(tuning.beamWidth, tuning.beamWidth * 0.6f, length);
                return;
            }
            beam.transform.SetPositionAndRotation(from, look);
            beam.transform.localScale = Vector3.one;
            E06BeamParts.Layout(beam.transform, length, tuning.beamWidth);
        }

        // ---------- 대기 · 등장 · 격노 ----------

        protected override void IdleTick()
        {
            FacePlayer(tuning.turnSpeed);
            float distance = DistanceToPlayer;
            if (distance > tuning.keepDistance.y) Walk(DirectionToPlayer(), tuning.walkSpeed);
            else if (distance < tuning.keepDistance.x) Walk(-DirectionToPlayer(), tuning.walkSpeed);
            Bump();
        }

        protected override IEnumerator Entrance() => EntranceReload();

        /// <summary>일어서며 총 장전(Reloading 동작 한 벌) + 끝에 흔들림, 피해 없음.</summary>
        /// <summary>바닥에서 일어서고(StandingUp) 총을 장전(Reloading 끝부분) + 끝에 흔들림, 피해 없음.</summary>
        private IEnumerator EntranceReload()
        {
            Step = "일어섬";
            Entrances++;
            IgnorePlayerCollision();
            if (grip != null) grip.Weight = 0f;
            SetFloat(ShooterAnim.Tempo, 1f);
            Play(ShooterAnim.StandUp, 0.05f);
            for (float t = 0f; t < tuning.entranceStandTime; t += Time.deltaTime) yield return null;
            Step = "장전";
            Play(ShooterAnim.ReloadEnd, 0.15f);
            for (float t = 0f; t < tuning.entranceReloadTime; t += Time.deltaTime)
            {
                FacePlayer(tuning.turnSpeed * 0.5f);
                yield return null;
            }
            Shake(tuning.entranceShake, 0.5f, CinemachineImpulseDefinition.ImpulseShapes.Bump);
            if (grip != null) grip.Weight = 1f;
            Play(ShooterAnim.Locomotion, 0.25f);
        }

        /// <summary>격노 전환 = 레이저 격자 한 번(패턴 순서 밖).</summary>
        protected override IEnumerator EnragePause()
        {
            SetFloat(ShooterAnim.Tempo, 1f);
            return OverloadTaunt();
        }

        /// <summary>과부하: 가슴을 펴고 포효(StandingTauntBattlecry, 길이 = enrageTauntTime으로 구움) + 흔들림 → 레이저 격자 한 번. 포효 동안 피해 없음.</summary>
        private IEnumerator OverloadTaunt()
        {
            Step = "과부하";
            Taunts++;
            if (grip != null) grip.Weight = 0f;
            Play(ShooterAnim.Taunt, 0.15f);
            bool shaken = false;
            for (float t = 0f; t < tuning.enrageTauntTime; t += Time.deltaTime)
            {
                if (!shaken && t >= tuning.enrageTauntTime * 0.35f)
                {
                    shaken = true;
                    Shake(tuning.enrageShake, 0.8f, CinemachineImpulseDefinition.ImpulseShapes.Rumble);
                }
                yield return null;
            }
            if (grip != null) grip.Weight = 1f;
            SetFloat(ShooterAnim.Tempo, Tempo);
            yield return LaserGrid("과부하 — 레이저 격자");
        }

        protected override IEnumerator RunPattern(BossPattern pattern)
        {
            SetFloat(ShooterAnim.Tempo, Tempo);
            switch (pattern)
            {
                case BossPattern.RifleStrafe: return RifleStrafe();
                case BossPattern.EnergyShield: return EnergyShield();
                case BossPattern.LaserGrid: return LaserGrid("레이저 격자 예고");
                default: return LaserCannon();
            }
        }

        // ---------- 패턴 1: 레이저포 차지 빔 ----------

        private IEnumerator LaserCannon()
        {
            int count = IsEnraged ? tuning.enragedBeams : tuning.beams;
            for (int i = 0; i < count; i++)
            {
                Step = i == 0 ? "레이저포 조준" : $"레이저포 조준 {i + 1}";
                Vector3 direction = DirectionToPlayer();
                transform.rotation = Quaternion.LookRotation(direction);
                Vector3 start = Flat(transform.position);
                float length = BeamLength(start, direction);
                Vector3 end = BeamEndPoint(start, direction, length);
                Play(ShooterAnim.Aim, 0.12f);
                float aim = (i == 0 ? tuning.beamAimTime : tuning.beamReaimTime) / Tempo;
                for (float t = 0f; t < aim; t += Time.deltaTime)
                {
                    lean = tuning.beamChargeLean * Mathf.Clamp01(t / aim); // 차지: 상체를 천천히 뒤로 젖힘
                    ShowAimLineFromMuzzle(end);
                    Bump();
                    yield return null;
                }
                HideAimLine();

                Step = "레이저포";
                BeamsFired++;
                LastBeamLength = length;
                Play(ShooterAnim.Fire, 0.05f);
                beamEnd = end;
                if (muzzle != null) PlaceBeam(muzzle.position, end);
                beam.SetActive(true);
                Shake(tuning.beamShake, 0.4f, CinemachineImpulseDefinition.ImpulseShapes.Rumble);
                if (Player != null && !Player.IsDead)
                {
                    Vector3 p = Flat(Player.transform.position) - start;
                    float along = Vector3.Dot(p, direction);
                    float side = (p - direction * along).magnitude;
                    if (along >= -0.3f && along <= length && side <= tuning.beamWidth * 0.5f + 0.3f && Damage(tuning.beamDamage, tuning.beamName))
                    {
                        BeamHits++;
                        Vector3 sideways = Vector3.Cross(Vector3.up, direction);
                        if (Vector3.Dot(sideways, p) < 0f) sideways = -sideways;
                        Push((direction * 0.5f + sideways).normalized * tuning.beamPush);
                    }
                }
                // 반동: 상체가 뒤로 튀고 몸이 뒤로 밀렸다가 recoilTime 동안 돌아온다(빔 끝은 그대로, 시작은 총구를 따라감 — LateUpdate)
                Recoils++;
                float recoil = Mathf.Max(0.05f, tuning.beamRecoilTime);
                for (float t = 0f; t < tuning.beamTime; t += Time.deltaTime)
                {
                    float r = Mathf.Clamp01(t / recoil);
                    lean = Mathf.Lerp(tuning.beamChargeLean + tuning.beamRecoilAngle, 0f, r * r * (3f - 2f * r));
                    if (t < recoil) Walk(-direction, tuning.beamRecoilPush / recoil * (1f - r) * 2f);
                    Bump();
                    yield return null;
                }
                lean = 0f;
                beam.SetActive(false);
            }
            Step = "빈틈";
            Play(ShooterAnim.Locomotion, 0.25f);
            yield return Still(tuning.beamRecover / Tempo, contact: true);
        }

        /// <summary>빔 길이: 방 끝(경기장)과 엄폐물(체력 없는 충돌체) 중 가까운 곳까지.</summary>
        private float BeamLength(Vector3 start, Vector3 direction)
        {
            float length = DistanceToArenaEdge(start, direction, tuning.beamRange) + tuning.bodyRadius;
            Vector3 origin = new Vector3(start.x, GroundY + BeamHeight, start.z) + direction * (tuning.bodyRadius * 0.5f);
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider is CharacterController || hit.collider.GetComponentInParent<Health>() != null) continue;
                length = Mathf.Min(length, hit.distance + tuning.bodyRadius * 0.5f);
            }
            return Mathf.Max(1f, length);
        }

        // ---------- 패턴 2: 소총 연사 + 옆걸음 ----------

        private IEnumerator RifleStrafe()
        {
            int count = IsEnraged ? tuning.enragedBursts : tuning.bursts;
            strafeSide = -strafeSide;
            Play(ShooterAnim.Locomotion, 0.2f);
            for (int b = 0; b < count; b++)
            {
                Step = b == 0 ? "소총 조준" : $"소총 조준 {b + 1}";
                Vector3 target = Player != null ? Player.transform.position : transform.position + transform.forward * 8f;
                float aim = tuning.burstAimTime / Tempo;
                ShooterAnim.SetUpper(Animator, ShooterAnim.UpperAim); // 하체는 옆걸음, 상체는 조준
                for (float t = 0f; t < aim; t += Time.deltaTime)
                {
                    StrafeStep();
                    ShowAimLineTo(target);
                    yield return null;
                }
                HideAimLine();
                Step = "소총 연사";
                Bursts++;
                ShooterAnim.SetUpper(Animator, ShooterAnim.UpperFire);
                int shots = tuning.burstShots;
                for (int s = 0; s < shots; s++)
                {
                    float angle = shots <= 1 ? 0f : (s - (shots - 1) * 0.5f) * tuning.burstSpread;
                    FireBullet(target, angle, tuning.rifleName);
                    for (float t = 0f; t < tuning.shotInterval; t += Time.deltaTime)
                    {
                        StrafeStep();
                        yield return null;
                    }
                }
                for (float t = 0f; t < tuning.burstGap / Tempo; t += Time.deltaTime)
                {
                    StrafeStep();
                    yield return null;
                }
            }
            ShooterAnim.SetUpper(Animator, 0);
            Step = "빈틈";
            yield return Still(tuning.strafeRecover / Tempo, contact: true);
        }

        /// <summary>플레이어를 보며 옆으로 한 걸음(경기장 끝에 닿으면 반대로).</summary>
        private void StrafeStep()
        {
            FacePlayer(tuning.turnSpeed);
            Vector3 side = Vector3.Cross(Vector3.up, DirectionToPlayer()) * strafeSide;
            Vector3 before = transform.position;
            Walk(side, tuning.strafeSpeed * Tempo);
            if ((transform.position - before).sqrMagnitude < 1e-6f) strafeSide = -strafeSide;
            Bump();
        }

        // ---------- 패턴 3: 에너지 방패 ----------

        private IEnumerator EnergyShield()
        {
            Step = "방패";
            ShieldRaises++;
            RaiseShield(true);
            if (grip != null) grip.Weight = 0f; // 왼팔은 방패 자세(총은 오른손에 그대로)
            Play(ShooterAnim.Shield, 0.15f);
            float duration = IsEnraged ? tuning.enragedShieldTime : tuning.shieldTime;
            float nextShot = tuning.shieldShotInterval * 0.5f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                FacePlayer(tuning.shieldTurnSpeed);
                Vector3 forward = Flat(transform.forward).normalized;
                Vector3 aimPoint = ShieldAimPoint();
                ShowAimLineFromMuzzle(ShieldAimLineEnd(aimPoint, forward)); // 총구에서 앞으로 쏜다는 예고
                if (t >= nextShot)
                {
                    nextShot += tuning.shieldShotInterval / Tempo;
                    Vector3 target = aimPoint; // 총구 → 앞쪽 플레이어 거리의 가슴 높이(팔이 겨누는 곳)
                    FireBullet(target, 0f, tuning.shieldShotName);
                }
                Bump();
                yield return null;
            }
            HideAimLine();
            RaiseShield(false);
            if (grip != null) grip.Weight = 1f;
            Step = "빈틈";
            Play(ShooterAnim.Locomotion, 0.25f);
            yield return Still(tuning.shieldRecover / Tempo, contact: true);
        }

        private void RaiseShield(bool up)
        {
            shieldUp = up;
            if (shield != null) shield.SetActive(up);
            if (up) IgnorePlayerCollision();
        }

        // ---------- 패턴 4: 바닥 레이저 격자 ----------

        /// <summary>
        /// 경기장 바닥에 평행한 줄(간격 gridSpacing · 폭 gridLineWidth)을 예고 뒤 켠다. 물결마다 가로 · 세로 번갈아, 홀수 물결은 반 칸 밀림.
        /// 켜지는 순간 줄 위(땅에 서 있음)면 피해. 줄 사이에 서거나 점프 · 구르기 무적으로 피한다. 보스는 제자리.
        /// </summary>
        private IEnumerator LaserGrid(string label)
        {
            Play(ShooterAnim.Ready, 0.15f);
            for (int wave = 0; wave < tuning.gridWaves; wave++)
            {
                Step = wave == 0 ? label : $"{label} {wave + 1}";
                bool alongX = wave % 2 == 0; // 줄이 x로 뻗음(z 자리마다)
                List<float> offsets = GridOffsets(alongX ? ArenaHalf.y : ArenaHalf.x, wave);
                ShowGrid(offsets, alongX, gridWarningMaterial);
                float warn = tuning.gridWarnTime / Tempo;
                for (float t = 0f; t < warn; t += Time.deltaTime)
                {
                    FacePlayer(tuning.turnSpeed * 0.5f);
                    yield return null;
                }
                GridWaves++;
                ShowGrid(offsets, alongX, laserMaterial);
                Shake(0.25f, 0.3f, CinemachineImpulseDefinition.ImpulseShapes.Rumble);
                if (Player != null && !Player.IsDead)
                {
                    Vector3 p = Player.transform.position;
                    float coordinate = alongX ? p.z - ArenaCenter.z : p.x - ArenaCenter.x;
                    bool onLine = false;
                    foreach (float o in offsets) if (Mathf.Abs(coordinate - o) <= tuning.gridLineWidth * 0.5f + 0.25f) onLine = true;
                    bool grounded = p.y <= GroundY + tuning.gridJumpClearance;
                    if (onLine && grounded && Damage(tuning.gridDamage, tuning.gridName)) GridHits++;
                }
                yield return Still(tuning.gridActiveTime, contact: false);
                HideGrid();
            }
            Step = "빈틈";
            Play(ShooterAnim.Locomotion, 0.25f);
            yield return Still(tuning.gridRecover / Tempo, contact: true);
        }

        /// <summary>줄 자리(경기장 가운데 기준). 물결마다 반 칸 밀린다.</summary>
        private List<float> GridOffsets(float half, int wave)
        {
            var offsets = new List<float>();
            float phase = (wave / 2) % 2 == 0 ? 0f : 0.5f;
            int n = Mathf.CeilToInt(half / tuning.gridSpacing) + 1;
            for (int k = -n; k <= n; k++)
            {
                float o = (k + phase) * tuning.gridSpacing;
                if (Mathf.Abs(o) <= half + 0.5f) offsets.Add(o);
            }
            return offsets;
        }

        private void ShowGrid(List<float> offsets, bool alongX, Material material)
        {
            float lengthX = (ArenaHalf.x + tuning.bodyRadius) * 2f, lengthZ = (ArenaHalf.y + tuning.bodyRadius) * 2f;
            while (gridLines.Count < offsets.Count)
            {
                GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(line.GetComponent<Collider>());
                line.name = "E06_GridLine";
                line.transform.SetParent(transform.parent, true);
                Renderer r = line.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                gridLines.Add(line);
            }
            for (int i = 0; i < gridLines.Count; i++)
            {
                GameObject line = gridLines[i];
                bool used = i < offsets.Count;
                line.SetActive(used);
                if (!used) continue;
                line.GetComponent<Renderer>().sharedMaterial = material;
                float o = offsets[i];
                line.transform.position = alongX
                    ? new Vector3(ArenaCenter.x, GroundY + 0.03f, ArenaCenter.z + o)
                    : new Vector3(ArenaCenter.x + o, GroundY + 0.03f, ArenaCenter.z);
                line.transform.rotation = Quaternion.identity;
                bool active = material == laserMaterial;
                float thick = active ? 0.25f : 0.01f;
                line.transform.localScale = alongX ? new Vector3(lengthX, thick, tuning.gridLineWidth) : new Vector3(tuning.gridLineWidth, thick, lengthZ);
            }
        }

        private void HideGrid()
        {
            foreach (GameObject line in gridLines) if (line != null) line.SetActive(false);
        }

        // ---------- 맞음 · 쓰러짐 · 멈춤 ----------

        protected override void OnHurt()
        {
            Animator a = Animator;
            if (a == null || !a.isActiveAndEnabled || a.layerCount <= EnemyAnim.HitLayer) return;
            a.Play(ShooterAnim.Hit, EnemyAnim.HitLayer, 0f);
        }

        protected override void OnStopped()
        {
            HideAimLine();
            HideGrid();
            RaiseShield(false);
            if (beam != null) beam.SetActive(false);
            ShooterAnim.SetUpper(Animator, 0);
            lean = 0f;
            if (grip != null && !IsDead) grip.Weight = 1f;
        }

        protected override IEnumerator FallDown()
        {
            if (grip != null) grip.Weight = 0f;
            SetFloat(ShooterAnim.Tempo, 1f);
            Play(ShooterAnim.Death, 0.15f);
            Vector3 position = transform.position;
            transform.position = new Vector3(position.x, GroundY, position.z);
            yield return new WaitForSeconds(tuning.corpseTime);
            Destroy(gameObject);
        }

        // ---------- 도움 ----------

        private void FireBullet(Vector3 target, float angle, string attackName)
        {
            if (bulletPrefab == null || muzzle == null) return;
            Vector3 from = muzzle.position;
            Vector3 aim = new Vector3(target.x, GroundY + tuning.targetCenterHeight, target.z);
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * (aim - from);
            EnemyBullet bullet = Instantiate(bulletPrefab, from, Quaternion.LookRotation(direction), transform.parent);
            bullet.Launch(new EnemyBullet.Shot
            {
                from = from,
                direction = direction,
                speed = tuning.bulletSpeed,
                range = tuning.bulletRange,
                target = Player,
                damage = tuning.bulletDamage,
                hitRadius = tuning.bulletHitRadius,
                targetCenterHeight = tuning.targetCenterHeight,
                source = $"{tuning.displayName}의 {attackName}",
            });
            BulletsFired++;
        }

        /// <summary>빔 높이 기준(바닥에서, m): 플레이어 가슴 위 — 총구(약 1.9 m)에서 수평으로 쏘면 고라니 머리 위로 지나가 보여 맞는 판정과 어긋났다.</summary>
        private float BeamHeight => tuning.targetCenterHeight + 0.3f;

        /// <summary>
        /// 빔 · 빔 조준선 끝점. 판정 선(몸 가운데 start → direction · length, 높이 무시)의 끝에 둔다. 높이는 총구에서 내려오는 직선이
        /// 조준 때 플레이어 거리(4 m..length)에서 <see cref="BeamHeight"/>를 지나게, 끝은 바닥 위 0.4 m보다 낮지 않게.
        /// </summary>
        private Vector3 BeamEndPoint(Vector3 start, Vector3 direction, float length)
        {
            float muzzleHeight = muzzle != null ? muzzle.position.y - GroundY : BeamHeight;
            float distance = Mathf.Clamp(DistanceToPlayer, 4f, Mathf.Max(4f, length));
            float height = muzzleHeight + (BeamHeight - muzzleHeight) * (length / distance);
            height = Mathf.Clamp(height, 0.4f, Mathf.Max(muzzleHeight, BeamHeight));
            return new Vector3(start.x, GroundY + height, start.z) + direction * length;
        }

        private void ShowAimLineTo(Vector3 target)
        {
            if (aimLine == null || muzzle == null) return;
            Vector3 from = muzzle.position;
            Vector3 to = new Vector3(target.x, GroundY + tuning.targetCenterHeight, target.z);
            Vector3 d = (to - from).normalized;
            aimLine.enabled = true;
            aimLine.SetPosition(0, from);
            aimLine.SetPosition(1, from + d * tuning.bulletRange);
        }

        /// <summary>총구 → end 조준선. 시작점은 LateUpdate가 지금 자세의 총구로 다시 잡는다.</summary>
        private void ShowAimLineFromMuzzle(Vector3 end)
        {
            if (aimLine == null || muzzle == null) return;
            aimEnd = end;
            aimFromMuzzle = true;
            aimLine.enabled = true;
            aimLine.SetPosition(0, muzzle.position);
            aimLine.SetPosition(1, end);
        }

        /// <summary>방패 조준선 끝: 총구에서 겨누는 곳을 지나 방 끝 · 엄폐물까지(땅에 닿으면 거기까지).</summary>
        private Vector3 ShieldAimLineEnd(Vector3 aimPoint, Vector3 forward)
        {
            Vector3 from = muzzle != null ? muzzle.position : aimPoint;
            Vector3 d = aimPoint - from;
            if (d.sqrMagnitude < 0.0001f) d = forward;
            d.Normalize();
            float length = BeamLength(Flat(transform.position), forward);
            if (d.y < -0.001f) length = Mathf.Min(length, (from.y - GroundY) / -d.y);
            return from + d * length;
        }

        private void HideAimLine()
        {
            aimFromMuzzle = false;
            if (aimLine != null) aimLine.enabled = false;
        }

        private IEnumerator Still(float duration, bool contact)
        {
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

        private void Walk(Vector3 direction, float speed)
        {
            Vector3 next = ClampToArena(transform.position + Flat(direction).normalized * (speed * Time.deltaTime));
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

        /// <summary>방패 충돌체가 플레이어를 밀지 않게(총알 선 · 근접 판정만 막는다).</summary>
        private void IgnorePlayerCollision()
        {
            if (Player == null || shield == null) return;
            var body = Player.GetComponent<CharacterController>();
            if (body == null) return;
            foreach (Collider c in shield.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(c, body, true);
        }

        private void Play(int state, float fade)
        {
            Animator a = Animator;
            if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return;
            a.CrossFadeInFixedTime(state, fade, 0, 0f);
        }

        private void SetFloat(int id, float value)
        {
            Animator a = Animator;
            if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return;
            a.SetFloat(id, value);
        }
    }
}
