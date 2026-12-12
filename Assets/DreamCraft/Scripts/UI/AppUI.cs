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

        private void BuildLockScreen()
        {
            var canvas = UIFactory.CreateCanvas(transform, "LockCanvas", 100);
            var bg = UIFactory.Panel(canvas.transform, "LockScreen", UIFactory.NightTop);
            UIFactory.Stretch(bg.rectTransform);
            _lockScreen = bg.gameObject;
            UIFactory.Gradient(bg.transform, "NightSky", UIFactory.NightTop, UIFactory.NightBottom);
            AddStars(bg.transform);

            var safe = UIFactory.Stretch(UIFactory.Rect(bg.transform, "Safe"));
            safe.gameObject.AddComponent<SafeArea>();
            var col = UIFactory.Stretch(UIFactory.Rect(safe, "Column"), 60, 60, 160, 80);
            var v = UIFactory.VList(col, 30);
            v.childAlignment = TextAnchor.UpperCenter;

            // 달 (금색 원 + 겹친 원으로 초승달)
            var moonBox = UIFactory.Rect(col, "Moon");
            UIFactory.Size(moonBox, 170);
            var moon = UIFactory.Panel(moonBox, "MoonDisc", UIFactory.PointColor);
            moon.sprite = UIFactory.CircleSprite;
            moon.rectTransform.anchorMin = moon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            moon.rectTransform.sizeDelta = new Vector2(150, 150);
            var bite = UIFactory.Panel(moon.transform, "MoonBite", Color.Lerp(UIFactory.NightBottom, UIFactory.NightTop, 0.85f)); // 배경색과 맞춰 초승달처럼
            bite.sprite = UIFactory.CircleSprite;
            bite.rectTransform.anchorMin = bite.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            bite.rectTransform.sizeDelta = new Vector2(130, 130);
            bite.rectTransform.anchoredPosition = new Vector2(42, 28);
            var lockTitle = UIFactory.Label(col, "꿈나라 여행 중", 50, UIFactory.PointColor, TextAnchor.MiddleCenter);
            UIFactory.Size(lockTitle, 80);
            _lockUntil = UIFactory.Label(col, "", 56, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Size(_lockUntil, 100);
            _lockRemaining = UIFactory.Label(col, "", 96, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Size(_lockRemaining, 150);
            var info = UIFactory.Label(col, "끝까지 지키면 재료를 받을 수 있어요.\n폰은 내려놓고 푹 자요!", 38, UIFactory.MainLight, TextAnchor.MiddleCenter);
            UIFactory.Size(info, 140);

            var allowTitle = UIFactory.Label(col, "잠금 중에도 쓸 수 있는 앱", 34, UIFactory.SubSoft, TextAnchor.MiddleCenter);
            UIFactory.Size(allowTitle, 60);
            var row = UIFactory.HRow(col, 140);
            var nightBtn = UIFactory.Hex("4B4590");
            UIFactory.Button(row.transform, "전화", AllowedApps.OpenPhone, nightBtn);
            UIFactory.Button(row.transform, "문자", AllowedApps.OpenMessages, nightBtn);
            UIFactory.Button(row.transform, "알람", AllowedApps.OpenAlarm, nightBtn);

            var spacer = UIFactory.Rect(col, "Spacer");
            UIFactory.Size(spacer.GetComponent<RectTransform>(), 120);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var dbg = UIFactory.HRow(col, 100);
            var dbgColor = UIFactory.Hex("2C2860");
            UIFactory.Button(dbg.transform, "[테스트] +1시간", () => _app.DebugAdvance(TimeSpan.FromHours(1)), dbgColor, 32);
            UIFactory.Button(dbg.transform, "[테스트] +3시간", () => _app.DebugAdvance(TimeSpan.FromHours(3)), dbgColor, 32);
#endif
            var giveUp = UIFactory.Button(col, "잠금 포기하기", ShowGiveUpConfirm, UIFactory.Hex("5A3A6E"), 36);
            UIFactory.Size(giveUp, 110);
            _lockMethod = UIFactory.Label(col, "", 28, UIFactory.SubSoft, TextAnchor.MiddleCenter);
            UIFactory.Size(_lockMethod, 50);

            // 포기 확인창
            var dim = UIFactory.Panel(bg.transform, "Confirm", new Color(0.05f, 0.04f, 0.15f, 0.75f));
            UIFactory.Stretch(dim.rectTransform);
            _confirm = dim.gameObject;
            var box = UIFactory.CardBox(dim.transform);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(900, 560);
            var q = UIFactory.Label(box, "정말 포기할까요?", 50, UIFactory.TextDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Size(q, 100);
            var w = UIFactory.Label(box, "포기하면 오늘은 재료를 받을 수 없어요.", 38, UIFactory.TextSub, TextAnchor.MiddleCenter);
            UIFactory.Size(w, 120);
            var r = UIFactory.HRow(box, 130);
            UIFactory.Button(r.transform, "계속 잠그기", () => _confirm.SetActive(false), UIFactory.Primary);
            UIFactory.Button(r.transform, "포기하기", () => { _confirm.SetActive(false); _app.GiveUpLock(); }, UIFactory.Danger);
            _confirm.SetActive(false);
        }

        private void ShowGiveUpConfirm() => _confirm.SetActive(true);

        /// <summary>잠금 화면 밤하늘에 반짝이는 별</summary>
        private static void AddStars(Transform parent)
        {
            var rng = new System.Random(7);
            var layer = UIFactory.Stretch(UIFactory.Rect(parent, "Stars"));
            for (int i = 0; i < 40; i++)
            {
                var star = UIFactory.Panel(layer, "Star", new Color(1f, 0.97f, 0.85f, 0.35f + (float)rng.NextDouble() * 0.5f));
                star.sprite = UIFactory.CircleSprite;
                star.raycastTarget = false;
                var rt = star.rectTransform;
                float x = (float)rng.NextDouble(), y = 0.35f + (float)rng.NextDouble() * 0.65f;
                rt.anchorMin = rt.anchorMax = new Vector2(x, y);
                float size = 4f + (float)rng.NextDouble() * 8f;
                rt.sizeDelta = new Vector2(size, size);
            }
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
            if (!locked) _confirm.SetActive(false);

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
                if (shown % 3 == 0) row = UIFactory.HRow(t, 110, 12); // 한 줄에 3개씩
                bool selected = world.CurrentMode == ForestWorldView.Mode.Place && world.SelectedItemId == r.ItemId;
                var id = r.ItemId;
                UIFactory.Button(row.transform, $"{r.DisplayName} {n}", () => { world.SetMode(ForestWorldView.Mode.Place, id); RefreshAll(); },
                    selected ? UIFactory.PointColor : UIFactory.Primary, 32);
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
