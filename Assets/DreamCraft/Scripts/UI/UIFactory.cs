using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DreamCraft.UI
{
    /// <summary>코드로 UI를 만드는 도우미 (씬/프리팹 없이도 동작하게).</summary>
    public static class UIFactory
    {
        // ===== 색 팔레트 "꿈결" (메인 6 : 서브 3 : 포인트 1) =====
        // 메인(60%)  라벤더   : 배경, 카드, 기본 버튼
        // 서브(30%)  밤하늘 남색 : 글자, 탭 바, 잠금 화면
        // 포인트(10%) 달빛 금색 : 보상 버튼, 선택 표시, 강조
        public static readonly Color MainColor = Hex("9B8AF4");     // 라벤더
        public static readonly Color MainLight = Hex("E6DFFF");     // 연한 라벤더 (보조 버튼, 칸)
        public static readonly Color MainPale = Hex("F7F4FF");      // 아주 연한 라벤더 (카드)
        public static readonly Color BgTop = Hex("DCD3FF");         // 배경 그라데이션 위
        public static readonly Color BgBottom = Hex("F6E6F7");      // 배경 그라데이션 아래 (분홍빛 라벤더)
        public static readonly Color SubColor = Hex("35316B");      // 밤하늘 남색
        public static readonly Color SubSoft = Hex("8079B5");       // 흐린 남색 (설명 글자)
        public static readonly Color PointColor = Hex("FFCB6B");    // 달빛 금색
        public static readonly Color NightTop = Hex("16143A");
        public static readonly Color NightBottom = Hex("4A3780");

        // 예전 이름 (다른 파일 호환용)
        public static readonly Color Bg = new Color(0, 0, 0, 0);
        public static readonly Color Card = MainPale;
        public static readonly Color Primary = MainColor;
        public static readonly Color Accent = PointColor;
        public static readonly Color Soft = MainLight;
        public static readonly Color Danger = Hex("EE8AA0");        // 부드러운 장미색 (포기 등)
        public static readonly Color Muted = Hex("DDD8EE");
        public static readonly Color TextDark = SubColor;
        public static readonly Color TextSub = SubSoft;
        public static readonly Color Night = NightTop;

        public const float CardRadius = 44f;
        public const float ButtonRadius = 40f;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        private static Font _font;
        /// <summary>동글동글한 한글 폰트 "주아체"(Jua, OFL 라이선스: 상업적 사용 무료)</summary>
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.Load<Font>("Fonts/Jua-Regular");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        // ===== 둥근 모서리 / 그라데이션 이미지 (코드로 생성) =====
        private const int RoundTex = 128, RoundBorder = 60;
        private static Sprite _round, _circle;

        /// <summary>9-slice 둥근 사각형 스프라이트 (반지름 60px 기준)</summary>
        public static Sprite RoundedSprite
        {
            get
            {
                if (_round != null) return _round;
                var tex = new Texture2D(RoundTex, RoundTex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                float r = RoundBorder;
                for (int y = 0; y < RoundTex; y++)
                for (int x = 0; x < RoundTex; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, RoundTex - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, RoundTex - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
                }
                tex.Apply();
                _round = Sprite.Create(tex, new Rect(0, 0, RoundTex, RoundTex), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(RoundBorder, RoundBorder, RoundBorder, RoundBorder));
                return _round;
            }
        }

        public static Sprite CircleSprite
        {
            get
            {
                if (_circle != null) return _circle;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n / 2f - d)));
                }
                tex.Apply();
                _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return _circle;
            }
        }

        /// <summary>이미지를 둥근 모서리로 (radius: 화면 단위)</summary>
        public static Image MakeRounded(Image img, float radius)
        {
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = RoundBorder / Mathf.Max(1f, radius);
            return img;
        }

        /// <summary>세로 그라데이션 배경</summary>
        public static RawImage Gradient(Transform parent, string name, Color top, Color bottom)
        {
            var rt = Rect(parent, name);
            Stretch(rt);
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 64; y++) tex.SetPixel(0, y, Color.Lerp(bottom, top, y / 63f));
            tex.Apply();
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            return raw;
        }

        /// <summary>배경 밝기에 맞춰 글자색 자동 선택</summary>
        public static Color TextOn(Color bg)
        {
            float lum = 0.299f * bg.r + 0.587f * bg.g + 0.114f * bg.b;
            return lum > 0.68f ? SubColor : Color.white;
        }

        public static void AddSoftShadow(Graphic g)
        {
            var sh = g.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(SubColor.r, SubColor.g, SubColor.b, 0.12f);
            sh.effectDistance = new Vector2(0, -6);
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
            t.fontStyle = FontStyle.Normal; // 주아체는 원래 두꺼워서 굵게(Bold) 처리 안 함
            t.lineSpacing = 1.1f;
            t.color = color ?? TextDark;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string label, UnityAction onClick, Color? color = null, int fontSize = 40)
        {
            var bg = color ?? Primary;
            var img = MakeRounded(Panel(parent, "Button:" + label, bg), ButtonRadius);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.pressedColor = new Color(0.85f, 0.83f, 0.95f);
            colors.highlightedColor = Color.white;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var t = Label(img.transform, label, fontSize, TextOn(bg), TextAnchor.MiddleCenter);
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
            var img = MakeRounded(Panel(parent, "Card", color ?? Card), CardRadius);
            AddSoftShadow(img);
            VList(img, 14, 40);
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
