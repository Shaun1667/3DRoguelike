using UnityEngine;

namespace Game
{
    /// <summary>
    /// 고라니 쪽 바람(화면만): 켜질 때 <see cref="PlayerTuning.wind"/>를 전역으로 보내고, 매 프레임 발 자리를 넣어 둘레의 풀 · 꽃 · 고사리가 바깥으로 눕게 한다.
    /// <see cref="PlayerController"/>가 Awake에서 붙인다. 충돌 · 판정과 상관없다.
    /// </summary>
    public sealed class PlayerWind : MonoBehaviour
    {
        private WindSettings settings;

        public void Init(WindSettings wind)
        {
            settings = wind;
            GameWind.Apply(settings);
        }

        private void OnEnable()
        {
            if (settings != null) GameWind.Apply(settings);
        }

        private void LateUpdate()
        {
#if UNITY_EDITOR
            if (settings != null) GameWind.Apply(settings); // 에셋 값을 Play 중에 바꿔 보며 맞출 수 있게(에디터만)
#endif
            GameWind.SetPusher(transform.position, settings != null ? settings.playerPushRadius : 0f);
        }

        private void OnDisable() => GameWind.ClearPusher();
    }
}
