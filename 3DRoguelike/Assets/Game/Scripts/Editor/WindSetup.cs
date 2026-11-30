using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 바람 한 곳(에디터 쪽): 전역 값 에셋 `Data/Wind.asset`(없을 때만 만들고 `PlayerTuning.wind`에 이음) · 바람 셰이더(`Art/Shaders/WindLit.shader`, "Game/Wind Lit")로
    /// 재질 바꾸기(텍스처 · 색 · 발광 · 노멀 · 키워드는 그대로, 바람 값만 넣음). ForestPropSetup · TreeSetup이 부른다. Play 밖에서도 전역 값을 넣어 씬 화면에서 바람이 보인다.
    /// 새 흔들리는 재질 = 그 Setup 표에 <see cref="Look"/> 한 줄.
    /// </summary>
    [InitializeOnLoad]
    public static class WindSetup
    {
        public const string WindPath = "Assets/Game/Data/Wind.asset";
        public const string ShaderPath = "Assets/Game/Art/Shaders/WindLit.shader";
        public const string ShaderName = "Game/Wind Lit";
        public const string PlayerTuningPath = "Assets/Game/Data/PlayerTuning.asset";

        /// <summary>재질 하나의 흔들림. sway · flutter · wiggle · push는 모델 1배 크기 기준 m(오브젝트 크기를 따라 커짐), height = 세기 마스크 기준 높이(m, 바닥 0 → 이 높이에서 1, 제곱).</summary>
        public readonly struct Look
        {
            public readonly float sway, flutter, height, speed, wiggle, push;

            public Look(float sway, float flutter, float height, float speed, float wiggle = 0f, float push = 0f)
            {
                this.sway = sway;
                this.flutter = flutter;
                this.height = height;
                this.speed = speed;
                this.wiggle = wiggle;
                this.push = push;
            }
        }

        static WindSetup()
        {
            EditorApplication.delayCall += PushEditorWind;
            EditorApplication.projectChanged += PushEditorWind;
        }

        /// <summary>Play 밖: 에셋 값을 전역으로(씬 화면에서 바람이 보이게). Play 중에는 PlayerWind가 넣는다.</summary>
        private static void PushEditorWind()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var wind = AssetDatabase.LoadAssetAtPath<WindSettings>(WindPath);
            if (wind != null) GameWind.Apply(wind);
            GameWind.ClearPusher();
        }

        public static Shader WindShader => AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);

        /// <summary>바람 에셋이 없으면 첫 값으로 만들고(있으면 에셋 값이 기준), PlayerTuning.wind가 비었으면 잇는다.</summary>
        public static WindSettings EnsureAsset()
        {
            var wind = AssetDatabase.LoadAssetAtPath<WindSettings>(WindPath);
            if (wind == null)
            {
                wind = ScriptableObject.CreateInstance<WindSettings>(); // 첫 값 = 클래스 기본값(BALANCE 바람 절)
                AssetDatabase.CreateAsset(wind, WindPath);
                Debug.Log($"[WindSetup] 바람 값 에셋을 만들었습니다: {WindPath}");
            }
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(PlayerTuningPath);
            if (tuning != null && tuning.wind != wind)
            {
                tuning.wind = wind;
                EditorUtility.SetDirty(tuning);
            }
            if (!EditorApplication.isPlayingOrWillChangePlaymode) GameWind.Apply(wind);
            return wind;
        }

        /// <summary>재질을 바람 셰이더로 바꾸고 바람 값을 넣는다. 다른 값 · 키워드 · 발광 설정은 그대로. 매번 같은 결과.</summary>
        public static void Apply(Material material, Look look)
        {
            Shader shader = WindShader;
            if (material == null || shader == null)
            {
                if (shader == null) Debug.LogError($"[WindSetup] 바람 셰이더가 없습니다: {ShaderPath}");
                return;
            }
            if (material.shader != shader)
            {
                string[] keywords = material.shaderKeywords;
                int queue = material.renderQueue;
                MaterialGlobalIlluminationFlags gi = material.globalIlluminationFlags;
                material.shader = shader;
                material.shaderKeywords = keywords;
                material.renderQueue = queue;
                material.globalIlluminationFlags = gi;
            }
            material.SetFloat("_WindSway", look.sway);
            material.SetFloat("_WindFlutter", look.flutter);
            material.SetFloat("_WindHeight", Mathf.Max(0.01f, look.height));
            material.SetFloat("_WindSpeed", look.speed);
            material.SetFloat("_WindWiggle", look.wiggle);
            material.SetFloat("_WindPush", look.push);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        /// <summary>바람 없는 재질은 URP Lit로 둔다(표에서 빠진 소품이 예전 바람 셰이더로 남지 않게).</summary>
        public static void Remove(Material material)
        {
            if (material == null || material.shader != WindShader) return;
            string[] keywords = material.shaderKeywords;
            int queue = material.renderQueue;
            MaterialGlobalIlluminationFlags gi = material.globalIlluminationFlags;
            material.shader = Shader.Find("Universal Render Pipeline/Lit");
            material.shaderKeywords = keywords;
            material.renderQueue = queue;
            material.globalIlluminationFlags = gi;
            EditorUtility.SetDirty(material);
        }
    }
}
