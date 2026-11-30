using System;
using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game
{
    /// <summary>지금 씬이 싸우는 중인가(던전: 문이 잠김 · 보스 등장, 월드: 길 위 무리가 살아 있음). 레벨업 진화는 싸움이 끝나야 뜬다.</summary>
    public interface ICombatPhase
    {
        bool InCombat { get; }
    }

    /// <summary>
    /// 판 안 레벨 HUD + 레벨업 흐름. 월드 · 층 진행자가 코드로 붙인다(<see cref="Attach"/>, 씬 · 프리팹에 넣지 않음).
    /// 왼쪽 아래 체력 막대 위에 "Lv N" · 경험치 막대(바뀐 때만 고침), 레벨이 오르면 가운데 잠깐 "레벨 업!".
    /// 싸우는 중에 레벨이 오르면 바로 띄우지 않고 몫으로 모았다가, 싸움이 끝나면(방을 깸 · 무리를 다 잡음 · 다른 화면이 없음) 몫마다 고르기 화면.
    /// Tab = 이번 판 진화 트리 보기.
    /// </summary>
    public sealed class EvolutionHud : MonoBehaviour
    {
        private TMP_FontAsset font;
        private Func<RunStats> statsSource;
        private ICombatPhase combat;
        private Func<bool> sceneBlocked;
        private Action<EvolutionNode> taken;

        private RectTransform fill;
        private TMP_Text label;
        private TMP_Text toast;
        private float toastUntil;
        private RunStats hooked;

        public static EvolutionHud Current { get; private set; }

        public string LabelText => label != null ? label.text : "";
        public float FillRatio => fill != null ? fill.anchorMax.x : 0f;

        /// <param name="stats">지금 판 기록(층 씬만 Play해도 있음)</param>
        /// <param name="combat">싸우는 중인지</param>
        /// <param name="blocked">그 씬의 다른 화면(보상 고르기 · 이어 하기 · 떠나는 중 …)이 떠 있어 고르기를 미룰 때 true</param>
        /// <param name="onTaken">진화를 고른 뒤(모습 · 저장)</param>
        public static EvolutionHud Attach(TMP_FontAsset font, Func<RunStats> stats, ICombatPhase combat, Func<bool> blocked, Action<EvolutionNode> onTaken)
        {
            var root = new GameObject("[EvolutionHud]");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1; // HUD 캔버스(결과 · 보상 화면)보다 아래
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = root.AddComponent<EvolutionHud>();
            hud.font = font;
            hud.statsSource = stats;
            hud.combat = combat;
            hud.sceneBlocked = blocked;
            hud.taken = onTaken;
            hud.Build();
            Current = hud;
            return hud;
        }

        private void Build()
        {
            // 체력 막대(왼쪽 아래 40,40 · 320×26) 바로 위
            RectTransform bar = Rect("LevelBar", transform, new Vector2(40f, 74f), new Vector2(320f, 12f));
            bar.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            fill = Rect("Fill", bar, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);
            fill.gameObject.AddComponent<Image>().color = new Color(0.95f, 0.8f, 0.3f, 0.95f);
            label = NewText("LevelText", transform, 20f, TextAlignmentOptions.BottomLeft);
            Place(label.rectTransform, new Vector2(0f, 0f), new Vector2(40f, 88f), new Vector2(620f, 30f), Vector2.zero);

            toast = NewText("LevelUpToast", transform, 46f, TextAlignmentOptions.Center);
            Place(toast.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1200f, 70f), new Vector2(0.5f, 0.5f));
            toast.color = new Color(1f, 0.88f, 0.45f);
            toast.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            RunEvolution.Changed += OnChanged;
            RunEvolution.LeveledUp += OnLeveledUp;
        }

        private void OnDisable()
        {
            RunEvolution.Changed -= OnChanged;
            RunEvolution.LeveledUp -= OnLeveledUp;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Start() => Refresh();

        private void OnChanged(RunStats stats)
        {
            if (stats == statsSource?.Invoke()) Refresh();
        }

        private void OnLeveledUp(RunStats stats, int gained)
        {
            if (stats != statsSource?.Invoke()) return;
            toast.text = $"레벨 업!  Lv {stats.Level.Level}" + (combat != null && combat.InCombat ? "\n<size=60%>싸움이 끝나면 진화를 고릅니다</size>" : "");
            toast.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 2f;
        }

        /// <summary>레벨 · 경험치 글과 막대를 다시 그린다.</summary>
        public void Refresh()
        {
            RunStats stats = statsSource?.Invoke();
            bool show = stats != null && RunEvolution.Ready;
            label.gameObject.SetActive(show);
            fill.parent.gameObject.SetActive(show);
            if (!show) return;
            RunLevel level = stats.Level;
            RunEvolution.Progress(level, out int into, out int need);
            float ratio = need > 0 ? Mathf.Clamp01((float)into / need) : 1f;
            fill.anchorMax = new Vector2(ratio, 1f);
            string pending = level.PendingPicks > 0 ? $"   <color=#ffd27f>진화 {level.PendingPicks} 대기</color>" : "";
            label.text = $"<b>Lv {level.Level}</b>  <size=80%>{(need > 0 ? $"{Mathf.Min(into, need)} / {need}" : "최대")}   진화 {level.Evolutions.Count}  [Tab]</size>{pending}";
        }

        /// <summary>지금 고르기 화면을 띄울 수 있나(몫이 있고 · 싸움이 끝났고 · 다른 화면이 없음).</summary>
        public bool CanOfferNow(out RunStats stats)
        {
            stats = statsSource?.Invoke();
            if (stats == null || !RunEvolution.Ready || stats.Outcome != RunOutcome.Playing || stats.Level.PendingPicks <= 0) return false;
            if (Time.timeScale <= 0f || EvolutionScreen.Shown != null || MetaTreeScreen.Shown != null) return false;
            if (combat != null && combat.InCombat) return false;
            return sceneBlocked == null || !sceneBlocked();
        }

        /// <summary>몫 하나의 고르기 화면을 연다. force면 싸우는 중이어도(디버그 창). 고를 노드가 없으면 몫을 건너뛴다.</summary>
        public EvolutionScreen OfferNow(bool force = false)
        {
            RunStats stats;
            if (force)
            {
                stats = statsSource?.Invoke();
                if (stats == null || !RunEvolution.Ready || stats.Level.PendingPicks <= 0 || EvolutionScreen.Shown != null || stats.Outcome != RunOutcome.Playing) return null;
            }
            else if (!CanOfferNow(out stats)) return null;

            List<EvolutionNode> offers = RunEvolution.Offer(stats);
            if (offers.Count == 0)
            {
                RunEvolution.Skip(stats);
                taken?.Invoke(null);
                return null;
            }
            RunStats chosenFor = stats;
            return EvolutionScreen.OpenChoice(font, stats, offers, node =>
            {
                if (RunEvolution.Take(chosenFor, node)) taken?.Invoke(node);
            });
        }

        private void Update()
        {
            if (toast.gameObject.activeSelf && Time.unscaledTime >= toastUntil) toast.gameObject.SetActive(false);
            OfferNow();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame && EvolutionScreen.CanOpenThisFrame && Time.timeScale > 0f
                && MetaTreeScreen.Shown == null && (sceneBlocked == null || !sceneBlocked()))
                OpenTree();
        }

        public EvolutionScreen OpenTree()
        {
            RunStats stats = statsSource?.Invoke();
            return EvolutionScreen.OpenTree(font, stats);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            Place(rect, Vector2.zero, position, size, Vector2.zero);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private TMP_Text NewText(string name, Transform parent, float size, TextAlignmentOptions alignment)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            if (font != null) text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.richText = true;
            text.outlineWidth = 0.2f;
            text.outlineColor = new Color32(0, 0, 0, 200);
            return text;
        }
    }
}
