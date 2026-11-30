using UnityEngine;

namespace Game
{
    /// <summary>
    /// 플레이어 시계(3-11 고속화). 고속화는 <see cref="Time.timeScale"/>을 낮춰 세상을 느리게 하고, 플레이어 쪽(이동 · 평타 · 구르기 · 총 · 미사일 · 쿨다운 · 동작)은
    /// 이 시계로 원래 빠르기를 지킨다. 고속화가 아니면 <see cref="Time.deltaTime"/>과 같다. 화면이 시간을 멈추면(timeScale 0) 이 시계도 멈춘다.
    /// 매 프레임 가장 먼저 <see cref="PlayerHaste"/>가 <see cref="Tick"/>을 부른다. 새 플레이어 코드는 Time.time · deltaTime 대신 <see cref="Now"/> · <see cref="Delta"/>를 쓴다.
    /// </summary>
    public static class PlayerTime
    {
        private static float now;
        private static float delta;
        private static int tickedFrame = -1;
        private static bool compensating;
        private static float frameScale = 1f;

        /// <summary>플레이어 기준 지금(초). 판 · 씬과 상관없이 계속 늘어난다(비교에만 쓴다).</summary>
        public static float Now => now;

        /// <summary>이번 프레임 플레이어 시간(초). 이번 프레임에 아직 Tick이 없었으면 Time.deltaTime.</summary>
        public static float Delta => tickedFrame == Time.frameCount ? delta : Time.deltaTime;

        /// <summary>플레이어 동작(애니메이터) 빠르기 보정: 세상이 느린 만큼 곱한다. 보통 1.</summary>
        public static float AnimatorScale => compensating && frameScale > 0f ? 1f / frameScale : 1f;

        /// <summary>세상이 플레이어보다 느린 중인가(고속화).</summary>
        public static bool Compensating => compensating;

        /// <summary>이번 프레임 시간을 센다(<see cref="PlayerHaste"/>, 다른 스크립트보다 먼저). compensate = 고속화가 timeScale을 낮춘 상태.</summary>
        public static void Tick(bool compensate)
        {
            if (tickedFrame == Time.frameCount) return;
            tickedFrame = Time.frameCount;
            compensating = compensate;
            float scale = Time.timeScale;
            frameScale = scale;
            // 이 프레임의 deltaTime은 프레임 처음의 timeScale로 줄어 있다 — 그만큼 되돌린다(0이면 멈춤)
            delta = compensate && scale > 0f ? Time.deltaTime / scale : Time.deltaTime;
            now += delta;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            now = 0f;
            delta = 0f;
            tickedFrame = -1;
            compensating = false;
            frameScale = 1f;
        }
    }
}
