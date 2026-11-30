using System;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Human 총 단계 표(권총 → 돌격소총 → 레이저포) + 마지막 E 스킬 미사일 포. 새 총 = 표 한 줄(수치 <see cref="WeaponSpec"/> + 모습).
    /// 규칙은 <see cref="HumanWeaponLadder"/>, 쓰는 곳은 <see cref="PlayerGun"/>(총) · <see cref="PlayerMissile"/>(E 스킬). 값은 BALANCE 19번.
    /// 모델 프리팹 · 머티리얼은 <c>WeaponSetup</c>(메뉴 Tools/Game/Setup Weapons)가 만들어 이 표에 넣는다. 모델이 비면 권총 도형을 그대로 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Human Weapons")]
    public sealed class HumanWeaponTable : ScriptableObject
    {
        [Serializable]
        public struct Row
        {
            public WeaponSpec spec;
            [Tooltip("손에 드는 모델(오른손 손목 기준, z = 조준 방향). 비면 권총 도형")]
            public GameObject model;
            [Tooltip("총구 자리(손목 기준). 탄도 선 · 빔이 여기서 나간다")]
            public Vector3 muzzle;
            [Header("탄도 표현")]
            public Color shotColor;
            [Min(0.001f)] public float shotWidth;
            [Tooltip("탄도 선 · 빔이 보이는 시간(초). 빔은 쏘는 동안 이어진다")]
            [Min(0f)] public float shotTime;
        }

        [Header("총 단계 (표 순서 = 단계, 첫 줄은 권총 · Human 0)")]
        public Row[] weapons =
        {
            new Row
            {
                spec = new WeaponSpec { weapon = HumanWeapon.Pistol, displayName = "권총", humanRequired = 0, damage = 6, mode = FireMode.Single, fireInterval = 0.22f,
                                        magazine = 12, reloadTime = 1.2f, range = 40f, spreadDegrees = 0f, pierce = 1, aimMoveMultiplier = 0.6f },
                muzzle = new Vector3(-0.04f, 0.088f, 0.33f), shotColor = new Color(1f, 0.85f, 0.4f), shotWidth = 0.02f, shotTime = 0.05f,
            },
            new Row
            {
                spec = new WeaponSpec { weapon = HumanWeapon.Rifle, displayName = "돌격소총", humanRequired = 4, damage = 5, mode = FireMode.Auto, fireInterval = 0.1f,
                                        magazine = 30, reloadTime = 1.8f, range = 50f, spreadDegrees = 1.5f, pierce = 1, aimMoveMultiplier = 0.5f },
                muzzle = new Vector3(-0.04f, 0.1f, 0.62f), shotColor = new Color(1f, 0.75f, 0.3f), shotWidth = 0.025f, shotTime = 0.04f,
            },
            new Row
            {
                spec = new WeaponSpec { weapon = HumanWeapon.Laser, displayName = "레이저포", humanRequired = 8, damage = 5, mode = FireMode.Beam, fireInterval = 0.08f,
                                        magazine = 40, reloadTime = 2f, range = 60f, spreadDegrees = 0f, pierce = 4, aimMoveMultiplier = 0.45f },
                muzzle = new Vector3(-0.04f, 0.1f, 0.66f), shotColor = new Color(0.35f, 0.95f, 1f), shotWidth = 0.07f, shotTime = 0.1f,
            },
        };

        [Header("E 스킬 — 마지막 단계")]
        public MissileSpec missile = new MissileSpec
        {
            displayName = "미사일 포", humanRequired = 12, damage = 80, radius = 4.5f, edgeDamageRatio = 0.4f, cooldown = 10f, speed = 28f, range = 45f,
        };
        [Tooltip("날아가는 미사일 모델(앞 = +z). 비면 도형")]
        public GameObject missileModel;
        [Tooltip("폭발 구 · 착탄 예고 원 머티리얼(비면 아래 색의 Unlit)")]
        public Material explosionMaterial;
        public Material warningMaterial;
        [Tooltip("폭발 · 착탄 예고 색(머티리얼이 없을 때)")]
        public Color explosionColor = new Color(1f, 0.55f, 0.15f);
        public Color warningColor = new Color(1f, 0.2f, 0.15f);
        [Tooltip("폭발이 보이는 시간(초)")]
        [Min(0.05f)] public float explosionTime = 0.35f;

        public HumanWeaponLadder ToLadder()
        {
            var specs = new WeaponSpec[weapons.Length];
            for (int i = 0; i < weapons.Length; i++) specs[i] = weapons[i].spec;
            return new HumanWeaponLadder(specs, missile);
        }
    }
}
