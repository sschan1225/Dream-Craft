using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 숲 위의 몽환적인 밤하늘: 어두운 라벤더 하늘 + 반짝이는 별 + 은은한 달빛 조명.
    /// 별은 SpriteRenderer(기본 Sprite 셰이더)로 만들어서 빌드에서도 셰이더가 빠지지 않아요.
    /// </summary>
    public class NightSky : MonoBehaviour
    {
        public static readonly Color SkyColor = new Color(0.36f, 0.31f, 0.60f);  // 조금 어두운 라벤더
        private static readonly Color Zenith = new Color(0.09f, 0.08f, 0.22f);   // 하늘 꼭대기: 깊은 남색
        private static readonly Color MidSky = new Color(0.24f, 0.19f, 0.46f);
        private static readonly Color Horizon = new Color(0.50f, 0.40f, 0.70f);  // 지평선: 라벤더 빛
        private const float BackdropDistance = 150f;
        private Camera _cam;
        private Transform _backdrop;
        private const int StarCount = 160;
        private const float Radius = 80f;

        private SpriteRenderer[] _stars;
        private float[] _phase, _speed, _baseAlpha;

        public static NightSky Create(Transform parent, Camera cam)
        {
            var go = new GameObject("NightSky");
            go.transform.SetParent(parent, false);
            var sky = go.AddComponent<NightSky>();
            sky.Build(cam);
            return sky;
        }

        private void Build(Camera cam)
        {
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Horizon;
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, BackdropDistance + 20f);
                cam.allowMSAA = true;
                _cam = cam;
                BuildBackdrop();
            }
            SetupLighting();
            BuildMoon();

            var sprite = UI.UIFactory.CircleSprite;
            var rng = new System.Random(11);
            _stars = new SpriteRenderer[StarCount];
            _phase = new float[StarCount]; _speed = new float[StarCount]; _baseAlpha = new float[StarCount];
            for (int i = 0; i < StarCount; i++)
            {
                // 지평선 위쪽 반구에 고르게 뿌리기
                float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                float elev = Mathf.Asin(Mathf.Lerp(0.05f, 1f, (float)rng.NextDouble()));
                var dir = new Vector3(Mathf.Cos(elev) * Mathf.Cos(yaw), Mathf.Sin(elev), Mathf.Cos(elev) * Mathf.Sin(yaw));
                var star = new GameObject("Star");
                star.transform.SetParent(transform, false);
                star.transform.localPosition = dir * Radius;
                star.transform.rotation = Quaternion.LookRotation(dir); // 가운데(월드)를 바라보게
                float size = Mathf.Lerp(0.25f, 0.9f, (float)rng.NextDouble() * (float)rng.NextDouble());
                star.transform.localScale = Vector3.one * size;
                var sr = star.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                bool gold = rng.NextDouble() < 0.15;
                _baseAlpha[i] = Mathf.Lerp(0.5f, 1f, (float)rng.NextDouble());
                sr.color = gold ? new Color(1f, 0.85f, 0.55f, _baseAlpha[i]) : new Color(1f, 0.98f, 0.92f, _baseAlpha[i]);
                _stars[i] = sr;
                _phase[i] = (float)rng.NextDouble() * 10f;
                _speed[i] = Mathf.Lerp(0.8f, 2.5f, (float)rng.NextDouble());
            }
        }

        /// <summary>카메라 뒤에 붙은 그라데이션 하늘 (위는 깊은 남색, 아래는 라벤더)</summary>
        private void BuildBackdrop()
        {
            const int h = 256;
            var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f); // 0=아래, 1=위
                Color c = t < 0.45f ? Color.Lerp(Horizon, MidSky, Mathf.SmoothStep(0, 1, t / 0.45f))
                                    : Color.Lerp(MidSky, Zenith, Mathf.SmoothStep(0, 1, (t - 0.45f) / 0.55f));
                tex.SetPixel(0, y, c); tex.SetPixel(1, y, c);
            }
            tex.Apply();
            var go = new GameObject("SkyGradient");
            go.transform.SetParent(_cam.transform, false);
            go.transform.localPosition = new Vector3(0, 0, BackdropDistance);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 1f);
            sr.sortingOrder = -1000; // 별/반딧불보다 먼저(뒤에) 그림
            _backdrop = go.transform;
            FitBackdrop();
        }

        private void FitBackdrop()
        {
            if (_backdrop == null || _cam == null) return;
            float height = 2f * BackdropDistance * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.15f;
            float width = height * Mathf.Max(_cam.aspect, 0.3f) * 1.15f;
            _backdrop.localScale = new Vector3(width / 2f, height / 256f, 1f);
        }

        /// <summary>
        /// 조명: 부드러운 달빛(그림자) + 반대편 보랏빛 보조광 + 위/옆/아래가 다른 주변광 + 먼 곳은 하늘색 안개.
        /// 안티에일리어싱과 그림자 품질도 올려서 계단 현상과 거친 그림자를 줄여요.
        /// </summary>
        private void SetupLighting()
        {
            Light key = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { key = l; break; }
            if (key == null) key = new GameObject("Moonlight").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.94f, 0.90f);
            key.intensity = 1.05f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.6f;
            key.shadowBias = 0.04f;
            key.shadowNormalBias = 0.3f;
            key.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.type = LightType.Directional;
            fill.color = new Color(0.62f, 0.54f, 1f);
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(22f, 150f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.46f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.32f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.24f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.36f, 0.30f, 0.58f);
            RenderSettings.fogStartDistance = 34f;
            RenderSettings.fogEndDistance = 95f;

            QualitySettings.antiAliasing = 4;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.shadowDistance = 55f;
            QualitySettings.shadowCascades = 2;
        }

        /// <summary>하늘에 뜬 달 + 은은한 달무리</summary>
        private void BuildMoon()
        {
            var dir = Quaternion.Euler(-24f, 150f, 0f) * Vector3.forward;
            var moon = new GameObject("Moon");
            moon.transform.SetParent(transform, false);
            moon.transform.localPosition = dir * 90f;
            moon.transform.rotation = Quaternion.LookRotation(dir);
            var halo = new GameObject("Halo").AddComponent<SpriteRenderer>();
            halo.transform.SetParent(moon.transform, false);
            halo.sprite = UI.UIFactory.GlowSprite;
            halo.color = new Color(1f, 0.92f, 0.80f, 0.45f);
            halo.transform.localScale = Vector3.one * 26f;
            halo.sortingOrder = -900;
            var disc = new GameObject("Disc").AddComponent<SpriteRenderer>();
            disc.transform.SetParent(moon.transform, false);
            disc.sprite = UI.UIFactory.CircleSprite;
            disc.color = new Color(1f, 0.95f, 0.84f, 1f);
            disc.transform.localScale = Vector3.one * 4.2f;
            disc.sortingOrder = -899;
        }

        private void LateUpdate() => FitBackdrop();

        private void Update()
        {
            if (_stars == null) return;
            float t = Time.time;
            for (int i = 0; i < _stars.Length; i++)
            {
                var c = _stars[i].color;
                c.a = _baseAlpha[i] * (0.65f + 0.35f * Mathf.Sin(t * _speed[i] + _phase[i])); // 반짝반짝
                _stars[i].color = c;
            }
        }
    }
}
