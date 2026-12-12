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
                cam.backgroundColor = SkyColor;
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, Radius * 2f);
            }

            // 달빛 조명: 살짝 보랏빛, 너무 어둡지 않게
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.color = new Color(0.82f, 0.78f, 1f);
                l.intensity = 0.85f;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.38f, 0.62f);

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
