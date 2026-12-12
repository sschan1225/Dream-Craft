using System.Collections;
using System.Collections.Generic;
using DreamCraft.Core;
using DreamCraft.Game;
using UnityEngine;
using UnityEngine.UI;
using F = DreamCraft.UI.UIFactory;
using W = DreamCraft.UI.Weight;

namespace DreamCraft.UI
{
    /// <summary>
    /// 보상 상자 열기 연출 (차분하고 고급스럽게):
    /// 밤하늘 배경 위로 상자가 천천히 떠오름 → 탭하면 살짝 떨리고 뚜껑이 열리며 금빛이 퍼짐 →
    /// 나온 것이 하나씩 상자에서 떠올라 크게 보였다가 위쪽 줄에 정리됨 → 받기.
    /// openAll이면 쌓인 상자를 한 번에 열어 내용물을 합쳐 보여줘요.
    /// </summary>
    public class RewardReveal : MonoBehaviour
    {
        private class Entry { public string Id; public int Count; public bool IsItem; public string Badge; }

        private DreamCraftApp _app;
        private bool _openAll;
        private int _boxCount;
        private RectTransform _root, _chest, _lid, _rays, _glow, _focusArea, _results, _bottom;
        private Image _inner, _flash;
        private CanvasGroup _group;
        private Text _hint;
        private bool _tapped;
        private string _note;
        private readonly List<Entry> _entries = new List<Entry>();

        private static readonly Color Ink = new Color(0.06f, 0.05f, 0.16f, 1f);

        public static void Play(Transform parent, DreamCraftApp app, bool openAll = false)
        {
            if (app.Data.rewardBoxes.Count == 0) return;
            if (FindFirstObjectByType<RewardReveal>() != null) return;
            var go = new GameObject("RewardReveal");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<RewardReveal>();
            r._app = app;
            r._openAll = openAll;
            r.Collect();
            r.Build();
            r.StartCoroutine(r.Run());
        }

        private void Collect()
        {
            var boxes = _app.Data.rewardBoxes;
            int n = _openAll ? boxes.Count : 1;
            _boxCount = n;
            string visitor = "";
            int streak = 0;
            for (int i = 0; i < n; i++)
            {
                var p = boxes[i];
                foreach (var m in p.materials)
                    Add(m.id, m.count, false, m.id == MaterialIds.Soul && p.streak > 0 && p.streak % RewardCalculator.StreakSoulDay == 0 ? $"{p.streak}일 연속" : null);
                streak = p.streak;
                if (!string.IsNullOrEmpty(p.visitorItemId)) visitor = p.visitorItemId;
            }
            for (int i = 0; i < n; i++)
                foreach (var it in boxes[i].items)
                    Add(it.id, it.count, true, it.id == SpecialItems.MoonLantern ? "30일 연속" : it.id == SpecialItems.WhiteTiger ? "LEGENDARY" : "BONUS");

            _note = !string.IsNullOrEmpty(visitor) ? $"꿈 토템을 보고 {CraftingDatabase.DisplayName(visitor)} 친구가 놀러 왔어요"
                : streak >= 2 ? $"{streak}일째 이어가는 중이에요. 오늘 밤도 함께해요" : "오늘 밤도 푹 자요";
        }

        private void Add(string id, int count, bool isItem, string badge)
        {
            foreach (var e in _entries)
                if (e.Id == id && e.IsItem == isItem) { e.Count += count; if (e.Badge == null) e.Badge = badge; return; }
            _entries.Add(new Entry { Id = id, Count = count, IsItem = isItem, Badge = badge });
        }

        // ---------- 화면 만들기 ----------
        private void Build()
        {
            var canvas = F.CreateCanvas(transform, "RevealCanvas", 150);
            _group = canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            // 배경: 앱 배경과 같은 밤하늘을 완전히 덮어서 뒤 화면이 비치지 않게
            var bg = F.Rect(canvas.transform, "Bg");
            F.Stretch(bg);
            var raw = bg.gameObject.AddComponent<RawImage>();
            raw.texture = F.BackgroundTexture;
            raw.raycastTarget = true;
            bg.gameObject.AddComponent<Button>().onClick.AddListener(() => _tapped = true);
            var shade = F.Panel(bg, "Shade", F.WithAlpha(Ink, 0.45f));
            F.Stretch(shade.rectTransform); shade.raycastTarget = false;

            var safe = F.Stretch(F.Rect(canvas.transform, "Safe"));
            safe.gameObject.AddComponent<SafeArea>();
            _root = F.Stretch(F.Rect(safe, "Root"));

            // 위: 제목
            var eyebrow = F.Label(_root, F.Spaced("MORNING GIFT"), 26, F.Gold, TextAnchor.MiddleCenter, W.Semi);
            F.Anchor(eyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(900, 44), new Vector2(0, -150));
            var sub = F.Label(_root, _boxCount > 1 ? $"상자 {_boxCount}개를 한번에 열어요" : Remaining() > 0 ? $"상자 1 / {Remaining() + 1}" : "어젯밤의 선물", 30, F.TextMuted, TextAnchor.MiddleCenter, W.Regular);
            F.Anchor(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(900, 50), new Vector2(0, -200));

            // 받은 것 정리되는 줄
            _results = F.Rect(_root, "Results");
            F.Anchor(_results, new Vector2(0.5f, 1f), new Vector2(1000, 240), new Vector2(0, -290));
            var g = _results.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(150, 220); g.spacing = new Vector2(16, 16);
            g.childAlignment = TextAnchor.UpperCenter;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 6;

            // 가운데: 빛 + 상자
            var stage = F.Rect(_root, "Stage");
            F.Anchor(stage, new Vector2(0.5f, 0.5f), new Vector2(10, 10), new Vector2(0, -230));
            stage.pivot = new Vector2(0.5f, 0.5f);

            _glow = MakeImage(stage, "Glow", null, new Color(1f, 0.82f, 0.48f, 0.18f), 980);
            ((Image)_glow.GetComponent<Image>()).sprite = F.GlowSprite;
            _rays = MakeImage(stage, "Rays", "Reward/box_rays", new Color(1f, 1f, 1f, 0f), 1100);
            _rays.anchoredPosition = new Vector2(0, 20);

            _chest = F.Rect(stage, "Chest");
            F.Anchor(_chest, new Vector2(0.5f, 0.5f), new Vector2(500, 500), Vector2.zero);
            _chest.pivot = new Vector2(0.5f, 0.5f);
            AppUI.BuildChest(_chest);
            _lid = (RectTransform)_chest.Find("Lid");
            _inner = _chest.Find("Inner").GetComponent<Image>();

            _flash = MakeImage(stage, "Flash", "Reward/box_sparkle", new Color(1f, 1f, 1f, 0f), 420).GetComponent<Image>();
            _flash.rectTransform.anchoredPosition = new Vector2(0, 20);

            // 상자에서 떠오른 것을 크게 보여주는 곳
            _focusArea = F.Rect(_root, "Focus");
            F.Anchor(_focusArea, new Vector2(0.5f, 0.5f), new Vector2(10, 10), new Vector2(0, 230));
            _focusArea.pivot = new Vector2(0.5f, 0.5f);

            _hint = F.Label(_root, "탭해서 열기", 32, F.TextSecondary, TextAnchor.MiddleCenter, W.Regular);
            F.Anchor(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(900, 60), new Vector2(0, 250));

            _bottom = F.Rect(_root, "Bottom");
            F.Anchor(_bottom, new Vector2(0.5f, 0f), new Vector2(1080 - 120, 300), new Vector2(0, 120));
        }

        private int Remaining() => _app.Data.rewardBoxes.Count - _boxCount;

        private static RectTransform MakeImage(RectTransform parent, string name, string sprite, Color color, float size)
        {
            var img = F.Panel(parent, name, color);
            if (sprite != null) img.sprite = F.ResSprite(sprite);
            img.preserveAspect = true;
            img.raycastTarget = false;
            F.Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size, size), Vector2.zero);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return img.rectTransform;
        }

        // ---------- 연출 ----------
        private IEnumerator Run()
        {
            // 1) 화면이 어두워지며 상자가 아래에서 천천히 떠오름
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                float u = EaseOutCubic(t / 0.6f);
                _group.alpha = Mathf.Clamp01(t / 0.3f);
                _chest.anchoredPosition = new Vector2(0, Mathf.Lerp(-60f, 0f, u));
                _chest.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, u);
                yield return null;
            }
            _group.alpha = 1f;

            // 2) 탭 기다리기 (숨 쉬듯 떠 있음)
            _tapped = false;
            float idle = 0f;
            while (!_tapped)
            {
                idle += Time.unscaledDeltaTime;
                _chest.anchoredPosition = new Vector2(0, Mathf.Sin(idle * 1.6f) * 8f);
                _hint.color = F.WithAlpha(F.TextSecondary, 0.45f + 0.4f * (0.5f + 0.5f * Mathf.Sin(idle * 2.2f)));
                SetAlpha(_glow, 0.18f + 0.05f * Mathf.Sin(idle * 1.6f));
                yield return null;
            }
            _hint.gameObject.SetActive(false);
            var restY = _chest.anchoredPosition.y;

            // 3) 살짝 웅크렸다가 (기대감) 작게 떨림
            for (float t = 0; t < 0.55f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.55f;
                float squash = Mathf.Sin(Mathf.Min(1f, k * 1.4f) * Mathf.PI) * 0.04f;
                _chest.localScale = new Vector3(1f + squash, 1f - squash, 1f);
                _chest.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 42f) * 2.2f * k);
                _chest.anchoredPosition = new Vector2(0, Mathf.Lerp(restY, 0f, k));
                SetAlpha(_glow, Mathf.Lerp(0.2f, 0.5f, k));
                yield return null;
            }
            _chest.localRotation = Quaternion.identity;
            _chest.localScale = Vector3.one;
            _chest.anchoredPosition = Vector2.zero;

            // 4) 뚜껑이 열리며 빛
            _inner.gameObject.SetActive(true);
            var lidGroup = _lid.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                float u = t / 0.7f, e = EaseOutCubic(u);
                _lid.anchoredPosition = new Vector2(e * 40f, e * 230f);
                _lid.localRotation = Quaternion.Euler(0, 0, -e * 14f);
                lidGroup.alpha = 1f - Mathf.Clamp01((u - 0.35f) / 0.65f);
                SetAlpha(_rays, 0.55f * e);
                _rays.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, e);
                SetAlpha(_glow, Mathf.Lerp(0.5f, 0.42f, u));
                float f = Mathf.Sin(Mathf.Clamp01(u * 1.6f) * Mathf.PI);
                _flash.color = new Color(1f, 1f, 1f, f);
                _flash.rectTransform.localScale = Vector3.one * (0.4f + f * 0.9f);
                yield return null;
            }
            _lid.gameObject.SetActive(false);
            _flash.color = new Color(1, 1, 1, 0);
            StartCoroutine(Ambient());

            // 5) 하나씩 떠오름
            foreach (var e in _entries) yield return Reveal(e);

            // 6) 마무리
            var note = F.Label(_bottom, _note, 32, F.TextSecondary, TextAnchor.MiddleCenter, W.Regular);
            F.Anchor(note.rectTransform, new Vector2(0.5f, 1f), new Vector2(960, 60), new Vector2(0, 0));
            bool done = false, next = false;
            int remainingAfter = Remaining();
            if (!_openAll && remainingAfter > 0)
            {
                var close = F.Button(_bottom, "닫기", () => done = true, F.ButtonStyle.Glass, 36, F.PillRadius);
                F.Anchor((RectTransform)close.transform, new Vector2(0f, 0f), new Vector2(380, 130), new Vector2(0, 40));
                var more = F.Button(_bottom, $"다음 상자 열기 ({remainingAfter})", () => { done = true; next = true; }, F.ButtonStyle.Gold, 36, F.PillRadius);
                F.Anchor((RectTransform)more.transform, new Vector2(1f, 0f), new Vector2(540, 130), new Vector2(0, 40));
            }
            else
            {
                var ok = F.Button(_bottom, "받기", () => done = true, F.ButtonStyle.Gold, 38, F.PillRadius);
                F.Anchor((RectTransform)ok.transform, new Vector2(0.5f, 0f), new Vector2(600, 130), new Vector2(0, 40));
            }
            var bottomGroup = _bottom.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime) { bottomGroup.alpha = t / 0.3f; yield return null; }
            bottomGroup.alpha = 1f;
            while (!done) yield return null;

            if (_openAll) _app.ClaimAllQuiet(); else _app.ClaimRewardQuiet();
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime) { _group.alpha = 1f - t / 0.3f; yield return null; }
            var parent = transform.parent;
            var app = _app;
            if (next) app.StartCoroutine(PlayNextFrame(parent, app)); // 이 화면이 지워진 다음 프레임에 다음 상자
            Destroy(gameObject);
        }

        private static IEnumerator PlayNextFrame(Transform parent, DreamCraftApp app)
        {
            yield return null;
            Play(parent, app, openAll: false);
        }

        /// <summary>열린 뒤: 빛이 천천히 돌고 은은하게 숨 쉼</summary>
        private IEnumerator Ambient()
        {
            while (_rays != null)
            {
                _rays.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 6f);
                SetAlpha(_glow, 0.40f + 0.05f * Mathf.Sin(Time.unscaledTime * 1.4f));
                yield return null;
            }
        }

        /// <summary>하나: 상자 입구에서 떠올라 크게 → 개수 → 위쪽 줄로 정리</summary>
        private IEnumerator Reveal(Entry e)
        {
            string name = e.IsItem ? CraftingDatabase.DisplayName(e.Id) : MaterialIds.DisplayName(e.Id);
            bool special = e.IsItem || e.Id == MaterialIds.Soul || e.Id == MaterialIds.Moonshard;

            var focus = F.Rect(_focusArea, "Focus:" + e.Id);
            F.Anchor(focus, new Vector2(0.5f, 0.5f), new Vector2(600, 560), Vector2.zero);
            focus.pivot = new Vector2(0.5f, 0.5f);
            var fg = focus.gameObject.AddComponent<CanvasGroup>();

            var halo = F.Panel(focus, "Halo", special ? new Color(1f, 0.85f, 0.55f, 0.45f) : new Color(0.75f, 0.70f, 1f, 0.30f));
            halo.sprite = F.GlowSprite; halo.raycastTarget = false;
            F.Anchor(halo.rectTransform, new Vector2(0.5f, 1f), new Vector2(460, 460), new Vector2(0, 80));
            var art = MakeArt(focus, e, 250);
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 1f);
            art.pivot = new Vector2(0.5f, 1f);
            art.anchoredPosition = new Vector2(0, -20);

            var nameT = F.Label(focus, name, 42, F.TextPrimary, TextAnchor.MiddleCenter, W.Semi);
            F.Anchor(nameT.rectTransform, new Vector2(0.5f, 0f), new Vector2(560, 64), new Vector2(0, 120));
            var countT = F.Label(focus, "", 56, F.Gold, TextAnchor.MiddleCenter, W.Light);
            F.Anchor(countT.rectTransform, new Vector2(0.5f, 0f), new Vector2(400, 80), new Vector2(0, 40));
            if (!string.IsNullOrEmpty(e.Badge))
            {
                var chip = F.MakeRounded(F.Panel(focus, "Badge", F.WithAlpha(F.Gold, 0.12f)), 26f);
                F.AddOutline(chip, 26f, F.WithAlpha(F.Gold, 0.8f));
                F.Anchor(chip.rectTransform, new Vector2(0.5f, 1f), new Vector2(240, 54), new Vector2(0, 40));
                var bt = F.Label(chip.transform, e.Badge.StartsWith("LEGEND") || e.Badge == "BONUS" ? F.Spaced(e.Badge) : e.Badge, 24, F.Gold, TextAnchor.MiddleCenter, W.Semi);
                F.Stretch(bt.rectTransform);
            }

            // 상자 입구(아래)에서 떠오르기
            var from = new Vector2(0, -420);
            for (float t = 0; t < 0.55f; t += Time.unscaledDeltaTime)
            {
                float u = EaseOutCubic(t / 0.55f);
                focus.anchoredPosition = Vector2.Lerp(from, Vector2.zero, u);
                focus.localScale = Vector3.one * Mathf.Lerp(0.35f, 1f, u);
                fg.alpha = Mathf.Clamp01(t / 0.25f);
                yield return null;
            }
            focus.anchoredPosition = Vector2.zero; focus.localScale = Vector3.one; fg.alpha = 1f;

            // 개수 (탭하면 바로)
            _tapped = false;
            float dur = Mathf.Min(0.6f, 0.1f * e.Count);
            for (float t = 0; t < dur && !_tapped; t += Time.unscaledDeltaTime)
            {
                countT.text = "× " + Mathf.Max(1, Mathf.CeilToInt(e.Count * t / dur));
                yield return null;
            }
            countT.text = "× " + e.Count;
            float hold = special ? 1.4f : 0.8f;
            for (float t = 0; t < hold && !_tapped; t += Time.unscaledDeltaTime)
            {
                art.anchoredPosition = new Vector2(0, -20 + Mathf.Sin(t * 2.4f) * 6f);
                yield return null;
            }
            _tapped = false;

            // 위쪽 줄 칸 만들기
            var slot = F.Rect(_results, "Got:" + e.Id);
            var sg = slot.gameObject.AddComponent<CanvasGroup>();
            sg.alpha = 0f;
            var sArt = MakeArt(slot, e, 112);
            sArt.anchorMin = sArt.anchorMax = new Vector2(0.5f, 1f);
            sArt.pivot = new Vector2(0.5f, 1f);
            sArt.anchoredPosition = new Vector2(0, -8);
            if (special)
            {
                var ring = F.Panel(slot, "Ring", F.WithAlpha(F.Gold, 0.9f));
                ring.sprite = F.RingSprite; ring.raycastTarget = false;
                F.Anchor(ring.rectTransform, new Vector2(0.5f, 1f), new Vector2(132, 132), new Vector2(0, 2));
                ring.transform.SetAsFirstSibling();
            }
            var sn = F.Label(slot, name, 24, F.TextMuted, TextAnchor.MiddleCenter, W.Regular);
            F.Anchor(sn.rectTransform, new Vector2(0.5f, 0f), new Vector2(150, 36), new Vector2(0, 44));
            var sc = F.Label(slot, "× " + e.Count, 30, F.TextPrimary, TextAnchor.MiddleCenter, W.Semi);
            F.Anchor(sc.rectTransform, new Vector2(0.5f, 0f), new Vector2(150, 44), new Vector2(0, 2));
            Canvas.ForceUpdateCanvases();

            // 날아가기: 그림만 작아지며 칸으로
            Vector3 start = art.position, target = sArt.position;
            float startScale = 1f, endScale = 112f / 250f;
            nameT.gameObject.SetActive(false); countT.gameObject.SetActive(false);
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                float u = EaseInOut(t / 0.4f);
                art.position = Vector3.Lerp(start, target, u);
                art.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, u);
                halo.color = F.WithAlpha(halo.color, Mathf.Lerp(halo.color.a, 0f, u));
                foreach (Transform ch in focus) if (ch != art && ch != halo.transform) ch.gameObject.SetActive(false);
                yield return null;
            }
            Destroy(focus.gameObject);
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { sg.alpha = t / 0.25f; yield return null; }
            sg.alpha = 1f;
        }

        /// <summary>재료는 아이콘, 완성 아이템은 3D 미리보기 그림</summary>
        private static RectTransform MakeArt(RectTransform parent, Entry e, float size)
        {
            if (e.IsItem)
            {
                var rt = F.Rect(parent, "Art");
                var raw = rt.gameObject.AddComponent<RawImage>();
                raw.texture = ItemThumbnails.Get(e.Id);
                raw.raycastTarget = false;
                rt.sizeDelta = new Vector2(size, size);
                return rt;
            }
            var img = F.Icon(parent, e.Id, size);
            if (img.sprite == null) { img.sprite = F.CircleSprite; img.color = F.Lavender; }
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img.rectTransform;
        }

        private static void SetAlpha(RectTransform rt, float a)
        {
            var g = rt.GetComponent<Graphic>();
            if (g != null) g.color = F.WithAlpha(g.color, a);
        }

        private static float EaseOutCubic(float u) { u = Mathf.Clamp01(u); float x = 1f - u; return 1f - x * x * x; }
        private static float EaseInOut(float u) { u = Mathf.Clamp01(u); return u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) / 2f; }
    }
}
