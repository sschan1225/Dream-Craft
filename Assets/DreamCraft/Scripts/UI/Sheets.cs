using System;
using DreamCraft.Core;
using DreamCraft.Game;
using UnityEngine;
using UnityEngine.UI;
using F = DreamCraft.UI.UIFactory;
using W = DreamCraft.UI.Weight;

namespace DreamCraft.UI
{
    /// <summary>
    /// 화면 전체를 덮는 시트 (우편함, 설정 공통 틀): 아래에서 살짝 올라오고, 오른쪽 위 X로 닫아요.
    /// </summary>
    public abstract class Sheet : MonoBehaviour
    {
        protected DreamCraftApp App;
        protected RectTransform Content;
        private CanvasGroup _group;
        private RectTransform _panel;
        private float _t;
        private bool _closing;

        protected abstract string Eyebrow { get; }
        protected abstract string Title { get; }
        protected abstract void BuildContent();
        protected virtual void BuildHeaderExtra(RectTransform header) { }

        protected static T Open<T>(Transform parent, DreamCraftApp app) where T : Sheet
        {
            if (FindFirstObjectByType<T>() != null) return null;
            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<T>();
            s.App = app;
            s.Build();
            return s;
        }

        private void Build()
        {
            var canvas = F.CreateCanvas(transform, "SheetCanvas", 140);
            _group = canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            var bg = F.Rect(canvas.transform, "Bg");
            F.Stretch(bg);
            var raw = bg.gameObject.AddComponent<RawImage>();
            raw.texture = F.BackgroundTexture;
            raw.raycastTarget = true; // 뒤 화면 터치 막기

            var safe = F.Stretch(F.Rect(canvas.transform, "Safe"));
            safe.gameObject.AddComponent<SafeArea>();
            _panel = F.Stretch(F.Rect(safe, "Panel"));

            // 머리: 작은 영문 + 제목 + 닫기
            var header = F.Rect(_panel, "Header");
            header.anchorMin = new Vector2(0, 1); header.anchorMax = new Vector2(1, 1); header.pivot = new Vector2(0.5f, 1);
            header.sizeDelta = new Vector2(-120, 200); header.anchoredPosition = new Vector2(0, -50);
            var eb = F.Label(header, F.Spaced(Eyebrow), 24, F.Gold, TextAnchor.MiddleLeft, W.Semi);
            F.Anchor(eb.rectTransform, new Vector2(0, 1), new Vector2(600, 40), new Vector2(0, -20));
            var title = F.Label(header, Title, 64, F.TextPrimary, TextAnchor.MiddleLeft, W.Bold);
            F.Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(700, 100), new Vector2(0, -64));
            var close = IconButton(header, "ui_close", Close);
            ((RectTransform)close.transform).anchorMin = ((RectTransform)close.transform).anchorMax = new Vector2(1, 1);
            ((RectTransform)close.transform).pivot = new Vector2(1, 1);
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0, -20);
            BuildHeaderExtra(header);

            var body = F.Rect(_panel, "Body");
            F.Stretch(body, 0, 0, 250, 0);
            Content = F.ScrollView(body, 60, 24, 120);
            var mask = Content.GetComponentInParent<RectMask2D>();
            if (mask != null) mask.softness = new Vector2Int(0, 36); // 스크롤 때 위쪽이 칼같이 잘리지 않게
            BuildContent();
        }

        /// <summary>둥근 유리 아이콘 버튼 (오른쪽 위 우편함/설정/닫기)</summary>
        internal static Button IconButton(Transform parent, string icon, UnityEngine.Events.UnityAction onClick, float size = 104)
        {
            var bg = F.Circle(parent, "Btn:" + icon, F.WithAlpha(F.Navy, 0.75f), size);
            bg.raycastTarget = true; // Circle은 기본으로 터치를 안 받아서 켜줘야 눌려요
            var ring = F.Panel(bg.transform, "Ring", F.GlassBorder);
            ring.sprite = F.RingSprite; ring.raycastTarget = false;
            F.Stretch(ring.rectTransform);
            bg.rectTransform.sizeDelta = new Vector2(size, size);
            var img = F.Panel(bg.transform, "Icon", F.TextPrimary);
            img.sprite = F.ResSprite("Icons/" + icon);
            img.preserveAspect = true; img.raycastTarget = false;
            F.Stretch(img.rectTransform, size * 0.24f, size * 0.24f, size * 0.24f, size * 0.24f);
            var b = bg.gameObject.AddComponent<Button>();
            b.onClick.AddListener(onClick);
            return b;
        }

        protected void Rebuild()
        {
            F.Clear(Content);
            BuildContent();
        }

        public void Close()
        {
            _closing = true;
            _t = 0f;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(_t / 0.25f);
            float e = 1f - (1f - u) * (1f - u);
            if (!_closing)
            {
                _group.alpha = e;
                _panel.anchoredPosition = new Vector2(0, -60f * (1f - e));
            }
            else
            {
                _group.alpha = 1f - e;
                _panel.anchoredPosition = new Vector2(0, -60f * e);
                if (u >= 1f) Destroy(gameObject);
            }
        }

        // ----- 공통 조각 -----
        protected static RectTransform Card(Transform parent, float height)
        {
            var card = F.MakeRounded(F.Panel(parent, "Card", F.Glass), 36f);
            F.AddOutline(card, 36f);
            if (height > 0) F.Size(card, height);
            return card.rectTransform;
        }

        /// <summary>구역 제목: 카드 위의 작은 회색 글씨 (iOS 설정처럼 조용하게)</summary>
        protected static void Section(Transform parent, string eng, string title)
        {
            F.Size(F.Rect(parent, "Gap"), 8);
            var t = F.Label(parent, title, 26, F.TextMuted, TextAnchor.LowerLeft, W.Semi);
            F.Size(t, 44);
            t.rectTransform.offsetMin = new Vector2(20, t.rectTransform.offsetMin.y);
        }
    }

    // ================= 우편함 =================

    public class MailboxSheet : Sheet
    {
        protected override string Eyebrow => "MAILBOX";
        protected override string Title => "우편함";

        public static void Show(Transform parent, DreamCraftApp app) => Open<MailboxSheet>(parent, app);

        private void Start() { App.Changed += OnChanged; }
        private void OnDestroy() { if (App != null) App.Changed -= OnChanged; }
        private void OnChanged() { if (Content != null) Rebuild(); }

        protected override void BuildContent()
        {
            var mail = App.Data.mail;
            if (mail.Count == 0)
            {
                F.Size(F.Rect(Content, "Gap"), 200);
                var icon = F.Panel(Content, "EmptyIcon", F.WithAlpha(F.TextMuted, 0.5f));
                icon.sprite = F.ResSprite("Icons/ui_mail"); icon.preserveAspect = true; icon.raycastTarget = false;
                F.Size(icon, 140);
                F.Size(F.Label(Content, "도착한 우편이 없어요", 40, F.TextSecondary, TextAnchor.MiddleCenter, W.Semi), 70);
                F.Size(F.Label(Content, "연속으로 잠금을 지키면 3일째, 7일째, 30일째에 선물이 와요", 28, F.TextMuted, TextAnchor.MiddleCenter), 50);
                return;
            }

            var top = F.HRow(Content, 96, 20, false);
            F.Size(F.Label(top.transform, $"받지 않은 우편 {mail.Count}통", 30, F.TextSecondary, TextAnchor.MiddleLeft), -1, 500);
            F.Spacer(top.transform);
            if (mail.Count > 1)
            {
                var all = F.Button(top.transform, "모두 받기", App.ClaimAllMail, F.ButtonStyle.Gold, 32, F.PillRadius);
                F.Size(all, -1, 260);
            }

            foreach (var m in mail) MailCard(m);
        }

        private void MailCard(MailItem m)
        {
            var card = Card(Content, 290);
            var h = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(36, 36, 32, 32); h.spacing = 30;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;

            // 왼쪽: 첫 번째 첨부 그림
            var thumb = F.MakeRounded(F.Panel(card, "Thumb", new Color(1, 1, 1, 0.06f)), 36f);
            F.Size(thumb, 170, 170);
            string firstItem = m.items.Count > 0 ? m.items[0].id : null;
            if (firstItem != null)
            {
                var rt = F.Rect(thumb.transform, "Art");
                F.Stretch(rt, 8, 8, 8, 8);
                var raw = rt.gameObject.AddComponent<RawImage>();
                raw.texture = ItemThumbnails.Get(firstItem); raw.raycastTarget = false;
            }
            else if (m.materials.Count > 0)
            {
                var ic = F.Icon(thumb.transform, m.materials[0].id, 120);
                ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                ic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                ic.rectTransform.anchoredPosition = Vector2.zero;
            }

            // 가운데: 제목, 내용, 첨부
            var col = F.Rect(card, "Info");
            F.Size(col, -1, -1, 1);
            var v = F.VList(col, 6);
            v.childAlignment = TextAnchor.MiddleLeft;
            var tag = m.kind == MailKinds.Welcome ? "WELCOME" : m.kind == MailKinds.Streak ? "STREAK" : "GIFT";
            F.Size(F.Label(col, F.Spaced(tag), 20, F.Gold, TextAnchor.MiddleLeft, W.Semi), 30);
            F.Size(F.Label(col, m.title, 38, F.TextPrimary, TextAnchor.MiddleLeft, W.Semi), 52);
            var body = F.Label(col, m.body, 26, F.TextMuted, TextAnchor.UpperLeft);
            F.Size(body, 74);
            var chips = F.HRow(col, 44, 18, false);
            foreach (var e in m.materials) AttachChip(chips.transform, e.id, $"× {e.count}", false);
            foreach (var e in m.items) AttachChip(chips.transform, e.id, CraftingDatabase.DisplayName(e.id), true);

            // 오른쪽: 받기
            var get = F.Button(card, "받기", () => App.ClaimMail(m.id), F.ButtonStyle.Gold, 32, F.PillRadius);
            F.Size(get, 96, 170);
        }

        private static void AttachChip(Transform parent, string id, string text, bool item)
        {
            var row = F.Rect(parent, "Chip");
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            row.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (!item)
            {
                var ic = F.Icon(row, id, 40);
                F.Size(ic, 40, 40);
            }
            var t = F.Label(row, text, 26, item ? F.Gold : F.TextPrimary, TextAnchor.MiddleLeft, W.Semi);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
    }

    // ================= 설정 =================

    public class SettingsSheet : Sheet
    {
        protected override string Eyebrow => "SETTINGS";
        protected override string Title => "설정";

        public static void Show(Transform parent, DreamCraftApp app) => Open<SettingsSheet>(parent, app);

        private GameSettings S => App.Data.settings;

        protected override void BuildContent()
        {
            Section(Content, "SOUND", "소리");
            var sound = Group();
            ToggleRow(sound, "효과음", "버튼, 상자 열기 소리", S.sfx, v => S.sfx = v);
            Divider(sound);
            ToggleRow(sound, "배경 음악", "잔잔한 밤 음악", S.music, v => S.music = v);
            Divider(sound);
            VolumeRow(sound);

            Section(Content, "GENERAL", "일반");
            var general = Group();
            ToggleRow(general, "진동", "버튼을 누를 때 살짝 진동", S.vibration, v => S.vibration = v);
            Divider(general);
            ToggleRow(general, "잠들기 전 알림", "잠금 30분 전에 알려드려요", S.bedtimeReminder, v => S.bedtimeReminder = v);

            Section(Content, "LANGUAGE", "언어");
            var lang = Group();
            LanguageRow(lang);

            Section(Content, "ABOUT", "정보");
            var about = Group();
            InfoRow(about, "버전", Application.version);
            Divider(about);
            InfoRow(about, "오픈소스 라이선스", "Pretendard, KayKit, Kenney");
        }

        private RectTransform Group()
        {
            var card = Card(Content, -1);
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(36, 32, 4, 4);
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return card;
        }

        private static void Divider(Transform parent)
        {
            var d = F.Panel(parent, "Divider", new Color(1, 1, 1, 0.07f));
            d.raycastTarget = false;
            F.Size(d, 2);
        }

        private RectTransform Row(Transform parent, string title, string desc)
        {
            var row = F.Rect(parent, "Row:" + title);
            F.Size(row, string.IsNullOrEmpty(desc) ? 96 : 116);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft; h.spacing = 20;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var texts = F.Rect(row, "Texts");
            F.Size(texts, -1, -1, 1);
            F.VList(texts, 2).childAlignment = TextAnchor.MiddleLeft;
            F.Size(F.Label(texts, title, 31, F.TextPrimary, TextAnchor.MiddleLeft, W.Regular), 42);
            if (!string.IsNullOrEmpty(desc)) F.Size(F.Label(texts, desc, 23, F.TextMuted), 32);
            return row;
        }

        private void ToggleRow(Transform parent, string title, string desc, bool on, Action<bool> set)
        {
            var row = Row(parent, title, desc);
            AppUI.Switch(row, on, () => { set(!on); Changed(); }, 54f);
        }

        private void VolumeRow(Transform parent)
        {
            var row = Row(parent, "음량", null);
            var holder = F.Rect(row, "Slider");
            F.Size(holder, 44, 360);
            var slider = holder.gameObject.AddComponent<Slider>();
            var track = F.MakeRounded(F.Panel(holder, "Track", new Color(1, 1, 1, 0.14f)), 3f);
            track.rectTransform.anchorMin = new Vector2(0, 0.5f); track.rectTransform.anchorMax = new Vector2(1, 0.5f);
            track.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0, 6); track.rectTransform.anchoredPosition = Vector2.zero;
            var fillArea = F.Rect(holder, "FillArea");
            fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.sizeDelta = new Vector2(0, 6); fillArea.anchoredPosition = Vector2.zero;
            var fill = F.MakeRounded(F.Panel(fillArea, "Fill", F.Lavender), 3f);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = F.Rect(holder, "HandleArea");
            F.Stretch(handleArea, 18, 18, 0, 0);
            var handle = F.Circle(handleArea, "Handle", Color.white, 36);
            handle.raycastTarget = true;
            // Slider가 손잡이를 위아래로 꽉 채우므로 높이는 0으로 두고 폭만 지정 → 홀더 높이(44)보다 작은 동그라미가 되게 위아래를 줄임
            handle.rectTransform.sizeDelta = new Vector2(36, -8);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f;
            slider.SetValueWithoutNotify(S.volume);
            slider.onValueChanged.AddListener(v => { S.volume = v; App.ApplySettings(); });
            // 손을 뗄 때 저장 (드래그 중 계속 저장하지 않게)
            var up = holder.gameObject.AddComponent<PointerUpRelay>();
            up.OnUp = () => App.Save();
        }

        private void LanguageRow(Transform parent)
        {
            var row = Row(parent, "언어", "영어는 곧 지원할 예정이에요");
            var seg = F.MakeRounded(F.Panel(row, "Seg", new Color(1, 1, 1, 0.07f)), 22f);
            F.Size(seg, 60, 280);
            var h = seg.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(4, 4, 4, 4); h.spacing = 4;
            h.childControlWidth = h.childControlHeight = h.childForceExpandWidth = h.childForceExpandHeight = true;
            foreach (var (code, label) in new[] { ("ko", "한국어"), ("en", "English") })
            {
                bool on = S.language == code;
                var b = F.Button(seg.transform, label, () =>
                {
                    if (code == "en") { App.ShowToast("영어는 준비 중이에요"); return; }
                    S.language = code; Changed();
                }, on ? F.ButtonStyle.Glass : F.ButtonStyle.Ghost, 24, 18f);
                if (on) b.image.color = new Color(1, 1, 1, 0.16f);
                b.GetComponentInChildren<Text>().color = on ? F.TextPrimary : F.TextMuted;
            }
        }

        private void InfoRow(Transform parent, string title, string value)
        {
            var row = Row(parent, title, null);
            var t = F.Label(row, value, 25, F.TextMuted, TextAnchor.MiddleRight);
            F.Size(t, 50, 460);
        }

        private void Changed()
        {
            App.ApplySettings();
            App.Save();
            Rebuild();
        }
    }

    /// <summary>손가락을 뗄 때 알려줌 (슬라이더 저장용)</summary>
    public class PointerUpRelay : MonoBehaviour, UnityEngine.EventSystems.IPointerUpHandler
    {
        public Action OnUp;
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) => OnUp?.Invoke();
    }
}
