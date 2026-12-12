using System.Collections.Generic;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 밤하늘에 떠 있는 숲 섬. 
    /// - 윗면: 완만한 언덕 + 부드러운 음영 + 여러 초록이 섞인 잔디 텍스처
    /// - 옆면/아래: 흙과 보랏빛 바위 지층이 보이는 떠 있는 섬, 빙산처럼 뾰족한 아랫부분
    /// - 장식: 가장자리 나무 숲, 풀 무리, 꽃밭, 조약돌, 반딧불 (터치/배치에는 영향 없음)
    /// </summary>
    public class FloatingIsland : MonoBehaviour
    {
        public float Radius = 12f;
        private const float Cell = 0.5f;
        private const float Seed = 37.3f;

        // 잔디 색 (텍스처로 부드럽게 섞음)
        private static readonly Color GrassDeep = new Color(0.24f, 0.47f, 0.33f);
        private static readonly Color GrassMid = new Color(0.36f, 0.60f, 0.32f);
        private static readonly Color GrassLight = new Color(0.50f, 0.72f, 0.36f);
        private static readonly Color Meadow = new Color(0.66f, 0.78f, 0.46f);
        private static readonly Color Moss = new Color(0.20f, 0.40f, 0.34f);
        private static readonly Color Soil = new Color(0.47f, 0.34f, 0.28f);
        private static readonly Color SoilDark = new Color(0.33f, 0.24f, 0.24f);
        private static readonly Color RockPurple = new Color(0.44f, 0.39f, 0.58f);
        private static readonly Color RockDeep = new Color(0.27f, 0.24f, 0.42f);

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
        private Texture2D _grassTex;
        private Texture2D GrassTexture()
        {
            if (_grassTex != null) return _grassTex;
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
                c = Color.Lerp(c, Meadow, meadow * 0.35f);           // 햇살 받은 듯한 밝은 풀밭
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
            _grassTex = tex;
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
                if (vv < 0.025f) c = GrassDeep;                                             // 잔디 끝
                else if (vv < 0.07f) c = Color.Lerp(GrassDeep, Soil, (vv - 0.025f) / 0.045f); // 잔디 뿌리 → 흙
                else if (vv < 0.16f) c = Color.Lerp(Soil, RockPurple, Mathf.SmoothStep(0, 1, (vv - 0.07f) / 0.09f)); // 흙 → 바위
                else c = Color.Lerp(RockPurple, RockDeep, Mathf.Clamp01((vv - 0.16f) / 0.84f)); // 바위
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
            var cliff = TexturedMat(CliffTexture());
            // 큰 섬 몸통: 빙산처럼 아래로 길게 뾰족
            RockBody("IslandSides", transform, Vector3.zero, Radius, 13f, 7.1f, cliff, true, HeightAt);
            // 몸통 아래에 매달린 작은 바위 뿔들 (불규칙한 실루엣)
            var spikes = new[] { new Vector3(4.2f, -3.2f, 2.0f), new Vector3(-3.6f, -3.8f, -3.0f), new Vector3(1.2f, -5.0f, -4.6f), new Vector3(-4.6f, -2.8f, 3.4f), new Vector3(5.2f, -2.2f, -3.2f) };
            float[] sizes = { 3.4f, 3.0f, 2.4f, 2.6f, 2.2f };
            for (int i = 0; i < spikes.Length; i++)
                RockBody("Spike" + i, transform, spikes[i], sizes[i], sizes[i] * 2.6f, 17.3f * (i + 1), cliff, false, null);

            // 주변에 떠 있는 작은 섬들 (하늘에 떠다니는 느낌)
            var grassMat = TexturedMat(GrassTexture());
            // 카메라가 도는 길(반지름 약 26)보다 멀리 둬서 화면 앞을 가리지 않게
            var minis = new[] { new Vector3(-36f, -2f, 22f), new Vector3(30f, -7f, 30f) };
            float[] miniR = { 3.2f, 2.6f };
            for (int i = 0; i < minis.Length; i++)
            {
                var mini = new GameObject("MiniIsland" + i).transform;
                mini.SetParent(transform, false);
                mini.localPosition = minis[i];
                float r = miniR[i];
                RockBody("Body", mini, Vector3.zero, r, r * 3.2f, 41f + i * 13f, cliff, true, null);
                GrassCap(mini, r, grassMat);
                mini.gameObject.AddComponent<Bob>().Init(0.25f + i * 0.08f, i * 1.7f);
            }
        }

        /// <summary>
        /// 위가 넓고 아래로 뾰족해지는 바위 덩어리 (빙산을 뒤집은 모양).
        /// 각도마다 반지름이 조금씩 달라 울퉁불퉁하고, 세로 골이 있어 바위처럼 보여요.
        /// </summary>
        private static void RockBody(string name, Transform parent, Vector3 offset, float topRadius, float depth, float seed,
            Material mat, bool flatTop, System.Func<float, float, float> topHeight)
        {
            const int segs = 72, rings = 18;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            for (int r = 0; r < rings; r++)
            {
                float t = r / (rings - 1f);
                for (int s = 0; s <= segs; s++)
                {
                    float ang = (s % segs) * Mathf.PI * 2f / segs;
                    float cx = Mathf.Cos(ang), sz = Mathf.Sin(ang);
                    // 큰 굴곡 + 세로 골(바위 결)
                    float lobe = Mathf.PerlinNoise(cx * 1.3f + seed, sz * 1.3f + t * 1.6f) - 0.5f;
                    float ridge = Mathf.PerlinNoise(cx * 4f + seed * 2f, sz * 4f + t * 0.6f) - 0.5f;
                    // 윗부분은 거의 그대로, 아래로 갈수록 빠르게 좁아짐 (살짝 볼록)
                    // 가장자리 바로 아래부터 둥글게 안쪽으로 들어가며 끝으로 갈수록 뾰족 (빙산 모양)
                    float k = Mathf.Pow(1f - t, 0.62f);
                    float rough = Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(t * 3f)); // 윗가장자리는 매끈, 아래는 울퉁불퉁
                    float rad = topRadius * (r == 0 ? 1f : k * 0.97f * (1f + (lobe * 0.5f + ridge * 0.25f) * rough));
                    rad = Mathf.Max(rad, 0f);
                    float x = cx * rad, z = sz * rad;
                    float y = r == 0
                        ? (topHeight != null ? topHeight(x, z) : 0f)
                        : -t * depth + lobe * depth * 0.06f * (1f - t);
                    // 맨 아래 끝은 한 점으로 살짝 비켜서 자연스럽게
                    if (r == rings - 1) { x = topRadius * 0.12f; z = topRadius * -0.08f; y = -depth; }
                    else if (r > 0) { x += topRadius * 0.12f * t * t; z -= topRadius * 0.08f * t * t; } // 끝이 살짝 한쪽으로 휘게
                    verts.Add(offset + new Vector3(x, y - (r == 0 ? 0f : 0.02f), z));
                    uvs.Add(new Vector2(s / (float)segs * Mathf.Max(2f, topRadius * 0.5f), 1f - t));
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
            if (!flatTop) // 윗면 뚜껑 (매달린 바위는 위가 보일 수 있어서)
            {
                int center = verts.Count;
                verts.Add(offset); uvs.Add(new Vector2(0.5f, 1f));
                for (int s = 0; s < segs; s++) tris.AddRange(new[] { center, s + 1, s });
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // 바깥을 향하도록 확인 (반대면 뒤집기)
            int probe = row * (rings / 2);
            var outward = verts[probe] - offset; outward.y = 0;
            if (Vector3.Dot(mesh.normals[probe], outward) < 0)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>작은 섬 윗면 잔디 (살짝 볼록한 원판)</summary>
        private static void GrassCap(Transform parent, float radius, Material mat)
        {
            const int segs = 48;
            var verts = new List<Vector3> { new Vector3(0, 0.18f, 0) };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            for (int s = 0; s <= segs; s++)
            {
                float a = s * Mathf.PI * 2f / segs;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.1f, 0.5f + Mathf.Sin(a) * 0.1f));
            }
            var tris = new List<int>();
            for (int s = 1; s <= segs; s++) tris.AddRange(new[] { 0, s + 1, s });
            var mesh = new Mesh { name = "GrassCap" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            }
            var go = new GameObject("GrassCap");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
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

            // 1) 빽빽한 숲: 가운데(꾸미기 공간)를 빼고, 바깥으로 갈수록 촘촘하게
            var bushes = LowPolyModels.LoadModels("Decor/shrub");
            // 숲 무리(작은 숲) 몇 개 + 드문드문 홀로 선 나무. 무리 사이엔 빈 풀밭을 남겨요.
            const float clearing = 5.5f;
            var placed = new List<Vector2>();
            bool TryTree(Vector2 p, float minGap)
            {
                if (p.magnitude > Radius - 0.7f || p.magnitude < clearing) return false;
                foreach (var q in placed) if ((q - p).sqrMagnitude < minGap * minGap) return false;
                placed.Add(p);
                bool pine = R() < 0.35f;
                float hgt = pine ? 2.4f + R() * 1.4f : 2.2f + R() * 1.5f;
                Put(pine ? pines : trees, p, hgt);
                if (R() < 0.5f) Put(grass, p + new Vector2(Gauss(), Gauss()) * 0.7f, 0.25f + R() * 0.15f);
                return true;
            }
            int groves = 6;
            float groveStart = R() * Mathf.PI * 2f;
            for (int g = 0; g < groves; g++)
            {
                // 무리를 섬 둘레에 고르지 않게 배치 (간격이 들쭉날쭉해야 자연스러움)
                float ang = groveStart + (g + (R() - 0.5f) * 0.5f) / groves * Mathf.PI * 2f;
                float rr = Mathf.Lerp(7.5f, 10f, R());
                var c = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rr;
                int want = 3 + rng.Next(5);
                for (int k = 0, n = 0; k < 40 && n < want; k++)
                    if (TryTree(c + new Vector2(Gauss(), Gauss()) * 1.8f, 1.6f)) n++;
            }
            for (int k = 0, n = 0; k < 200 && n < 8; k++) // 홀로 선 나무
                if (TryTree(RandomIn(clearing, Radius - 0.8f), 3.0f)) n++;
            // 나무 사이 덤불
            foreach (var t in placed) // 덤불은 나무 곁에
                if (R() < 0.45f) Put(bushes, t + new Vector2(Gauss(), Gauss()) * 1.1f, 0.4f + R() * 0.4f);
            for (int i = 0; i < 8; i++) Put(bushes, RandomIn(clearing - 1f, Radius - 0.6f), 0.4f + R() * 0.35f);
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

    /// <summary>작은 섬이 위아래로 천천히 둥실둥실</summary>
    public class Bob : MonoBehaviour
    {
        private Vector3 _base; private float _amp, _phase;
        public void Init(float amp, float phase) { _base = transform.localPosition; _amp = amp; _phase = phase; }
        private void Update() => transform.localPosition = _base + Vector3.up * Mathf.Sin(Time.time * 0.6f + _phase) * _amp;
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
