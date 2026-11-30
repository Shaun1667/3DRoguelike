using UnityEngine;

namespace Game
{
    /// <summary>
    /// 바람 셰이더 전역 값 한 곳(`Art/Shaders/GameWind.hlsl`이 읽음). 값은 <see cref="WindSettings"/>(Data/Wind.asset), 시간은 셰이더 _Time(게임 시간)이라
    /// 고속화(timeScale)를 따라 바람도 느려진다. 고라니 자리는 <see cref="PlayerWind"/>가 매 프레임 넣는다. 에디터에서는 WindSetup이 Play 밖에서도 넣는다.
    /// </summary>
    public static class GameWind
    {
        public static readonly int DirectionId = Shader.PropertyToID("_GameWindDirection");
        public static readonly int GustId = Shader.PropertyToID("_GameWindGust");
        public static readonly int FlutterId = Shader.PropertyToID("_GameWindFlutter");
        public static readonly int PusherId = Shader.PropertyToID("_GameWindPusher");

        /// <summary>마지막으로 넣은 바람 값(없으면 null).</summary>
        public static WindSettings Current { get; private set; }

        /// <summary>바람 값을 전역으로 보낸다. null이면 바람을 끈다(세기 0).</summary>
        public static void Apply(WindSettings settings)
        {
            Current = settings;
            if (settings == null)
            {
                Shader.SetGlobalVector(DirectionId, new Vector4(0f, 0f, 1f, 0f));
                Shader.SetGlobalVector(GustId, new Vector4(0f, 8f, 12f, 0f));
                Shader.SetGlobalVector(FlutterId, Vector4.zero);
                return;
            }
            Vector3 d = settings.Direction;
            Shader.SetGlobalVector(DirectionId, new Vector4(d.x, 0f, d.z, settings.strength));
            Shader.SetGlobalVector(GustId, new Vector4(settings.gustStrength, settings.gustPeriod, settings.waveLength, settings.swayFrequency));
            Shader.SetGlobalVector(FlutterId, new Vector4(settings.flutterFrequency, 0f, 0f, 0f));
        }

        /// <summary>고라니 발 자리 · 눕히는 반경(m). 반경 0 = 없음.</summary>
        public static void SetPusher(Vector3 position, float radius)
        {
            Shader.SetGlobalVector(PusherId, new Vector4(position.x, position.y, position.z, Mathf.Max(0f, radius)));
        }

        public static void ClearPusher() => Shader.SetGlobalVector(PusherId, Vector4.zero);
    }
}
