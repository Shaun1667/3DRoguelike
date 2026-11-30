using UnityEngine;

namespace Game
{
    /// <summary>
    /// 전역 바람 값(데이터 `Data/Wind.asset`, `PlayerTuning.wind`). <see cref="GameWind"/>가 셰이더 전역 값으로 보낸다.
    /// 소품 · 나무마다 흔들리는 양은 재질 값(ForestPropSetup · TreeSetup 표)이고, 여기는 방향 · 세기 · 돌풍 · 빠르기 · 고라니 반경만 둔다. 화면에만 보이고 충돌 · NavMesh와 상관없다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Wind Settings", fileName = "Wind")]
    public sealed class WindSettings : ScriptableObject
    {
        [Tooltip("바람이 불어 가는 쪽(도). 0 = +Z(북), 90 = +X(동)")]
        public float directionDegrees = 35f;
        [Tooltip("평소 바람 세기(재질 흔들림 양에 곱함). 0이면 바람 없음(꿈틀 · 고라니 눕히기는 남음)")]
        [Min(0f)] public float strength = 1f;
        [Tooltip("돌풍이 더하는 세기(가장 셀 때). 평소 세기에 더해진다")]
        [Min(0f)] public float gustStrength = 0.6f;
        [Tooltip("돌풍 띠 하나가 지나가는 주기(초)")]
        [Min(0.1f)] public float gustPeriod = 8f;
        [Tooltip("물결 길이(m). 바람 쪽으로 이만큼 떨어진 풀은 같은 박자로 흔들린다. 돌풍 띠는 이 값의 4배")]
        [Min(0.5f)] public float waveLength = 12f;
        [Tooltip("흔들림 빠르기(Hz). 재질 빠르기 배율을 곱함 — 풀 1, 나무 0.35")]
        [Min(0f)] public float swayFrequency = 0.55f;
        [Tooltip("잎 떨림 빠르기(Hz)")]
        [Min(0f)] public float flutterFrequency = 1.8f;
        [Tooltip("고라니 둘레에서 풀 · 꽃 · 고사리가 바깥으로 눕는 반경(m). 0이면 안 눕는다")]
        [Min(0f)] public float playerPushRadius = 1.2f;

        /// <summary>바람이 불어 가는 쪽(수평, 길이 1).</summary>
        public Vector3 Direction
        {
            get
            {
                float r = directionDegrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
            }
        }
    }
}
