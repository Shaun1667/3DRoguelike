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
        [Tooltip("레이저포 빔(1 × 1 × 1 상자 — 길이는 z)")]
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
        private IEnumerator EntranceReload()
        {
            Step = "장전";
            Entrances++;
            IgnorePlayerCollision();
            if (grip != null) grip.Weight = 0f;
            SetFloat(ShooterAnim.Tempo, 1f);
            Play(ShooterAnim.Reload, 0.15f);
            for (float t = 0f; t < tuning.entranceTime; t += Time.deltaTime)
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
            SetFloat(ShooterAnim.Tempo, Tempo);
            return LaserGrid("과부하 — 레이저 격자");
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
                Play(ShooterAnim.Aim, 0.12f);
                float aim = (i == 0 ? tuning.beamAimTime : tuning.beamReaimTime) / Tempo;
                for (float t = 0f; t < aim; t += Time.deltaTime)
                {
                    ShowAimLine(direction, length, flat: true);
                    Bump();
                    yield return null;
                }
                HideAimLine();

                Step = "레이저포";
                BeamsFired++;
                LastBeamLength = length;
                Play(ShooterAnim.Fire, 0.05f);
                float height = BeamHeight;
                beam.transform.SetPositionAndRotation(new Vector3(start.x, GroundY + height, start.z) + direction * (length * 0.5f), Quaternion.LookRotation(direction));
                beam.transform.localScale = new Vector3(tuning.beamWidth, tuning.beamWidth * 0.6f, length);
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
                yield return Still(tuning.beamTime, contact: true);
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
                for (float t = 0f; t < aim; t += Time.deltaTime)
                {
                    StrafeStep();
                    ShowAimLineTo(target);
                    yield return null;
                }
                HideAimLine();
                Step = "소총 연사";
                Bursts++;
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
            Play(ShooterAnim.Ready, 0.15f);
            float duration = IsEnraged ? tuning.enragedShieldTime : tuning.shieldTime;
            float nextShot = tuning.shieldShotInterval * 0.5f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                FacePlayer(tuning.shieldTurnSpeed);
                Vector3 forward = Flat(transform.forward).normalized;
                ShowAimLine(forward, BeamLength(Flat(transform.position), forward), flat: true); // 앞으로 쏜다는 예고
                if (t >= nextShot)
                {
                    nextShot += tuning.shieldShotInterval / Tempo;
                    Vector3 target = transform.position + forward * 12f;
                    FireBullet(target, 0f, tuning.shieldShotName);
                }
                Bump();
                yield return null;
            }
            HideAimLine();
            RaiseShield(false);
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

        /// <summary>빔 · 빔 조준선 높이(바닥에서, m): 플레이어 가슴 높이 — 총구(약 2 m)로 두면 고라니 머리 위로 지나가 보여 맞는 판정과 어긋났다.</summary>
        private float BeamHeight => tuning.targetCenterHeight + 0.3f;

        private void ShowAimLine(Vector3 direction, float length, bool flat)
        {
            if (aimLine == null || muzzle == null) return;
            Vector3 from = flat ? new Vector3(muzzle.position.x, GroundY + BeamHeight, muzzle.position.z) : muzzle.position;
            Vector3 d = flat ? Flat(direction).normalized : direction.normalized;
            aimLine.enabled = true;
            aimLine.SetPosition(0, from);
            aimLine.SetPosition(1, from + d * length);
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

        private void HideAimLine()
        {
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
