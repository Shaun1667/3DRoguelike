using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 숲 적 수치의 공통 부분. 종마다 이것을 이어받은 에셋 하나에 Mutant와 E 개체 값을 같이 둔다(BALANCE.md 9번).
    /// E 개체 = 체력 × <see cref="evolvedHealthMultiplier"/> + 공격 <see cref="extraAttackEvery"/>번마다 추가 공격 한 번.
    /// </summary>
    public abstract class EnemyTuning : ScriptableObject
    {
        [Tooltip("결과 화면의 사망 원인: '{이름}의 {공격 이름}'")]
        public string displayName = "Mutant";
        public string evolvedDisplayName = "E 개체";

        [Min(1)] public int maxHealth = 30;
        [Tooltip("E 개체 체력 배율(결정 2026-11-12: ×1.8)")]
        [Min(1f)] public float evolvedHealthMultiplier = 1.8f;
        [Min(0f)] public float moveSpeed = 3f;
        [Tooltip("초당 회전 각도")]
        [Min(0f)] public float turnSpeed = 540f;
        [Tooltip("길을 다시 찾는 간격(초)")]
        [Min(0.02f)] public float repathInterval = 0.2f;
        [Tooltip("나타나기 전 바닥 예고(초). 이동 · 공격 · 피격 없음")]
        [Min(0f)] public float spawnTime = 1f;
        [Tooltip("E 개체: 공격을 이만큼 할 때마다 한 번은 추가 공격(2 = 번갈아)")]
        [Min(1)] public int extraAttackEvery = 2;

        [Header("경험치 (판 안 레벨, BALANCE 18번)")]
        [Tooltip("Mutant를 쓰러뜨리면 얻는 경험치")]
        [Min(0)] public int experience = 2;
        [Tooltip("E 개체를 쓰러뜨리면 얻는 경험치")]
        [Min(0)] public int evolvedExperience = 4;

        [Header("① 동물 모습 (3-12, BALANCE 9 · 14번)")]
        [Tooltip("① 동물 이름(비면 displayName)")]
        public string animalDisplayName = "";
        [Tooltip("① 동물 체력 = maxHealth × 이 값(② Mutant = 1)")]
        [Range(0.1f, 1f)] public float animalHealthMultiplier = 0.6f;
        [Tooltip("① 동물 피해 = 공격 피해 × 이 값(1 아래는 올림 없이 반올림, 최소 1)")]
        [Range(0.1f, 1f)] public float animalDamageMultiplier = 0.7f;
        [Tooltip("① 동물을 쓰러뜨리면 얻는 경험치")]
        [Min(0)] public int animalExperience = 1;

        [Header("연출")]
        [Tooltip("예고 동안 몸을 뒤로 젖히는 각도")]
        [Range(0f, 60f)] public float windupLeanAngle = 25f;
        [Tooltip("공격할 때 앞으로 숙이는 각도. 빈틈 동안 천천히 선다")]
        [Range(0f, 60f)] public float strikeLeanAngle = 20f;
        [Min(0f)] public float hitFlashTime = 0.08f;
        [Tooltip("동작이 없는 모델(정적 모델 · 임시 도형): 죽은 뒤 사라질 때까지(초)")]
        [Min(0f)] public float corpseTime = 1f;
        [Tooltip("동작이 있는 모델(E 개체 · 네 발 Mutant 리깅 모델): 죽은 뒤 쓰러지는 동작을 보여 주고 사라질 때까지(초). 판정 · 보상은 죽는 순간 끝난다. 바꾸면 Setup Test Room 다시 실행(죽는 동작 빠르기)")]
        [Min(0f)] public float evolvedCorpseTime = 2.2f;

        public int HealthFor(EnemyGrade grade)
        {
            switch (grade)
            {
                case EnemyGrade.Evolved: return Mathf.RoundToInt(maxHealth * evolvedHealthMultiplier);
                case EnemyGrade.Animal: return Mathf.Max(1, Mathf.RoundToInt(maxHealth * animalHealthMultiplier));
                default: return maxHealth;
            }
        }

        public string NameFor(EnemyGrade grade)
        {
            if (grade == EnemyGrade.Evolved) return evolvedDisplayName;
            if (grade == EnemyGrade.Animal && !string.IsNullOrEmpty(animalDisplayName)) return animalDisplayName;
            return displayName;
        }

        /// <summary>쓰러뜨렸을 때 얻는 경험치(① 동물 / ② Mutant / ③ E 개체).</summary>
        public int ExperienceFor(EnemyGrade grade) => grade == EnemyGrade.Evolved ? evolvedExperience : grade == EnemyGrade.Animal ? animalExperience : experience;

        /// <summary>공격 피해 하나를 이 모습에 맞게(① 동물은 배율, ② · ③는 그대로 — E 개체는 공격이 하나 더 있다).</summary>
        public int DamageFor(EnemyGrade grade, int damage)
        {
            if (grade != EnemyGrade.Animal || damage <= 0) return damage;
            return Mathf.Max(1, Mathf.RoundToInt(damage * animalDamageMultiplier));
        }
    }
}
