using System.Collections.Generic;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 밤하늘에 떠 있는 숲 섬. 
    /// - 윗면: 완만한 언덕 + 부드러운 음영 + 여러 초록이 섞인 잔디 텍스처
    /// - 옆면/아래: 흙과 보랏빛 바위 지층이 보이는 떠 있는 섬, 가장자리엔 늘어진 덩굴
    /// - 장식: 가장자리 나무 숲, 풀 무리, 꽃밭, 조약돌, 반딧불 (터치/배치에는 영향 없음)
    /// </summary>
    public class FloatingIsland : MonoBehaviour
    {
        public float Radius = 12f;
        private const float Cell = 0.5f;
        private const float Seed = 37.3f;

        // 잔디 색 (텍스처로 부드럽게 섞음)
        private static readonly Color GrassDeep = new Color(0.24f, 0.47f, 0.33f);
        private static readonly Color GrassMid = new Color(0.36f, 0.62f, 0.38f);
        private static readonly Color GrassLight = new Color(0.55f, 0.74f, 0.42f);
        private static readonly Color Meadow = new Color(0.66f, 0.78f, 0.46f);
        private static readonly Color Moss = new Color(0.20f, 0.40f, 0.34f);
        private static readonly Color Soil = new Color(0.47f, 0.34f, 0.28f);
        private static readonly Color SoilDark = new Color(0.33f, 0.24f, 0.24f);
        private static readonly Color RockPurple = new Color(0.36f, 0.32f, 0.48f);
        private static readonly Color RockDeep = new Color(0.22f, 0.20f, 0.34f);

        /// <summary>(x,z) 위치의 땅 높이. 아이템을 놓을 때도 이 높이를 써요.</summary>
        public float HeightAt(float x, float z)
        {
            float r = new Vector2(x, z).magnitude / Radius;
            float n = Mathf.PerlinNoise(x * 0.13f + Seed, z * 0.13f + Seed) - 0.5f;
            float n2 = Mathf.PerlinNoise(x * 0.37f + Seed * 2, z * 0.37f) - 0.5f;
            float h = n * 0.7f + n2 * 0.06f;
            if (r > 0.86f) h -= Mathf.Pow((r - 0.86f) / 0.14f, 2f) * 0.35f; // 가장자리는 둥글게 내려감
            return h;
        }

        public void Build()
        {
            BuildTop();
            BuildSides();
            Scatter();
            Fireflies.Create(transform, Radius);
        }

        private static Material TexturedMat(Texture2D tex)
        {
            var m = new Material(LowPolyModels.Mat(Color.white)) { mainTexture = tex };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
            return m;
        }

        private static float Fbm(float x, float y, int oct)
        {
            float v = 0, amp = 0.5f, f = 1f;
            for (int i = 0; i < oct; i++) { v += (Mathf.PerlinNoise(x * f + 31.7f * i, y * f + 17.3f * i) - 0.5f) * amp; f *= 2.03f; amp *= 0.5f; }
            return v; // 대략 -0.5~0.5
        }

        // ---------- 윗면: 부드러운 잔디 (매끈한 음영 + 그림 같은 잔디 텍스처) ----------
        private Texture2D GrassTexture()
        {
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float wx = (x / (n - 1f) - 0.5f) * Radius * 2f, wz = (y / (n - 1f) - 0.5f) * Radius * 2f;
                float big = Fbm(wx * 0.09f, wz * 0.09f, 3);        // 넓은 색 얼룩
                float mid = Fbm(wx * 0.35f + 50, wz * 0.35f, 3);    // 잔디 결
                float fine = Fbm(wx * 1.6f + 9, wz * 1.6f + 4, 2);  // 아주 작은 결
                Color c = Color.Lerp(GrassMid, GrassLight, Mathf.SmoothStep(0, 1, 0.5f + big * 1.6f));
                c = Color.Lerp(c, GrassDeep, Mathf.Clamp01(-big * 2.2f - 0.15f));
                float meadow = Mathf.Clamp01((Fbm(wx * 0.14f + 200, wz * 0.14f + 80, 2) - 0.12f) * 4f);
                c = Color.Lerp(c, Meadow, meadow * 0.55f);           // 햇살 받은 듯한 밝은 풀밭
                float moss = Mathf.Clamp01((Fbm(wx * 0.2f + 400, wz * 0.2f, 2) - 0.14f) * 4f);
                c = Color.Lerp(c, Moss, moss * 0.6f);                // 이끼 진 곳
                c *= 1f + mid * 0.22f + fine * 0.12f;
                float r = Mathf.Sqrt(wx * wx + wz * wz) / Radius;
                if (r > 0.9f) c = Color.Lerp(c, GrassDeep * 0.85f, Mathf.Clamp01((r - 0.9f) / 0.1f) * 0.6f);
                c.a = 1f;
                px[y * n + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private void BuildTop()
        {
            int n = Mathf.CeilToInt(Radius * 2f / Cell) + 1;
            var index = new int[n, n];
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float x = -Radius + i * Cell, z = -Radius + j * Cell;
                var p = new Vector2(x, z);
                if (p.magnitude > Radius + Cell * 1.5f) { index[i, j] = -1; continue; }
                if (p.magnitude > Radius) p = p.normalized * Radius; // 가장자리는 원 위로 당김
                index[i, j] = verts.Count;
                verts.Add(new Vector3(p.x, HeightAt(p.x, p.y), p.y));
                uvs.Add(new Vector2(p.x / (Radius * 2f) + 0.5f, p.y / (Radius * 2f) + 0.5f));
            }
            var tris = new List<int>();
            for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < n - 1; j++)
            {
                int a = index[i, j], b = index[i, j + 1], c = index[i + 1, j + 1], d = index[i + 1, j];
                if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                tris.AddRange(new[] { a, b, c, a, c, d });
            }

            var mesh = new Mesh { name = "IslandTop", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); // 꼭짓점을 공유해서 매끈하게 음영
            mesh.RecalculateBounds();

            var go = new GameObject("Ground");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = TexturedMat(GrassTexture());
            go.AddComponent<MeshCollider>().sharedMesh = mesh; // 탭한 위치 찾기용
        }

        // ---------- 옆면 + 아래 (떠 있는 섬): 흙 → 보랏빛 바위 층 ----------
        private static Texture2D CliffTexture()
        {
            const int w = 128, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = 1f - y / (h - 1f);                 // 0=위(잔디 가장자리), 1=맨 아래
                float u = x / (float)w;
                float wob = (Mathf.PerlinNoise(u * 12f, 3.3f) - 0.5f) * 0.06f;
                float vv = v + wob;
                Color c;
                if (vv < 0.04f) c = GrassDeep;                                              // 잔디 끝
                else if (vv < 0.24f) c = Color.Lerp(Soil, SoilDark, (vv - 0.04f) / 0.2f);    // 흙
                else c = Color.Lerp(RockPurple, RockDeep, Mathf.Clamp01((vv - 0.24f) / 0.76f)); // 바위
                float strata = Mathf.PerlinNoise(u * 3f, vv * 22f);                          // 가로 지층 무늬
                c *= 0.86f + strata * 0.26f;
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private void BuildSides()
        {
            const int segs = 96, rings = 14;
            const float depth = 6.2f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            for (int r = 0; r < rings; r++)
            {
                float t = r / (rings - 1f);
                for (int s = 0; s <= segs; s++)
                {
                    float ang = (s % segs) * Mathf.PI * 2f / segs;
                    float wobble = (Mathf.PerlinNoise(Mathf.Cos(ang) * 2f + 10f, Mathf.Sin(ang) * 2f + t * 3f) - 0.5f);
                    // 위는 넓고 아래로 갈수록 뾰족 (살짝 볼록한 모양)
                    float k = Mathf.Pow(1f - t, 0.75f);
                    float rad = r == 0 ? Radius : Radius * (0.98f * k) + wobble * 1.4f * k;
                    rad = Mathf.Max(rad, 0f);
                    float x = Mathf.Cos(ang) * rad, z = Mathf.Sin(ang) * rad;
                    float y = r == 0 ? HeightAt(x, z) : -t * depth + wobble * 0.6f * (1f - t) - 0.05f;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(s / (float)segs * 6f, 1f - t));
                }
            }
            var tris = new List<int>();
            int row = segs + 1;
            for (int r = 0; r < rings - 1; r++)
            for (int s = 0; s < segs; s++)
            {
                int a = r * row + s, b = a + 1, c = a + row + 1, d = a + row;
                tris.AddRange(new[] { a, b, c, a, c, d });
            }
            var mesh = new Mesh { name = "IslandSides" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // 바깥을 향하도록 확인 (반대면 뒤집기)
            if (Vector3.Dot(mesh.normals[row + 1], new Vector3(verts[row + 1].x, 0, verts[row + 1].z)) < 0)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();

            var go = new GameObject("IslandSides");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = TexturedMat(CliffTexture());
        }

        // ---------- 장식: 무리 지어 자연스럽게 ----------
        private void Scatter()
        {
            var root = new GameObject("Decor").transform;
            root.SetParent(transform, false);
            var rng = new System.Random(5);
            float R() => (float)rng.NextDouble();
            float Gauss() => (R() + R() + R() - 1.5f) / 1.5f;

            var grass = LowPolyModels.LoadModels("Decor/grass");
            var flowers = LowPolyModels.LoadModels("Decor/flower");
            var pebbles = LowPolyModels.LoadModels("Decor/pebble");
            var trees = LowPolyModels.LoadModels("Decor/scenery_tree");
            var pines = LowPolyModels.LoadModels("Decor/scenery_pine");
            var stones = LowPolyModels.LoadModels("Decor/stone");
            var moss = LowPolyModels.LoadModels("Decor/moss");

            Vector3 OnGround(float x, float z) => new Vector3(x, HeightAt(x, z) - 0.02f, z);
            Vector2 RandomIn(float minR, float maxR)
            {
                float a = R() * Mathf.PI * 2f, rr = Mathf.Lerp(minR, maxR, Mathf.Sqrt(R()));
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            }
            void Put(GameObject[] set, Vector2 p, float h)
            {
                if (set.Length == 0) return;
                Decor(root, set[rng.Next(set.Length)], OnGround(p.x, p.y), h, R);
            }

            // 1) 섬 가장자리를 두르는 나무 숲 (가운데는 꾸미기 공간으로 비워둠)
            int treeCount = 22;
            for (int i = 0; i < treeCount; i++)
            {
                float a = (i + R() * 0.6f) / treeCount * Mathf.PI * 2f;
                float rr = Radius - 1.0f - R() * 1.6f;
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                bool pine = R() < 0.4f;
                Put(pine ? pines : trees, p, pine ? 1.8f + R() * 0.9f : 2.2f + R() * 1.4f);
                // 나무 밑엔 풀
                for (int k = 0; k < 3; k++) Put(grass, p + new Vector2(Gauss(), Gauss()) * 0.9f, 0.25f + R() * 0.15f);
            }
            // 2) 큰 돌 몇 개
            for (int i = 0; i < 5; i++) Put(stones, RandomIn(Radius - 3f, Radius - 1.2f), 0.9f + R() * 0.8f);

            // 3) 풀 무리
            for (int g = 0; g < 16; g++)
            {
                var c = RandomIn(1.5f, Radius - 1.5f);
                int count = 6 + rng.Next(8);
                for (int k = 0; k < count; k++) Put(grass, c + new Vector2(Gauss(), Gauss()) * 1.2f, 0.2f + R() * 0.18f);
            }
            // 4) 꽃밭 (같은 색끼리 모여 핌)
            for (int f = 0; f < 7; f++)
            {
                var c = RandomIn(2f, Radius - 2f);
                if (flowers.Length == 0) break;
                var kind = flowers[rng.Next(flowers.Length)];
                int count = 5 + rng.Next(6);
                for (int k = 0; k < count; k++)
                {
                    var p = c + new Vector2(Gauss(), Gauss()) * 0.8f;
                    Decor(root, kind, OnGround(p.x, p.y), 0.26f + R() * 0.12f, R);
                }
            }
            // 5) 조약돌
            for (int i = 0; i < 16; i++) Put(pebbles, RandomIn(1f, Radius - 0.6f), 0.08f + R() * 0.1f);

            // 6) 섬 가장자리 아래로 늘어진 덩굴
            if (moss.Length > 0)
                for (int i = 0; i < 26; i++)
                {
                    float a = (i + R() * 0.5f) / 26f * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var p = dir * (Radius - 0.15f);
                    var go = LowPolyModels.InstantiateFitted(moss[0], root, 0.7f + R() * 0.7f);
                    go.transform.localPosition = new Vector3(p.x, HeightAt(p.x, p.z) - (0.7f + R() * 0.5f), p.z);
                    go.transform.localRotation = Quaternion.LookRotation(-dir);
                }

            // 작은 장식이 많아서 하나로 묶어 그리기 (폰 성능용)
            StaticBatchingUtility.Combine(root.gameObject);
        }

        private static void Decor(Transform root, GameObject prefab, Vector3 pos, float height, System.Func<float> R)
        {
            var go = LowPolyModels.InstantiateFitted(prefab, root, height);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, R() * 360f, 0);
        }
    }

    /// <summary>섬 위를 떠다니는 반딧불 (몽환적인 밤 분위기)</summary>
    public class Fireflies : MonoBehaviour
    {
        private Transform[] _flies;
        private Vector3[] _home;
        private float[] _phase;
        private SpriteRenderer[] _sr;

        public static Fireflies Create(Transform parent, float radius)
        {
            var go = new GameObject("Fireflies");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<Fireflies>();
            f.Build(radius);
            return f;
        }

        private void Build(float radius)
        {
            const int count = 22;
            var rng = new System.Random(3);
            _flies = new Transform[count]; _home = new Vector3[count]; _phase = new float[count]; _sr = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f, rad = Mathf.Sqrt((float)rng.NextDouble()) * (radius - 1f);
                _home[i] = new Vector3(Mathf.Cos(ang) * rad, 0.6f + (float)rng.NextDouble() * 1.6f, Mathf.Sin(ang) * rad);
                var go = new GameObject("Firefly");
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * 0.32f;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = UI.UIFactory.GlowSprite;
                sr.color = new Color(1f, 0.92f, 0.55f, 0.9f);
                _sr[i] = sr; _flies[i] = go.transform; _phase[i] = (float)rng.NextDouble() * 20f;
            }
        }

        private void Update()
        {
            float t = Time.time;
            var cam = Camera.main;
            for (int i = 0; i < _flies.Length; i++)
            {
                float p = _phase[i];
                _flies[i].localPosition = _home[i] + new Vector3(Mathf.Sin(t * 0.5f + p) * 0.8f, Mathf.Sin(t * 0.9f + p * 2f) * 0.3f, Mathf.Cos(t * 0.4f + p) * 0.8f);
                if (cam != null) _flies[i].rotation = cam.transform.rotation;
                var c = _sr[i].color; c.a = 0.35f + 0.6f * Mathf.Abs(Mathf.Sin(t * 1.5f + p)); _sr[i].color = c;
            }
        }
    }
}
