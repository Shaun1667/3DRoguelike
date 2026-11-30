using System;
using System.Collections.Generic;
using System.Text;
using Game.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// 판 안 진화 화면. 코드로 세운다(씬 · 프리팹에 넣지 않음). 두 가지:
    /// 고르기 = 레벨업 몫이 있고 싸움이 끝났을 때 — 보상 카드 화면(<see cref="RewardChoiceScreen"/>)과 같은 모양의 카드 3장, 1 · 2 · 3 · 클릭.
    /// 트리 보기 = Tab(또는 디버그 창) — 두 갈래에 고른 것 · 고를 수 있는 것 · 잠긴 것. 판 밖 성장 트리(<see cref="MetaTreeScreen"/>)와 다른 화면이다.
    /// 떠 있는 동안 게임 시간은 멈추고 커서가 풀린다. 닫으면 연 때 상태로 돌린다.
    /// </summary>
    public sealed class EvolutionScreen : MonoBehaviour
    {
        private static readonly Color BeastColor = new Color(0.27f, 0.16f, 0.12f, 0.96f);
        private static readonly Color HumanColor = new Color(0.12f, 0.17f, 0.27f, 0.96f);
        public const string BeastTitle = "야수의 진화";
        public const string HumanTitle = "인간의 진화";

        private static EvolutionScreen shown;
        private static int closedFrame = -1;

        private RunStats stats;
        private IReadOnlyList<EvolutionNode> offers;
        private Action<EvolutionNode> onChosen;
        private TMP_Text header;
        private TMP_Text beastColumn;
        private TMP_Text humanColumn;
        private float previousTimeScale;
        private CursorLockMode previousLock;
        private bool previousVisible;
        private int openedFrame;

        public static EvolutionScreen Shown => shown != null && shown.gameObject.activeSelf ? shown : null;
        /// <summary>떠 있지 않고, 이번 프레임에 Tab으로 닫힌 것도 아니면 true.</summary>
        public static bool CanOpenThisFrame => Shown == null && Time.frameCount != closedFrame;

        public bool IsChoosing => offers != null;
        public bool IsShown => gameObject.activeSelf;
        public string HeaderText => header != null ? header.text : "";
        public IReadOnlyList<EvolutionNode> Offers => offers;
        public string BeastText => beastColumn != null ? beastColumn.text : "";
        public string HumanText => humanColumn != null ? humanColumn.text : "";

        /// <summary>레벨업 진화 고르기. 고르면 화면이 닫히고 chosen이 불린다.</summary>
        public static EvolutionScreen OpenChoice(TMP_FontAsset font, RunStats stats, IReadOnlyList<EvolutionNode> offers, Action<EvolutionNode> chosen)
        {
            if (stats == null || offers == null || offers.Count == 0 || !RunEvolution.Ready) return null;
            if (Shown != null) return null;
            EvolutionScreen screen = Create(font, stats);
            screen.offers = offers;
            screen.onChosen = chosen;
            screen.BuildChoice(font);
            return screen;
        }

        /// <summary>지금까지 고른 진화 트리 보기(Tab).</summary>
        public static EvolutionScreen OpenTree(TMP_FontAsset font, RunStats stats)
        {
            if (stats == null || !RunEvolution.Ready || Shown != null) return null;
            EvolutionScreen screen = Create(font, stats);
            screen.BuildTree(font);
            return screen;
        }

        private static EvolutionScreen Create(TMP_FontAsset font, RunStats stats)
        {
            var root = new GameObject("[EvolutionScreen]");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            var screen = root.AddComponent<EvolutionScreen>();
            screen.stats = stats;
            screen.previousTimeScale = Time.timeScale;
            screen.previousLock = Cursor.lockState;
            screen.previousVisible = Cursor.visible;
            screen.openedFrame = Time.frameCount;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            shown = screen;
            return screen;
        }

        // --- 고르기 ---

        private void BuildChoice(TMP_FontAsset font)
        {
            RectTransform shade = Rect("Shade", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            shade.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RunLevel level = stats.Level;
            Text(font, "Title", transform, $"레벨 {level.Level}!  진화 — 하나를 고르세요", 40, new Vector2(0f, 330f), new Vector2(1400f, 60f), new Color(1f, 0.88f, 0.5f));
            header = Text(font, "Header", transform,
                $"지금 성향  Beast {stats.Beast} · Human {stats.Human}" + (level.PendingPicks > 1 ? $"   ·   남은 진화 {level.PendingPicks}" : ""),
                30, new Vector2(0f, 275f), new Vector2(1400f, 44f), Color.white);
            for (int i = 0; i < offers.Count && i < 3; i++)
            {
                EvolutionNode node = offers[i];
                RectTransform card = Rect($"Card{i + 1}", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - (Math.Min(offers.Count, 3) - 1) * 0.5f) * 380f, -20f), new Vector2(340f, 440f));
                var back = card.gameObject.AddComponent<Image>();
                back.color = node.Branch == Tendency.Beast ? BeastColor : HumanColor;
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                int index = i;
                button.onClick.AddListener(() => Choose(index));
                TMP_Text body = Text(font, "Text", card, CardText(node, i), 25, Vector2.zero, new Vector2(300f, 400f), Color.white);
                body.richText = true;
            }
            Text(font, "Note", transform, "레벨업 진화 · 이번 판에만 (판이 끝나면 사라짐 — 영구 성장 트리와 따로)   ·   1 · 2 · 3 또는 클릭   ·   고른 진화는 Tab", 22,
                 new Vector2(0f, -290f), new Vector2(1500f, 36f), new Color(0.7f, 0.7f, 0.65f));
        }

        private string CardText(EvolutionNode node, int index)
        {
            EvolutionTree tree = RunEvolution.Tree;
            var text = new StringBuilder();
            string branch = node.Branch == Tendency.Beast ? BeastTitle : HumanTitle;
            text.Append($"<size=80%><color=#{(node.Branch == Tendency.Beast ? "E8A07A" : "8FB8F0")}>{branch} · {tree.Depth(node)}단계</color></size>\n");
            text.Append($"<size=125%><b>{node.Name}</b></size>\n\n{node.Description}\n\n");
            foreach (StatEffect effect in node.Effects)
            {
                text.Append("<color=#9fe39f>").Append(UpgradeStats.Describe(effect)).Append("</color>");
                float now = stats.Upgrades.Bonus(effect.stat) * 100f;
                if (now > 0.01f) text.Append($"<size=75%>  (지금 +{now:0.#}%)</size>");
                text.Append('\n');
            }
            if (node.Amount > 0) text.Append($"{node.Branch} +{node.Amount}\n");
            List<EvolutionNode> opens = tree.Children(node.Id);
            if (opens.Count > 0)
            {
                var names = new List<string>();
                foreach (EvolutionNode child in opens) names.Add(child.Name);
                text.Append($"\n<size=75%><color=#C8C8B4>다음에 열림: {string.Join(", ", names)}</color></size>\n");
            }
            text.Append($"\n<size=70%>[{index + 1}]</size>");
            return text.ToString();
        }

        /// <summary>고르기(키 · 클릭 · 확인용 코드). 범위를 벗어나면 무시한다.</summary>
        public void Choose(int index)
        {
            if (!IsShown || offers == null || index < 0 || index >= offers.Count) return;
            EvolutionNode node = offers[index];
            Action<EvolutionNode> callback = onChosen;
            onChosen = null;
            offers = null;
            CloseInternal();
            callback?.Invoke(node);
        }

        // --- 트리 보기 ---

        private void BuildTree(TMP_FontAsset font)
        {
            RectTransform shade = Rect("Shade", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            shade.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.03f, 0.03f, 0.95f);
            Text(font, "Title", transform, "이번 판 진화 트리", 54, new Vector2(0f, 470f), new Vector2(1400f, 76f), new Color(1f, 0.88f, 0.5f));
            header = Text(font, "Header", transform, "", 28, new Vector2(0f, 405f), new Vector2(1700f, 44f), Color.white);
            Text(font, "BeastHead", transform, $"Beast — {BeastTitle}", 34, new Vector2(-460f, 345f), new Vector2(820f, 50f), new Color(0.9f, 0.6f, 0.45f));
            Text(font, "HumanHead", transform, $"Human — {HumanTitle}", 34, new Vector2(460f, 345f), new Vector2(820f, 50f), new Color(0.55f, 0.72f, 0.95f));
            beastColumn = Column(font, "BeastColumn", -460f);
            humanColumn = Column(font, "HumanColumn", 460f);
            Text(font, "Note", transform, "● 고름   ○ 고를 수 있음   · 잠김(앞 노드 · 권총 필요)\n레벨이 오를 때 고른다 · 판이 끝나면 사라짐 · 영구 성장 트리(길 시작 G)와 따로   ·   [Tab · Esc] 닫기", 24,
                 new Vector2(0f, -455f), new Vector2(1700f, 80f), new Color(0.7f, 0.7f, 0.65f));
            RefreshTree();
        }

        private TMP_Text Column(TMP_FontAsset font, string name, float x)
        {
            TMP_Text text = Text(font, name, transform, "", 25, new Vector2(x, -30f), new Vector2(820f, 700f), Color.white);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.richText = true;
            return text;
        }

        private void RefreshTree()
        {
            RunLevel level = stats.Level;
            RunEvolution.Progress(level, out int into, out int need);
            header.text = $"레벨 {level.Level} · 경험치 {(need > 0 ? $"{Math.Min(into, need)} / {need}" : "최대")} · 진화 {level.Evolutions.Count}개" +
                          (level.PendingPicks > 0 ? $" · 고를 몫 {level.PendingPicks}(싸움이 끝나면)" : "") +
                          $"   ·   성향 Beast {stats.Beast} · Human {stats.Human}";
            beastColumn.text = DescribeBranch(Tendency.Beast, stats) + DescribeBeastMelee(FindMelee());
            humanColumn.text = DescribeBranch(Tendency.Human, stats) + DescribeWeapons(FindGun());
        }

        private static PlayerGun FindGun()
        {
            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.GetComponent<PlayerGun>() : null;
        }

        /// <summary>
        /// Human 갈래 아래 총 단계 줄(3-10): "● 권총 → ○ 돌격소총 (Human 4) → · 레이저포 (Human 8) → · E 미사일 포 (Human 12)".
        /// 진화 노드가 아니라 Human 값으로 저절로 열린다. 확인용 코드도 쓴다.
        /// </summary>
        public static string DescribeWeapons(PlayerGun gun)
        {
            if (gun == null || gun.Ladder == null || gun.Ladder.Count < 2) return "";
            HumanWeaponLadder ladder = gun.Ladder;
            var parts = new List<string>();
            for (int i = 0; i < ladder.Count; i++)
            {
                string mark = i <= gun.Stage ? "<color=#9fe39f>●" : i == gun.Stage + 1 ? "<color=#ffd27f>○" : "<color=#7A7A7A>·";
                parts.Add($"{mark} {ladder[i].displayName}{(i > 0 ? $" <size=80%>(Human {ladder[i].humanRequired})</size>" : "")}</color>");
            }
            string skill = gun.SkillUnlocked ? "<color=#9fe39f>●" : gun.Stage == ladder.LastStage ? "<color=#ffd27f>○" : "<color=#7A7A7A>·";
            parts.Add($"{skill} E {ladder.Missile.displayName} <size=80%>(Human {ladder.Missile.humanRequired})</size></color>");
            string wait = gun.Stage < 0 ? "\n<size=80%><color=#C8C8B4>권총을 얻어야 다음 총으로 (Human이 넘어도 대기)</color></size>" : "";
            return $"\n<b>총 단계</b> <size=80%>(Human이 오르면 저절로)</size>\n{string.Join("  →  ", parts)}{wait}\n";
        }

        private static PlayerMelee FindMelee()
        {
            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.GetComponent<PlayerMelee>() : null;
        }

        /// <summary>
        /// Beast 갈래 아래 평타 단계 줄(3-11, 총 단계 줄과 대칭): "● 평타 가속 (Beast 3) → ○ 범위 강화 (Beast 6) → · 돌진 할퀴기 (Beast 9) → · Q 고속화 (Beast 12)".
        /// 진화 노드가 아니라 Beast 값으로 저절로 열린다. 확인용 코드도 쓴다.
        /// </summary>
        public static string DescribeBeastMelee(PlayerMelee melee)
        {
            if (melee == null || melee.Ladder == null) return "";
            BeastMeleeLadder ladder = melee.Ladder;
            var parts = new List<string>();
            for (int i = 0; i < ladder.Count; i++)
            {
                string mark = i < melee.Stage ? "<color=#9fe39f>●" : i == melee.Stage ? "<color=#ffd27f>○" : "<color=#7A7A7A>·";
                string name = ladder[i].stage == BeastStage.Haste ? $"Q {ladder[i].displayName}" : ladder[i].displayName;
                parts.Add($"{mark} {name} <size=80%>(Beast {ladder[i].beastRequired})</size></color>");
            }
            return $"\n<b>평타 단계</b> <size=80%>(Beast가 오르면 저절로)</size>\n{string.Join("  →  ", parts)}\n";
        }


        /// <summary>한 갈래의 노드를 뿌리부터 앞 → 뒤 순서로(들여 써서 갈래가 보이게). 확인용 코드도 쓴다.</summary>
        public static string DescribeBranch(Tendency branch, RunStats stats)
        {
            EvolutionTree tree = RunEvolution.Tree;
            if (tree == null || stats == null) return "";
            var available = new HashSet<string>();
            foreach (EvolutionNode node in tree.Available(stats.Level.EvolutionIds, stats.Upgrades)) available.Add(node.Id);
            var text = new StringBuilder();
            foreach (EvolutionNode node in tree.Nodes)
            {
                if (node.Branch != branch || node.Requires != null) continue;
                AppendNode(text, tree, node, 0, stats, available);
            }
            return text.ToString();
        }

        private static void AppendNode(StringBuilder text, EvolutionTree tree, EvolutionNode node, int depth, RunStats stats, HashSet<string> available)
        {
            string indent = new string(' ', depth * 4);
            var effects = new List<string>();
            foreach (StatEffect effect in node.Effects) effects.Add(UpgradeStats.Describe(effect));
            if (node.Amount > 0) effects.Add($"{node.Branch} +{node.Amount}");
            string detail = string.Join(" · ", effects);
            if (stats.Level.HasTaken(node.Id))
                text.Append($"{indent}<color=#9fe39f>● <b>{node.Name}</b></color>  <size=80%><color=#B8D8B0>{detail}</color></size>\n");
            else if (available.Contains(node.Id))
                text.Append($"{indent}<color=#ffd27f>○ {node.Name}</color>  <size=80%><color=#D8C8A0>{detail}</color></size>\n");
            else
            {
                string why = node.Requires != null && !stats.Level.HasTaken(node.Requires) && tree.TryGet(node.Requires, out EvolutionNode before) ? $"앞: {before.Name}"
                    : node.RequiresUnlock != RewardUnlock.None && !stats.Upgrades.Has(node.RequiresUnlock) ? $"{RewardUnlocks.Label(node.RequiresUnlock)} 필요"
                    : node.ComingLater ? "준비 중" : "잠김";
                text.Append($"{indent}<color=#7A7A7A>· {node.Name}  <size=80%>({why}) {detail}</size></color>\n");
            }
            foreach (EvolutionNode child in tree.Children(node.Id))
                if (child.Branch == node.Branch) AppendNode(text, tree, child, depth + 1, stats, available);
        }

        /// <summary>트리 보기를 닫는다. 고르는 중이면 닫지 않는다(골라야 닫힘).</summary>
        public void Close()
        {
            if (!IsShown || IsChoosing) return;
            CloseInternal();
        }

        private void CloseInternal()
        {
            Time.timeScale = previousTimeScale;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
            if (shown == this) shown = null;
            closedFrame = Time.frameCount;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (shown == this) shown = null;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || Time.frameCount == openedFrame) return;
            if (IsChoosing)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Choose(0);
                else if (keyboard.digit2Key.wasPressedThisFrame) Choose(1);
                else if (keyboard.digit3Key.wasPressedThisFrame) Choose(2);
                return;
            }
            if (keyboard.tabKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) Close();
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static TMP_Text Text(TMP_FontAsset font, string name, Transform parent, string value, float size, Vector2 position, Vector2 box, Color color)
        {
            RectTransform rect = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, box);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }
    }
}
