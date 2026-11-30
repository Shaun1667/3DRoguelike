using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Human 성향이 올리는 총 단계. 끝에만 추가한다.</summary>
    public enum HumanWeapon
    {
        /// <summary>총이 없다(맨몸 — 권총을 아직 못 얻음).</summary>
        None,
        Pistol,
        Rifle,
        Laser,
    }

    /// <summary>방아쇠를 어떻게 당기나. 끝에만 추가한다.</summary>
    public enum FireMode
    {
        /// <summary>한 번 누를 때 한 발(권총).</summary>
        Single,
        /// <summary>누르고 있는 동안 간격마다 한 발(돌격소총).</summary>
        Auto,
        /// <summary>누르고 있는 동안 빔이 이어지고 간격마다 피해(레이저포). 줄 위의 적을 여럿 꿰뚫는다.</summary>
        Beam,
    }

    /// <summary>
    /// 총 한 종류의 수치(표 한 줄). 피해 · 탄창은 강화 "총 피해"(<see cref="UpgradeStat.PistolDamage"/>) · "탄창"(<see cref="UpgradeStat.PistolMagazine"/>)이
    /// 단계와 상관없이 그대로 곱해진다(권총 강화가 새 총에 이어짐). 값은 BALANCE 19번.
    /// </summary>
    [Serializable]
    public struct WeaponSpec
    {
        public HumanWeapon weapon;
        public string displayName;
        /// <summary>Human이 이 값 이상이면 이 단계(권총은 0 — 얻으면 바로).</summary>
        public int humanRequired;
        /// <summary>한 발(빔은 한 번) 피해, 강화 전.</summary>
        public int damage;
        public FireMode mode;
        /// <summary>다음 발까지 최소 간격(초).</summary>
        public float fireInterval;
        /// <summary>탄창(빔은 에너지 칸 수), 강화 전.</summary>
        public int magazine;
        public float reloadTime;
        public float range;
        /// <summary>퍼짐: 화면 가운데에서 벗어나는 최대 각(도). 0이면 정확히 가운데.</summary>
        public float spreadDegrees;
        /// <summary>한 발이 맞히는 대상 수(1 = 처음 맞은 대상만, 빔은 꿰뚫음).</summary>
        public int pierce;
        /// <summary>조준 중 이동 배율(조준 강화가 곱해짐, 1을 넘지 않음).</summary>
        public float aimMoveMultiplier;

        /// <summary>초당 피해(강화 전, 한 대상, 재장전 빼고).</summary>
        public float BurstDps => fireInterval > 0f ? damage / fireInterval : damage;

        /// <summary>탄창을 비우고 갈아 끼우는 것까지 넣은 평균 초당 피해(강화 전, 한 대상).</summary>
        public float SustainedDps => magazine * damage / (magazine * fireInterval + reloadTime);
    }

    /// <summary>
    /// Human 마지막 단계에 열리는 E 스킬 "미사일 포"의 수치. 피해는 폭발 가운데 값, 가장자리로 갈수록 <see cref="edgeDamageRatio"/>까지 줄어든다.
    /// 피해도 강화 "총 피해"가 곱해진다. 값은 BALANCE 19번.
    /// </summary>
    [Serializable]
    public struct MissileSpec
    {
        public string displayName;
        /// <summary>마지막 총 단계에 있고 Human이 이 값 이상이면 열린다.</summary>
        public int humanRequired;
        public int damage;
        public float radius;
        /// <summary>가장자리 피해 = 가운데 × 이 비율.</summary>
        public float edgeDamageRatio;
        public float cooldown;
        /// <summary>미사일 속도(m/s).</summary>
        public float speed;
        /// <summary>조준점이 없을 때 날아가는 거리(m).</summary>
        public float range;

        /// <summary>폭발 가운데에서 distance만큼 떨어진 대상의 피해(강화 전). 반경 밖이면 0, 1 아래로 내려가지 않는다.</summary>
        public int DamageAt(float distance, float damageScale = 1f)
        {
            if (distance < 0f) distance = 0f;
            if (radius <= 0f || distance > radius) return 0;
            float t = distance / radius;
            float value = damage * damageScale * (1f - t * (1f - edgeDamageRatio));
            return Math.Max(1, (int)Math.Round(value, MidpointRounding.AwayFromZero));
        }
    }

    /// <summary>
    /// Human 성향 → 총 단계 · E 스킬 해금 규칙(엔진 모름). 권총 → 돌격소총 → 레이저포, 단계마다 Human이 정해진 값 이상이어야 한다.
    /// 권총이 없으면(맨몸) Human이 높아도 다음 단계로 가지 않고 기다린다 — 권총을 얻는 순간 Human에 맞는 단계가 된다.
    /// 단계는 Human과 권총에서 늘 다시 계산되므로 판 저장(형식 3)에 따로 담지 않는다. 판마다 Human이 0이라 판이 끝나면 다시 권총부터.
    /// </summary>
    public sealed class HumanWeaponLadder
    {
        readonly WeaponSpec[] stages;

        public HumanWeaponLadder(IReadOnlyList<WeaponSpec> weapons, MissileSpec missile)
        {
            if (weapons == null) throw new ArgumentNullException(nameof(weapons));
            if (weapons.Count == 0) throw new ArgumentException("At least the pistol stage is required.", nameof(weapons));
            stages = new WeaponSpec[weapons.Count];
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponSpec w = weapons[i];
                if (w.weapon == HumanWeapon.None) throw new ArgumentException($"Stage {i} has no weapon.", nameof(weapons));
                if (i == 0 && w.weapon != HumanWeapon.Pistol) throw new ArgumentException("The first stage must be the pistol.", nameof(weapons));
                if (i == 0 && w.humanRequired != 0) throw new ArgumentException("The pistol stage needs Human 0.", nameof(weapons));
                if (i > 0 && w.humanRequired <= stages[i - 1].humanRequired) throw new ArgumentException($"Stage {i} must need more Human than stage {i - 1}.", nameof(weapons));
                for (int j = 0; j < i; j++) if (stages[j].weapon == w.weapon) throw new ArgumentException($"Weapon {w.weapon} appears twice.", nameof(weapons));
                if (w.damage < 1 || w.magazine < 1 || w.fireInterval <= 0f || w.reloadTime < 0f || w.range <= 0f || w.spreadDegrees < 0f || w.pierce < 1
                    || w.aimMoveMultiplier <= 0f || w.aimMoveMultiplier > 1f)
                    throw new ArgumentOutOfRangeException(nameof(weapons), $"Stage {i} ({w.weapon}) has an invalid value.");
                stages[i] = w;
            }
            if (missile.humanRequired < stages[stages.Length - 1].humanRequired) throw new ArgumentException("The missile must need at least the last stage's Human.", nameof(missile));
            if (missile.damage < 1 || missile.radius <= 0f || missile.cooldown <= 0f || missile.speed <= 0f || missile.range <= 0f
                || missile.edgeDamageRatio < 0f || missile.edgeDamageRatio > 1f)
                throw new ArgumentOutOfRangeException(nameof(missile), "The missile has an invalid value.");
            Missile = missile;
        }

        public int Count => stages.Length;
        public WeaponSpec this[int index] => stages[index];
        public MissileSpec Missile { get; }
        public int LastStage => stages.Length - 1;

        /// <summary>그 총의 단계 번호. 표에 없으면 -1.</summary>
        public int IndexOf(HumanWeapon weapon)
        {
            for (int i = 0; i < stages.Length; i++) if (stages[i].weapon == weapon) return i;
            return -1;
        }

        /// <summary>지금 단계. 권총이 없으면 -1(맨몸).</summary>
        public int StageFor(int human, bool hasPistol)
        {
            if (!hasPistol) return -1;
            int stage = 0;
            for (int i = 1; i < stages.Length; i++) if (human >= stages[i].humanRequired) stage = i;
            return stage;
        }

        /// <summary>E 스킬이 열렸나: 마지막 총 단계 + Human이 미사일 값 이상.</summary>
        public bool MissileUnlocked(int human, bool hasPistol) => StageFor(human, hasPistol) == LastStage && human >= Missile.humanRequired;

        /// <summary>
        /// 다음 목표(다음 총 또는 미사일)와 남은 Human. 다 열렸으면 false.
        /// 권총이 없으면 목표는 권총(남은 Human 0, waitingForPistol = true).
        /// </summary>
        public bool TryNext(int human, bool hasPistol, out string nextName, out int remaining, out bool waitingForPistol)
        {
            waitingForPistol = false;
            if (!hasPistol)
            {
                nextName = stages[0].displayName;
                remaining = 0;
                waitingForPistol = true;
                return true;
            }
            int stage = StageFor(human, true);
            if (stage < LastStage)
            {
                nextName = stages[stage + 1].displayName;
                remaining = Math.Max(0, stages[stage + 1].humanRequired - human);
                return true;
            }
            if (human < Missile.humanRequired)
            {
                nextName = Missile.displayName;
                remaining = Missile.humanRequired - human;
                return true;
            }
            nextName = null;
            remaining = 0;
            return false;
        }

        /// <summary>HUD 한 줄: "돌격소총 · 레이저포까지 Human 3", 다 열리면 "레이저포 · E 미사일 포", 맨몸이면 "맨몸 · 권총을 얻으면 총".</summary>
        public string Describe(int stage, int human, bool hasPistol, bool missileUnlocked)
        {
            if (stage < 0) return hasPistol ? "" : $"맨몸 · {stages[0].displayName}을 얻으면 총";
            string name = stages[Math.Min(stage, LastStage)].displayName;
            if (missileUnlocked) return $"{name} · E {Missile.displayName}";
            if (!TryNext(human, hasPistol, out string next, out int remaining, out _)) return name;
            return remaining > 0 ? $"{name} · {next}까지 Human {remaining}" : name;
        }

        /// <summary>바뀌는 순간 알림 글자: "돌격소총으로 진화". 받침이 있으면 "으로", 없거나 ㄹ 받침이면 "로".</summary>
        public static string EvolvedMessage(string weaponName) => $"{weaponName}{Euro(weaponName)} 진화";

        static string Euro(string word)
        {
            if (string.IsNullOrEmpty(word)) return "로";
            char last = word[word.Length - 1];
            if (last < 0xAC00 || last > 0xD7A3) return "로";
            int final = (last - 0xAC00) % 28;
            return final == 0 || final == 8 ? "로" : "으로";
        }
    }

    /// <summary>스킬 재사용 대기(시계는 화면 쪽이 넘긴다 — 규칙은 시계를 모름). 판 저장에 넣지 않는다(싸우는 중 상태).</summary>
    public sealed class SkillCooldown
    {
        double readyAt = double.NegativeInfinity;

        public bool IsReady(double now) => now >= readyAt;

        /// <summary>남은 초(0 이상).</summary>
        public float Remaining(double now) => (float)Math.Max(0.0, readyAt - now);

        /// <summary>준비됐으면 쓰고 대기를 건다. 아직이면 false.</summary>
        public bool TryUse(double now, float cooldown)
        {
            if (cooldown < 0f) throw new ArgumentOutOfRangeException(nameof(cooldown));
            if (!IsReady(now)) return false;
            readyAt = now + cooldown;
            return true;
        }

        /// <summary>바로 쓸 수 있게(디버그 창).</summary>
        public void Reset() => readyAt = double.NegativeInfinity;
    }
}
