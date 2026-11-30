using System;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// E 스킬 "미사일 포"(3-10): Human 마지막 단계(레이저포 + Human 값)에 열린다(<see cref="HumanWeaponLadder.MissileUnlocked"/>).
    /// E를 누르면 화면 가운데가 가리키는 지점(없으면 앞쪽 사거리 끝)으로 미사일이 날아가 폭발 범위 피해를 준다. 재사용 대기는 <see cref="SkillCooldown"/>.
    /// 수치 · 모습은 <see cref="HumanWeaponTable"/>(PlayerTuning.humanWeapons), 날아가기 · 폭발은 <see cref="MissileProjectile"/>.
    /// <see cref="PlayerGun"/>이 Awake에서 붙인다(프리팹에 넣지 않아도 됨). 키는 Player 맵 "Skill"(없으면 E가 묶인 "Interact").
    /// </summary>
    public sealed class PlayerMissile : MonoBehaviour
    {
        private const float LaunchHeight = 1.7f;
        private const float LaunchSide = 0.35f;

        private PlayerGun gun;
        private InputAction skillAction;
        private Camera mainCamera;
        private readonly SkillCooldown cooldown = new SkillCooldown();
        private readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>미사일을 쏜 순간(착탄 예정 지점).</summary>
        public event Action<Vector3> Launched;

        public bool Unlocked => gun != null && gun.SkillUnlocked;
        public MissileSpec Spec => gun.Ladder.Missile;
        public float Cooldown => Spec.cooldown;
        public float Remaining => cooldown.Remaining(PlayerTime.Now); // 플레이어 시계(고속화 중에도 원래 빠르기, 3-11)
        public bool IsReady => Unlocked && cooldown.IsReady(PlayerTime.Now);
        /// <summary>강화 "총 피해"를 곱한 가운데 피해.</summary>
        public int CenterDamage => Spec.DamageAt(0f, gun.Upgrades.Scale(UpgradeStat.PistolDamage));
        public string KeyName { get; private set; } = "E";

        private void Awake()
        {
            gun = GetComponent<PlayerGun>();
            skillAction = InputSystem.actions.FindAction("Player/Skill", throwIfNotFound: false)
                          ?? InputSystem.actions.FindAction("Player/Interact", throwIfNotFound: false);
            if (skillAction == null) Debug.LogWarning("[PlayerMissile] Player 맵에 Skill · Interact 키가 없어 E 스킬은 코드로만 쏠 수 있습니다");
            mainCamera = Camera.main;
        }

        private void Update()
        {
            if (skillAction != null && skillAction.WasPressedThisFrame()) TryLaunch();
        }

        /// <summary>쏠 수 있으면 쏜다(열림 · 대기 끝 · 살아 있음 · 멈춘 화면 아님).</summary>
        public bool TryLaunch()
        {
            if (!Unlocked || gun == null || !gun.isActiveAndEnabled || Time.timeScale <= 0f) return false;
            if (EvolutionScreen.Shown != null || MetaTreeScreen.Shown != null) return false;
            MissileSpec spec = Spec;
            if (!cooldown.TryUse(PlayerTime.Now, spec.cooldown)) return false;
            Vector3 start = transform.position + Vector3.up * LaunchHeight + transform.right * LaunchSide;
            Vector3 target = Target(spec.range);
            MissileProjectile.Launch(transform, start, target, spec, gun.Upgrades.Scale(UpgradeStat.PistolDamage), gun.Table);
            Debug.Log($"[PlayerMissile] {spec.displayName} 발사 → {target} (대기 {spec.cooldown}초)");
            Launched?.Invoke(target);
            return true;
        }

        /// <summary>디버그 창: 대기를 없앤다.</summary>
        public void DebugResetCooldown() => cooldown.Reset();

        /// <summary>화면 가운데가 가리키는 가장 가까운 지점(자기 몸 빼고). 없으면 앞쪽 사거리 끝.</summary>
        private Vector3 Target(float range)
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return transform.position + transform.forward * range;
            Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            int count = Physics.RaycastNonAlloc(ray, hits, range, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance < nearest && !hits[i].collider.transform.IsChildOf(transform)) nearest = hits[i].distance;
            }
            return ray.GetPoint(nearest < float.MaxValue ? nearest : range);
        }
    }
}
