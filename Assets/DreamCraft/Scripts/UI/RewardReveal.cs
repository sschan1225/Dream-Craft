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
    /// 보상 상자 열기 연출:
    /// 상자가 떨어지며 통통 → 탭하면 흔들리다 뚜껑이 튀어 오르고 빛이 퍼짐 →
    /// 재료가 하나씩 상자에서 튀어나와 크게 보였다가 위쪽 목록으로 모임 → "확인"으로 받기.
    /// </summary>
    public class RewardReveal : MonoBehaviour
    {
        private class Entry { public string Id; public int Count; public bool IsItem; public string Badge; }

        private DreamCraftApp _app;
        private RectTransform _root, _chest, _lid, _burst, _stage, _summary;
        private CanvasGroup _dim;
        private Text _hint, _title;
        private bool _tapped;
        private readonly List<Entry> _entries = new List<Entry>();

        public static void Play(Transform parent, DreamCraftApp app)
        {
            if (!app.Data.pendingReward.HasValue) return;
            if (FindFirstObjectByType<RewardReveal>() != null) return;
            var go = new GameObject("RewardReveal");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<RewardReveal>();
            r._app = app;
            r.Collect();
            r.Build();
            r.StartCoroutine(r.Run());
        }

        private void Collect()
        {
            var p = _app.Data.pendingReward;
            foreach (var m in p.materials)
                _entries.Add(new Entry { Id = m.id, Count = m.count, Badge = m.id == MaterialIds.Soul ? $"{p.streak}일 연속!" : null });
            foreach (var it in p.items)
                _entries.Add(new Entry { Id = it.id, Count = it.count, IsItem = true, Badge = it.id == SpecialItems.MoonLantern ? "30일 연속!" : it.id == SpecialItems.WhiteTiger ? "전설!" : "보너스!" });
        }

        // ---------- 화면 만들기 ----------
        private void Build()
        {
            var canvas = F.CreateCanvas(transform, "RevealCanvas", 150);
            var dim = F.Panel(canvas.transform, "Dim", new Color(0.04f, 0.03f, 0.12f, 0.86f));
            F.Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            dim.gameObject.AddComponent<Button>().onClick.AddListener(() => _tapped = true);
            _dim = dim.gameObject.AddComponent<CanvasGroup>();
            _root = F.Stretch(F.Rect(dim.transform, "Root"));

            _title = F.Label(_root, F.Spaced("REWARD"), 30, F.Gold, TextAnchor.MiddleCenter, W.Semi);
            F.Anchor(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(900, 60), new Vector2(0, -230));

            // 위쪽: 받은 것 모아두는 곳
            _summary = F.Rect(_root, "Summary");
            F.Anchor(_summary, new Vector2(0.5f, 1f), new Vector2(960, 420), new Vector2(0, -320));
            var g = _summary.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(200, 200); g.spacing = new Vector2(20, 20);
            g.childAlignment = TextAnchor.UpperCenter;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 4;

            // 빛 (상자 뒤에서 돌며 퍼짐)
            _burst = F.Rect(_root, "Burst");
            F.Anchor(_burst, new Vector2(0.5f, 0.5f), new Vector2(900, 900), new Vector2(0, -180));
            _burst.pivot = new Vector2(0.5f, 0.5f);
            var glow = F.Circle(_burst, "Glow", F.WithAlpha(F.Gold, 0.35f), 700);
            glow.sprite = F.GlowSprite;
            F.Anchor(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(760, 760), Vector2.zero);
            glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < 12; i++)
            {
                var ray = F.MakeRounded(F.Panel(_burst, "Ray", F.WithAlpha(new Color(1f, 0.92f, 0.7f), 0.22f)), 20f);
                ray.raycastTarget = false;
                ray.rectTransform.anchorMin = ray.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                ray.rectTransform.pivot = new Vector2(0.5f, 0f);
                ray.rectTransform.sizeDelta = new Vector2(i % 2 == 0 ? 46 : 26, 440);
                ray.rectTransform.localRotation = Quaternion.Euler(0, 0, i * 30f);
            }
            _burst.localScale = Vector3.zero;

            // 상자
            _chest = F.Rect(_root, "Chest");
            F.Anchor(_chest, new Vector2(0.5f, 0.5f), new Vector2(250, 230), new Vector2(0, -260));
            _chest.pivot = new Vector2(0.5f, 0f);
            AppUI.BuildChest(_chest);
            _chest.localScale = Vector3.one * 1.7f;
            _lid = (RectTransform)_chest.Find("Lid");
            // 뚜껑에 붙은 장식(자물쇠/띠 윗부분)은 몸통에 남겨도 자연스러워요

            // 가운데: 지금 나온 재료를 크게 보여주는 곳
            _stage = F.Rect(_root, "Stage");
            F.Anchor(_stage, new Vector2(0.5f, 0.5f), new Vector2(600, 600), new Vector2(0, 120));
            _stage.pivot = new Vector2(0.5f, 0.5f);

            _hint = F.Label(_root, "탭해서 열기", 36, F.TextSecondary, TextAnchor.MiddleCenter, W.Semi);
            F.Anchor(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(900, 80), new Vector2(0, 260));
        }

        // ---------- 연출 ----------
        private IEnumerator Run()
        {
            // 1) 상자가 위에서 떨어져 통통
            var basePos = _chest.anchoredPosition;
            for (float t = 0; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                float u = t / 0.7f;
                _dim.alpha = Mathf.Clamp01(u * 3f);
                float y = Bounce(u);
                _chest.anchoredPosition = basePos + new Vector2(0, (1f - y) * 900f);
                yield return null;
            }
            _chest.anchoredPosition = basePos;

            // 2) 탭 기다리기 (상자가 살짝 들썩)
            _tapped = false;
            float wob = 0f;
            while (!_tapped)
            {
                wob += Time.unscaledDeltaTime;
                _chest.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(wob * 9f) * (Mathf.Repeat(wob, 1.6f) < 0.5f ? 4f : 0f));
                _hint.color = F.WithAlpha(F.TextSecondary, 0.55f + 0.45f * Mathf.Sin(wob * 3f));
                yield return null;
            }
            _hint.text = "";

            // 3) 부르르 떨다가 뚜껑이 튀어 오름 + 빛
            for (float t = 0; t < 0.45f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.45f;
                _chest.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 70f) * 7f * k);
                _chest.localScale = Vector3.one * (1.7f + k * 0.15f);
                yield return null;
            }
            _chest.localRotation = Quaternion.identity;
            var lidStart = _lid.anchoredPosition;
            for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                float u = t / 0.5f;
                _lid.anchoredPosition = lidStart + new Vector2(u * 60f, Mathf.Sin(u * Mathf.PI * 0.8f) * 160f);
                _lid.localRotation = Quaternion.Euler(0, 0, -u * 55f);
                _chest.localScale = Vector3.one * Mathf.Lerp(1.85f, 1.6f, u);
                _burst.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01(u * 1.4f));
                yield return null;
            }
            StartCoroutine(SpinBurst());

            // 4) 재료가 하나씩 튀어나옴
            foreach (var e in _entries)
            {
                yield return Pop(e);
            }

            // 5) 마무리: 놀러 온 동물 안내 + 확인
            _stage.gameObject.SetActive(false);
            var p = _app.Data.pendingReward;
            string note = !string.IsNullOrEmpty(p.visitorItemId)
                ? $"꿈 토템을 보고 {CraftingDatabase.DisplayName(p.visitorItemId)}가 놀러 왔어요!"
                : p.streak >= 2 ? $"{p.streak}일 연속 성공! 오늘 밤도 지켜봐요" : "오늘 밤도 푹 자요";
            var nl = F.Label(_root, note, 34, F.TextPrimary, TextAnchor.MiddleCenter, W.Semi);
            F.Anchor(nl.rectTransform, new Vector2(0.5f, 0f), new Vector2(900, 80), new Vector2(0, 400));
            var ok = F.Button(_root, "받기", null, F.ButtonStyle.Gold, 40, 36f);
            F.Anchor((RectTransform)ok.transform, new Vector2(0.5f, 0f), new Vector2(600, 140), new Vector2(0, 220));
            bool done = false;
            ok.onClick.AddListener(() => done = true);
            while (!done) yield return null;

            _app.ClaimRewardQuiet();
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { _dim.alpha = 1f - t / 0.25f; yield return null; }
            Destroy(gameObject);
        }

        /// <summary>재료 하나: 상자에서 튀어나와 크게 → 개수 올라가기 → 위쪽 목록으로 날아감</summary>
        private IEnumerator Pop(Entry e)
        {
            var card = F.Rect(_stage, "Pop:" + e.Id);
            F.Anchor(card, new Vector2(0.5f, 0.5f), new Vector2(360, 460), Vector2.zero);
            card.pivot = new Vector2(0.5f, 0.5f);
            var art = MakeArt(card, e, 300);
            F.Anchor(art, new Vector2(0.5f, 1f), new Vector2(300, 300), new Vector2(0, 0));
            string name = e.IsItem ? CraftingDatabase.DisplayName(e.Id) : MaterialIds.DisplayName(e.Id);
            var nameT = F.Label(card, name, 44, F.TextPrimary, TextAnchor.MiddleCenter, W.Bold);
            F.Anchor(nameT.rectTransform, new Vector2(0.5f, 0f), new Vector2(500, 70), new Vector2(0, 80));
            var countT = F.Label(card, "×0", 56, F.Gold, TextAnchor.MiddleCenter, W.Bold);
            F.Anchor(countT.rectTransform, new Vector2(0.5f, 0f), new Vector2(400, 80), new Vector2(0, 0));
            if (!string.IsNullOrEmpty(e.Badge))
            {
                var b = F.MakeRounded(F.Panel(card, "Badge", F.Gold), 24f);
                F.Anchor(b.rectTransform, new Vector2(0.5f, 1f), new Vector2(240, 60), new Vector2(0, 50));
                var bt = F.Label(b.transform, e.Badge, 28, F.TextOnGold, TextAnchor.MiddleCenter, W.Bold);
                F.Stretch(bt.rectTransform);
            }

            // 상자 입구에서 위로 튀어나오기
            var from = new Vector2(0, -360);
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                float u = t / 0.4f;
                card.anchoredPosition = Vector2.Lerp(from, Vector2.zero, EaseOut(u)) + new Vector2(0, Mathf.Sin(u * Mathf.PI) * 80f);
                card.localScale = Vector3.one * EaseOutBack(u);
                card.localRotation = Quaternion.Euler(0, 0, (1f - u) * 25f);
                yield return null;
            }
            card.localScale = Vector3.one; card.localRotation = Quaternion.identity; card.anchoredPosition = Vector2.zero;

            // 개수 올라가기 (탭하면 바로)
            _tapped = false;
            float dur = Mathf.Min(0.7f, 0.12f * e.Count);
            for (float t = 0; t < dur && !_tapped; t += Time.unscaledDeltaTime)
            {
                countT.text = "×" + Mathf.Max(1, Mathf.CeilToInt(e.Count * t / dur));
                art.localScale = Vector3.one * (1f + Mathf.Sin(t * 30f) * 0.03f);
                yield return null;
            }
            countT.text = "×" + e.Count;
            art.localScale = Vector3.one;
            for (float t = 0; t < 0.5f && !_tapped; t += Time.unscaledDeltaTime) yield return null;
            _tapped = false;

            // 위쪽 목록 칸으로 날아가기
            var slot = F.MakeRounded(F.Panel(_summary, "Got:" + e.Id, new Color(1, 1, 1, 0.08f)), 32f);
            F.AddOutline(slot, 32f, e.IsItem ? F.WithAlpha(F.Gold, 0.8f) : F.GlassBorder);
            var sArt = MakeArt(slot.rectTransform, e, 130);
            F.Anchor(sArt, new Vector2(0.5f, 1f), new Vector2(130, 130), new Vector2(0, -12));
            var sc = F.Label(slot.transform, "×" + e.Count, 30, F.TextPrimary, TextAnchor.MiddleCenter, W.Bold);
            F.Anchor(sc.rectTransform, new Vector2(0.5f, 0f), new Vector2(180, 50), new Vector2(0, 8));
            var slotGroup = slot.gameObject.AddComponent<CanvasGroup>();
            slotGroup.alpha = 0f;
            Canvas.ForceUpdateCanvases();
            Vector3 target = slot.rectTransform.position, start = card.position;
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                float u = EaseOut(t / 0.3f);
                card.position = Vector3.Lerp(start, target, u);
                card.localScale = Vector3.one * Mathf.Lerp(1f, 0.4f, u);
                yield return null;
            }
            Destroy(card.gameObject);
            slotGroup.alpha = 1f;
            for (float t = 0; t < 0.15f; t += Time.unscaledDeltaTime)
            {
                slot.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t / 0.15f * Mathf.PI) * 0.12f);
                yield return null;
            }
            slot.rectTransform.localScale = Vector3.one;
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
            return img.rectTransform;
        }

        private IEnumerator SpinBurst()
        {
            while (_burst != null)
            {
                _burst.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * 14f);
                yield return null;
            }
        }

        private static float EaseOut(float u) => 1f - (1f - u) * (1f - u);
        private static float EaseOutBack(float u) { const float c = 1.70158f; float x = u - 1f; return 1f + (c + 1f) * x * x * x + c * x * x; }
        private static float Bounce(float u)
        {
            if (u < 0.55f) { float k = u / 0.55f; return k * k; }
            if (u < 0.8f) { float k = (u - 0.55f) / 0.25f; return 1f - Mathf.Sin(k * Mathf.PI) * 0.12f; }
            float k2 = (u - 0.8f) / 0.2f; return 1f - Mathf.Sin(k2 * Mathf.PI) * 0.04f;
        }
    }
}
