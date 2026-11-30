using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Tests
{
    /// <summary>바람(화면만): 전역 값 · 에셋 연결 · 흔들리는 재질만 바람 셰이더인지 · 정적 합치기 꺼짐.</summary>
    public class WindTests
    {
        const string WindPath = "Assets/Game/Data/Wind.asset";
        const string PlayerTuningPath = "Assets/Game/Data/PlayerTuning.asset";
        const string WindShaderName = "Game/Wind Lit";
        const string PropFolder = "Assets/Game/Prefabs/World/Forest/Props";

        static readonly string[] SwayingProps =
            { "GrassClump", "Fern", "FlowerWhite", "FlowerYellow", "FlowerPurple", "LeafLitter", "Bush", "MutantFlower", "TentacleVine", "GlowMushroom" };
        static readonly string[] PushedProps = { "GrassClump", "Fern", "FlowerWhite", "FlowerYellow", "FlowerPurple" };
        static readonly string[] SolidProps =
            { "RockLarge", "RockFlat", "RockMossy", "RockPile", "RustyDrum", "EvolutionSign", "BarbedFence", "Signpost", "FallenTreeRoots", "AbandonedTent", "MossyPebbles", "ToxicPuddle", "CampfireRemains", "MushroomCluster" };
        static readonly string[] Trees = { "Pine", "Oak", "Mutant" };

        WindSettings previous;

        [SetUp]
        public void Remember() => previous = AssetDatabase.LoadAssetAtPath<WindSettings>(WindPath);

        [TearDown]
        public void Restore()
        {
            GameWind.Apply(previous);
            GameWind.ClearPusher();
        }

        [Test]
        public void WindAsset_IsLinkedFromPlayerTuning()
        {
            var wind = AssetDatabase.LoadAssetAtPath<WindSettings>(WindPath);
            Assert.IsNotNull(wind, "Data/Wind.asset");
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(PlayerTuningPath);
            Assert.IsNotNull(tuning);
            Assert.AreSame(wind, tuning.wind, "PlayerTuning.wind = Data/Wind.asset");
            Assert.Greater(wind.playerPushRadius, 0f);
            Assert.Greater(wind.gustPeriod, 0f);
        }

        [Test]
        public void Apply_SendsGlobals()
        {
            var settings = ScriptableObject.CreateInstance<WindSettings>();
            settings.directionDegrees = 90f;
            settings.strength = 0.8f;
            settings.gustStrength = 0.5f;
            settings.gustPeriod = 6f;
            settings.waveLength = 10f;
            settings.swayFrequency = 0.4f;
            settings.flutterFrequency = 2f;
            GameWind.Apply(settings);

            Vector4 dir = Shader.GetGlobalVector(GameWind.DirectionId);
            Assert.AreEqual(1f, dir.x, 1e-4f, "90° = +X");
            Assert.AreEqual(0f, dir.z, 1e-4f);
            Assert.AreEqual(0.8f, dir.w, 1e-5f, "세기");
            Assert.AreEqual(new Vector4(0.5f, 6f, 10f, 0.4f), Shader.GetGlobalVector(GameWind.GustId));
            Assert.AreEqual(2f, Shader.GetGlobalVector(GameWind.FlutterId).x, 1e-5f);
            Assert.AreSame(settings, GameWind.Current);

            GameWind.Apply(null);
            Assert.AreEqual(0f, Shader.GetGlobalVector(GameWind.DirectionId).w, "없으면 바람 세기 0");
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void Direction_ZeroDegreesIsNorth()
        {
            var settings = ScriptableObject.CreateInstance<WindSettings>();
            settings.directionDegrees = 0f;
            Assert.AreEqual(Vector3.forward.z, settings.Direction.z, 1e-5f);
            Assert.AreEqual(0f, settings.Direction.x, 1e-5f);
            Assert.AreEqual(1f, settings.Direction.magnitude, 1e-5f);
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void Pusher_SetsAndClears()
        {
            GameWind.SetPusher(new Vector3(1f, 2f, 3f), 1.2f);
            Assert.AreEqual(new Vector4(1f, 2f, 3f, 1.2f), Shader.GetGlobalVector(GameWind.PusherId));
            GameWind.SetPusher(Vector3.zero, -1f);
            Assert.AreEqual(0f, Shader.GetGlobalVector(GameWind.PusherId).w, "음수 반경 = 0");
            GameWind.ClearPusher();
            Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector(GameWind.PusherId));
        }

        [Test]
        public void WindShader_CompilesWithoutErrors()
        {
            Shader shader = Shader.Find(WindShaderName);
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            foreach (string p in new[] { "_WindSway", "_WindFlutter", "_WindHeight", "_WindSpeed", "_WindWiggle", "_WindPush", "_BaseMap", "_BumpMap", "_EmissionColor" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(p), 0, p);
        }

        static Material[] Materials(GameObject prefab)
        {
            var list = new System.Collections.Generic.List<Material>();
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials) if (m != null) list.Add(m);
            return list.ToArray();
        }

        static GameObject Prop(string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropFolder}/Forest_{id}.prefab");
            Assert.IsNotNull(prefab, id);
            return prefab;
        }

        [Test]
        public void SwayingProps_UseWindShader_KeepTextures_NoStaticBatching()
        {
            foreach (string id in SwayingProps)
            {
                GameObject prefab = Prop(id);
                Material m = prefab.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                Assert.AreEqual(WindShaderName, m.shader.name, id);
                Assert.IsNotNull(m.GetTexture("_BaseMap"), id + " 바탕색");
                Assert.IsNotNull(m.GetTexture("_BumpMap"), id + " 노멀");
                Assert.IsTrue(m.IsKeywordEnabled("_NORMALMAP"), id + " 노멀 키워드");
                Assert.IsTrue(m.enableInstancing, id + " GPU Instancing");
                Assert.Greater(m.GetFloat("_WindHeight"), 0f, id);
                Assert.GreaterOrEqual(m.GetFloat("_WindSway"), 0f, id);
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                    Assert.IsFalse(GameObjectUtility.AreStaticEditorFlagsSet(t.gameObject, StaticEditorFlags.BatchingStatic),
                        $"{id}: 정적 합치기를 하면 원점이 사라져 바닥 고정이 깨진다");
            }
        }

        [Test]
        public void GroundPlants_LieDownAroundPlayer_OthersDoNot()
        {
            foreach (string id in PushedProps)
                Assert.Greater(Prop(id).GetComponentInChildren<MeshRenderer>().sharedMaterial.GetFloat("_WindPush"), 0f, id);
            foreach (string id in new[] { "LeafLitter", "Bush", "MutantFlower", "TentacleVine", "GlowMushroom" })
                Assert.AreEqual(0f, Prop(id).GetComponentInChildren<MeshRenderer>().sharedMaterial.GetFloat("_WindPush"), id);
            Assert.Greater(Prop("TentacleVine").GetComponentInChildren<MeshRenderer>().sharedMaterial.GetFloat("_WindWiggle"), 0f, "촉수 덩굴은 꿈틀");
        }

        [Test]
        public void GlowMushroom_KeepsEmission()
        {
            Material m = Prop("GlowMushroom").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"));
            Assert.Greater(m.GetColor("_EmissionColor").maxColorComponent, 0.5f);
            Assert.AreEqual(MaterialGlobalIlluminationFlags.RealtimeEmissive, m.globalIlluminationFlags);
        }

        [Test]
        public void SolidProps_StayOnLit()
        {
            foreach (string id in SolidProps)
                foreach (Material m in Materials(Prop(id)))
                    Assert.AreNotEqual(WindShaderName, m.shader.name, $"{id}: 단단한 소품은 흔들지 않는다");
        }

        [Test]
        public void Trees_SwayAndLeavesFlutter()
        {
            foreach (string id in Trees)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Prefabs/World/Tree_{id}.prefab");
                Assert.IsNotNull(prefab, id);
                int leaves = 0, trunks = 0;
                foreach (Material m in Materials(prefab))
                {
                    Assert.AreEqual(WindShaderName, m.shader.name, $"{id} {m.name}");
                    Assert.Greater(m.GetFloat("_WindSway"), 0f, m.name);
                    Assert.Greater(m.GetFloat("_WindHeight"), 5f, m.name + " 기준 높이 = 나무 키");
                    if (m.name.Contains("Leaf"))
                    {
                        leaves++;
                        Assert.Greater(m.GetFloat("_WindFlutter"), 0f, m.name + " 잎 떨림");
                        Assert.IsTrue(m.IsKeywordEnabled("_ALPHATEST_ON"), m.name + " 잎 알파 자르기");
                        Assert.AreEqual((int)RenderQueue.AlphaTest, m.renderQueue, m.name);
                    }
                    else
                    {
                        trunks++;
                        Assert.AreEqual(0f, m.GetFloat("_WindFlutter"), m.name + " 줄기는 sway만");
                    }
                    Assert.AreEqual(0f, m.GetFloat("_WindPush"), m.name);
                }
                Assert.Greater(leaves, 0, id);
                Assert.Greater(trunks, 0, id);
            }
        }
    }
}
