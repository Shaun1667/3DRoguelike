namespace Game.EditorTools
{
    /// <summary>
    /// 3-12 ① 동물 새 종 7개의 처음 수치(BALANCE 9번 3-12 줄). <see cref="EnemySetup"/>이 수치 에셋이 없을 때 한 번만 넣는다 — 그 뒤 기준은 에셋.
    /// 행동은 기존 종의 수치 클래스를 쓴다(늑대 = 오소리 · 삵 · 담비 = 멧토끼 · 산양 · 호랑이 · 곰 = 멧돼지 · 수달 = 두꺼비).
    /// 에셋의 기본 값(maxHealth · damage …)은 ② Mutant 기준이고 ① 동물은 animal 배율을 곱한다(체력 ×0.6 · 피해 ×0.7). 새 종의 ② · ③는 아직 기존 종이 대신한다.
    /// 정한 것(Claude, 확인 필요, 2026-11-30): 호랑이 · 곰은 강하게, 삵 · 담비는 약하고 빠르게.
    /// </summary>
    internal static class EnemyAnimalTunings
    {
        private static void Names(EnemyTuning t, string name, int mutantXp, int evolvedXp, int animalXp)
        {
            t.displayName = $"{name} Mutant";
            t.evolvedDisplayName = $"{name} E 개체";
            t.animalDisplayName = name;
            t.experience = mutantXp;
            t.evolvedExperience = evolvedXp;
            t.animalExperience = animalXp;
        }

        /// <summary>늑대: 오소리 행동(근접 할퀴기) · 무리 2~3, 오소리보다 빠르고 조금 약하다.</summary>
        internal static void Wolf(BadgerTuning t)
        {
            Names(t, "늑대", 3, 5, 2);
            t.maxHealth = 26;
            t.moveSpeed = 4f;
            t.attackName = "물어뜯기";
            t.windupTime = 0.8f;
            t.hitRange = 2f;
            t.hitAngle = 90f;
            t.damage = 10;
            t.recoverTime = 1.1f;
        }

        /// <summary>삵: 멧토끼 행동(도약 들이받기) · 혼자, 약하고 빠르다.</summary>
        internal static void LeopardCat(HareTuning t)
        {
            Names(t, "삵", 2, 3, 1);
            t.maxHealth = 10;
            t.moveSpeed = 4.8f;
            t.attackName = "덮치기";
            t.leapStartRange = 5.5f;
            t.crouchTime = 0.8f;
            t.leapDistance = 6.5f;
            t.damage = 7;
            t.recoverTime = 1.6f;
        }

        /// <summary>담비: 멧토끼 행동 · 1~2마리, 가장 약하고 가장 빠르다.</summary>
        internal static void Marten(HareTuning t)
        {
            Names(t, "담비", 1, 2, 1);
            t.maxHealth = 8;
            t.moveSpeed = 5.2f;
            t.attackName = "물기";
            t.leapStartRange = 4.5f;
            t.crouchTime = 0.7f;
            t.leapDistance = 5.5f;
            t.damage = 5;
            t.recoverTime = 1.4f;
        }

        /// <summary>산양: 멧돼지 행동(돌진) · 멧돼지보다 조금 약하고 빠르게 돌진.</summary>
        internal static void Goral(BoarTuning t)
        {
            Names(t, "산양", 4, 7, 3);
            t.maxHealth = 60;
            t.moveSpeed = 2.8f;
            t.attackName = "뿔 들이받기";
            t.chargeSpeed = 10f;
            t.chargeDistance = 14f;
            t.damage = 18;
            t.slamDamage = 13;
        }

        /// <summary>호랑이: 멧돼지 행동 · 강함(체력 · 피해 · 돌진 빠르기 가장 큼), 드물게 나온다.</summary>
        internal static void Tiger(BoarTuning t)
        {
            Names(t, "호랑이", 12, 18, 8);
            t.maxHealth = 150;
            t.moveSpeed = 3.6f;
            t.attackName = "덮치기";
            t.windupTime = 1f;
            t.chargeSpeed = 12f;
            t.chargeDistance = 16f;
            t.hitRadius = 1.5f;
            t.damage = 30;
            t.knockbackSpeed = 14f;
            t.stunTime = 1.6f;
            t.slamName = "앞발 내려치기";
            t.slamRadius = 3.5f;
            t.slamDamage = 22;
        }

        /// <summary>반달가슴곰(일반 적 ①): 멧돼지 행동 · 강함(체력 가장 큼, 돌진은 느림). 숲 보스 곰(②, 4.5 m)과 따로, 드물게 · 작게.</summary>
        internal static void Bear(BoarTuning t)
        {
            Names(t, "반달가슴곰", 12, 18, 8);
            t.maxHealth = 170;
            t.moveSpeed = 2.8f;
            t.attackName = "몸통 박치기";
            t.windupTime = 1.3f;
            t.chargeSpeed = 8.5f;
            t.chargeDistance = 13f;
            t.hitRadius = 1.5f;
            t.damage = 28;
            t.slamName = "앞발 내려치기";
            t.slamRadius = 3.5f;
            t.slamDamage = 25;
        }

        /// <summary>수달: 두꺼비 행동(거리 유지 · 포물선 원거리) · 두꺼비보다 가깝고 빠르게.</summary>
        internal static void Otter(ToadTuning t)
        {
            Names(t, "수달", 3, 5, 2);
            t.maxHealth = 20;
            t.moveSpeed = 3f;
            t.attackName = "물 뿜기";
            t.keepMin = 6f;
            t.keepMax = 12f;
            t.windupTime = 1f;
            t.damage = 7;
            t.puddleName = "진흙 웅덩이";
        }
    }
}
