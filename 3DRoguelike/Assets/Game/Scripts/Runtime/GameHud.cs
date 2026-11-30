using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// 화면 HUD: 왼쪽 아래 체력 막대, 오른쪽 아래 남은 탄, 오른쪽 위 미니맵(층이 있을 때만).
    /// 바뀐 것만 고친다 — 체력은 맞을 때, 탄은 쏘거나 재장전할 때, 미니맵은 방에 들어서거나 방을 깰 때.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        [SerializeField] private PlayerVitals player;
        [Tooltip("층 씬에서만. 비어 있으면 미니맵을 숨긴다(시험 방)")]
        [SerializeField] private FloorRun floor;
        [Tooltip("체력 막대 안쪽. 오른쪽 끝(anchorMax.x)을 남은 체력 비율로 줄인다")]
        [SerializeField] private RectTransform healthFill;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private RectTransform minimap;

        [Header("미니맵")]
        [Tooltip("격자 한 칸의 화면 크기(px)")]
        [SerializeField] private float minimapCell = 16f;
        [SerializeField] private float minimapGap = 2f;
        [SerializeField] private Color currentRoomColor = new Color(1f, 1f, 1f, 0.95f);
        [SerializeField] private Color visitedRoomColor = new Color(0.65f, 0.65f, 0.65f, 0.85f);
        [SerializeField] private Color knownRoomColor = new Color(0.4f, 0.4f, 0.4f, 0.45f);
        [SerializeField] private Color bossMarkColor = new Color(0.9f, 0.25f, 0.2f, 1f);
        [SerializeField] private Color treasureMarkColor = new Color(0.95f, 0.8f, 0.2f, 1f);

        private readonly List<Image> roomImages = new List<Image>();
        private readonly List<Image> bossMarks = new List<Image>();
        private Health health;
        private PlayerGun gun;
        private bool shownReloading;

        // 총 단계 · E 스킬(3-10): 탄 표시 위에 코드로 만든다(HudSetup을 다시 돌리지 않아도)
        private PlayerMissile missile;
        private TMP_Text weaponText;
        private RectTransform skillIcon;
        private RectTransform skillFill;
        private TMP_Text skillText;
        private TMP_Text toastText;
        private float toastUntil;
        private (int stage, int human, bool owned, bool skill) shownWeapon = (-9, -1, false, false);
        private int shownSkillTenths = -2;

        // Beast 평타 단계 · Q 고속화(3-11): 총 줄 위 한 줄 + E 아이콘 위 Q 아이콘(코드로 만든다)
        private PlayerMelee melee;
        private PlayerHaste haste;
        private TMP_Text beastText;
        private RectTransform hasteIcon;
        private RectTransform hasteFill;
        private Image hasteFillImage;
        private TMP_Text hasteText;
        private (int stage, int beast) shownBeast = (-9, -1);
        private int shownHasteTenths = -2;
        private bool shownHasteActive;
        private (bool weapon, bool beast, bool skill, bool haste) shownLayout = (false, false, false, false);

        /// <summary>Beast 평타 단계 한 줄(확인용).</summary>
        public string BeastLine => beastText != null && beastText.gameObject.activeSelf ? beastText.text : "";
        /// <summary>Q 스킬 글(확인용). 안 열렸으면 빈 글자.</summary>
        public string HasteLine => hasteIcon != null && hasteIcon.gameObject.activeSelf ? hasteText.text : "";

        /// <summary>총 단계 한 줄(확인용).</summary>
        public string WeaponLine => weaponText != null ? weaponText.text : "";
        /// <summary>E 스킬 글(확인용). 안 열렸으면 빈 글자.</summary>
        public string SkillLine => skillIcon != null && skillIcon.gameObject.activeSelf ? skillText.text : "";
        /// <summary>지금 떠 있는 알림(확인용).</summary>
        public string Toast => toastText != null && toastText.gameObject.activeSelf ? toastText.text : "";

        private void Start()
        {
            health = player.Health;
            gun = player.Gun;
            health.Damaged += OnDamaged;
            health.Healed += OnDamaged;
            gun.AmmoChanged += OnAmmoChanged;
            gun.Upgrades.Changed += RefreshAmmo; // 권총을 얻으면 탄 표시가 나타난다
            gun.WeaponChanged += OnWeaponChanged;
            gun.SkillUnlockedChanged += OnSkillUnlockedChanged;
            missile = gun.GetComponent<PlayerMissile>();
            melee = player.GetComponent<PlayerMelee>();
            haste = player.GetComponent<PlayerHaste>();
            if (melee != null) melee.StageChanged += OnBeastStageChanged;
            BuildWeaponHud();
            BuildBeastHud();
            RefreshHealth();
            RefreshAmmo();
            RefreshWeapon();
            RefreshSkill();
            RefreshBeast();
            RefreshHaste();
            Layout();

            minimap.gameObject.SetActive(floor != null);
            if (floor == null) return;
            BuildMinimap();
            floor.Progress.RoomEntered += OnRoomChanged;
            floor.Progress.RoomCleared += OnRoomChanged;
            RefreshMinimap();
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Healed -= OnDamaged;
            }
            if (gun != null)
            {
                gun.AmmoChanged -= OnAmmoChanged;
                gun.WeaponChanged -= OnWeaponChanged;
                gun.SkillUnlockedChanged -= OnSkillUnlockedChanged;
                if (gun.Upgrades != null) gun.Upgrades.Changed -= RefreshAmmo;
            }
            if (melee != null) melee.StageChanged -= OnBeastStageChanged;
            if (floor != null && floor.Progress != null)
            {
                floor.Progress.RoomEntered -= OnRoomChanged;
                floor.Progress.RoomCleared -= OnRoomChanged;
            }
        }

        private void Update()
        {
            // 재장전 시작 · 끝은 이벤트가 따로 없어 상태가 바뀔 때만 글자를 고친다
            if (gun.IsReloading != shownReloading) RefreshAmmo();
            RefreshWeapon(); // Human · 단계가 바뀐 때만 글자를 고침
            RefreshSkill(); // 남은 초(0.1초 단위)가 바뀐 때만
            RefreshBeast(); // Beast · 단계가 바뀐 때만
            RefreshHaste(); // 남은 초가 바뀐 때만
            Layout(); // 보이는 줄이 바뀐 때만
            if (toastText.gameObject.activeSelf && Time.unscaledTime >= toastUntil) toastText.gameObject.SetActive(false);
        }

        private void OnDamaged(int amount) => RefreshHealth(); // 맞았을 때 · 회복했을 때
        private void OnAmmoChanged(int ammo) => RefreshAmmo();
        private void OnRoomChanged(int roomId) => RefreshMinimap();

        private void RefreshHealth()
        {
            float ratio = health.Max > 0 ? (float)health.Current / health.Max : 0f;
            healthFill.anchorMax = new Vector2(ratio, 1f);
            healthText.text = $"{health.Current} / {health.Max}";
        }

        private void RefreshAmmo()
        {
            shownReloading = gun.IsReloading;
            ammoText.gameObject.SetActive(gun.Owned); // 권총이 없으면(맨몸) 탄 표시를 숨긴다
            ammoText.text = shownReloading ? "재장전…" : $"{gun.Ammo} / {gun.Magazine}";
        }

        private void BuildWeaponHud()
        {
            Transform parent = ammoText.transform.parent;
            weaponText = Instantiate(ammoText, parent);
            weaponText.name = "WeaponText";
            weaponText.fontSize = 22f;
            weaponText.richText = true;
            Place(weaponText.rectTransform, new Vector2(-40f, 84f), new Vector2(720f, 32f));

            skillIcon = (RectTransform)new GameObject("SkillIcon", typeof(RectTransform), typeof(Image)).transform;
            skillIcon.SetParent(parent, false);
            Place(skillIcon, new Vector2(-40f, 124f), new Vector2(58f, 58f));
            Image back = skillIcon.GetComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0.55f);
            back.raycastTarget = false;
            skillFill = (RectTransform)new GameObject("Ready", typeof(RectTransform), typeof(Image)).transform;
            skillFill.SetParent(skillIcon, false);
            skillFill.anchorMin = Vector2.zero;
            skillFill.anchorMax = Vector2.one;
            skillFill.offsetMin = new Vector2(3f, 3f);
            skillFill.offsetMax = new Vector2(-3f, -3f);
            Image fillImage = skillFill.GetComponent<Image>();
            fillImage.color = new Color(1f, 0.55f, 0.15f, 0.9f);
            fillImage.raycastTarget = false;
            TMP_Text key = Instantiate(ammoText, skillIcon);
            key.name = "Key";
            key.text = missile != null ? missile.KeyName : "E";
            key.fontSize = 30f;
            key.alignment = TextAlignmentOptions.Center;
            key.rectTransform.anchorMin = Vector2.zero;
            key.rectTransform.anchorMax = Vector2.one;
            key.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            key.rectTransform.offsetMin = Vector2.zero;
            key.rectTransform.offsetMax = Vector2.zero;
            key.gameObject.SetActive(true);
            skillText = Instantiate(ammoText, skillIcon);
            skillText.name = "SkillText";
            skillText.fontSize = 22f;
            skillText.alignment = TextAlignmentOptions.Right;
            skillText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            skillText.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            skillText.rectTransform.pivot = new Vector2(1f, 0.5f);
            skillText.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            skillText.rectTransform.sizeDelta = new Vector2(320f, 40f);
            skillText.gameObject.SetActive(true);
            skillIcon.gameObject.SetActive(false);

            toastText = Instantiate(ammoText, parent);
            toastText.name = "WeaponToast";
            toastText.fontSize = 46f;
            toastText.alignment = TextAlignmentOptions.Center;
            toastText.color = new Color(0.65f, 0.85f, 1f);
            RectTransform toastRect = toastText.rectTransform;
            toastRect.anchorMin = toastRect.anchorMax = new Vector2(0.5f, 0.5f);
            toastRect.pivot = new Vector2(0.5f, 0.5f);
            toastRect.anchoredPosition = new Vector2(0f, 230f);
            toastRect.sizeDelta = new Vector2(1200f, 70f);
            toastText.gameObject.SetActive(false);
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private void OnWeaponChanged(int stage, bool announce)
        {
            RefreshWeapon();
            RefreshAmmo();
            if (announce && stage > 0) ShowToast(HumanWeaponLadder.EvolvedMessage(gun.Spec.displayName));
        }

        private void OnSkillUnlockedChanged(bool unlocked, bool announce)
        {
            RefreshWeapon();
            RefreshSkill();
            if (unlocked && announce) ShowToast($"E 스킬 열림 — {gun.Ladder.Missile.displayName}");
        }

        private void ShowToast(string message)
        {
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 2.5f;
        }

        private void RefreshWeapon()
        {
            var now = (gun.Stage, gun.Upgrades.Human, gun.Owned, gun.SkillUnlocked);
            if (now == shownWeapon) return;
            shownWeapon = now;
            string line = gun.StageText;
            weaponText.gameObject.SetActive(line.Length > 0 && gun.Owned); // 맨몸이면 탄 표시처럼 숨김
            weaponText.text = line;
        }

        private void RefreshSkill()
        {
            bool unlocked = missile != null && missile.Unlocked;
            int tenths = !unlocked ? -1 : Mathf.CeilToInt(missile.Remaining * 10f);
            if (tenths == shownSkillTenths) return;
            shownSkillTenths = tenths;
            skillIcon.gameObject.SetActive(unlocked);
            if (!unlocked) return;
            float ratio = missile.Cooldown > 0f ? 1f - Mathf.Clamp01(missile.Remaining / missile.Cooldown) : 1f;
            skillFill.anchorMax = new Vector2(1f, ratio);
            skillText.text = tenths <= 0 ? $"{missile.Spec.displayName} <color=#ffd27f>준비</color>" : $"{missile.Spec.displayName} {tenths / 10f:0.0}초";
        }

        /// <summary>Beast 평타 단계 한 줄 · Q 아이콘(3-11). E 아이콘과 같은 모양, 자리는 <see cref="Layout"/>이 정한다.</summary>
        private void BuildBeastHud()
        {
            Transform parent = ammoText.transform.parent;
            beastText = Instantiate(ammoText, parent);
            beastText.name = "BeastText";
            beastText.fontSize = 22f;
            beastText.richText = true;
            beastText.color = new Color(1f, 0.8f, 0.65f);
            Place(beastText.rectTransform, new Vector2(-40f, 116f), new Vector2(720f, 32f));
            beastText.gameObject.SetActive(false);

            hasteIcon = (RectTransform)new GameObject("HasteIcon", typeof(RectTransform), typeof(Image)).transform;
            hasteIcon.SetParent(parent, false);
            Place(hasteIcon, new Vector2(-40f, 190f), new Vector2(58f, 58f));
            Image back = hasteIcon.GetComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0.55f);
            back.raycastTarget = false;
            hasteFill = (RectTransform)new GameObject("Ready", typeof(RectTransform), typeof(Image)).transform;
            hasteFill.SetParent(hasteIcon, false);
            hasteFill.anchorMin = Vector2.zero;
            hasteFill.anchorMax = Vector2.one;
            hasteFill.offsetMin = new Vector2(3f, 3f);
            hasteFill.offsetMax = new Vector2(-3f, -3f);
            hasteFillImage = hasteFill.GetComponent<Image>();
            hasteFillImage.color = new Color(0.45f, 0.8f, 1f, 0.9f);
            hasteFillImage.raycastTarget = false;
            TMP_Text key = Instantiate(ammoText, hasteIcon);
            key.name = "Key";
            key.text = haste != null ? haste.KeyName : "Q";
            key.fontSize = 30f;
            key.alignment = TextAlignmentOptions.Center;
            key.rectTransform.anchorMin = Vector2.zero;
            key.rectTransform.anchorMax = Vector2.one;
            key.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            key.rectTransform.offsetMin = Vector2.zero;
            key.rectTransform.offsetMax = Vector2.zero;
            key.gameObject.SetActive(true);
            hasteText = Instantiate(ammoText, hasteIcon);
            hasteText.name = "HasteText";
            hasteText.fontSize = 22f;
            hasteText.richText = true;
            hasteText.alignment = TextAlignmentOptions.Right;
            hasteText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            hasteText.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            hasteText.rectTransform.pivot = new Vector2(1f, 0.5f);
            hasteText.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            hasteText.rectTransform.sizeDelta = new Vector2(320f, 40f);
            hasteText.gameObject.SetActive(true);
            hasteIcon.gameObject.SetActive(false);
        }

        private void OnBeastStageChanged(int stage, bool announce)
        {
            RefreshBeast();
            RefreshHaste();
            if (announce && stage > 0 && melee.Ladder != null) ShowToast(melee.Ladder[stage - 1].Message);
        }

        private void RefreshBeast()
        {
            if (beastText == null) return;
            var now = melee != null ? (melee.Stage, melee.Upgrades.Beast) : (-1, -1);
            if (now == shownBeast) return;
            shownBeast = now;
            string line = melee != null ? melee.StageText : "";
            beastText.gameObject.SetActive(line.Length > 0);
            beastText.text = line;
        }

        private void RefreshHaste()
        {
            if (hasteIcon == null) return;
            bool unlocked = haste != null && haste.Unlocked;
            bool active = unlocked && haste.IsActive;
            float seconds = !unlocked ? 0f : active ? haste.ActiveRemaining : haste.Remaining;
            int tenths = !unlocked ? -1 : Mathf.CeilToInt(seconds * 10f);
            if (tenths == shownHasteTenths && active == shownHasteActive) return;
            shownHasteTenths = tenths;
            shownHasteActive = active;
            hasteIcon.gameObject.SetActive(unlocked);
            if (!unlocked) return;
            string name = haste.Spec.displayName;
            if (active)
            {
                // 쓰는 중: 남은 지속만큼 채움(밝은 색)
                hasteFill.anchorMax = new Vector2(1f, Mathf.Clamp01(seconds / Mathf.Max(0.01f, haste.Spec.duration)));
                hasteFillImage.color = new Color(0.75f, 0.95f, 1f, 0.95f);
                hasteText.text = $"{name} <color=#bfefff>{tenths / 10f:0.0}초</color>";
                return;
            }
            hasteFillImage.color = new Color(0.45f, 0.8f, 1f, 0.9f);
            float ratio = haste.Cooldown > 0f ? 1f - Mathf.Clamp01(seconds / haste.Cooldown) : 1f;
            hasteFill.anchorMax = new Vector2(1f, ratio);
            hasteText.text = tenths <= 0 ? $"{name} <color=#9fe3ff>준비</color>" : $"{name} {tenths / 10f:0.0}초";
        }

        /// <summary>오른쪽 아래 줄 쌓기: 탄 → 총 줄 → Beast 줄 → E 아이콘 → Q 아이콘(위로). 보이는 것이 바뀐 때만 옮긴다.</summary>
        private void Layout()
        {
            if (beastText == null) return;
            var now = (weaponText.gameObject.activeSelf, beastText.gameObject.activeSelf, skillIcon.gameObject.activeSelf, hasteIcon.gameObject.activeSelf);
            if (now == shownLayout) return;
            shownLayout = now;
            float y = 84f;
            if (now.Item1) { weaponText.rectTransform.anchoredPosition = new Vector2(-40f, y); y += 32f; }
            if (now.Item2) { beastText.rectTransform.anchoredPosition = new Vector2(-40f, y); y += 32f; }
            y = Mathf.Max(y + 8f, 124f);
            skillIcon.anchoredPosition = new Vector2(-40f, y);
            hasteIcon.anchoredPosition = new Vector2(-40f, now.Item3 ? y + 66f : y);
        }


        /// <summary>방마다 사각형 하나. 큰 방은 칸 수만큼 크게. 시작 방이 미니맵 가운데.</summary>
        private void BuildMinimap()
        {
            FloorLayout layout = floor.Layout;
            foreach (FloorRoom room in layout.Rooms)
            {
                var image = NewImage($"Room_{room.Id}", minimap);
                var rect = image.rectTransform;
                rect.sizeDelta = new Vector2(room.Width * minimapCell - minimapGap, room.Height * minimapCell - minimapGap);
                rect.anchoredPosition = new Vector2(
                    (room.X + room.Width * 0.5f - (layout.Width / 2 + 0.5f)) * minimapCell,
                    (room.Y + room.Height * 0.5f - (layout.Height / 2 + 0.5f)) * minimapCell);
                roomImages.Add(image);

                var mark = NewImage("Boss", rect);
                mark.rectTransform.sizeDelta = new Vector2(minimapCell * 0.4f, minimapCell * 0.4f);
                mark.color = room.Kind == RoomKind.Treasure ? treasureMarkColor : bossMarkColor;
                mark.gameObject.SetActive(false);
                bool marked = room.Kind == RoomKind.Boss || room.Kind == RoomKind.Treasure;
                bossMarks.Add(marked ? mark : null);
                if (!marked) Destroy(mark.gameObject);
            }
        }

        private void RefreshMinimap()
        {
            FloorProgress progress = floor.Progress;
            for (int id = 0; id < roomImages.Count; id++)
            {
                RoomVisibility visibility = progress.Visibility(id);
                Image image = roomImages[id];
                image.gameObject.SetActive(visibility != RoomVisibility.Hidden);
                image.color = id == progress.CurrentRoom ? currentRoomColor
                    : visibility == RoomVisibility.Visited ? visitedRoomColor
                    : knownRoomColor;
                if (bossMarks[id] != null) bossMarks[id].gameObject.SetActive(visibility != RoomVisibility.Hidden);
            }
        }

        private static Image NewImage(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
    }
}
