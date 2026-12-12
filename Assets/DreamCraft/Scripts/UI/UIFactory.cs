using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DreamCraft.UI
{
    /// <summary>코드로 UI를 만드는 도우미 (씬/프리팹 없이도 동작하게).</summary>
    public static class UIFactory
    {
        public static readonly Color Bg = new Color(0.97f, 0.96f, 0.93f, 0.97f);
        public static readonly Color Card = new Color(1f, 1f, 1f, 1f);
        public static readonly Color Primary = new Color(0.33f, 0.45f, 0.85f);
        public static readonly Color Accent = new Color(0.30f, 0.65f, 0.40f);
        public static readonly Color Danger = new Color(0.85f, 0.33f, 0.30f);
        public static readonly Color Muted = new Color(0.75f, 0.75f, 0.75f);
        public static readonly Color TextDark = new Color(0.15f, 0.16f, 0.20f);
        public static readonly Color TextSub = new Color(0.40f, 0.42f, 0.48f);
        public static readonly Color Night = new Color(0.07f, 0.09f, 0.20f, 1f);

        private static Font _font;
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Canvas CreateCanvas(Transform parent, string name, int sortOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string text, int size = 40, Color? color = null,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Rect(parent, "Text");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color ?? TextDark;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string label, UnityAction onClick, Color? color = null, int fontSize = 40)
        {
            var img = Panel(parent, "Button:" + label, color ?? Primary);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var t = Label(img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform, 8, 8, 4, 4);
            return btn;
        }

        public static void SetButtonLabel(Button b, string label)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = label;
        }

        public static LayoutElement Size(Component c, float height = -1, float width = -1, float flexWidth = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>(); // Unity 객체에는 ?? 대신 == null 사용
            if (height >= 0) { le.preferredHeight = height; le.minHeight = height; }
            if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
            if (flexWidth >= 0) le.flexibleWidth = flexWidth;
            return le;
        }

        public static VerticalLayoutGroup VList(Component c, float spacing = 20, int padding = 0)
        {
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HRow(Transform parent, float height, float spacing = 16)
        {
            var rt = Rect(parent, "Row");
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            h.childAlignment = TextAnchor.MiddleCenter;
            Size(h, height);
            return h;
        }

        /// <summary>카드(흰 배경 + 세로 정렬). 높이는 내용에 맞게 자동.</summary>
        public static RectTransform CardBox(Transform parent, Color? color = null)
        {
            var img = Panel(parent, "Card", color ?? Card);
            VList(img, 14, 32);
            return img.rectTransform;
        }

        /// <summary>세로 스크롤 영역. 반환값은 내용(Content)을 넣을 곳.</summary>
        public static RectTransform ScrollView(Transform parent, Color bg)
        {
            var root = Panel(parent, "Scroll", bg);
            Stretch(root.rectTransform);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30f;

            var viewport = Rect(root.transform, "Viewport");
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>(); // 드래그 받기용 (투명)
            vpImg.color = new Color(0, 0, 0, 0);

            var content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            VList(content, 28, 36);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }
    }

    /// <summary>노치/홈 바를 피해서 UI를 배치</summary>
    public class SafeArea : MonoBehaviour
    {
        private Rect _last;
        private void Update()
        {
            var sa = Screen.safeArea;
            if (sa == _last || Screen.width == 0 || Screen.height == 0) return;
            _last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
