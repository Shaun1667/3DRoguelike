using System;
using Game.Rules;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// Q 스킬 "고속화"(3-11) + 플레이어 시계. Beast 마지막 단계(<see cref="BeastMeleeLadder"/> Haste)에 열린다.
    /// 쓰면 <see cref="HasteSpec.duration"/> 동안 <see cref="Time.timeScale"/>을 <see cref="HasteSpec.worldScale"/>로 낮춰 적 · 보스 · 투사체 · 독 웅덩이 · 패턴 타이머 ·
    /// NavMesh · 물리 · 애니메이션이 모두 느려지고, 플레이어 쪽은 <see cref="PlayerTime"/>으로 원래 빠르기를 지킨다(이동 · 평타 · 구르기 · 총 · 미사일 · 쿨다운 · 동작).
    /// 물리는 fixedDeltaTime을 같이 줄여 끊기지 않게, Cinemachine은 그동안 IgnoreTimeScale. 화면이 시간을 멈추면(보상 · 진화 · 결과 · 이어 하기, timeScale 0) 건드리지 않고
    /// 플레이어 시계도 멈춘다(고속화 남은 시간도 멈춤). 보스 등장 연출 중에는 못 쓰고, 연출이 시작되면 바로 끝난다.
    /// 연출: 화면 위 UI 한 장(색 · 가장자리 비네트, 처음과 끝은 부드럽게). 소리 파일이 프로젝트에 없어 소리는 없다.
    /// <see cref="PlayerMelee"/>가 Awake에서 붙인다. 키는 Player 맵 "Skill2"(Q, 입력 에셋에 감독이 넣음 — 없으면 코드 · 디버그 창으로만).
    /// 이 컴포넌트는 플레이어 애니메이터 speed의 한 곳 주인이다(고속화 보정 × 평타 가속).
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class PlayerHaste : MonoBehaviour
    {
        public const string ActionName = "Player/Skill2";

        private static float normalFixedDelta = -1f;

        private PlayerMelee melee;
        private Animator animator;
        private InputAction action;
        private FloorRun floor;
        private CinemachineBrain brain;
        private bool brainIgnoredBefore;
        private readonly HasteClock clock = new HasteClock();
        private readonly SkillCooldown cooldown = new SkillCooldown();
        private bool applied;
        private float lastApplied = 1f;
        private Canvas overlay;
        private Image tint;
        private Image vignette;
        private Texture2D vignetteTexture;
        private float shownWeight = -1f;

        /// <summary>고속화를 쓴 순간.</summary>
        public event Action Activated;
        /// <summary>고속화가 끝난 순간(다 됨 · 막힘).</summary>
        public event Action Ended;

        public bool Unlocked => melee != null && melee.HasteUnlocked;
        public HasteSpec Spec => melee != null && melee.Ladder != null ? melee.Ladder.Haste : default;
        public bool IsActive => clock.IsActive(PlayerTime.Now);
        /// <summary>남은 지속(초).</summary>
        public float ActiveRemaining => clock.Remaining(PlayerTime.Now);
        public float Cooldown => Spec.cooldown;
        /// <summary>재사용까지 남은 초(쓴 순간부터 셈).</summary>
        public float Remaining => cooldown.Remaining(PlayerTime.Now);
        public bool IsReady => Unlocked && !IsActive && cooldown.IsReady(PlayerTime.Now);
        /// <summary>지금 세상 빠르기(1 = 보통).</summary>
        public float WorldScale => clock.WorldScale(PlayerTime.Now);
        public string KeyName => "Q";
        /// <summary>키(Player/Skill2)가 입력 에셋에 있나.</summary>
        public bool HasKey => action != null;

        private void Awake()
        {
            melee = GetComponent<PlayerMelee>();
            animator = melee != null ? melee.Animator : GetComponentInChildren<Animator>();
            if (normalFixedDelta <= 0f) normalFixedDelta = Time.fixedDeltaTime;
            action = InputSystem.actions != null ? InputSystem.actions.FindAction(ActionName, throwIfNotFound: false) : null;
            if (action == null) Debug.Log($"[PlayerHaste] 입력 에셋에 '{ActionName}'(Q)이 아직 없어 고속화는 코드 · 디버그 창(F1)으로만 쓸 수 있습니다");
        }

        private void Start()
        {
            floor = FindAnyObjectByType<FloorRun>();
            Camera main = Camera.main;
            brain = main != null ? main.GetComponent<CinemachineBrain>() : null;
        }

        private void OnDisable() => Restore();

        private void OnDestroy()
        {
            Restore();
            if (vignetteTexture != null) Destroy(vignetteTexture);
            if (overlay != null) Destroy(overlay.gameObject);
        }

        /// <summary>보스 등장 연출 중인가(쓸 수 없음 · 쓰던 것도 끝남).</summary>
        private bool IntroPlaying => floor != null && floor.BossIntroPlaying;

        /// <summary>보스의 짧은 등장 동작(곰 포효 등) 중인가(쓸 수만 없음).</summary>
        private bool BossEntering => floor != null && floor.Boss != null && !floor.Boss.IsDead && floor.Boss.IsEntering;

        private void Update()
        {
            PlayerTime.Tick(applied); // 다른 스크립트보다 먼저(DefaultExecutionOrder)
            if (action != null && action.WasPressedThisFrame()) TryActivate();

            double now = PlayerTime.Now;
            if (clock.IsActive(now) && (!Unlocked || IntroPlaying || melee == null || !melee.isActiveAndEnabled))
            {
                clock.Stop();
                Debug.Log("[PlayerHaste] 고속화 중단(보스 연출 · 조작 멈춤 · 잠김)");
            }

            if (clock.IsActive(now)) Apply(clock.WorldScale(now));
            else if (applied)
            {
                Restore();
                Debug.Log("[PlayerHaste] 고속화 끝 — 세상 빠르기 1");
                Ended?.Invoke();
            }
            else if (Time.timeScale > 0f && lastApplied < 1f && Mathf.Approximately(Time.timeScale, lastApplied))
            {
                Time.timeScale = 1f; // 멈춘 화면이 고속화 때 값으로 되돌려 놓은 경우(끝난 뒤)
                lastApplied = 1f;
            }

            if (animator != null) animator.speed = PlayerTime.AnimatorScale * (melee != null ? melee.AnimationRate : 1f);
            UpdateLook(clock.EffectWeight(now));
        }

        /// <summary>쓸 수 있으면 쓴다(열림 · 대기 끝 · 조작 가능 · 멈춘 화면 아님 · 보스 등장 아님).</summary>
        public bool TryActivate()
        {
            if (!Unlocked || melee == null || !melee.isActiveAndEnabled || Time.timeScale <= 0f) return false;
            if (EvolutionScreen.Shown != null || MetaTreeScreen.Shown != null || IntroPlaying || BossEntering) return false;
            double now = PlayerTime.Now;
            if (clock.IsActive(now)) return false;
            HasteSpec spec = Spec;
            if (!cooldown.TryUse(now, spec.cooldown)) return false;
            clock.Start(now, spec);
            Debug.Log($"[PlayerHaste] {spec.displayName} — {spec.duration}초 동안 세상 ×{spec.worldScale} (대기 {spec.cooldown}초)");
            Activated?.Invoke();
            return true;
        }

        /// <summary>디버그 창: 대기를 없앤다.</summary>
        public void DebugResetCooldown() => cooldown.Reset();

        /// <summary>디버그 · 확인: 바로 끝낸다.</summary>
        public void Stop() => clock.Stop();

        private void Apply(float scale)
        {
            if (!applied && brain != null) brainIgnoredBefore = brain.IgnoreTimeScale;
            if (Time.timeScale > 0f) // 멈춘 화면(0)은 건드리지 않는다 — 닫히면 다음 프레임에 다시 맞춤
            {
                Time.timeScale = scale;
                Time.fixedDeltaTime = normalFixedDelta * scale; // 물리도 같은 간격으로(느려도 끊기지 않게)
                lastApplied = scale;
            }
            if (brain != null) brain.IgnoreTimeScale = true; // 카메라는 플레이어 빠르기로 따라감
            applied = true;
        }

        private void Restore()
        {
            if (!applied) return;
            applied = false;
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            Time.fixedDeltaTime = normalFixedDelta;
            if (brain != null) brain.IgnoreTimeScale = brainIgnoredBefore;
            lastApplied = Time.timeScale > 0f ? 1f : lastApplied;
            if (animator != null) animator.speed = melee != null ? melee.AnimationRate : 1f;
            UpdateLook(0f);
        }

        // ---------- 연출 ----------

        private void UpdateLook(float weight)
        {
            if (Mathf.Approximately(weight, shownWeight)) return;
            shownWeight = weight;
            if (weight <= 0f)
            {
                if (overlay != null) overlay.gameObject.SetActive(false);
                return;
            }
            if (overlay == null) BuildOverlay();
            overlay.gameObject.SetActive(true);
            BeastMeleeTable table = melee != null ? melee.Table : null;
            Color t = table != null ? table.hasteTint : new Color(0.55f, 0.75f, 1f, 0.1f);
            Color v = table != null ? table.hasteVignette : new Color(0.05f, 0.1f, 0.2f, 0.55f);
            tint.color = new Color(t.r, t.g, t.b, t.a * weight);
            vignette.color = new Color(v.r, v.g, v.b, v.a * weight);
        }

        private void BuildOverlay()
        {
            var go = new GameObject("[HasteOverlay]", typeof(RectTransform), typeof(Canvas));
            overlay = go.GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = -10; // HUD 아래
            tint = FullScreen("Tint", null);
            vignetteTexture = MakeVignette(128);
            vignette = FullScreen("Vignette", Sprite.Create(vignetteTexture, new Rect(0, 0, vignetteTexture.width, vignetteTexture.height), new Vector2(0.5f, 0.5f)));
        }

        private Image FullScreen(string name, Sprite sprite)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(Image)).transform;
            rect.SetParent(overlay.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Image image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>가운데는 투명, 가장자리로 갈수록 진해지는 흰 텍스처(색은 Image가 곱함).</summary>
        private static Texture2D MakeVignette(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HasteVignette" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float w = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + w * w) / 1.4142f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
