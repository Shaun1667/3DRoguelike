using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// 총. 우클릭을 누르는 동안 조준하고, 조준 중 좌클릭으로 쏜다. 총알은 화면 중앙 방향(퍼짐만큼 흔들림)으로 즉시 명중한다.
    /// 탄은 무한이고 탄창만 갈아 끼운다(R, 또는 빈 탄창으로 쏠 때 자동).
    /// 총 단계(3-10): Human 성향이 오르면 권총 → 돌격소총(자동 연사) → 레이저포(빔, 꿰뚫음). 규칙은 <see cref="HumanWeaponLadder"/>,
    /// 표는 <see cref="HumanWeaponTable"/>(PlayerTuning.humanWeapons). 단계는 Human · 권총에서 매 프레임 다시 계산하고 바뀐 때만 알린다.
    /// 강화 "총 피해" · "탄창"은 어느 단계에나 곱해진다. E 스킬(마지막)은 <see cref="PlayerMissile"/>(이 컴포넌트가 붙인다).
    /// </summary>
    public sealed class PlayerGun : MonoBehaviour
    {
        private const int MaxRayHits = 16;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private PlayerTuning tuning;
        [SerializeField] private PlayerMelee melee;
        [SerializeField] private PlayerRoll roll;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform pistol;
        [SerializeField] private Transform muzzle;
        [SerializeField] private LineRenderer tracer;

        private readonly RaycastHit[] rayHits = new RaycastHit[MaxRayHits];
        private readonly List<IDamageable> struck = new List<IDamageable>(8);
        private InputAction attackAction;
        private InputAction aimAction;
        private InputAction reloadAction;
        private Camera mainCamera;
        private Transform hand;
        private float nextShotTime;
        private float reloadEndTime;
        private float tracerEndTime;
        private bool reloading;
        private PlayerUpgrades upgrades;
        private int shownMagazine;
        private UpgradeSheet boundSheet;
        private HumanWeaponLadder ladder;
        private HumanWeaponTable table;
        private GameObject[] models;
        private readonly List<GameObject> pistolShapes = new List<GameObject>();
        private Vector3 pistolMuzzle;
        private MaterialPropertyBlock tracerBlock;
        private int debugStage = -1;

        /// <summary>남은 탄이 바뀔 때.</summary>
        public event Action<int> AmmoChanged;

        /// <summary>총알이 대상을 맞힌 순간(꿰뚫으면 대상마다).</summary>
        public event Action<IDamageable> Hit;

        /// <summary>총 단계가 바뀐 순간(새 단계, 알림을 띄울까). 판을 이어받을 때는 알림 없이.</summary>
        public event Action<int, bool> WeaponChanged;

        /// <summary>E 스킬이 열리거나 닫힌 순간(열렸나, 알림을 띄울까).</summary>
        public event Action<bool, bool> SkillUnlockedChanged;

        public int Ammo { get; private set; }
        /// <summary>강화(탄창)를 반영한 지금 총의 탄창 크기.</summary>
        public int Magazine => upgrades.ScaleInt(UpgradeStat.PistolMagazine, Spec.magazine);
        /// <summary>강화(총 피해)를 반영한 지금 총의 한 발 피해.</summary>
        public int Damage => upgrades.ScaleInt(UpgradeStat.PistolDamage, Spec.damage);
        /// <summary>달린 강화. 조준 화면(카메라 · 팔)도 여기서 읽는다.</summary>
        public PlayerUpgrades Upgrades => upgrades;
        /// <summary>권총을 가졌는가. 판은 맨몸으로 시작하고 첫 던전의 보장 보상으로 얻는다(3-4). 시험 방은 늘 가짐.</summary>
        public bool Owned => upgrades.Has(RewardUnlock.Pistol);
        public bool IsAiming { get; private set; }
        public bool IsReloading => reloading;
        public Vector3 AimPoint { get; private set; }

        /// <summary>총 단계 규칙(표가 없으면 권총 한 단계).</summary>
        public HumanWeaponLadder Ladder => ladder;
        /// <summary>미사일 · 폭발 모습(표가 없으면 null).</summary>
        public HumanWeaponTable Table => table;
        /// <summary>지금 단계(0 = 권총). 권총이 없으면 -1.</summary>
        public int Stage { get; private set; } = -1;
        /// <summary>지금 총의 수치(맨몸이면 권총 줄).</summary>
        public WeaponSpec Spec => ladder[Mathf.Max(0, Stage)];
        public bool SkillUnlocked { get; private set; }
        /// <summary>조준 중 이동 배율(총마다 다름 × 조준 강화, 1을 넘지 않음).</summary>
        public float AimMoveMultiplier => Mathf.Min(1f, Spec.aimMoveMultiplier * upgrades.Scale(UpgradeStat.AimMoveSpeed));
        /// <summary>HUD 한 줄: "돌격소총 · 레이저포까지 Human 3".</summary>
        public string StageText => ladder.Describe(Stage, upgrades.Human, Owned, SkillUnlocked);

        /// <summary>디버그: 입력 없이 조준 상태를 유지한다.</summary>
        public bool DebugForceAim { get; set; }
        /// <summary>디버그: 좌클릭을 누르고 있는 것으로 친다(자동 연사 · 빔 확인).</summary>
        public bool DebugHoldTrigger { get; set; }

        /// <summary>디버그: 총 단계를 정한다(-1 = Human대로). 저장되지 않는다.</summary>
        public int DebugStage
        {
            get => debugStage;
            set
            {
                debugStage = Mathf.Clamp(value, -1, ladder.LastStage);
                RefreshStage(announce: true);
            }
        }

        private void Awake()
        {
            attackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
            aimAction = InputSystem.actions.FindAction("Player/Aim", throwIfNotFound: true);
            reloadAction = InputSystem.actions.FindAction("Player/Reload", throwIfNotFound: true);
            mainCamera = Camera.main;
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            upgrades = GetComponent<PlayerUpgrades>();
            upgrades.Changed += OnUpgradesChanged;
            tracerBlock = new MaterialPropertyBlock();
            BuildLadder();
            boundSheet = upgrades.Sheet;
            RefreshStage(announce: false);
            shownMagazine = Magazine;
            Ammo = shownMagazine;
            tracer.enabled = false;
            pistol.gameObject.SetActive(false);
            if (GetComponent<PlayerMissile>() == null) gameObject.AddComponent<PlayerMissile>(); // E 스킬(프리팹을 다시 만들지 않아도)
        }

        /// <summary>표가 있으면 단계 표, 없으면 PlayerTuning 권총 값 한 단계. 모델은 권총 리그(손목 기준) 아래에 단계마다 하나.</summary>
        private void BuildLadder()
        {
            table = tuning.humanWeapons;
            foreach (Transform child in pistol) if (child != muzzle) pistolShapes.Add(child.gameObject);
            pistolMuzzle = muzzle.localPosition;
            if (table != null && table.weapons != null && table.weapons.Length > 0)
            {
                ladder = table.ToLadder();
                models = new GameObject[table.weapons.Length];
                for (int i = 0; i < table.weapons.Length; i++)
                {
                    GameObject prefab = table.weapons[i].model;
                    if (prefab == null) continue;
                    models[i] = Instantiate(prefab, pistol, false);
                    models[i].name = prefab.name;
                    models[i].SetActive(false);
                }
                return;
            }
            ladder = new HumanWeaponLadder(new[]
            {
                new WeaponSpec { weapon = HumanWeapon.Pistol, displayName = "권총", damage = tuning.pistolDamage, mode = FireMode.Single, fireInterval = Mathf.Max(0.01f, tuning.pistolFireInterval),
                                 magazine = tuning.pistolMagazine, reloadTime = tuning.pistolReloadTime, range = tuning.pistolRange, pierce = 1, aimMoveMultiplier = Mathf.Clamp(tuning.aimMoveMultiplier, 0.01f, 1f) },
            }, new MissileSpec { displayName = "미사일 포", humanRequired = int.MaxValue, damage = 1, radius = 1f, cooldown = 1f, speed = 1f, range = 1f });
            models = new GameObject[1];
        }

        private void OnDestroy()
        {
            if (upgrades != null) upgrades.Changed -= OnUpgradesChanged;
        }

        /// <summary>강화 · 도구가 바뀜: 단계를 다시 보고, 탄창이 커지면 늘어난 만큼 바로 채워 준다(줄면 넘친 탄을 버린다).</summary>
        private void OnUpgradesChanged()
        {
            // 다른 판 합계를 쓰기 시작했으면(씬을 옮김 · 이어 하기) 그 판의 단계로 조용히
            bool rebound = upgrades.Sheet != boundSheet;
            boundSheet = upgrades.Sheet;
            RefreshStage(announce: !rebound);
            int magazine = Magazine;
            if (magazine == shownMagazine) return;
            Ammo = Mathf.Clamp(Ammo + magazine - shownMagazine, 0, magazine);
            shownMagazine = magazine;
            AmmoChanged?.Invoke(Ammo);
        }

        /// <summary>Human · 권총으로 단계를 다시 정한다. 바뀌었을 때만 모델 · 총구 · 탄도를 바꾸고 새 탄창을 가득 채운다.</summary>
        public void RefreshStage(bool announce)
        {
            if (ladder == null || upgrades == null) return;
            int human = upgrades.Human;
            bool hasPistol = Owned;
            int stage = debugStage >= 0 && hasPistol ? debugStage : ladder.StageFor(human, hasPistol);
            bool skill = ladder.MissileUnlocked(human, hasPistol);
            if (stage != Stage)
            {
                int before = Stage;
                Stage = stage;
                ApplyStage();
                reloading = false;
                shownMagazine = Magazine;
                Ammo = shownMagazine;
                AmmoChanged?.Invoke(Ammo);
                bool evolved = announce && stage > 0 && stage > before;
                if (evolved) Debug.Log($"[PlayerGun] {HumanWeaponLadder.EvolvedMessage(Spec.displayName)} (Human {human})");
                WeaponChanged?.Invoke(stage, evolved);
            }
            if (skill != SkillUnlocked)
            {
                SkillUnlocked = skill;
                if (skill && announce) Debug.Log($"[PlayerGun] E 스킬 '{ladder.Missile.displayName}' 열림 (Human {human})");
                SkillUnlockedChanged?.Invoke(skill, announce);
            }
        }

        private void ApplyStage()
        {
            int index = Mathf.Max(0, Stage);
            GameObject model = models[index];
            for (int i = 0; i < models.Length; i++) if (models[i] != null) models[i].SetActive(i == index);
            foreach (GameObject shape in pistolShapes) shape.SetActive(model == null);
            bool hasRow = table != null && index < table.weapons.Length;
            muzzle.localPosition = hasRow && table.weapons[index].muzzle != Vector3.zero ? table.weapons[index].muzzle : pistolMuzzle;
            if (hasRow)
            {
                HumanWeaponTable.Row row = table.weapons[index];
                tracer.widthMultiplier = row.shotWidth;
                tracer.GetPropertyBlock(tracerBlock);
                tracerBlock.SetColor(BaseColorId, row.shotColor);
                tracer.SetPropertyBlock(tracerBlock);
            }
        }

        private float ShotTime => table != null && Mathf.Max(0, Stage) < table.weapons.Length ? table.weapons[Mathf.Max(0, Stage)].shotTime : tuning.tracerTime;

        private void OnDisable()
        {
            SetAiming(false);
        }

        private void Update()
        {
            RefreshStage(announce: true); // Human은 보상 · 진화가 올린다 — 바뀐 때만 무언가 한다
            SetAiming(Owned && (aimAction.IsPressed() || DebugForceAim) && !melee.IsAttacking && !roll.IsRolling);
            UpdateAimPoint();

            if (reloadAction.WasPressedThisFrame()) StartReload();
            if (reloading && PlayerTime.Now >= reloadEndTime) FinishReload(); // 플레이어 시계(고속화 중에도 원래 빠르기, 3-11)
            bool trigger = Spec.mode == FireMode.Single ? attackAction.WasPressedThisFrame() : attackAction.IsPressed() || DebugHoldTrigger;
            if (IsAiming && trigger) TryFire();
            if (tracer.enabled && PlayerTime.Now >= tracerEndTime) tracer.enabled = false;
        }

        private void LateUpdate()
        {
            if (!IsAiming) return;
            pistol.SetPositionAndRotation(hand.position, Quaternion.LookRotation(AimPoint - hand.position));
            if (tracer.enabled && Spec.mode == FireMode.Beam) tracer.SetPosition(0, muzzle.position); // 빔은 총구를 따라감
        }

        private void SetAiming(bool aiming)
        {
            if (IsAiming == aiming) return;
            IsAiming = aiming;
            pistol.gameObject.SetActive(aiming);
        }

        public bool TryFire()
        {
            if (!Owned || reloading) return false;
            if (Ammo == 0)
            {
                StartReload();
                return false;
            }
            if (PlayerTime.Now < nextShotTime) return false;

            WeaponSpec spec = Spec;
            nextShotTime = PlayerTime.Now + spec.fireInterval;
            Ammo--;
            AmmoChanged?.Invoke(Ammo);

            Vector3 end = CastShot(spec, struck);
            ShowTracer(end);
            int damage = Damage;
            foreach (IDamageable target in struck)
            {
                target.TakeDamage(damage);
                Hit?.Invoke(target);
            }
            return true;
        }

        public void StartReload()
        {
            if (!Owned || reloading || Ammo >= Magazine) return;
            reloading = true;
            reloadEndTime = PlayerTime.Now + Spec.reloadTime;
        }

        /// <summary>이어 하기(3-6): 저장한 남은 탄으로 맞춘다(탄창 크기를 넘지 않음). 갈아 끼우던 중이면 멈춘다.</summary>
        public void SetAmmo(int ammo)
        {
            reloading = false;
            Ammo = Mathf.Clamp(ammo, 0, Magazine);
            AmmoChanged?.Invoke(Ammo);
        }


        private void FinishReload()
        {
            reloading = false;
            Ammo = Magazine;
            AmmoChanged?.Invoke(Ammo);
        }

        private void UpdateAimPoint()
        {
            Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            AimPoint = Cast(ray, Spec.range, 1, null);
        }

        /// <summary>퍼짐만큼 흔든 화면 가운데 방향으로 쏜다. 맞은 대상(꿰뚫으면 여럿)을 targets에, 멈춘 자리를 돌려준다.</summary>
        private Vector3 CastShot(WeaponSpec spec, List<IDamageable> targets)
        {
            Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (spec.spreadDegrees > 0f)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * Mathf.Tan(spec.spreadDegrees * Mathf.Deg2Rad);
                Transform view = mainCamera.transform;
                ray.direction = (ray.direction + view.right * offset.x + view.up * offset.y).normalized;
            }
            return Cast(ray, spec.range, spec.pierce, targets);
        }

        /// <summary>
        /// 자기 몸을 뺀 가까운 순서로: 맞을 수 있는 대상은 pierce개까지 모으고, 벽(맞을 수 없는 것)에서 멈춘다.
        /// 멈춘 자리(아무것도 없으면 사거리 끝)를 돌려준다.
        /// </summary>
        private Vector3 Cast(Ray ray, float range, int pierce, List<IDamageable> targets)
        {
            targets?.Clear();
            int count = Physics.RaycastNonAlloc(ray, rayHits, range, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(rayHits, 0, count, HitDistance.Instance);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = rayHits[i];
                if (hit.collider.transform.IsChildOf(transform)) continue;
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target == null) return ray.GetPoint(hit.distance);
                if (targets == null) return ray.GetPoint(hit.distance);
                if (!targets.Contains(target)) targets.Add(target);
                if (targets.Count >= pierce) return ray.GetPoint(hit.distance);
            }
            return ray.GetPoint(range);
        }

        private sealed class HitDistance : IComparer<RaycastHit>
        {
            public static readonly HitDistance Instance = new HitDistance();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        private void ShowTracer(Vector3 end)
        {
            tracer.SetPosition(0, muzzle.position);
            tracer.SetPosition(1, end);
            tracer.enabled = true;
            tracerEndTime = PlayerTime.Now + ShotTime;
        }
    }
}