using System.Collections.Generic;
using DreamCraft.World;
using UnityEngine;

namespace DreamCraft.UI
{
    /// <summary>
    /// 제작/가방 카드에 쓰는 3D 아이템 미리보기 그림.
    /// 화면 밖 먼 곳에 모델을 잠깐 만들어 전용 카메라로 한 번 찍고 바로 지워요. 결과는 아이템별로 저장해 재사용.
    /// </summary>
    public static class ItemThumbnails
    {
        private const int Layer = 31;
        private const int Size = 256;
        private static readonly Vector3 Studio = new Vector3(0f, -1000f, 0f);
        private static readonly Dictionary<string, Texture> Cache = new Dictionary<string, Texture>();
        private static Camera _cam;
        private static Light _key;

        public static Texture Get(string itemId)
        {
            if (Cache.TryGetValue(itemId, out var tex) && tex != null) return tex;
            tex = Render(itemId);
            Cache[itemId] = tex;
            return tex;
        }

        private static void EnsureStudio()
        {
            if (_cam != null) return;
            var go = new GameObject("ThumbnailStudio");
            Object.DontDestroyOnLoad(go);
            go.transform.position = Studio;
            _cam = go.AddComponent<Camera>();
            _cam.enabled = false; // 직접 Render()할 때만 찍음
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0, 0, 0, 0);
            _cam.cullingMask = 1 << Layer;
            _cam.fieldOfView = 26f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 60f;

            var lightGo = new GameObject("ThumbLight");
            lightGo.transform.SetParent(go.transform, false);
            _key = lightGo.AddComponent<Light>();
            _key.type = LightType.Point;
            _key.range = 30f;
            _key.intensity = 1.4f;
            _key.color = new Color(1f, 0.96f, 0.92f);
        }

        private static Texture Render(string itemId)
        {
            EnsureStudio();
            GameObject model = null;
            try
            {
                model = LowPolyModels.Build(itemId, 0);
                if (model == null) return null;
                model.transform.position = Studio;
                model.transform.rotation = Quaternion.Euler(0f, 205f, 0f);
                SetLayer(model.transform);

                var renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return null;
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);

                float radius = Mathf.Max(b.extents.magnitude, 0.1f);
                float dist = radius / Mathf.Sin(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                var dir = new Vector3(0f, 0.42f, -1f).normalized;
                _cam.transform.position = b.center + dir * dist;
                _cam.transform.LookAt(b.center);
                _key.transform.position = b.center + new Vector3(-1.5f, 2.5f, -2.5f) * radius;

                var rt = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Thumb_" + itemId };
                _cam.targetTexture = rt;
                _cam.Render();
                _cam.targetTexture = null;
                return rt;
            }
            finally
            {
                if (model != null) Object.DestroyImmediate(model);
            }
        }

        private static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform c in t) SetLayer(c);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cache.Clear();
            _cam = null; _key = null;
        }
    }
}
