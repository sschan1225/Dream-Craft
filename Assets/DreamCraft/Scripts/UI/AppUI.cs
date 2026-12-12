using System;
using System.Collections.Generic;
using DreamCraft.Core;
using DreamCraft.Game;
using DreamCraft.Platform;
using DreamCraft.World;
using UnityEngine;
using UnityEngine.UI;
using W = DreamCraft.UI.Weight;
using F = DreamCraft.UI.UIFactory;

namespace DreamCraft.UI
{
    /// <summary>
    /// 화면 구성: 홈 / 제작 / 내 숲 (아래 탭) + 잠금 화면 + 안내 메시지.
    /// 디자인: 깊은 밤하늘 배경 + 반투명 유리 카드, 본문 프리텐다드, 로고만 주아체.
    /// 모든 UI를 코드로 만들어서, 씬을 따로 편집하지 않아도 바로 실행돼요.
    /// </summary>
    public class AppUI : MonoBehaviour
    {
        private enum Tab { Home, Craft, World }
        private enum CraftFilter { Nature, Animal }

        private const int Side = 60;            // 화면 좌우 여백
        private const float TabBarH = 170f;

        private DreamCraftApp _app;
        private Tab _tab = Tab.Home;
        private CraftFilter _filter = CraftFilter.Nature;
        private bool _devOpen;

        private RectTransform _homeContent, _craftContent;
        private GameObject _homeScreen, _craftScreen, _worldScreen;
        private RectTransform _worldTray;
        private Text _worldHint;
        private readonly List<(Text label, Image dot)> _tabs = new List<(Text, Image)>();
        private GameObject _menuBackground;
        private Canvas _mainCanvas;

        private GameObject _lockScreen;
        private Text _lockRemaining, _lockUntil, _lockMethod;
        private RectTransform _lockProgress;
        private GameObject _confirm;

        private Text _toast;
        private CanvasGroup _toastGroup;
        private float _toastTimer;

        private Text _statusText, _debugClock;

        // 스케줄 편집 중인 값 (저장 전)
        private int _bedMin, _wakeMin; // 0~1439 (하루 중 분)

        public void Init(DreamCraftApp app)
        {
            _app = app;
            LoadDraftFromData();
            BuildLayout();
            _app.Changed += RefreshAll;
            _app.Toast += ShowToast;
            RefreshAll();
        }

        private void OnDestroy()
        {
            if (_app == null) return;
            _app.Changed -= RefreshAll;
            _app.Toast -= ShowToast;
        }

        private void LoadDraftFromData()
        {
            var d = _app.Data;
            _bedMin = d.bedHour * 60 + d.bedMinute;
            _wakeMin = d.wakeHour * 60 + d.wakeMinute;
        }

        // ================= 레이아웃 =================

        private void BuildLayout()
        {
            var canvas = F.CreateCanvas(transform, "MainCanvas", 0);
            _mainCanvas = canvas;
            var bg = F.Rect(canvas.transform, "NightBackground");
            F.Stretch(bg);
            var raw = bg.gameObject.AddComponent<RawImage>();
            raw.texture = F.BackgroundTexture;
            raw.raycastTarget = false;
            _menuBackground = bg.gameObject;

            var safe = F.Rect(canvas.transform, "SafeArea");
            F.Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();

            var screens = F.Stretch(F.Rect(safe, "Screens"));
            _homeContent = F.ScrollView(screens, Side, 60, 80, (int)TabBarH + 50);
            _homeScreen = _homeContent.GetComponentInParent<ScrollRect>().gameObject;
            _craftContent = F.ScrollView(screens, Side, 60, 80, (int)TabBarH + 50);
            _craftScreen = _craftContent.GetComponentInParent<ScrollRect>().gameObject;
            BuildWorldScreen(screens);
            BuildTabBar(safe);
            BuildTopButtons(safe);

            BuildLockScreen();
            BuildToast();
        }

        /// <summary>아래에 떠 있는 남색 탭 바. 글자만, 선택된 탭은 흰 글씨 + 금색 점.</summary>
        private void BuildTabBar(Transform safe)
        {
            var bar = F.MakeRounded(F.Panel(safe, "TabBar", F.WithAlpha(F.Navy, 0.94f)), 70f);
            F.AddOutline(bar, 70f);
            F.Anchor(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(1080 - Side * 2, TabBarH), new Vector2(0, 36));
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(20, 20, 0, 0);
            h.childControlWidth = h.childControlHeight = h.childForceExpandWidth = h.childForceExpandHeight = true;

            string[] names = { "홈", "제작", "내 숲" };
            _tabs.Clear();
            for (int i = 0; i < names.Length; i++)
            {
                var t = (Tab)i;
                var cell = F.Panel(bar.transform, "Tab:" + names[i], new Color(0, 0, 0, 0));
                cell.gameObject.AddComponent<Button>().onClick.AddListener(() => SwitchTab(t));
                var label = F.Label(cell.transform, names[i], 38, F.TextMuted, TextAnchor.MiddleCenter, W.Semi);
                F.Stretch(label.rectTransform, 0, 0, 0, 20);
                var dot = F.Circle(cell.transform, "Dot", F.Gold, 12);
                F.Anchor(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(12, 12), new Vector2(0, -38));
                dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                _tabs.Add((label, dot));
            }
        }

        private GameObject _mailBadge;
        private Text _mailBadgeText;

        /// <summary>오른쪽 위: 우편함 + 설정 (모든 탭에서 보임)</summary>
        private void BuildTopButtons(Transform safe)
        {
            var row = F.Rect(safe, "TopButtons");
            F.Anchor(row, new Vector2(1f, 1f), new Vector2(228, 104), new Vector2(-Side + 6, -44));
            row.pivot = new Vector2(1f, 1f);
            row.anchoredPosition = new Vector2(-Side + 6, -44);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 20; h.childAlignment = TextAnchor.MiddleRight;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            var mail = Sheet.IconButton(row, "ui_mail", () => MailboxSheet.Show(transform, _app));
            var badge = F.Circle(mail.transform, "Badge", F.Gold, 40);
            F.Anchor(badge.rectTransform, new Vector2(1f, 1f), new Vector2(40, 40), new Vector2(6, 6));
            badge.rectTransform.pivot = new Vector2(1f, 1f);
            badge.raycastTarget = false;
            _mailBadgeText = F.Label(badge.transform, "", 24, F.TextOnGold, TextAnchor.MiddleCenter, W.Bold);
            F.Stretch(_mailBadgeText.rectTransform);
            _mailBadge = badge.gameObject;

            Sheet.IconButton(row, "ui_settings", () => SettingsSheet.Show(transform, _app));
        }

        private void RefreshTopButtons()
        {
            int n = _app.Data.mail.Count;
            _mailBadge.SetActive(n > 0);
            _mailBadgeText.text = n > 9 ? "9+" : n.ToString();
        }

        private void BuildWorldScreen(Transform parent)
        {
            var root = F.Stretch(F.Rect(parent, "WorldScreen"));
            _worldScreen = root.gameObject;

            var hint = F.MakeRounded(F.Panel(root, "Hint", F.WithAlpha(F.Navy, 0.78f)), F.PillRadius);
            F.AddOutline(hint, 50f);
            // 오른쪽 위 우편함/설정 버튼 자리를 비워둠
            F.Anchor(hint.rectTransform, new Vector2(0f, 1f), new Vector2(1080 - Side * 2 - 250, 104), new Vector2(Side, -44));
            hint.rectTransform.pivot = new Vector2(0f, 1f);
            hint.rectTransform.anchoredPosition = new Vector2(Side, -44);
            _worldHint = F.Label(hint.transform, "", 32, F.TextPrimary, TextAnchor.MiddleCenter);
            F.Stretch(_worldHint.rectTransform, 30, 30, 0, 0);

            var tray = F.MakeRounded(F.Panel(root, "Tray", F.WithAlpha(F.Navy, 0.92f)), F.CardRadius);
            F.AddOutline(tray, F.CardRadius);
            tray.rectTransform.anchorMin = new Vector2(0, 0); tray.rectTransform.anchorMax = new Vector2(1, 0);
            tray.rectTransform.pivot = new Vector2(0.5f, 0);
            tray.rectTransform.sizeDelta = new Vector2(-Side * 2, 330);
            tray.rectTransform.anchoredPosition = new Vector2(0, TabBarH + 56);
            F.VList(tray, 22, 40);
            tray.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; // 아이템 수에 맞게 높이 자동
            _worldTray = tray.rectTransform;
        }

        // ================= 잠금 화면 =================

        private const float GiveUpCountdownSeconds = 10f;
        private CanvasGroup _lockInfo, _lockBottom, _countdownGroup;
        private Text _countdownText;
        private float _countdown = -1f; // -1 = 카운트다운 아님
        private float _sleepHold = -1f; // 카운트다운이 끝난 뒤 동물이 자는 모습을 보여주는 시간 (-1 = 아님)
        private const float SleepHoldSeconds = 3f;

        /// <summary>
        /// 잠금 화면: 뒤로 내가 만든 숲(3D)이 밤하늘 아래 천천히 돌며 보이고,
        /// 위에는 남은 시간, 아래에는 허용 앱/포기.
        /// </summary>
        private void BuildLockScreen()
        {
            var canvas = F.CreateCanvas(transform, "LockCanvas", 100);
            var root = F.Panel(canvas.transform, "LockScreen", new Color(0, 0, 0, 0)); // 투명하지만 터치는 막음
            F.Stretch(root.rectTransform);
            _lockScreen = root.gameObject;

            Shade(root.transform, "TopShade", new Vector2(0, 0.5f), Vector2.one, true);
            Shade(root.transform, "BottomShade", Vector2.zero, new Vector2(1, 0.45f), false);

            var safe = F.Stretch(F.Rect(root.transform, "Safe"));
            safe.gameObject.AddComponent<SafeArea>();

            // ---- 위: 남은 시간 ----
            var top = F.Rect(safe, "Top");
            top.anchorMin = new Vector2(0, 1); top.anchorMax = new Vector2(1, 1); top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-Side * 2 - 60, 600); top.anchoredPosition = new Vector2(0, -130);
            F.VList(top, 0).childAlignment = TextAnchor.UpperCenter;
            _lockInfo = top.gameObject.AddComponent<CanvasGroup>();
            F.Size(F.Label(top, F.Spaced("SLEEPING"), 28, F.Gold, TextAnchor.MiddleCenter, W.Semi), 50);
            _lockRemaining = F.Label(top, "", 230, Color.white, TextAnchor.MiddleCenter, W.Light);
            F.Size(_lockRemaining, 270);
            _lockUntil = F.Label(top, "", 38, F.TextSecondary, TextAnchor.MiddleCenter);
            F.Size(_lockUntil, 60);
            F.Size(F.Rect(top, "Gap"), 50);
            var track = F.MakeRounded(F.Panel(top, "Progress", new Color(1, 1, 1, 0.12f)), 6f);
            F.Size(track, 10);
            var fill = F.MakeRounded(F.Panel(track.transform, "Fill", F.LavenderSoft), 6f);
            _lockProgress = fill.rectTransform;
            _lockProgress.anchorMin = Vector2.zero; _lockProgress.anchorMax = new Vector2(0, 1);
            _lockProgress.offsetMin = _lockProgress.offsetMax = Vector2.zero;
            F.Size(F.Rect(top, "Gap"), 30);
            F.Size(F.Label(top, "끝까지 지키면 아침에 재료 상자가 도착해요", 32, F.TextMuted, TextAnchor.MiddleCenter), 50);

            // ---- 아래: 허용 앱 + 포기 ----
            var bottom = F.Rect(safe, "Bottom");
            bottom.anchorMin = Vector2.zero; bottom.anchorMax = new Vector2(1, 0); bottom.pivot = new Vector2(0.5f, 0);
            bottom.sizeDelta = new Vector2(-Side * 2, 620); bottom.anchoredPosition = new Vector2(0, 50);
            var bv = F.VList(bottom, 14);
            bv.childAlignment = TextAnchor.LowerCenter;
            _lockBottom = bottom.gameObject.AddComponent<CanvasGroup>();
            F.Size(F.Label(bottom, "잠금 중에도 쓸 수 있어요", 30, F.TextMuted, TextAnchor.MiddleCenter), 50);
            var apps = F.HRow(bottom, 210, 70, false);
            apps.childAlignment = TextAnchor.MiddleCenter;
            apps.childControlWidth = false;
            AppCircle(apps.transform, "전화", AllowedApps.OpenPhone);
            AppCircle(apps.transform, "문자", AllowedApps.OpenMessages);
            AppCircle(apps.transform, "알람", AllowedApps.OpenAlarm);
            F.Size(F.Rect(bottom, "Gap"), 30);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var dbg = F.HRow(bottom, 76, 14);
            F.Button(dbg.transform, "테스트 +1시간", () => _app.DebugAdvance(TimeSpan.FromHours(1)), F.ButtonStyle.Glass, 26, 38);
            F.Button(dbg.transform, "테스트 +3시간", () => _app.DebugAdvance(TimeSpan.FromHours(3)), F.ButtonStyle.Glass, 26, 38);
            F.Button(dbg.transform, "테스트 초기화", () => { ResetGiveUpUI(); _app.DebugResetAll(); LoadDraftFromData(); RefreshAll(); }, F.ButtonStyle.Glass, 26, 38);
#endif
            var giveUp = F.Button(bottom, "잠금 포기", StartGiveUpCountdown, F.ButtonStyle.Ghost, 34);
            F.Size(giveUp, 100);
            _lockMethod = F.Label(bottom, "", 24, F.WithAlpha(F.TextMuted, 0.7f), TextAnchor.MiddleCenter);
            F.Size(_lockMethod, 36);

            // ---- 포기 카운트다운 (10초 동안 내 숲 둘러보기) ----
            var cd = F.Stretch(F.Rect(safe, "Countdown"));
            _countdownGroup = cd.gameObject.AddComponent<CanvasGroup>();
            var cdTop = F.Rect(cd, "CdTop");
            cdTop.anchorMin = new Vector2(0, 1); cdTop.anchorMax = new Vector2(1, 1); cdTop.pivot = new Vector2(0.5f, 1);
            cdTop.sizeDelta = new Vector2(-Side * 2, 440); cdTop.anchoredPosition = new Vector2(0, -130);
            F.VList(cdTop, 0).childAlignment = TextAnchor.UpperCenter;
            F.Size(F.Label(cdTop, F.Spaced("BEFORE YOU GO"), 28, F.Gold, TextAnchor.MiddleCenter, W.Semi), 50);
            _countdownText = F.Label(cdTop, "10", 240, Color.white, TextAnchor.MiddleCenter, W.Light);
            F.Size(_countdownText, 280);
            F.Size(F.Label(cdTop, "포기하기 전에, 내가 만든 숲을 한 번 봐요", 34, F.TextSecondary, TextAnchor.MiddleCenter), 60);
            var keep = F.Button(cd, "계속 잠그기", CancelGiveUp, F.ButtonStyle.Primary, 40, F.PillRadius);
            F.Anchor((RectTransform)keep.transform, new Vector2(0.5f, 0f), new Vector2(1080 - Side * 2, 140), new Vector2(0, 90));

            // ---- 마지막 확인창 ----
            var dim = F.Panel(root.transform, "Confirm", new Color(0.03f, 0.02f, 0.1f, 0.7f));
            F.Stretch(dim.rectTransform);
            _confirm = dim.gameObject;
            var box = F.GlassCard(dim.transform, 64, 20, F.Navy, F.GlassBorder);
            F.Anchor(box, new Vector2(0.5f, 0.5f), new Vector2(920, 0), Vector2.zero);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            F.Size(F.Label(box, "정말 포기할까요?", 52, F.TextPrimary, TextAnchor.MiddleCenter, W.Bold), 80);
            F.Size(F.Label(box, "오늘은 재료 상자를 받을 수 없어요.", 34, F.TextSecondary, TextAnchor.MiddleCenter), 70);
            F.Size(F.Rect(box, "Gap"), 20);
            var keep2 = F.Button(box, "계속 잠그기", CancelGiveUp, F.ButtonStyle.Primary, 38, F.PillRadius);
            F.Size(keep2, 128);
            var quit = F.Button(box, "포기하기", () => { ResetGiveUpUI(); _app.GiveUpLock(); }, F.ButtonStyle.Ghost, 34);
            quit.GetComponentInChildren<Text>().color = F.Rose;
            F.Size(quit, 96);

            ResetGiveUpUI();
        }

        private static void Shade(Transform parent, string name, Vector2 min, Vector2 max, bool darkTop)
        {
            var rt = F.Rect(parent, name);
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var raw = rt.gameObject.AddComponent<RawImage>();
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float t = y / 63f;                // 0=아래, 1=위
                float a = darkTop ? t : 1f - t;
                a = a * a * (3f - 2f * a) * 0.88f; // 부드럽게
                tex.SetPixel(0, y, F.WithAlpha(F.NightTop, a));
            }
            tex.Apply();
            raw.texture = tex;
            raw.raycastTarget = false;
        }

        private static void AppCircle(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var col = F.Rect(parent, "App:" + label);
            col.sizeDelta = new Vector2(150, 210);
            var circle = F.Panel(col, "Circle", F.GlassStrong);
            circle.sprite = F.CircleSprite;
            circle.raycastTarget = true;
            F.Anchor(circle.rectTransform, new Vector2(0.5f, 1f), new Vector2(140, 140), Vector2.zero);
            var ring = F.Panel(circle.transform, "Ring", F.WithAlpha(Color.white, 0.14f));
            ring.sprite = F.RingSprite; ring.raycastTarget = false;
            F.Stretch(ring.rectTransform);
            circle.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            var glyph = F.Label(circle.transform, label.Substring(0, 1), 46, F.TextPrimary, TextAnchor.MiddleCenter, W.Semi);
            F.Stretch(glyph.rectTransform);
            var name = F.Label(col, label, 28, F.TextSecondary, TextAnchor.MiddleCenter);
            F.Anchor(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(150, 50), Vector2.zero);
        }

        private void StartGiveUpCountdown()
        {
            _countdown = GiveUpCountdownSeconds;
            SetGroup(_lockInfo, false); SetGroup(_lockBottom, false); SetGroup(_countdownGroup, true);
            _app.World.PlayGiveUpCinematic(GiveUpCountdownSeconds, () => { });
        }

        private void CancelGiveUp()
        {
            ResetGiveUpUI();
            _app.World.StopCinematic();
        }

        private void ResetGiveUpUI()
        {
            _countdown = -1f;
            _sleepHold = -1f;
            _confirm.SetActive(false);
            SetGroup(_lockInfo, true); SetGroup(_lockBottom, true); SetGroup(_countdownGroup, false);
        }

        private void UpdateCountdown()
        {
            if (_sleepHold >= 0f)
            {
                // 숫자는 감추고 잠든 동물을 충분히 보여준 뒤 마지막 확인
                _sleepHold -= Time.unscaledDeltaTime;
                if (_sleepHold <= 0f)
                {
                    _sleepHold = -1f;
                    SetGroup(_countdownGroup, false);
                    _confirm.SetActive(true);
                }
                return;
            }
            if (_countdown < 0f) return;
            _countdown -= Time.unscaledDeltaTime;
            _countdownText.text = Mathf.CeilToInt(Mathf.Max(0f, _countdown)).ToString();
            if (_countdown <= 0f)
            {
                _countdown = -1f;
                _countdownText.text = "";
                _sleepHold = SleepHoldSeconds; // 10초가 끝나도 바로 묻지 않고 잠든 모습을 잠깐 더 보여줘요
            }
        }

        private static void SetGroup(CanvasGroup g, bool on)
        {
            g.alpha = on ? 1f : 0f;
            g.interactable = on;
            g.blocksRaycasts = on;
        }

        private void BuildToast()
        {
            var canvas = F.CreateCanvas(transform, "ToastCanvas", 200);
            var safe = F.Stretch(F.Rect(canvas.transform, "Safe"));
            safe.gameObject.AddComponent<SafeArea>();
            var holder = F.Rect(safe, "Toast");
            F.Anchor(holder, new Vector2(0.5f, 1f), new Vector2(940, 120), new Vector2(0, -40));
            var shadow = F.Panel(holder, "Shadow", new Color(0.02f, 0.01f, 0.08f, 0.55f));
            shadow.sprite = F.GlowSprite; shadow.raycastTarget = false;
            F.Stretch(shadow.rectTransform, -70, -70, -40, -80);
            var bg = F.MakeRounded(F.Panel(holder, "Bg", new Color(0.13f, 0.11f, 0.30f, 1f)), 40f);
            F.AddOutline(bg, 40f, F.WithAlpha(F.LavenderSoft, 0.25f));
            bg.raycastTarget = false;
            F.Stretch(bg.rectTransform);
            _toast = F.Label(bg.transform, "", 34, F.TextPrimary, TextAnchor.MiddleCenter, W.Semi);
            F.Stretch(_toast.rectTransform, 30, 30, 0, 0);
            _toastGroup = holder.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0; _toastGroup.blocksRaycasts = false;
        }

        // ================= 갱신 =================

        private void SwitchTab(Tab t)
        {
            _tab = t;
            if (t != Tab.World)
            {
                _app.World.SetMode(ForestWorldView.Mode.View);
                if (_app.World.HasPending) _app.World.CancelPending();
                _app.World.Deselect();
            }
            RefreshAll();
        }

        private void RefreshAll()
        {
            bool locked = _app.Sleep.State == SleepState.Locked;
            _lockScreen.SetActive(locked);
            if (!locked && (_countdown >= 0f || _sleepHold >= 0f || _confirm.activeSelf)) ResetGiveUpUI();
            _mainCanvas.gameObject.SetActive(!locked); // 잠금 중엔 메뉴를 숨기고 숲만 보이게
            _app.World.SetLockedNight(locked);

            _homeScreen.SetActive(_tab == Tab.Home);
            _craftScreen.SetActive(_tab == Tab.Craft);
            _worldScreen.SetActive(_tab == Tab.World);
            _app.World.Controls.InputEnabled = _tab == Tab.World && !locked;
            _menuBackground.SetActive(_tab != Tab.World);
            RefreshTopButtons();
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == (int)_tab;
                _tabs[i].label.color = on ? Color.white : F.TextMuted;
                _tabs[i].dot.enabled = on;
            }

            _statusText = null; _debugClock = null;
            if (_tab == Tab.Home) BuildHome();
            if (_tab == Tab.Craft) BuildCraft();
            if (_tab == Tab.World && !_app.World.IsDragging) BuildWorldTray();
            UpdateTimeTexts();
        }

        private void Update()
        {
            if (_toastTimer > 0)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                // 위에서 살짝 내려오고, 끝날 때 위로 올라가며 사라짐 (반투명하게 겹쳐 보이는 시간을 짧게)
                float shown = 2.8f - _toastTimer;
                float a = Mathf.Min(Mathf.Clamp01(shown / 0.18f), Mathf.Clamp01(_toastTimer / 0.18f));
                _toastGroup.alpha = a;
                ((RectTransform)_toastGroup.transform).anchoredPosition = new Vector2(0, -40 + (1f - a) * 50f);
            }
            UpdateCountdown();
            UpdateTimeTexts();
        }

        private void UpdateTimeTexts()
        {
            var now = GameClock.Now;
            if (_app.Sleep.State == SleepState.Locked)
            {
                var remain = _app.Sleep.LockEnd - now;
                if (remain < TimeSpan.Zero) remain = TimeSpan.Zero;
                _lockUntil.text = $"{_app.Sleep.LockEnd:HH:mm}에 잠금이 풀려요";
                _lockRemaining.text = $"{(int)remain.TotalHours}:{remain.Minutes:00}";
                _lockMethod.text = "잠금 방식 · " + _app.Lock.Name;
                double total = (_app.Sleep.LockEnd - _app.Sleep.LockStart).TotalSeconds;
                float p = total > 0 ? Mathf.Clamp01((float)(1.0 - remain.TotalSeconds / total)) : 0f;
                _lockProgress.anchorMax = new Vector2(p, 1);
            }
            if (_statusText != null) _statusText.text = StatusLine(now);
            if (_debugClock != null) _debugClock.text = $"게임 시각 {now:MM/dd HH:mm:ss}" +
                (GameClock.DebugOffset != TimeSpan.Zero ? $"  ·  +{GameClock.DebugOffset.TotalHours:0.#}시간" : "");
        }

        private string StatusLine(DateTime now)
        {
            var d = _app.Data;
            if (!d.scheduleEnabled) return "자동 잠금이 꺼져 있어요";
            if (!d.Schedule.IsValid) return d.Schedule.ValidationMessage;
            var next = d.Schedule.NextStartAfter(now);
            var left = next - now;
            return left.TotalHours >= 1
                ? $"잠금까지 {(int)left.TotalHours}시간 {left.Minutes}분 남았어요"
                : $"잠금까지 {left.Minutes}분 남았어요";
        }

        private static string Greeting(DateTime now)
        {
            int h = now.Hour;
            if (h >= 5 && h < 11) return "좋은 아침이에요";
            if (h >= 11 && h < 17) return "좋은 오후예요";
            if (h >= 17 && h < 21) return "편안한 저녁이에요";
            return "오늘도 푹 자요";
        }

        // ---------- 홈 ----------
        private void BuildHome()
        {
            var c = _homeContent;
            F.Clear(c);
            var d = _app.Data;
            var now = GameClock.Now;

            // 머리: 로고 (오른쪽 위는 우편함/설정 버튼 자리)
            var head = F.HRow(c, 90, 0, false);
            F.Size(F.Label(head.transform, "Dream Craft", 56, F.TextPrimary, TextAnchor.MiddleLeft, W.Logo), -1, 500);

            F.Size(F.Rect(c, "Gap"), 20);
            string[] days = { "일", "월", "화", "수", "목", "금", "토" };
            F.Size(F.Label(c, $"{now.Month}월 {now.Day}일 {days[(int)now.DayOfWeek]}요일", 30, F.TextMuted, TextAnchor.MiddleLeft), 40);
            F.Size(F.Label(c, Greeting(now), 76, F.TextPrimary, TextAnchor.MiddleLeft, W.Bold), 100);
            _statusText = F.Label(c, "", 34, F.TextSecondary);
            F.Size(_statusText, 50);
            F.Size(F.Rect(c, "Gap"), 10);

            if (d.rewardBoxes.Count > 0) RewardHero(c, d);

            ScheduleCard(c, d);
            AutoLockCard(c, d);
            StreakCard(c, d, now);

            SectionTitle(c, "보관함", "INVENTORY");
            MaterialTiles(c, d);

            SectionTitle(c, "최근 기록", "HISTORY");
            HistoryCard(c, d);

            F.Size(F.Label(c, "최소 5시간 · 하루 한 번 보상 · 잠금 중엔 전화, 문자, 알람만", 28, F.WithAlpha(F.TextMuted, 0.8f), TextAnchor.MiddleCenter), 80);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevTools(c);
#endif
        }

        /// <summary>
        /// 보상 상자 카드: 홈 맨 위. 어두운 유리 카드 + 얇은 금테 + 상자 뒤 은은한 금빛.
        /// 내용물은 미리 보여주지 않아요 (열 때의 기대감). 상자가 여러 개면 "한번에 열기"도.
        /// </summary>
        private void RewardHero(Transform c, PlayerData d)
        {
            int boxes = d.rewardBoxes.Count;
            var card = F.MakeRounded(F.Panel(c, "RewardHero", new Color(0.12f, 0.10f, 0.29f, 0.96f)), F.CardRadius);
            F.Size(card, 560);
            card.gameObject.AddComponent<RectMask2D>();

            // 위쪽에서 떨어지는 아주 옅은 빛 + 상자 뒤 금빛
            var wash = F.Panel(card.transform, "Wash", new Color(0.62f, 0.54f, 1f, 0.10f));
            wash.sprite = F.GlowSprite; wash.raycastTarget = false;
            F.Anchor(wash.rectTransform, new Vector2(0.3f, 1f), new Vector2(900, 520), new Vector2(0, 220));
            var glow = F.Panel(card.transform, "Glow", new Color(1f, 0.80f, 0.42f, 0.30f));
            glow.sprite = F.GlowSprite; glow.raycastTarget = false;
            F.Anchor(glow.rectTransform, new Vector2(1f, 1f), new Vector2(560, 480), new Vector2(-10, -30));
            glow.gameObject.AddComponent<Pulse>();
            Sparkle(card.transform, new Vector2(-330, -70), 34);
            Sparkle(card.transform, new Vector2(-90, -60), 22);
            Sparkle(card.transform, new Vector2(-60, -250), 26);

            // 상자 (그림 두 장: 몸통 + 뚜껑)
            var box = F.Rect(card.transform, "Chest");
            F.Anchor(box, new Vector2(1f, 1f), new Vector2(330, 330), new Vector2(-34, -36));
            BuildChest(box);
            box.gameObject.AddComponent<Breathe>();
            if (boxes > 1)
            {
                // 쌓인 상자 수: 상자 오른쪽 위 작은 금색 숫자
                var badge = F.Circle(card.transform, "Count", F.Gold, 64);
                F.Anchor(badge.rectTransform, new Vector2(1f, 1f), new Vector2(64, 64), new Vector2(-48, -70));
                var bt = F.Label(badge.transform, boxes.ToString(), 32, F.TextOnGold, TextAnchor.MiddleCenter, W.Bold);
                F.Stretch(bt.rectTransform);
            }

            // 글 + 버튼
            var text = F.Rect(card.transform, "Text");
            text.anchorMin = Vector2.zero; text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(56, 52); text.offsetMax = new Vector2(-56, -60);
            var v = F.VList(text, 10);
            v.childAlignment = TextAnchor.UpperLeft;
            F.Size(F.Label(text, F.Spaced("MORNING GIFT"), 24, F.Gold, TextAnchor.MiddleLeft, W.Semi), 36);
            F.Size(F.Label(text, boxes > 1 ? $"상자 {boxes}개가\n기다리고 있어요" : "오늘의 상자가\n도착했어요", 58, F.TextPrimary, TextAnchor.UpperLeft, W.Bold), 160);
            var first = d.rewardBoxes[0];
            string sub = boxes > 1 ? "열지 않은 날의 상자도 그대로 남아 있어요"
                : first.streak >= 2 ? $"{first.streak}일째 잠금을 끝까지 지켰어요" : "어젯밤 잠금을 끝까지 지켰어요";
            F.Size(F.Label(text, sub, 30, F.TextSecondary), 46);
            var flex = F.Rect(text, "Flex"); flex.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

            var row = F.HRow(text, 124, 20, true);
            if (boxes > 1)
            {
                var all = F.Button(row.transform, $"한번에 열기", () => RewardReveal.Play(transform, _app, openAll: true), F.ButtonStyle.Glass, 36, F.PillRadius);
                F.Size(all, -1, -1, 1);
            }
            var open = F.Button(row.transform, boxes > 1 ? "하나씩 열기" : "상자 열기", () => RewardReveal.Play(transform, _app, openAll: false), F.ButtonStyle.Gold, 38, F.PillRadius);
            F.Size(open, -1, -1, 1);
        }

        private static void Sparkle(Transform parent, Vector2 pos, float size)
        {
            var s = F.Panel(parent, "Sparkle", new Color(1f, 0.95f, 0.82f, 0.9f));
            s.sprite = F.ResSprite("Reward/box_sparkle"); s.raycastTarget = false;
            F.Anchor(s.rectTransform, new Vector2(1f, 1f), new Vector2(size, size), pos);
            s.gameObject.AddComponent<Twinkle>();
        }

        /// <summary>보상 상자 그림 (몸통 + 열린 입구 빛 + 뚜껑). 세 장 모두 같은 크기로 겹쳐요.</summary>
        internal static void BuildChest(RectTransform box)
        {
            foreach (var name in new[] { "base", "inner", "lid" })
            {
                var img = F.Panel(box, name == "base" ? "Body" : name == "inner" ? "Inner" : "Lid", Color.white);
                img.sprite = F.ResSprite("Reward/box_" + name);
                img.preserveAspect = true;
                img.raycastTarget = false;
                F.Stretch(img.rectTransform);
                if (name == "inner") img.gameObject.SetActive(false); // 열릴 때만
            }
        }

        private static void SectionTitle(Transform c, string title, string eng)
        {
            F.Size(F.Rect(c, "Gap"), 16);
            var row = F.HRow(c, 60, 0, false);
            F.Size(F.Label(row.transform, title, 40, F.TextPrimary, TextAnchor.MiddleLeft, W.Bold), -1, 400);
            F.Spacer(row.transform);
            F.Size(F.Label(row.transform, F.Spaced(eng), 22, F.TextMuted, TextAnchor.MiddleRight, W.Semi), -1, 400);
        }

        private void ScheduleCard(Transform c, PlayerData d)
        {
            var card = F.GlassCard(c, 50, 30);
            var draft = new SleepSchedule(_bedMin / 60, _bedMin % 60, _wakeMin / 60, _wakeMin % 60);
            var dur = draft.Duration;

            // 24시간 원형 그래프
            var holder = F.Rect(card, "RingHolder");
            F.Size(holder, 560);
            var ring = F.Rect(holder, "Ring");
            F.Anchor(ring, new Vector2(0.5f, 0.5f), new Vector2(520, 520), Vector2.zero);
            ring.pivot = new Vector2(0.5f, 0.5f);
            var track = F.Panel(ring, "Track", new Color(1, 1, 1, 0.08f));
            track.sprite = F.RingSprite; track.raycastTarget = false;
            F.Stretch(track.rectTransform);
            var arc = F.Panel(ring, "Arc", draft.IsValid ? F.Lavender : F.Rose);
            arc.sprite = F.RingSprite; arc.raycastTarget = false;
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Top;
            arc.fillClockwise = true;
            arc.fillAmount = (float)(dur.TotalMinutes / 1440.0);
            F.Stretch(arc.rectTransform);
            float bedAngle = _bedMin / 1440f * 360f;
            arc.rectTransform.localRotation = Quaternion.Euler(0, 0, -bedAngle);

            // 눈금 (0, 6, 12, 18시)
            for (int hr = 0; hr < 24; hr += 6)
            {
                float a = hr / 24f * Mathf.PI * 2f;
                var tick = F.Label(ring, hr.ToString(), 24, F.TextMuted, TextAnchor.MiddleCenter);
                F.Anchor(tick.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(60, 40), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 200f);
                tick.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            // 달(취침)과 해(기상) 점
            Dot(ring, _bedMin, F.Gold, 34);
            Dot(ring, _wakeMin, Color.white, 24);

            var center = F.Rect(ring, "Center");
            F.Anchor(center, new Vector2(0.5f, 0.5f), new Vector2(340, 220), Vector2.zero);
            center.pivot = new Vector2(0.5f, 0.5f);
            F.VList(center, 0).childAlignment = TextAnchor.MiddleCenter;
            F.Size(F.Label(center, F.Spaced("TONIGHT"), 22, F.TextMuted, TextAnchor.MiddleCenter, W.Semi), 36);
            string durText = dur.Minutes == 0 ? $"{(int)dur.TotalHours}시간" : $"{(int)dur.TotalHours}시간 {dur.Minutes}분";
            F.Size(F.Label(center, durText, dur.Minutes == 0 ? 84 : 64, F.TextPrimary, TextAnchor.MiddleCenter, W.Light), 110);
            F.Size(F.Label(center, $"{SleepSchedule.Format(_bedMin / 60, _bedMin % 60)}  →  {SleepSchedule.Format(_wakeMin / 60, _wakeMin % 60)}",
                28, F.TextSecondary, TextAnchor.MiddleCenter), 44);

            // 취침 / 기상 조절
            var tiles = F.HRow(card, 250, 24);
            TimeTile(tiles.transform, "취침", () => _bedMin, v => _bedMin = v);
            TimeTile(tiles.transform, "기상", () => _wakeMin, v => _wakeMin = v);

            if (!draft.IsValid)
                F.Size(F.Label(card, draft.ValidationMessage, 30, F.Rose, TextAnchor.MiddleCenter), 50);

            bool dirty = _bedMin != d.bedHour * 60 + d.bedMinute || _wakeMin != d.wakeHour * 60 + d.wakeMinute;
            if (dirty)
            {
                var save = F.Button(card, draft.IsValid ? "이 시간으로 저장" : "저장할 수 없어요",
                    draft.IsValid ? (UnityEngine.Events.UnityAction)(() => _app.TrySetSchedule(draft)) : null,
                    draft.IsValid ? F.ButtonStyle.Primary : F.ButtonStyle.Glass, 36, F.PillRadius);
                F.Size(save, 120);
            }
        }

        private static void Dot(RectTransform ring, int minutes, Color color, float size)
        {
            float a = minutes / 1440f * Mathf.PI * 2f;
            var dot = F.Circle(ring, "Dot", color, size);
            F.Anchor(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size, size), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 249f);
            dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        private void TimeTile(Transform parent, string label, Func<int> get, Action<int> set)
        {
            var tile = F.MakeRounded(F.Panel(parent, "Tile:" + label, new Color(1, 1, 1, 0.05f)), 40f);
            F.AddOutline(tile, 40f);
            var v = F.VList(tile, 6, 30);
            v.childAlignment = TextAnchor.MiddleCenter;
            F.Size(F.Label(tile.transform, label, 28, F.TextSecondary, TextAnchor.MiddleCenter), 40);
            int m = get();
            F.Size(F.Label(tile.transform, SleepSchedule.Format(m / 60, m % 60), 68, F.TextPrimary, TextAnchor.MiddleCenter, W.Light), 84);
            var row = F.HRow(tile.transform, 76, 20, false);
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = false;
            RoundIcon(row.transform, "−", () => { set(Wrap(get() - 30)); RefreshAll(); });
            RoundIcon(row.transform, "+", () => { set(Wrap(get() + 30)); RefreshAll(); });
        }

        private static void RoundIcon(Transform parent, string glyph, UnityEngine.Events.UnityAction onClick)
        {
            var b = F.Panel(parent, "Icon" + glyph, F.GlassStrong);
            b.sprite = F.CircleSprite;
            b.rectTransform.sizeDelta = new Vector2(76, 76);
            var btn = b.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var t = F.Label(b.transform, glyph, 40, F.TextPrimary, TextAnchor.MiddleCenter, W.Light);
            F.Stretch(t.rectTransform, 0, 0, 0, 4);
        }

        private static int Wrap(int minutes) => ((minutes % 1440) + 1440) % 1440;

        /// <summary>연속 성공 카드: 7칸 중 지금까지 채운 칸, 3일째(동물)와 7일째(달빛 랜턴)는 금빛 표시</summary>
        private static void StreakCard(Transform c, PlayerData d, DateTime now)
        {
            string today = SleepRules.RewardDayKey(now), yesterday = SleepRules.RewardDayKey(now.AddDays(-1));
            int streak = d.lastSuccessDay == today || d.lastSuccessDay == yesterday ? d.streak : 0;
            int inCycle = streak <= 0 ? 0 : (streak - 1) % RewardCalculator.StreakSoulDay + 1;

            var card = F.GlassCard(c, 44, 22);
            var head = F.HRow(card, 56, 0, false);
            F.Size(F.Label(head.transform, streak > 0 ? $"연속 {streak}일째" : "연속 기록", 38, F.TextPrimary, TextAnchor.MiddleLeft, W.Semi), -1, 400);
            F.Spacer(head.transform);
            F.Size(F.Label(head.transform, F.Spaced("STREAK"), 22, F.TextMuted, TextAnchor.MiddleRight, W.Semi), -1, 200);

            var row = F.HRow(card, 120, 0);
            for (int i = 1; i <= RewardCalculator.StreakSoulDay; i++)
            {
                bool done = i <= inCycle;
                bool special = i == RewardCalculator.StreakMaterialDay || i == RewardCalculator.StreakSoulDay;
                var cell = F.Rect(row.transform, "Day" + i);
                var dot = F.Circle(cell, "Dot", done ? (special ? F.Gold : F.Lavender) : new Color(1, 1, 1, 0.08f), 64);
                F.Anchor(dot.rectTransform, new Vector2(0.5f, 1f), new Vector2(64, 64), Vector2.zero);
                if (special && !done)
                {
                    var ring = F.Panel(dot.transform, "Ring", F.WithAlpha(F.Gold, 0.8f));
                    ring.sprite = F.RingSprite; ring.raycastTarget = false;
                    F.Stretch(ring.rectTransform);
                }
                var num = F.Label(dot.transform, i.ToString(), 26, done ? (special ? F.TextOnGold : Color.white) : F.TextMuted, TextAnchor.MiddleCenter, W.Semi);
                F.Stretch(num.rectTransform);
                string cap = i == RewardCalculator.StreakMaterialDay ? "재료" : i == RewardCalculator.StreakSoulDay ? "영혼" : "";
                if (cap != "")
                {
                    var l = F.Label(cell, cap, 22, F.Gold, TextAnchor.MiddleCenter, W.Semi);
                    F.Anchor(l.rectTransform, new Vector2(0.5f, 0f), new Vector2(100, 40), Vector2.zero);
                }
            }
            F.Size(F.Label(card, streak < RewardCalculator.StreakLanternDay
                ? $"3일째 재료, 7일째 영혼 · 30일 연속이면 달빛 랜턴 (앞으로 {RewardCalculator.StreakLanternDay - streak}일)"
                : "3일째 재료, 7일째 영혼 · 30일마다 달빛 랜턴", 28, F.TextMuted), 44);
        }

        private void AutoLockCard(Transform c, PlayerData d)
        {
            var card = F.MakeRounded(F.Panel(c, "AutoLock", F.Glass), F.CardRadius);
            F.AddOutline(card, F.CardRadius);
            F.Size(card, 170);
            var row = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(50, 44, 0, 0);
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = false; row.childForceExpandHeight = false;
            var texts = F.Rect(card.transform, "Texts");
            F.VList(texts, 4).childAlignment = TextAnchor.MiddleLeft;
            F.Size(texts, -1, -1, 1);
            F.Size(F.Label(texts, "자동 잠금", 38, F.TextPrimary, TextAnchor.MiddleLeft, W.Semi), 50);
            F.Size(F.Label(texts, d.scheduleEnabled ? "매일 취침 시각에 시작돼요" : "꺼져 있어요. 켜야 재료를 모을 수 있어요", 28, F.TextMuted), 40);
            Switch(card.transform, d.scheduleEnabled, () => _app.SetScheduleEnabled(!d.scheduleEnabled));
        }

        /// <param name="height">스위치 높이 (폭은 높이의 1.65배)</param>
        internal static void Switch(Transform parent, bool on, UnityEngine.Events.UnityAction onClick, float height = 84f)
        {
            float w = Mathf.Round(height * 1.65f), pad = Mathf.Max(4f, height * 0.08f), k = height - pad * 2f;
            var track = F.MakeRounded(F.Panel(parent, "Switch", on ? F.Lavender : new Color(1, 1, 1, 0.14f)), height / 2f);
            F.Size(track, height, w);
            track.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            var knob = F.Circle(track.transform, "Knob", Color.white, k);
            F.Anchor(knob.rectTransform, new Vector2(on ? 1f : 0f, 0.5f), new Vector2(k, k), new Vector2(on ? -pad : pad, 0));
            knob.rectTransform.pivot = new Vector2(on ? 1f : 0f, 0.5f);
        }

        private static Color MaterialColor(string id)
        {
            switch (id)
            {
                case MaterialIds.Wood: return F.Hex("D9A273");
                case MaterialIds.Stone: return F.Hex("B9BCD6");
                case MaterialIds.Leaf: return F.Hex("8FD6A4");
                case MaterialIds.Petal: return F.Hex("F6A9C8");
                case MaterialIds.Pinecone: return F.Hex("B57A4A");
                case MaterialIds.Moonshard: return F.Gold;
                case MaterialIds.Soul: return F.Hex("A9E4FF");
                default: return F.LavenderSoft;
            }
        }

        private static void MaterialTiles(Transform c, PlayerData d)
        {
            // 재료 7종: 4칸씩 두 줄
            var grid = F.Rect(c, "MatGrid");
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2((1080 - Side * 2 - 20 * 3) / 4f, 230);
            g.spacing = new Vector2(20, 20);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 4;
            int rows = (MaterialIds.All.Length + 3) / 4;
            F.Size(grid, rows * 230 + (rows - 1) * 20);
            foreach (var id in MaterialIds.All)
            {
                var tile = F.MakeRounded(F.Panel(grid, "Mat:" + id, F.Glass), 40f);
                F.AddOutline(tile, 40f);
                var v = F.VList(tile, 4, 24);
                v.childAlignment = TextAnchor.MiddleCenter;
                var orbHolder = F.Rect(tile.transform, "Orb");
                F.Size(orbHolder, 100);
                if (F.MaterialIcon(id) != null)
                {
                    var ic = F.Icon(orbHolder, id, 96);
                    F.Anchor(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(96, 96), Vector2.zero);
                    ic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                }
                else Orb(orbHolder, MaterialColor(id), 72);
                F.Size(F.Label(tile.transform, Inventory.Get(d.materials, id).ToString(), 44, F.TextPrimary, TextAnchor.MiddleCenter, W.Bold), 56);
                F.Size(F.Label(tile.transform, MaterialIds.DisplayName(id), 26, F.TextMuted, TextAnchor.MiddleCenter), 36);
            }
        }

        /// <summary>재료 구슬: 바깥 은은한 빛 + 본체 + 왼쪽 위 하이라이트</summary>
        private static void Orb(Transform parent, Color color, float size)
        {
            var halo = F.Circle(parent, "Halo", F.WithAlpha(color, 0.18f), size * 1.25f);
            F.Anchor(halo.rectTransform, new Vector2(0.5f, 0.5f), Vector2.one * size * 1.25f, Vector2.zero);
            halo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var body = F.Circle(parent, "Body", color, size * 0.8f);
            F.Anchor(body.rectTransform, new Vector2(0.5f, 0.5f), Vector2.one * size * 0.8f, Vector2.zero);
            body.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var hi = F.Circle(body.transform, "Hi", new Color(1, 1, 1, 0.45f), size * 0.24f);
            F.Anchor(hi.rectTransform, new Vector2(0.5f, 0.5f), Vector2.one * size * 0.24f, new Vector2(-size * 0.14f, size * 0.14f));
            hi.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void HistoryCard(Transform c, PlayerData d)
        {
            var card = F.GlassCard(c, 44, 0);
            if (d.sleepLog.Count == 0)
            {
                F.Size(F.Label(card, "첫 밤을 기다리고 있어요", 32, F.TextMuted, TextAnchor.MiddleCenter), 80);
                return;
            }
            string[] days = { "일", "월", "화", "수", "목", "금", "토" };
            for (int i = d.sleepLog.Count - 1, n = 0; i >= 0 && n < 5; i--, n++)
            {
                var e = d.sleepLog[i];
                var s = new DateTime(e.startTicks); var en = new DateTime(e.endTicks);
                if (n > 0) F.Size(F.Panel(card, "Divider", new Color(1, 1, 1, 0.06f)), 2);
                var row = F.HRow(card, 96, 16, false);
                F.Size(F.Label(row.transform, $"{s.Month}.{s.Day} {days[(int)s.DayOfWeek]}", 32, F.TextPrimary, TextAnchor.MiddleLeft, W.Semi), -1, 200);
                F.Size(F.Label(row.transform, $"{s:HH:mm} – {en:HH:mm}", 30, F.TextSecondary), -1, 300);
                F.Spacer(row.transform);
                string result; Color col;
                if (!e.success) { result = "포기"; col = F.Rose; }
                else if (e.rewarded) { result = "보상 받음"; col = F.Gold; }
                else { result = "성공"; col = F.LavenderSoft; }
                Pill(row.transform, result, col);
            }
        }

        private static void Pill(Transform parent, string text, Color color)
        {
            var p = F.MakeRounded(F.Panel(parent, "Pill", F.WithAlpha(color, 0.14f)), F.PillRadius);
            p.raycastTarget = false;
            var h = p.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(24, 24, 0, 0);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            var le = F.Size(p, 56);
            le.preferredHeight = 56;
            var t = F.Label(p.transform, text, 26, color, TextAnchor.MiddleCenter, W.Semi);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            p.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var wrap = p.rectTransform.parent.GetComponent<HorizontalLayoutGroup>();
            if (wrap != null) wrap.childForceExpandHeight = false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>테스트 도구 (출시 빌드에서는 안 보임). 평소엔 접혀 있어요.</summary>
        private void DevTools(Transform c)
        {
            var toggle = F.Button(c, _devOpen ? "개발자 도구 접기" : "개발자 도구", () => { _devOpen = !_devOpen; RefreshAll(); }, F.ButtonStyle.Ghost, 28);
            F.Size(toggle, 80);
            if (!_devOpen) return;
            var card = F.GlassCard(c, 40, 16, new Color(0, 0, 0, 0.18f));
            _debugClock = F.Label(card, "", 28, F.TextMuted, TextAnchor.MiddleCenter);
            F.Size(_debugClock, 44);
            var r1 = F.HRow(card, 96, 14);
            F.Button(r1.transform, "잠금 시각으로", _app.DebugJumpToBedtime, F.ButtonStyle.Glass, 30, 34);
            F.Button(r1.transform, "+1시간", () => _app.DebugAdvance(TimeSpan.FromHours(1)), F.ButtonStyle.Glass, 30, 34);
            var r2 = F.HRow(card, 96, 14);
            F.Button(r2.transform, "재료 +10", DebugGiveMaterials, F.ButtonStyle.Glass, 30, 34);
            F.Button(r2.transform, "상자 +1", () => { _app.DebugAddBox(); RefreshAll(); }, F.ButtonStyle.Glass, 30, 34);
            var reset = F.Button(r2.transform, "데이터 초기화", () => { _app.DebugResetAll(); LoadDraftFromData(); RefreshAll(); }, F.ButtonStyle.Glass, 30, 34);
            reset.GetComponentInChildren<Text>().color = F.Rose;
        }
#endif

        private void DebugGiveMaterials()
        {
            foreach (var id in MaterialIds.All) Inventory.Add(_app.Data.materials, id, 10);
            _app.Save(); _app.NotifyChanged();
        }

        // ---------- 제작 ----------
        private void BuildCraft()
        {
            var c = _craftContent;
            F.Clear(c);
            var d = _app.Data;

            F.Size(F.Rect(c, "Gap"), 20);
            F.Size(F.Label(c, F.Spaced("WORKSHOP"), 26, F.Gold, TextAnchor.MiddleLeft, W.Semi), 40);
            F.Size(F.Label(c, "제작", 76, F.TextPrimary, TextAnchor.MiddleLeft, W.Bold), 100);
            F.Size(F.Label(c, "자연은 재료로 만들고, 동물은 영혼과 좋아하는 것으로 불러와요", 28, F.TextMuted), 44);

            // 가진 재료 (작은 칩)
            // 7종이라 두 줄로 (작은 칩: 아이콘 + 개수)
            var mats = F.Rect(c, "Mats");
            var mg = mats.gameObject.AddComponent<GridLayoutGroup>();
            mg.cellSize = new Vector2((1080 - Side * 2 - 14 * 3) / 4f, 64);
            mg.spacing = new Vector2(14, 14);
            mg.constraint = GridLayoutGroup.Constraint.FixedColumnCount; mg.constraintCount = 4;
            mg.childAlignment = TextAnchor.UpperLeft;
            F.Size(mats, 64 * 2 + 14);
            foreach (var id in MaterialIds.All) MaterialChip(mats, id, Inventory.Get(d.materials, id), false, small: true);

            // 검색
            F.Size(F.Rect(c, "Gap"), 6);
            SearchBar(c);

            // 자연 만들기 / 동물 부르기
            var seg = F.MakeRounded(F.Panel(c, "Segment", new Color(1, 1, 1, 0.06f)), F.PillRadius);
            F.AddOutline(seg, 50f);
            F.Size(seg, 100);
            var sh = seg.gameObject.AddComponent<HorizontalLayoutGroup>();
            sh.padding = new RectOffset(8, 8, 8, 8); sh.spacing = 6;
            sh.childControlWidth = sh.childControlHeight = sh.childForceExpandWidth = sh.childForceExpandHeight = true;
            string[] names = { "자연 만들기", "동물 부르기" };
            for (int i = 0; i < 2; i++)
            {
                var f = (CraftFilter)i;
                bool on = _filter == f;
                var b = F.Button(seg.transform, names[i], () => { _filter = f; RefreshAll(); }, on ? F.ButtonStyle.Primary : F.ButtonStyle.Ghost, 32, F.PillRadius);
                b.GetComponentInChildren<Text>().color = on ? Color.white : F.TextSecondary;
            }

            // 검색 결과 (검색어가 바뀌면 이 부분만 다시 그려요 → 입력 중 키보드가 닫히지 않게)
            _craftResults = F.Rect(c, "Results");
            var rv = F.VList(_craftResults, 30);
            rv.childControlHeight = true;
            _craftResults.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            BuildCraftResults();
        }

        private string _search = "";
        private RectTransform _craftResults;

        private bool MatchesSearch(Recipe r)
        {
            var q = (_search ?? "").Trim();
            if (q.Length == 0) return true;
            if (r.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (var e in r.Cost) if (MaterialIds.DisplayName(e.id).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true; // "영혼"으로 찾으면 영혼이 드는 것
            if ((q == "동물" && CraftingDatabase.IsAnimal(r.ItemId)) || (q == "자연" && !CraftingDatabase.IsAnimal(r.ItemId) && r.Cost.Length > 0)) return true;
            return false;
        }

        private void BuildCraftResults()
        {
            var c = _craftResults;
            if (c == null) return;
            F.Clear(c);
            var d = _app.Data;
            int shown = 0;

            // 2열 카드
            var grid = F.Rect(c, "Grid");
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2((1080 - Side * 2 - 28) / 2f, 640);
            g.spacing = new Vector2(28, 28);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            bool searching = !string.IsNullOrEmpty((_search ?? "").Trim()); // 검색 중엔 자연/동물 모두에서 찾아요
            foreach (var r in CraftingDatabase.All)
            {
                bool animal = CraftingDatabase.IsAnimal(r);
                if (!searching && _filter == CraftFilter.Nature && animal) continue;
                if (!searching && _filter == CraftFilter.Animal && !animal) continue;
                if (!MatchesSearch(r)) continue;
                CraftCard(grid, d, r);
                shown++;
            }
            if (shown == 0) Destroy(grid.gameObject);

            // 특별 아이템 (제작 불가: 유료 / 잠으로만)
            {
                var specials = new System.Collections.Generic.List<(string id, string desc, string btn, UnityEngine.Events.UnityAction buy, string tag)>
                {
                    (SpecialItems.Totem, "섬에 두면 잠금에 성공한 아침, 동물이 놀러 올 수 있어요",
                        $"구매 · {_app.Purchases.PriceText(SpecialItems.Totem)}", () => _app.Buy(SpecialItems.Totem), "SLEEP ONLY"),
                    (SpecialItems.MoonLantern, "30일 연속으로 잠금을 지키면 받을 수 있어요", null, null, "SLEEP ONLY"),
                    (SpecialItems.WhiteTiger, "재료 상자에서 아주 드물게(0.005%) 나오는 전설 동물이에요", null, null, "LEGENDARY"),
                };
                // 토템·랜턴은 자연 쪽, 백호는 동물 쪽
                if (!searching) specials.RemoveAll(x => CraftingDatabase.IsAnimal(x.id) != (_filter == CraftFilter.Animal));
                specials.RemoveAll(x => !MatchesSearch(CraftingDatabase.Find(x.id)));
                if (specials.Count > 0) SectionTitle(c, "특별 아이템", "SPECIAL");
                foreach (var x in specials) { SpecialCard(c, d, x.id, x.desc, x.btn, x.buy, x.tag); shown++; }
            }

            if (shown == 0)
            {
                F.Size(F.Rect(c, "Gap"), 60);
                F.Size(F.Label(c, $"'{_search.Trim()}'에 맞는 아이템이 없어요", 34, F.TextSecondary, TextAnchor.MiddleCenter, W.Semi), 60);
                F.Size(F.Label(c, "이름이나 재료 이름으로 찾아보세요 (예: 사슴, 영혼)", 28, F.TextMuted, TextAnchor.MiddleCenter), 50);
            }
        }

        /// <summary>제작 탭 검색창: 이름 또는 재료 이름으로 찾기</summary>
        private void SearchBar(Transform c)
        {
            var box = F.MakeRounded(F.Panel(c, "Search", new Color(1, 1, 1, 0.06f)), F.PillRadius);
            F.AddOutline(box, F.PillRadius);
            F.Size(box, 104);
            var icon = F.Panel(box.transform, "Icon", F.TextMuted);
            icon.sprite = F.ResSprite("Icons/ui_search"); icon.preserveAspect = true; icon.raycastTarget = false;
            F.Anchor(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(48, 48), new Vector2(40, 0));
            icon.rectTransform.pivot = new Vector2(0f, 0.5f);

            var textRt = F.Rect(box.transform, "Text");
            F.Stretch(textRt, 110, 110, 0, 0);
            var text = textRt.gameObject.AddComponent<Text>();
            text.font = F.FontFor(W.Regular); text.fontSize = 34; text.color = F.TextPrimary;
            text.alignment = TextAnchor.MiddleLeft; text.supportRichText = false;
            var phRt = F.Rect(box.transform, "Placeholder");
            F.Stretch(phRt, 110, 110, 0, 0);
            var ph = phRt.gameObject.AddComponent<Text>();
            ph.font = F.FontFor(W.Regular); ph.fontSize = 34; ph.color = F.WithAlpha(F.TextMuted, 0.8f);
            ph.alignment = TextAnchor.MiddleLeft; ph.text = "아이템 또는 재료 이름으로 검색";

            var input = box.gameObject.AddComponent<InputField>();
            input.textComponent = text;
            input.placeholder = ph;
            input.targetGraphic = box;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 20;
            input.caretColor = F.Gold;
            input.selectionColor = F.WithAlpha(F.Lavender, 0.4f);
            input.SetTextWithoutNotify(_search);

            var clear = Sheet.IconButton(box.transform, "ui_close", () => { input.text = ""; }, 64);
            var crt = (RectTransform)clear.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 0.5f); crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = new Vector2(-24, 0);
            clear.gameObject.SetActive(_search.Length > 0);

            input.onValueChanged.AddListener(v =>
            {
                _search = v;
                clear.gameObject.SetActive(v.Length > 0);
                BuildCraftResults();
            });
        }

        private void SpecialCard(Transform c, PlayerData d, string itemId, string desc, string buttonText, UnityEngine.Events.UnityAction onBuy, string tagText = "SLEEP ONLY")
        {
            var card = F.MakeRounded(F.Panel(c, "Special:" + itemId, F.Glass), 44f);
            F.AddOutline(card, 44f, F.WithAlpha(F.Gold, 0.35f));
            F.Size(card, 300);
            var h = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(24, 36, 24, 24); h.spacing = 28;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;

            var thumb = F.MakeRounded(F.Panel(card.transform, "Thumb", new Color(1, 1, 1, 0.05f)), 32f);
            F.Size(thumb, -1, 252);
            var tex = ItemThumbnails.Get(itemId);
            if (tex != null)
            {
                var img = F.Rect(thumb.transform, "Model");
                F.Stretch(img, 6, 6, 6, 6);
                var raw = img.gameObject.AddComponent<RawImage>();
                raw.texture = tex; raw.raycastTarget = false;
            }
            var col = F.Rect(card.transform, "Info");
            F.Size(col, -1, -1, 1);
            var v = F.VList(col, 6);
            v.childAlignment = TextAnchor.MiddleLeft;
            int owned = Inventory.Get(d.items, itemId);
            F.Size(F.Label(col, CraftingDatabase.DisplayName(itemId) + (owned > 0 ? $"  ·  보유 {owned}" : ""), 38, F.TextPrimary, TextAnchor.MiddleLeft, W.Semi), 54);
            F.Size(F.Label(col, desc, 27, F.TextMuted), 76);
            if (onBuy != null)
            {
                var b = F.Button(col, buttonText, onBuy, F.ButtonStyle.Gold, 30, F.PillRadius);
                F.Size(b, 84);
            }
            else
            {
                var tag = F.Label(col, F.Spaced(tagText), 22, F.Gold, TextAnchor.MiddleLeft, W.Semi);
                F.Size(tag, 40);
            }
        }

        private void CraftCard(Transform grid, PlayerData d, Recipe r)
        {
            int owned = Inventory.Get(d.items, r.ItemId);
            bool can = CraftingDatabase.CanCraft(d, r);

            var card = F.MakeRounded(F.Panel(grid, "Craft:" + r.ItemId, F.Glass), 44f);
            F.AddOutline(card, 44f);
            var v = F.VList(card, 10, 24);
            v.childAlignment = TextAnchor.UpperLeft;

            // 3D 미리보기
            var thumbBg = F.MakeRounded(F.Panel(card.transform, "Thumb", new Color(1, 1, 1, 0.05f)), 32f);
            F.Size(thumbBg, 300);
            var glow = F.Circle(thumbBg.transform, "Glow", F.WithAlpha(F.LavenderSoft, 0.12f), 240);
            F.Anchor(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(240, 240), new Vector2(0, -10));
            glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var tex = ItemThumbnails.Get(r.ItemId);
            if (tex != null)
            {
                var img = F.Rect(thumbBg.transform, "Model");
                F.Anchor(img, new Vector2(0.5f, 0.5f), new Vector2(290, 290), Vector2.zero);
                img.pivot = new Vector2(0.5f, 0.5f);
                var raw = img.gameObject.AddComponent<RawImage>();
                raw.texture = tex; raw.raycastTarget = false;
            }
            if (owned > 0)
            {
                var badge = F.MakeRounded(F.Panel(thumbBg.transform, "Owned", F.WithAlpha(F.Navy, 0.85f)), F.PillRadius);
                F.Anchor(badge.rectTransform, new Vector2(1f, 1f), new Vector2(120, 50), new Vector2(-16, -16));
                var bt = F.Label(badge.transform, $"보유 {owned}", 24, F.Gold, TextAnchor.MiddleCenter, W.Semi);
                F.Stretch(bt.rectTransform);
            }

            bool isAnimal = CraftingDatabase.IsAnimal(r);
            F.Size(F.Label(card.transform, r.DisplayName, 38, F.TextPrimary, TextAnchor.MiddleLeft, W.Semi), 56);
            if (isAnimal) F.Size(F.Label(card.transform, CraftingDatabase.AnimalLikes(r.ItemId), 24, F.TextMuted), 34);
            var costs = F.HRow(card.transform, 50, 10, false);
            foreach (var e in r.Cost)
                MaterialChip(costs.transform, e.id, e.count, Inventory.Get(d.materials, e.id) < e.count, small: true);

            var flex = F.Rect(card.transform, "Flex"); flex.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var btn = F.Button(card.transform, can ? (isAnimal ? "부르기" : "만들기") : "재료 부족", can ? (UnityEngine.Events.UnityAction)(() => _app.Craft(r.ItemId)) : null,
                can ? F.ButtonStyle.Primary : F.ButtonStyle.Glass, 32, F.PillRadius);
            if (!can) btn.GetComponentInChildren<Text>().color = F.TextMuted;
            F.Size(btn, 96);
        }

        /// <summary>재료 칩: 색 점 + 숫자 (부족하면 분홍)</summary>
        private static void MaterialChip(Transform parent, string id, int count, bool lacking, bool small = false)
        {
            var chip = F.MakeRounded(F.Panel(parent, "Chip:" + id, new Color(1, 1, 1, small ? 0.06f : 0.07f)), F.PillRadius);
            chip.raycastTarget = false;
            var h = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(small ? 14 : 20, small ? 18 : 24, 0, 0);
            h.spacing = small ? 8 : 12;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            if (parent.GetComponent<GridLayoutGroup>() == null) // 격자 안에서는 칸 크기를 따름
                chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (F.MaterialIcon(id) != null) F.Icon(chip.transform, id, small ? 36 : 42);
            else { var dot = F.Circle(chip.transform, "Dot", MaterialColor(id), small ? 20 : 24); F.Size(dot, small ? 20 : 24, small ? 20 : 24); }
            string text = small ? count.ToString() : $"{MaterialIds.DisplayName(id)} {count}";
            var t = F.Label(chip.transform, text, small ? 26 : 28, lacking ? F.Rose : F.TextPrimary, TextAnchor.MiddleCenter, W.Semi);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>왼쪽/오른쪽 돌리기: 아이콘만 있는 작은 네모 버튼</summary>
        private static void RotateButton(Transform row, string icon, UnityEngine.Events.UnityAction onClick)
        {
            var b = F.Button(row, "", onClick, F.ButtonStyle.Glass, 32, F.PillRadius);
            F.Size(b, -1, 110, 0);
            var img = F.Panel(b.transform, "Icon", F.TextPrimary);
            img.sprite = F.ResSprite("Icons/" + icon); img.preserveAspect = true; img.raycastTarget = false;
            F.Stretch(img.rectTransform, 30, 30, 26, 26);
        }

        // ---------- 내 숲 ----------
        private void BuildWorldTray()
        {
            var t = _worldTray;
            F.Clear(t);
            var world = _app.World;
            var d = _app.Data;

            if (world.HasVisitorSelection)
                _worldHint.text = $"{CraftingDatabase.DisplayName(d.visitorItemId)}가 꿈 토템을 보고 놀러 왔어요";
            else if (world.HasPending)
                _worldHint.text = $"{CraftingDatabase.DisplayName(world.PendingItemId)} · 다른 곳을 탭하면 옮겨져요";
            else if (world.HasSelection)
                _worldHint.text = $"{CraftingDatabase.DisplayName(world.SelectedPlacedItemId)}을(를) 골랐어요";
            else
                _worldHint.text = HasAnyItem(d) ? "가방의 아이템을 섬 위로 끌어다 놓아요" : "드래그로 돌려보고, 두 손가락으로 확대해요";

            // 놀러 온 동물을 골랐을 때: 재료를 내고 데려오기
            if (world.HasVisitorSelection && !string.IsNullOrEmpty(d.visitorItemId))
            {
                var vh = F.HRow(t, 50, 0, false);
                F.Size(F.Label(vh.transform, CraftingDatabase.DisplayName(d.visitorItemId) + " · 손님", 34, F.TextPrimary, TextAnchor.MiddleLeft, W.Bold), -1, 500);
                F.Spacer(vh.transform);
                F.Size(F.Label(vh.transform, F.Spaced("VISITOR"), 22, F.Gold, TextAnchor.MiddleRight, W.Semi), -1, 300);
                F.Size(F.Label(t, "다음 잠금이 시작되면 돌아가요. 재료를 주면 내 숲에 머물러요", 28, F.TextMuted), 44);
                var costRow = F.HRow(t, 56, 10, false);
                foreach (var e in RewardCalculator.AdoptCost)
                    MaterialChip(costRow.transform, e.id, e.count, Inventory.Get(d.materials, e.id) < e.count, small: false);
                var vr = F.HRow(t, 110, 14);
                F.Button(vr.transform, "닫기", world.Deselect, F.ButtonStyle.Glass, 32, F.PillRadius);
                bool can = RewardCalculator.CanAdopt(d);
                var adopt = F.Button(vr.transform, can ? "데려오기" : "재료 부족", can ? (UnityEngine.Events.UnityAction)AdoptVisitor : null,
                    can ? F.ButtonStyle.Gold : F.ButtonStyle.Glass, 32, F.PillRadius);
                if (!can) adopt.GetComponentInChildren<Text>().color = F.TextMuted;
                return;
            }

            // 배치 대기 / 물건 선택 중이면 가방 대신 버튼을 보여줘요
            if (world.HasPending || world.HasSelection)
            {
                bool pending = world.HasPending;
                string name = CraftingDatabase.DisplayName(pending ? world.PendingItemId : world.SelectedPlacedItemId);
                var ch = F.HRow(t, 50, 0, false);
                F.Size(F.Label(ch.transform, name, 34, F.TextPrimary, TextAnchor.MiddleLeft, W.Bold), -1, 500);
                F.Spacer(ch.transform);
                F.Size(F.Label(ch.transform, F.Spaced(pending ? "PLACING" : "SELECTED"), 22, F.Gold, TextAnchor.MiddleRight, W.Semi), -1, 300);
                var row = F.HRow(t, 110, 14, false); // 돌리기 버튼은 작게, 나머지는 남은 폭을 나눠 가짐
                if (pending)
                {
                    RotateButton(row.transform, "ui_rotate_left", world.RotatePendingLeft);
                    RotateButton(row.transform, "ui_rotate_right", world.RotatePendingRight);
                    var cancel = F.Button(row.transform, "취소", world.CancelPending, F.ButtonStyle.Glass, 32, F.PillRadius);
                    cancel.GetComponentInChildren<Text>().color = F.Rose;
                    F.Size(cancel, -1, -1, 1);
                    F.Size(F.Button(row.transform, "배치 확정", world.ConfirmPending, F.ButtonStyle.Primary, 32, F.PillRadius), -1, -1, 1.4f);
                }
                else
                {
                    RotateButton(row.transform, "ui_rotate_left", world.RotateSelectedLeft);
                    RotateButton(row.transform, "ui_rotate_right", world.RotateSelectedRight);
                    var rm = F.Button(row.transform, "가방에 넣기", world.RemoveSelected, F.ButtonStyle.Glass, 32, F.PillRadius);
                    rm.GetComponentInChildren<Text>().color = F.Rose;
                    F.Size(rm, -1, -1, 1.4f);
                    F.Size(F.Button(row.transform, "완료", world.Deselect, F.ButtonStyle.Primary, 32, F.PillRadius), -1, -1, 1);
                }
                return;
            }

            var head = F.HRow(t, 50, 0, false);
            F.Size(F.Label(head.transform, "가방", 34, F.TextPrimary, TextAnchor.MiddleLeft, W.Bold), -1, 300);
            F.Spacer(head.transform);
            F.Size(F.Label(head.transform, F.Spaced("BAG"), 22, F.TextMuted, TextAnchor.MiddleRight, W.Semi), -1, 200);

            var grid = F.Rect(t, "BagGrid");
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            float cell = (1080 - Side * 2 - 80 - 3 * 18) / 4f;
            g.cellSize = new Vector2(cell, cell + 10);
            g.spacing = new Vector2(18, 18);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 4;
            int shown = 0;
            foreach (var r in CraftingDatabase.Everything)
            {
                int n = Inventory.Get(d.items, r.ItemId);
                if (n <= 0) continue;
                bool selected = world.CurrentMode == ForestWorldView.Mode.Place && world.SelectedItemId == r.ItemId;
                var id = r.ItemId;
                var slot = BagSlot(grid, r, n, selected, () => ShowToast("아이템을 꾹 눌러 섬 위로 끌어다 놓아요"));
                var drag = slot.gameObject.AddComponent<BagDragSource>();
                drag.Begin = e => { world.BeginDrag(id); _worldHint.text = $"{r.DisplayName}을(를) 놓을 곳으로 끌어요  ·  빨간색이면 놓을 수 없어요"; };
                drag.Drag = e => world.UpdateDrag(e.position, IsOverUI(e));
                drag.End = e => { if (!world.EndDrag(e.position, IsOverUI(e))) RefreshAll(); };
                shown++;
            }
            if (shown == 0)
            {
                Destroy(grid.gameObject);
                F.Size(F.Label(t, "가방이 비었어요. 제작 탭에서 만들어 보세요", 30, F.TextMuted, TextAnchor.MiddleCenter), 100);
            }

        }

        /// <summary>끄는 손가락이 UI(가방, 탭 바) 위에 있는지 → 그 위에선 놓지 않음</summary>
        private static bool IsOverUI(UnityEngine.EventSystems.PointerEventData e)
        {
            var go = e.pointerCurrentRaycast.gameObject;
            return go != null && go.GetComponentInParent<Canvas>() != null;
        }

        private static Image BagSlot(Transform grid, Recipe r, int count, bool selected, UnityEngine.Events.UnityAction onClick)
        {
            var slot = F.MakeRounded(F.Panel(grid, "Bag:" + r.ItemId, selected ? F.WithAlpha(F.Gold, 0.22f) : new Color(1, 1, 1, 0.06f)), 32f);
            F.AddOutline(slot, 32f, selected ? F.Gold : F.GlassBorder);
            slot.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            var tex = ItemThumbnails.Get(r.ItemId);
            if (tex != null)
            {
                var img = F.Rect(slot.transform, "Model");
                img.anchorMin = new Vector2(0, 0.22f); img.anchorMax = Vector2.one;
                img.offsetMin = new Vector2(10, 0); img.offsetMax = new Vector2(-10, -6);
                var raw = img.gameObject.AddComponent<RawImage>();
                raw.texture = tex; raw.raycastTarget = false;
            }
            var name = F.Label(slot.transform, r.DisplayName, 22, F.TextSecondary, TextAnchor.MiddleCenter);
            var nrt = name.rectTransform;
            nrt.anchorMin = Vector2.zero; nrt.anchorMax = new Vector2(1, 0.24f); nrt.offsetMin = new Vector2(4, 6); nrt.offsetMax = new Vector2(-4, 0);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            var badge = F.Circle(slot.transform, "Count", selected ? F.Gold : F.Lavender, 46);
            F.Anchor(badge.rectTransform, new Vector2(1f, 1f), new Vector2(46, 46), new Vector2(-8, -8));
            var bt = F.Label(badge.transform, count.ToString(), 24, selected ? F.TextOnGold : Color.white, TextAnchor.MiddleCenter, W.Bold);
            F.Stretch(bt.rectTransform);
            return slot;
        }

        private void AdoptVisitor()
        {
            string name = CraftingDatabase.DisplayName(_app.Data.visitorItemId);
            if (!RewardCalculator.TryAdopt(_app.Data)) return;
            _app.World.Deselect();
            _app.World.Rebuild();
            _app.Save(); _app.NotifyChanged();
            ShowToast($"{name}가 이제 내 친구예요! 가방에서 섬에 놓아주세요");
        }

        private static bool HasAnyItem(PlayerData d)
        {
            foreach (var r in CraftingDatabase.Everything) if (Inventory.Get(d.items, r.ItemId) > 0) return true;
            return false;
        }

        // ---------- 안내 메시지 ----------
        private void ShowToast(string msg)
        {
            _toast.text = msg;
            _toastTimer = 2.8f;
            _toastGroup.alpha = 1;
        }
    }

    /// <summary>가방 칸을 끌기 시작/끄는 중/놓음 이벤트를 받아 전달</summary>
    public class BagDragSource : MonoBehaviour, UnityEngine.EventSystems.IBeginDragHandler,
        UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IEndDragHandler
    {
        public Action<UnityEngine.EventSystems.PointerEventData> Begin, Drag, End;
        public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e) => Begin?.Invoke(e);
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) => Drag?.Invoke(e);
        public void OnEndDrag(UnityEngine.EventSystems.PointerEventData e) => End?.Invoke(e);
    }

    /// <summary>천천히 떠오르는 움직임 (보상 상자). 크게 흔들지 않고 숨 쉬듯.</summary>
    public class Breathe : MonoBehaviour
    {
        private Vector2 _base;
        private void Start() { _base = ((RectTransform)transform).anchoredPosition; }
        private void Update()
        {
            float t = Time.unscaledTime;
            float s = 1f + Mathf.Sin(t * 1.6f) * 0.012f;
            transform.localScale = new Vector3(s, s, 1f);
            ((RectTransform)transform).anchoredPosition = _base + new Vector2(0, Mathf.Sin(t * 1.3f) * 7f);
        }
    }

    /// <summary>빛이 천천히 밝아졌다 어두워짐</summary>
    public class Pulse : MonoBehaviour
    {
        private Graphic _g; private float _a;
        private void Start() { _g = GetComponent<Graphic>(); if (_g != null) _a = _g.color.a; }
        private void Update()
        {
            if (_g == null) return;
            var c = _g.color; c.a = _a * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 1.3f)); _g.color = c;
        }
    }

    /// <summary>반짝임 (투명도와 크기가 깜빡)</summary>
    public class Twinkle : MonoBehaviour
    {
        private Graphic _g;
        private float _phase;
        private void Start() { _g = GetComponent<Graphic>(); _phase = UnityEngine.Random.value * 10f; }
        private void Update()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f + _phase);
            if (_g != null) { var c = _g.color; c.a = 0.25f + 0.75f * k; _g.color = c; }
            float s = 0.7f + 0.5f * k;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
