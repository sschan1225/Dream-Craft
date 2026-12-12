using System;
using DreamCraft.Core;
using DreamCraft.Game;
using DreamCraft.Platform;
using DreamCraft.World;
using UnityEngine;
using UnityEngine.UI;

namespace DreamCraft.UI
{
    /// <summary>
    /// 화면 구성: 홈 / 제작 / 내 숲 (아래 탭) + 잠금 화면 + 안내 메시지.
    /// 모든 UI를 코드로 만들어서, 씬을 따로 편집하지 않아도 바로 실행돼요.
    /// </summary>
    public class AppUI : MonoBehaviour
    {
        private enum Tab { Home, Craft, World }

        private DreamCraftApp _app;
        private Tab _tab = Tab.Home;

        private RectTransform _homeContent, _craftContent;
        private GameObject _homeScreen, _craftScreen, _worldScreen;
        private RectTransform _worldTray;
        private Text _worldHint;
        private Button[] _tabButtons;
        private GameObject _menuBackground;
        private Canvas _mainCanvas;

        private GameObject _lockScreen;
        private Text _lockRemaining, _lockUntil, _lockMethod;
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
            var canvas = UIFactory.CreateCanvas(transform, "MainCanvas", 0);
            _mainCanvas = canvas;
            _menuBackground = UIFactory.Gradient(canvas.transform, "DreamyBackground", UIFactory.BgTop, UIFactory.BgBottom).gameObject;
            var safe = UIFactory.Rect(canvas.transform, "SafeArea");
            UIFactory.Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();

            const float tabH = 190f;
            var screens = UIFactory.Stretch(UIFactory.Rect(safe, "Screens"), 0, 0, 0, tabH);

            _homeContent = UIFactory.ScrollView(screens, UIFactory.Bg);
            _homeScreen = _homeContent.GetComponentInParent<ScrollRect>().gameObject;
            _craftContent = UIFactory.ScrollView(screens, UIFactory.Bg);
            _craftScreen = _craftContent.GetComponentInParent<ScrollRect>().gameObject;
            BuildWorldScreen(screens);

            // 아래 탭 바
            // 아래 탭 바: 밤하늘 남색의 떠 있는 둥근 바
            var bar = UIFactory.MakeRounded(UIFactory.Panel(safe, "TabBar", UIFactory.SubColor), 60f);
            UIFactory.AddSoftShadow(bar);
            bar.rectTransform.anchorMin = new Vector2(0, 0); bar.rectTransform.anchorMax = new Vector2(1, 0);
            bar.rectTransform.pivot = new Vector2(0.5f, 0);
            bar.rectTransform.sizeDelta = new Vector2(-60, tabH - 40);
            bar.rectTransform.anchoredPosition = new Vector2(0, 24);
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(16, 16, 16, 16); h.spacing = 12;
            h.childControlWidth = h.childControlHeight = h.childForceExpandWidth = h.childForceExpandHeight = true;
            _tabButtons = new[]
            {
                UIFactory.Button(bar.transform, "홈", () => SwitchTab(Tab.Home)),
                UIFactory.Button(bar.transform, "제작", () => SwitchTab(Tab.Craft)),
                UIFactory.Button(bar.transform, "내 숲", () => SwitchTab(Tab.World)),
            };

            BuildLockScreen();
            BuildToast();
        }

        private void BuildWorldScreen(Transform parent)
        {
            var root = UIFactory.Stretch(UIFactory.Rect(parent, "WorldScreen"));
            _worldScreen = root.gameObject;

            var hintBg = UIFactory.MakeRounded(UIFactory.Panel(root, "Hint", new Color(0.97f, 0.96f, 1f, 0.9f)), 50f);
            hintBg.rectTransform.anchorMin = new Vector2(0, 1); hintBg.rectTransform.anchorMax = new Vector2(1, 1);
            hintBg.rectTransform.pivot = new Vector2(0.5f, 1);
            hintBg.rectTransform.sizeDelta = new Vector2(-60, 120);
            hintBg.rectTransform.anchoredPosition = new Vector2(0, -24);
            _worldHint = UIFactory.Label(hintBg.transform, "", 34, UIFactory.TextDark, TextAnchor.MiddleCenter);
            UIFactory.Stretch(_worldHint.rectTransform, 20, 20, 10, 10);

            var trayBg = UIFactory.MakeRounded(UIFactory.Panel(root, "Tray", new Color(0.97f, 0.96f, 1f, 0.94f)), UIFactory.CardRadius);
            UIFactory.AddSoftShadow(trayBg);
            trayBg.rectTransform.anchorMin = new Vector2(0, 0); trayBg.rectTransform.anchorMax = new Vector2(1, 0);
            trayBg.rectTransform.pivot = new Vector2(0.5f, 0);
            trayBg.rectTransform.sizeDelta = new Vector2(-60, 330);
            trayBg.rectTransform.anchoredPosition = new Vector2(0, 12);
            UIFactory.VList(trayBg, 14, 28);
            trayBg.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; // 아이템 수에 맞게 높이 자동
            _worldTray = trayBg.rectTransform;
        }

        private const float GiveUpCountdownSeconds = 10f;
        private CanvasGroup _lockInfo, _lockBottom, _countdownGroup;
        private Text _countdownText;
        private float _countdown = -1f; // -1 = 카운트다운 아님

        /// <summary>
        /// 잠금 화면: 뒤로 내가 만든 숲(3D)이 밤하늘 아래 천천히 돌며 보이고,
        /// 위에는 남은 시간, 아래에는 허용 앱/포기 버튼.
        /// </summary>
        private void BuildLockScreen()
        {
            var canvas = UIFactory.CreateCanvas(transform, "LockCanvas", 100);
            var root = UIFactory.Panel(canvas.transform, "LockScreen", new Color(0, 0, 0, 0)); // 투명하지만 터치는 막음
            UIFactory.Stretch(root.rectTransform);
            _lockScreen = root.gameObject;

            var clear = new Color(UIFactory.NightTop.r, UIFactory.NightTop.g, UIFactory.NightTop.b, 0f);
            var shade = new Color(UIFactory.NightTop.r, UIFactory.NightTop.g, UIFactory.NightTop.b, 0.85f);
            var topShade = UIFactory.Gradient(root.transform, "TopShade", shade, clear).rectTransform;
            topShade.anchorMin = new Vector2(0, 0.55f); topShade.anchorMax = Vector2.one;
            var bottomShade = UIFactory.Gradient(root.transform, "BottomShade", clear, shade).rectTransform;
            bottomShade.anchorMin = Vector2.zero; bottomShade.anchorMax = new Vector2(1, 0.5f);

            var safe = UIFactory.Stretch(UIFactory.Rect(root.transform, "Safe"));
            safe.gameObject.AddComponent<SafeArea>();

            // ---- 위: 남은 시간 ----
            var top = UIFactory.Rect(safe, "Top");
            top.anchorMin = new Vector2(0, 1); top.anchorMax = new Vector2(1, 1); top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-120, 520); top.anchoredPosition = new Vector2(0, -60);
            UIFactory.VList(top, 6).childAlignment = TextAnchor.UpperCenter;
            _lockInfo = top.gameObject.AddComponent<CanvasGroup>();
            UIFactory.Size(UIFactory.Label(top, "꿈나라 여행 중", 46, UIFactory.PointColor, TextAnchor.MiddleCenter), 70);
            _lockUntil = UIFactory.Label(top, "", 44, Color.white, TextAnchor.MiddleCenter);
            UIFactory.Size(_lockUntil, 70);
            _lockRemaining = UIFactory.Label(top, "", 110, Color.white, TextAnchor.MiddleCenter);
            UIFactory.Size(_lockRemaining, 150);
            UIFactory.Size(UIFactory.Label(top, "끝까지 지키면 재료를 받을 수 있어요. 폰은 내려놓고 푹 자요!", 32, UIFactory.MainLight, TextAnchor.MiddleCenter), 100);

            // ---- 아래: 허용 앱 + 포기 ----
            var bottom = UIFactory.Rect(safe, "Bottom");
            bottom.anchorMin = Vector2.zero; bottom.anchorMax = new Vector2(1, 0); bottom.pivot = new Vector2(0.5f, 0);
            bottom.sizeDelta = new Vector2(-100, 640); bottom.anchoredPosition = new Vector2(0, 50);
            var bv = UIFactory.VList(bottom, 18);
            bv.childAlignment = TextAnchor.LowerCenter;
            _lockBottom = bottom.gameObject.AddComponent<CanvasGroup>();
            UIFactory.Size(UIFactory.Label(bottom, "잠금 중에도 쓸 수 있는 앱", 32, UIFactory.MainLight, TextAnchor.MiddleCenter), 50);
            var row = UIFactory.HRow(bottom, 130);
            var nightBtn = new Color(0.29f, 0.27f, 0.56f, 0.9f);
            UIFactory.Button(row.transform, "전화", AllowedApps.OpenPhone, nightBtn);
            UIFactory.Button(row.transform, "문자", AllowedApps.OpenMessages, nightBtn);
            UIFactory.Button(row.transform, "알람", AllowedApps.OpenAlarm, nightBtn);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var dbg = UIFactory.HRow(bottom, 90);
            var dbgColor = new Color(0.17f, 0.16f, 0.38f, 0.9f);
            UIFactory.Button(dbg.transform, "[테스트] +1시간", () => _app.DebugAdvance(TimeSpan.FromHours(1)), dbgColor, 30);
            UIFactory.Button(dbg.transform, "[테스트] +3시간", () => _app.DebugAdvance(TimeSpan.FromHours(3)), dbgColor, 30);
            UIFactory.Button(dbg.transform, "[테스트] 초기화", () => { ResetGiveUpUI(); _app.DebugResetAll(); LoadDraftFromData(); RefreshAll(); }, dbgColor, 30);
#endif
            var giveUp = UIFactory.Button(bottom, "잠금 포기하기", StartGiveUpCountdown, new Color(0.35f, 0.23f, 0.43f, 0.92f), 36);
            UIFactory.Size(giveUp, 110);
            _lockMethod = UIFactory.Label(bottom, "", 26, UIFactory.SubSoft, TextAnchor.MiddleCenter);
            UIFactory.Size(_lockMethod, 40);

            // ---- 포기 카운트다운 (10초 동안 내 숲 둘러보기) ----
            var cd = UIFactory.Stretch(UIFactory.Rect(safe, "Countdown"));
            _countdownGroup = cd.gameObject.AddComponent<CanvasGroup>();
            var cdTop = UIFactory.Rect(cd, "CdTop");
            cdTop.anchorMin = new Vector2(0, 1); cdTop.anchorMax = new Vector2(1, 1); cdTop.pivot = new Vector2(0.5f, 1);
            cdTop.sizeDelta = new Vector2(-120, 360); cdTop.anchoredPosition = new Vector2(0, -60);
            UIFactory.VList(cdTop, 4).childAlignment = TextAnchor.UpperCenter;
            _countdownText = UIFactory.Label(cdTop, "10", 150, UIFactory.PointColor, TextAnchor.MiddleCenter);
            UIFactory.Size(_countdownText, 190);
            UIFactory.Size(UIFactory.Label(cdTop, "포기하기 전에, 내가 만든 숲을 한 번 봐요", 36, Color.white, TextAnchor.MiddleCenter), 70);
            var keep = UIFactory.Button(cd, "계속 잠그기", CancelGiveUp, UIFactory.Primary, 42);
            var krt = (RectTransform)keep.transform;
            krt.anchorMin = new Vector2(0, 0); krt.anchorMax = new Vector2(1, 0); krt.pivot = new Vector2(0.5f, 0);
            krt.sizeDelta = new Vector2(-100, 130); krt.anchoredPosition = new Vector2(0, 80);

            // ---- 마지막 확인창 ----
            var dim = UIFactory.Panel(root.transform, "Confirm", new Color(0.05f, 0.04f, 0.15f, 0.6f));
            UIFactory.Stretch(dim.rectTransform);
            _confirm = dim.gameObject;
            var box = UIFactory.CardBox(dim.transform);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(900, 560);
            UIFactory.Size(UIFactory.Label(box, "정말 포기할까요?", 50, UIFactory.TextDark, TextAnchor.MiddleCenter), 100);
            UIFactory.Size(UIFactory.Label(box, "포기하면 오늘은 재료를 받을 수 없어요.", 38, UIFactory.TextSub, TextAnchor.MiddleCenter), 120);
            var r = UIFactory.HRow(box, 130);
            UIFactory.Button(r.transform, "계속 잠그기", CancelGiveUp, UIFactory.Primary);
            UIFactory.Button(r.transform, "포기하기", () => { ResetGiveUpUI(); _app.GiveUpLock(); }, UIFactory.Danger);

            ResetGiveUpUI();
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
            _confirm.SetActive(false);
            SetGroup(_lockInfo, true); SetGroup(_lockBottom, true); SetGroup(_countdownGroup, false);
        }

        private void UpdateCountdown()
        {
            if (_countdown < 0f) return;
            _countdown -= Time.unscaledDeltaTime;
            _countdownText.text = Mathf.CeilToInt(Mathf.Max(0f, _countdown)).ToString();
            if (_countdown <= 0f)
            {
                _countdown = -1f;
                SetGroup(_countdownGroup, false);
                _confirm.SetActive(true); // 10초가 끝나면 마지막 확인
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
            var canvas = UIFactory.CreateCanvas(transform, "ToastCanvas", 200);
            var safe = UIFactory.Stretch(UIFactory.Rect(canvas.transform, "Safe"));
            safe.gameObject.AddComponent<SafeArea>();
            var bg = UIFactory.MakeRounded(UIFactory.Panel(safe, "Toast", new Color(UIFactory.SubColor.r, UIFactory.SubColor.g, UIFactory.SubColor.b, 0.94f)), 60f);
            bg.raycastTarget = false;
            bg.rectTransform.anchorMin = new Vector2(0.5f, 1); bg.rectTransform.anchorMax = new Vector2(0.5f, 1);
            bg.rectTransform.pivot = new Vector2(0.5f, 1);
            bg.rectTransform.sizeDelta = new Vector2(960, 130);
            bg.rectTransform.anchoredPosition = new Vector2(0, -40);
            _toast = UIFactory.Label(bg.transform, "", 36, Color.white, TextAnchor.MiddleCenter);
            UIFactory.Stretch(_toast.rectTransform, 24, 24, 10, 10);
            _toastGroup = bg.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0; _toastGroup.blocksRaycasts = false;
        }

        // ================= 갱신 =================

        private void SwitchTab(Tab t)
        {
            _tab = t;
            if (t != Tab.World) _app.World.SetMode(ForestWorldView.Mode.View);
            RefreshAll();
        }

        private void RefreshAll()
        {
            bool locked = _app.Sleep.State == SleepState.Locked;
            _lockScreen.SetActive(locked);
            if (!locked && (_countdown >= 0f || _confirm.activeSelf)) ResetGiveUpUI();
            _mainCanvas.gameObject.SetActive(!locked); // 잠금 중엔 메뉴를 숨기고 숲만 보이게
            _app.World.SetLockedNight(locked);

            _homeScreen.SetActive(_tab == Tab.Home);
            _craftScreen.SetActive(_tab == Tab.Craft);
            _worldScreen.SetActive(_tab == Tab.World);
            _app.World.Controls.InputEnabled = _tab == Tab.World && !locked;
            _menuBackground.SetActive(_tab != Tab.World);
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                bool on = i == (int)_tab;
                _tabButtons[i].image.color = on ? UIFactory.MainColor : UIFactory.SubColor;
                _tabButtons[i].GetComponentInChildren<Text>().color = on ? Color.white : UIFactory.SubSoft;
            }

            if (_tab == Tab.Home) BuildHome();
            if (_tab == Tab.Craft) BuildCraft();
            if (_tab == Tab.World) BuildWorldTray();
            UpdateTimeTexts();
        }

        private void Update()
        {
            if (_toastTimer > 0)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                _toastGroup.alpha = Mathf.Clamp01(_toastTimer / 0.4f);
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
                _lockUntil.text = $"{_app.Sleep.LockEnd:HH:mm}까지";
                _lockRemaining.text = $"{(int)remain.TotalHours}:{remain.Minutes:00}:{remain.Seconds:00}";
                _lockMethod.text = "잠금 방식: " + _app.Lock.Name;
            }
            if (_statusText != null) _statusText.text = StatusLine(now);
            if (_debugClock != null) _debugClock.text = $"게임 시각: {now:MM/dd HH:mm:ss}" +
                (GameClock.DebugOffset != TimeSpan.Zero ? $" (실제보다 +{GameClock.DebugOffset.TotalHours:0.#}시간)" : "");
        }

        private string StatusLine(DateTime now)
        {
            var d = _app.Data;
            if (!d.scheduleEnabled) return "자동 잠금이 꺼져 있어요";
            if (!d.Schedule.IsValid) return d.Schedule.ValidationMessage;
            var next = d.Schedule.NextStartAfter(now);
            var left = next - now;
            string day = next.Date == now.Date ? "오늘" : "내일";
            return $"다음 잠금: {day} {next:HH:mm}  ({(int)left.TotalHours}시간 {left.Minutes}분 후)";
        }

        // ---------- 홈 ----------
        private void BuildHome()
        {
            var c = _homeContent;
            UIFactory.Clear(c);
            var d = _app.Data;

            var title = UIFactory.Label(c, "Dream Craft", 80, UIFactory.SubColor);
            UIFactory.Size(title, 110);
            var sub = UIFactory.Label(c, "오늘 밤도 꿈에서 재료를 모아요", 36, UIFactory.SubSoft);
            UIFactory.Size(sub, 50);
            _statusText = UIFactory.Label(c, "", 38, UIFactory.TextSub);
            UIFactory.Size(_statusText, 60);

            // 보상 카드
            if (d.pendingReward.HasValue)
            {
                var card = UIFactory.CardBox(c, UIFactory.Hex("FFF4DA"));
                UIFactory.Label(card, "잠금 성공! 보상이 도착했어요", 44, UIFactory.TextDark, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIFactory.Label(card, "끝까지 지킨 날만 받을 수 있는 재료 상자예요.", 34, UIFactory.TextSub);
                var b = UIFactory.Button(card, "보상 받기", _app.ClaimReward, UIFactory.PointColor, 46);
                UIFactory.Size(b, 130);
            }

            // 스케줄 카드
            {
                var card = UIFactory.CardBox(c);
                UIFactory.Label(card, "수면 스케줄", 44, UIFactory.TextDark, TextAnchor.MiddleLeft, FontStyle.Bold);
                TimeRow(card, "잠드는 시각", () => _bedMin, v => _bedMin = v);
                TimeRow(card, "일어나는 시각", () => _wakeMin, v => _wakeMin = v);
                var draft = new SleepSchedule(_bedMin / 60, _bedMin % 60, _wakeMin / 60, _wakeMin % 60);
                var dur = draft.Duration;
                UIFactory.Label(card, $"잠금 시간: {(int)dur.TotalHours}시간 {dur.Minutes}분" +
                    (draft.IsValid ? "" : "\n" + draft.ValidationMessage), 36, draft.IsValid ? UIFactory.TextSub : UIFactory.Danger);
                UIFactory.Label(card, "최소 5시간 · 하루 보상 1번 · 허용 앱: 전화, 문자, 알람", 30, UIFactory.TextSub);
                var row = UIFactory.HRow(card, 110);
                UIFactory.Button(row.transform, "저장", () => _app.TrySetSchedule(draft), draft.IsValid ? UIFactory.Primary : UIFactory.Muted);
                UIFactory.Button(row.transform, d.scheduleEnabled ? "자동 잠금: 켜짐" : "자동 잠금: 꺼짐",
                    () => _app.SetScheduleEnabled(!d.scheduleEnabled), d.scheduleEnabled ? UIFactory.SubColor : UIFactory.Muted, 34);
                bool dirty = _bedMin != d.bedHour * 60 + d.bedMinute || _wakeMin != d.wakeHour * 60 + d.wakeMinute;
                if (dirty) UIFactory.Label(card, "아직 저장하지 않았어요", 30, UIFactory.Danger);
            }

            // 재료 카드
            {
                var card = UIFactory.CardBox(c);
                UIFactory.Label(card, "내 재료", 44, UIFactory.TextDark, TextAnchor.MiddleLeft, FontStyle.Bold);
                foreach (var id in MaterialIds.All)
                    UIFactory.Label(card, $"{MaterialIds.DisplayName(id)}  {Inventory.Get(d.materials, id)}개", 38);
            }

            // 최근 기록
            {
                var card = UIFactory.CardBox(c);
                UIFactory.Label(card, "최근 수면 기록", 44, UIFactory.TextDark, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (d.sleepLog.Count == 0) UIFactory.Label(card, "아직 기록이 없어요", 34, UIFactory.TextSub);
                for (int i = d.sleepLog.Count - 1, n = 0; i >= 0 && n < 7; i--, n++)
                {
                    var e = d.sleepLog[i];
                    var s = new DateTime(e.startTicks); var en = new DateTime(e.endTicks);
                    string result = e.success ? (e.rewarded ? "성공 · 보상" : "성공 · 보상 없음") : "포기";
                    UIFactory.Label(card, $"{s:MM/dd HH:mm} ~ {en:HH:mm}   {result}", 34, e.success ? UIFactory.TextDark : UIFactory.Danger);
                }
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // 테스트 도구 (출시 빌드에서는 안 보임)
            {
                var card = UIFactory.CardBox(c, UIFactory.MainLight);
                UIFactory.Label(card, "테스트 도구 (개발용)", 40, UIFactory.TextDark, TextAnchor.MiddleLeft, FontStyle.Bold);
                _debugClock = UIFactory.Label(card, "", 32, UIFactory.TextSub);
                var r1 = UIFactory.HRow(card, 100);
                UIFactory.Button(r1.transform, "잠금 시각으로 이동", _app.DebugJumpToBedtime, UIFactory.Soft, 32);
                UIFactory.Button(r1.transform, "+1시간", () => _app.DebugAdvance(TimeSpan.FromHours(1)), UIFactory.Soft, 32);
                var r2 = UIFactory.HRow(card, 100);
                UIFactory.Button(r2.transform, "재료 치트 +10", DebugGiveMaterials, UIFactory.Soft, 32);
                UIFactory.Button(r2.transform, "데이터 초기화", () => { _app.DebugResetAll(); LoadDraftFromData(); RefreshAll(); }, UIFactory.Danger, 32);
            }
#endif
        }

        private void DebugGiveMaterials()
        {
            foreach (var id in MaterialIds.All) Inventory.Add(_app.Data.materials, id, 10);
            _app.Save(); _app.NotifyChanged();
        }

        private void TimeRow(Transform parent, string label, Func<int> get, Action<int> set)
        {
            var row = UIFactory.HRow(parent, 110, 12);
            var l = UIFactory.Label(row.transform, label, 36);
            UIFactory.Size(l, -1, 260);
            UIFactory.Button(row.transform, "-30분", () => { set(Wrap(get() - 30)); RefreshAll(); }, UIFactory.Soft, 32);
            var v = get();
            var t = UIFactory.Label(row.transform, SleepSchedule.Format(v / 60, v % 60), 48, UIFactory.TextDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Size(t, -1, 180);
            UIFactory.Button(row.transform, "+30분", () => { set(Wrap(get() + 30)); RefreshAll(); }, UIFactory.Soft, 32);
        }

        private static int Wrap(int minutes) => ((minutes % 1440) + 1440) % 1440;

        // ---------- 제작 ----------
        private void BuildCraft()
        {
            var c = _craftContent;
            UIFactory.Clear(c);
            var d = _app.Data;
            _statusText = null; _debugClock = null;

            var title = UIFactory.Label(c, "제작 · 숲 테마", 68, UIFactory.SubColor);
            UIFactory.Size(title, 100);
            var parts = new System.Collections.Generic.List<string>();
            foreach (var id in MaterialIds.All) parts.Add($"{MaterialIds.DisplayName(id)} {Inventory.Get(d.materials, id)}");
            UIFactory.Label(c, "가진 재료: " + string.Join(" · ", parts), 34, UIFactory.TextSub);

            foreach (var r in CraftingDatabase.All)
            {
                var card = UIFactory.CardBox(c);
                int owned = Inventory.Get(d.items, r.ItemId);
                UIFactory.Label(card, $"{r.DisplayName}" + (owned > 0 ? $"   (가방에 {owned}개)" : ""), 42, UIFactory.TextDark, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIFactory.Label(card, "필요: " + r.CostText(), 34, UIFactory.TextSub);
                bool can = CraftingDatabase.CanCraft(d, r);
                var b = UIFactory.Button(card, can ? "제작하기" : "재료 부족", () => _app.Craft(r.ItemId), can ? UIFactory.Primary : UIFactory.Muted, 38);
                UIFactory.Size(b, 100);
            }
        }

        // ---------- 내 숲 ----------
        private void BuildWorldTray()
        {
            _statusText = null; _debugClock = null;
            var t = _worldTray;
            UIFactory.Clear(t);
            var world = _app.World;
            var d = _app.Data;

            switch (world.CurrentMode)
            {
                case ForestWorldView.Mode.Place:
                    _worldHint.text = $"{CraftingDatabase.DisplayName(world.SelectedItemId)}: 땅을 탭해서 놓기 (방향 {world.PlaceRotation:0}°)";
                    break;
                case ForestWorldView.Mode.Remove:
                    _worldHint.text = "치우기: 물건을 탭하면 가방으로 돌아가요";
                    break;
                default:
                    _worldHint.text = "드래그로 돌려보고, 두 손가락으로 확대해보세요";
                    break;
            }

            var label = UIFactory.Label(t, "가방", 34, UIFactory.TextSub);
            UIFactory.Size(label, 44);
            HorizontalLayoutGroup row = null;
            int shown = 0;
            foreach (var r in CraftingDatabase.All)
            {
                int n = Inventory.Get(d.items, r.ItemId);
                if (n <= 0) continue;
                if (shown % 4 == 0) row = UIFactory.HRow(t, 100, 10); // 한 줄에 4개씩
                bool selected = world.CurrentMode == ForestWorldView.Mode.Place && world.SelectedItemId == r.ItemId;
                var id = r.ItemId;
                UIFactory.Button(row.transform, $"{r.DisplayName} {n}", () => { world.SetMode(ForestWorldView.Mode.Place, id); RefreshAll(); },
                    selected ? UIFactory.PointColor : UIFactory.Primary, 28);
                shown++;
            }
            if (shown == 0)
            {
                var empty = UIFactory.Label(t, "가방이 비었어요. '제작' 탭에서 만들어보세요", 32, UIFactory.TextSub);
                UIFactory.Size(empty, 110);
            }

            var tools = UIFactory.HRow(t, 100, 12);
            UIFactory.Button(tools.transform, "돌리기", () => { world.RotateNext(); RefreshAll(); }, UIFactory.Soft, 32);
            UIFactory.Button(tools.transform, "치우기", () => { world.SetMode(ForestWorldView.Mode.Remove); RefreshAll(); },
                world.CurrentMode == ForestWorldView.Mode.Remove ? UIFactory.Danger : UIFactory.Soft, 32);
            UIFactory.Button(tools.transform, "구경하기", () => { world.SetMode(ForestWorldView.Mode.View); RefreshAll(); }, UIFactory.Soft, 32);
        }

        // ---------- 안내 메시지 ----------
        private void ShowToast(string msg)
        {
            _toast.text = msg;
            _toastTimer = 2.8f;
            _toastGroup.alpha = 1;
        }
    }
}
