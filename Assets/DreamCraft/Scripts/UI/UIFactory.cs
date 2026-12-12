using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DreamCraft.UI
{
    public enum Weight { Light, Regular, Semi, Bold, Logo }

    /// <summary>
    /// 코드로 UI를 만드는 도우미 + 디자인 규칙(색, 폰트, 모서리, 유리 카드).
    /// 디자인: 라벤더빛 깊은 밤하늘 배경 위에 반투명 "유리" 카드. 본문은 프리텐다드, 로고만 주아체.
    /// 색 역할: 라벤더(메인 6) · 밤하늘 남색(서브 3) · 달빛 금색(포인트 1)
    /// </summary>
    public static class UIFactory
    {
        // ===== 색 =====
        public static readonly Color BgTop = Hex("5B4FA8");          // 라벤더빛 하늘 (위쪽 빛)
        public static readonly Color BgMid = Hex("2E2862");
        public static readonly Color BgBottom = Hex("17153A");       // 밤하늘 남색
        public static readonly Color Lavender = Hex("9B8AF4");       // 메인 버튼/강조
        public static readonly Color LavenderSoft = Hex("B9AEF7");
        public static readonly Color LavenderPale = Hex("C9BEFF");
        public static readonly Color Navy = Hex("1B1840");          // 탭 바, 대화창
        public static readonly Color Gold = Hex("FFCB6B");           // 달빛 금색
        public static readonly Color GoldDeep = Hex("E9A93E");
        public static readonly Color Rose = Hex("EE8AA0");
        public static readonly Color TextPrimary = Hex("EEEAFB");
        public static readonly Color TextSecondary = Hex("A69DD6");
        public static readonly Color TextMuted = Hex("8C84BE");
        public static readonly Color TextOnGold = Hex("2A2350");
        public static readonly Color Glass = new Color(1f, 1f, 1f, 0.06f);      // 유리 카드 채움
        public static readonly Color GlassStrong = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color GlassBorder = new Color(1f, 1f, 1f, 0.09f);
        public static readonly Color NightTop = Hex("0E0C24");
        public static readonly Color NightBottom = Hex("4A3780");

        // 3D 아이템/동물 쪽에서 쓰는 이름 (호환)
        public static readonly Color MainLight = LavenderPale;
        public static readonly Color SubSoft = TextMuted;

        public const float CardRadius = 50f;
        public const float PillRadius = 34f; // 알약(완전 둥근) 대신 살짝 둥근 사각형

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        // ===== 폰트 =====
        private static Font _light, _regular, _semi, _bold, _logo;

        private static Font LoadFont(ref Font cache, string name)
        {
            if (cache == null) cache = Resources.Load<Font>("Fonts/" + name);
            if (cache == null) cache = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return cache;
        }

        /// <summary>기본 본문 폰트 (프리텐다드 Regular, SIL OFL)</summary>
        public static Font Font => LoadFont(ref _regular, "Pretendard-Regular");

        public static Font FontFor(Weight w)
        {
            switch (w)
            {
                case Weight.Light: return LoadFont(ref _light, "Pretendard-Light");
                case Weight.Semi: return LoadFont(ref _semi, "Pretendard-SemiBold");
                case Weight.Bold: return LoadFont(ref _bold, "Pretendard-Bold");
                case Weight.Logo: return LoadFont(ref _logo, "Jua-Regular");
                default: return Font;
            }
        }

        // ===== 코드로 만드는 이미지 (둥근 사각형, 테두리, 원, 고리, 배경) =====
        private const int RoundTex = 128, RoundBorder = 60;
        private static Sprite _round, _outline, _circle, _ring, _glow;
        private static Texture2D _bg, _vignette;

        private static Texture2D NewTex(int w, int h)
            => new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        /// <summary>둥근 사각형까지의 거리 (안쪽이 음수)</summary>
        private static float RoundDist(float x, float y, float size, float r)
        {
            float cx = Mathf.Clamp(x, r, size - r), cy = Mathf.Clamp(y, r, size - r);
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
            bool inCore = x > r && x < size - r || y > r && y < size - r;
            if (inCore && d == 0f) return -Mathf.Min(Mathf.Min(x, size - x), Mathf.Min(y, size - y));
            return d - r;
        }

        public static Sprite RoundedSprite
        {
            get
            {
                if (_round != null) return _round;
                var tex = NewTex(RoundTex, RoundTex);
                for (int y = 0; y < RoundTex; y++)
                for (int x = 0; x < RoundTex; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(0.5f - RoundDist(x + 0.5f, y + 0.5f, RoundTex, RoundBorder))));
                tex.Apply();
                _round = Sprite.Create(tex, new Rect(0, 0, RoundTex, RoundTex), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(RoundBorder, RoundBorder, RoundBorder, RoundBorder));
                return _round;
            }
        }

        /// <summary>둥근 사각형 "테두리만" (유리 카드의 얇은 빛 테두리)</summary>
        public static Sprite OutlineSprite
        {
            get
            {
                if (_outline != null) return _outline;
                var tex = NewTex(RoundTex, RoundTex);
                const float w = 2.2f;
                for (int y = 0; y < RoundTex; y++)
                for (int x = 0; x < RoundTex; x++)
                {
                    float d = RoundDist(x + 0.5f, y + 0.5f, RoundTex, RoundBorder);
                    float a = Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + w + 0.5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                tex.Apply();
                _outline = Sprite.Create(tex, new Rect(0, 0, RoundTex, RoundTex), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(RoundBorder, RoundBorder, RoundBorder, RoundBorder));
                return _outline;
            }
        }

        public static Sprite CircleSprite
        {
            get
            {
                if (_circle != null) return _circle;
                const int n = 128;
                var tex = NewTex(n, n);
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

        /// <summary>가운데가 밝고 바깥으로 부드럽게 사라지는 빛 (반딧불, 달무리)</summary>
        public static Sprite GlowSprite
        {
            get
            {
                if (_glow != null) return _glow;
                const int n = 128;
                var tex = NewTex(n, n);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float core = Mathf.Clamp01(1f - d / 0.18f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f) * 0.55f;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(core + halo)));
                }
                tex.Apply();
                _glow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return _glow;
            }
        }

        /// <summary>도넛 모양 고리 (수면 시간 원형 그래프)</summary>
        public static Sprite RingSprite
        {
            get
            {
                if (_ring != null) return _ring;
                const int n = 512;
                const float outer = n / 2f, thickness = 22f;
                var tex = NewTex(n, n);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                    float a = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - (outer - thickness));
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                tex.Apply();
                _ring = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return _ring;
            }
        }

        /// <summary>위쪽 가운데에서 라벤더 빛이 퍼지는 밤하늘 배경</summary>
        public static Texture2D BackgroundTexture
        {
            get
            {
                if (_bg != null) return _bg;
                const int w = 64, h = 128;
                _bg = NewTex(w, h);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w - 0.5f, v = 1f - (y + 0.5f) / h; // v: 위=0
                    float r = Mathf.Sqrt(u * u / (0.6f * 0.6f) + v * v / (0.3f * 0.3f)); // 타원형 빛
                    Color c = r < 0.45f ? Color.Lerp(BgTop, BgMid, r / 0.45f) : Color.Lerp(BgMid, BgBottom, Mathf.Clamp01((r - 0.45f) / 0.55f));
                    c.a = 1f;
                    _bg.SetPixel(x, y, c);
                }
                _bg.Apply();
                return _bg;
            }
        }

        // ===== 재료 아이콘 (Resources/Icons/{재료 id}.png) =====
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> Icons = new System.Collections.Generic.Dictionary<string, Sprite>();

        public static Sprite MaterialIcon(string id) => ResSprite("Icons/" + id);

        /// <summary>Resources 안의 그림을 Sprite로 (Sprite로 안 들어와 있어도 Texture에서 만들어 줌). 캐시됨.</summary>
        public static Sprite ResSprite(string path)
        {
            if (Icons.TryGetValue(path, out var sp) && sp != null) return sp;
            sp = Resources.Load<Sprite>(path);
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>(path);
                if (tex != null) sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            Icons[path] = sp;
            return sp;
        }

        /// <summary>재료 그림 하나 (고정 크기)</summary>
        public static Image Icon(Transform parent, string materialId, float size)
        {
            var img = Panel(parent, "Icon:" + materialId, Color.white);
            img.sprite = MaterialIcon(materialId);
            img.preserveAspect = true;
            img.raycastTarget = false;
            Size(img, size, size);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        // ===== 기본 조립 =====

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

        public static RectTransform Anchor(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Image MakeRounded(Image img, float radius)
        {
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = RoundBorder / Mathf.Max(1f, radius);
            return img;
        }

        public static Image Circle(Transform parent, string name, Color color, float size)
        {
            var img = Panel(parent, name, color);
            img.sprite = CircleSprite;
            img.raycastTarget = false;
            Size(img, size, size);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        /// <summary>유리 테두리 추가 (부모를 꽉 채움)</summary>
        public static Image AddOutline(Graphic target, float radius, Color? color = null)
        {
            var o = Panel(target.transform, "Outline", color ?? GlassBorder);
            o.sprite = OutlineSprite;
            o.type = Image.Type.Sliced;
            o.pixelsPerUnitMultiplier = RoundBorder / Mathf.Max(1f, radius);
            o.raycastTarget = false;
            Stretch(o.rectTransform);
            o.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return o;
        }

        /// <summary>반투명 유리 카드 (세로 정렬, 높이는 내용에 맞춰 자동)</summary>
        public static RectTransform GlassCard(Transform parent, int padding = 44, float spacing = 18, Color? fill = null, Color? border = null)
        {
            var img = MakeRounded(Panel(parent, "Card", fill ?? Glass), CardRadius);
            AddOutline(img, CardRadius, border);
            VList(img, spacing, padding);
            return img.rectTransform;
        }

        public static Text Label(Transform parent, string text, int size, Color? color = null,
            TextAnchor align = TextAnchor.MiddleLeft, Weight weight = Weight.Regular)
        {
            var rt = Rect(parent, "Text");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = FontFor(weight);
            t.text = text;
            t.fontSize = size;
            t.color = color ?? TextPrimary;
            t.alignment = align;
            t.supportRichText = true;
            t.lineSpacing = 1.05f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>영문 라벨에 자간을 주는 효과 (TONIGHT → T O N I G H T 처럼 얇은 간격)</summary>
        public static string Spaced(string s)
        {
            string gap = FontFor(Weight.Semi).HasCharacter('\u2009') ? "\u2009" : " ";
            return string.Join(gap, s.ToCharArray());
        }

        public enum ButtonStyle { Primary, Gold, Glass, Ghost, Danger }

        public static Button Button(Transform parent, string label, UnityAction onClick, ButtonStyle style = ButtonStyle.Primary,
            int fontSize = 40, float radius = 40f)
        {
            Color bg, fg;
            switch (style)
            {
                case ButtonStyle.Gold: bg = Gold; fg = TextOnGold; break;
                case ButtonStyle.Glass: bg = GlassStrong; fg = TextPrimary; break;
                case ButtonStyle.Ghost: bg = new Color(1, 1, 1, 0f); fg = TextMuted; break;
                case ButtonStyle.Danger: bg = WithAlpha(Rose, 0.9f); fg = Color.white; break;
                default: bg = Lavender; fg = Color.white; break;
            }
            var img = MakeRounded(Panel(parent, "Button:" + label, bg), radius);
            if (style == ButtonStyle.Glass) AddOutline(img, radius);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.85f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var t = Label(img.transform, label, fontSize, fg, TextAnchor.MiddleCenter, Weight.Semi);
            Stretch(t.rectTransform, 8, 8, 2, 2);
            return btn;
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

        public static HorizontalLayoutGroup HRow(Transform parent, float height, float spacing = 16, bool expand = true)
        {
            var rt = Rect(parent, "Row");
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = expand; h.childForceExpandHeight = true;
            h.childAlignment = TextAnchor.MiddleLeft;
            if (height >= 0) Size(h, height);
            return h;
        }

        /// <summary>빈 공간 (가로 줄에서 양쪽 끝 정렬용)</summary>
        public static void Spacer(Transform parent, float flex = 1f)
        {
            var rt = Rect(parent, "Spacer");
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = flex;
        }

        /// <summary>세로 스크롤 영역. 반환값은 내용(Content)을 넣을 곳.</summary>
        /// <param name="viewportBottom">아래 탭 바 등에 가려지지 않도록 보이는 영역을 이만큼 위에서 끊어요 (가장자리는 부드럽게 흐려짐)</param>
        public static RectTransform ScrollView(Transform parent, int sidePadding = 60, int topPadding = 40, int bottomPadding = 260, int viewportBottom = 0)
        {
            var root = Panel(parent, "Scroll", new Color(0, 0, 0, 0));
            Stretch(root.rectTransform);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30f;
            scroll.movementType = ScrollRect.MovementType.Elastic;

            var viewport = Rect(root.transform, "Viewport");
            Stretch(viewport, 0, 0, 0, viewportBottom);
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            if (viewportBottom > 0) mask.softness = new Vector2Int(0, 48);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0); // 드래그 받기용

            var content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var v = VList(content, 30);
            v.padding = new RectOffset(sidePadding, sidePadding, topPadding, bottomPadding);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _light = _regular = _semi = _bold = _logo = null;
            _round = _outline = _circle = _ring = _glow = null;
            _bg = _vignette = null;
            Icons.Clear();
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
