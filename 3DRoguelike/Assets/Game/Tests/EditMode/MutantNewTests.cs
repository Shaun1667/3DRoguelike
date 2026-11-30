using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// 3-12 ② 새 7종(2026-11-30, Art/Enemies/MutantNew): 리그가 든 모델은 자기 ② 프리팹 · 컨트롤러를 쓰고, ①보다 조금 크며,
    /// 발 빠르기를 Blender에서 게임 이동 빠르기에 맞춰 구웠으므로 달리기 · 돌진 재생 빠르기가 1 가까이다(크기를 바꾼 만큼만 다름).
    /// </summary>
    public class MutantNewTests
    {
        static readonly EnemySpecies[] NewSpecies =
        {
            EnemySpecies.Wolf, EnemySpecies.LeopardCat, EnemySpecies.Marten, EnemySpecies.Otter, EnemySpecies.Goral, EnemySpecies.Tiger, EnemySpecies.Bear,
        };

        static bool HasRig(EnemySpecies species)
        {
            string file = species == EnemySpecies.Bear ? "BearCommon_Mutant" : $"{species}_Mutant";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Art/Enemies/MutantNew/{file}.fbx");
            return model != null && model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        }

        static EnemyRoster Roster => AssetDatabase.LoadAssetAtPath<EnemyRoster>("Assets/Game/Data/EnemyRoster.asset");

        [Test]
        public void RiggedNewMutants_OwnPrefab_SameBehaviourAndTuningAsAnimal()
        {
            int rigged = 0;
            foreach (EnemySpecies species in NewSpecies)
            {
                if (!HasRig(species)) continue;
                rigged++;
                Roster.TryGetEntry(species, out EnemyRoster.SpeciesEntry entry);
                Enemy mutant = entry.mutantPrefab.GetComponent<Enemy>();
                Enemy animal = entry.animalPrefab.GetComponent<Enemy>();
                Assert.That(mutant.Grade, Is.EqualTo(EnemyGrade.Mutant));
                Assert.That(mutant.GetType(), Is.EqualTo(animal.GetType()), $"{species} 행동 클래스");
                Assert.That(new SerializedObject(mutant).FindProperty("tuning").objectReferenceValue,
                    Is.SameAs(new SerializedObject(animal).FindProperty("tuning").objectReferenceValue), $"{species} ② 수치 = 같은 종 튜닝(BALANCE 9-1 ② 값)");
                Animator animator = entry.mutantPrefab.GetComponentInChildren<Animator>(true);
                Assert.That(animator, Is.Not.Null, $"{species} 리그");
                Assert.That(animator.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name, Is.EqualTo(species == EnemySpecies.Bear ? "BearCommon_Mutant" : $"{species}_Mutant"));
            }
            Assert.That(rigged, Is.GreaterThanOrEqualTo(6), "늑대 · 삵 · 담비 · 수달 · 산양 · 호랑이(곰은 리그 파일을 다시 받을 때까지 대역)");
        }

        [Test]
        public void RiggedNewMutants_SlightlyBiggerThanAnimal()
        {
            foreach (EnemySpecies species in NewSpecies)
            {
                if (!HasRig(species)) continue;
                Roster.TryGetEntry(species, out EnemyRoster.SpeciesEntry entry);
                float mutant = Length(entry.mutantPrefab), animal = Length(entry.animalPrefab);
                Assert.That(mutant / animal, Is.InRange(1.1f, 1.35f), $"{species} ② {mutant:0.00} m / ① {animal:0.00} m");
            }
        }

        [Test]
        public void RiggedNewMutants_RunAndChargePlaybackNearOne()
        {
            foreach (EnemySpecies species in NewSpecies)
            {
                if (!HasRig(species)) continue;
                Roster.TryGetEntry(species, out EnemyRoster.SpeciesEntry entry);
                var controller = (AnimatorController)entry.mutantPrefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
                ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
                var tree = (BlendTree)states.First(s => s.state.name == EnemyAnim.LocomotionState).state.motion;
                ChildMotion run = tree.children.First(c => c.motion != null && c.motion.name == "Run");
                Assert.That(run.timeScale, Is.InRange(0.8f, 1.25f), $"{species} 달리기 재생(발 빠르기 = 이동 빠르기로 구움)");
                var tuning = (EnemyTuning)new SerializedObject(entry.mutantPrefab.GetComponent<Enemy>()).FindProperty("tuning").objectReferenceValue;
                Assert.That(run.threshold, Is.EqualTo(tuning.moveSpeed).Within(0.01f), $"{species} 달리기 = 이동 빠르기");
                if (tuning is BoarTuning)
                {
                    AnimatorState charge = states.First(s => s.state.name == EnemyAnim.ChargeState).state;
                    Assert.That(charge.speed, Is.InRange(0.8f, 1.25f), $"{species} 돌진 재생");
                }
            }
        }

        /// <summary>프리팹을 잠깐 꺼내 스킨 메시를 구워 앞뒤(z) 길이를 잰다.</summary>
        static float Length(GameObject prefab)
        {
            GameObject probe = Object.Instantiate(prefab);
            var baked = new Mesh();
            try
            {
                float min = float.MaxValue, max = float.MinValue;
                foreach (SkinnedMeshRenderer r in probe.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    r.BakeMesh(baked, true);
                    Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                    foreach (Vector3 v in baked.vertices)
                    {
                        float z = toWorld.MultiplyPoint3x4(v).z;
                        min = Mathf.Min(min, z);
                        max = Mathf.Max(max, z);
                    }
                }
                return max - min;
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(probe);
            }
        }
    }
}
