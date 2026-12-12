using System.Collections.Generic;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 밤하늘에 떠 있는 숲 섬. 
    /// - 윗면: 살짝 울퉁불퉁한 로우폴리 잔디 (삼각형마다 초록 색조가 조금씩 다름)
    /// - 옆면/아래: 흙과 바위 층이 보이는 뒤집힌 원뿔 모양 (떠 있는 섬)
    /// - 장식: 풀 다발, 작은 꽃, 조약돌, 반딧불 (터치/배치에는 영향 없음)
    /// </summary>
    public class FloatingIsland : MonoBehaviour
    {
        public float Radius = 12f;
        private const float Cell = 0.6f;
        private const float Seed = 37.3f;

        private static readonly Color[] GrassShades =
        {
            new Color(0.36f, 0.62f, 0.42f),
            new Color(0.42f, 0.69f, 0.45f),
            new Color(0.31f, 0.56f, 0.43f),
            new Color(0.48f, 0.72f, 0.50f),
        };
        private static readonly Color DirtTop = new Color(0.50f, 0.36f, 0.30f);
        private static readonly Color DirtMid = new Color(0.40f, 0.29f, 0.30f);
        private static readonly Color RockBottom = new Color(0.38f, 0.34f, 0.48f); // 보랏빛 바위 (밤 분위기)

        /// <summary>(x,z) 위치의 땅 높이. 아이템을 놓을 때도 이 높이를 써요.</summary>
        public float HeightAt(float x, float z)
        {
            float r = new Vector2(x, z).magnitude / Radius;
            float n = Mathf.PerlinNoise(x * 0.16f + Seed, z * 0.16f + Seed) - 0.5f;
            float n2 = Mathf.PerlinNoise(x * 0.5f + Seed * 2, z * 0.5f) - 0.5f;
            float h = n * 0.55f + n2 * 0.08f;
            if (r > 0.85f) h -= (r - 0.85f) * 1.2f; // 가장자리는 살짝 둥글게 내려감
            return h;
        }

        public void Build()
        {
            BuildTop();
            BuildSides();
            Scatter();
            Fireflies.Create(transform, Radius);
        }

        // ---------- 윗면 ----------
        private void BuildTop()
        {
            int n = Mathf.CeilToInt(Radius * 2f / Cell) + 1;
            var grid = new Vector3[n, n];
            var inside = new bool[n, n];
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float x = -Radius + i * Cell, z = -Radius + j * Cell;
                // 자연스럽게 보이도록 격자를 살짝 흔듦
                x += (Mathf.PerlinNoise(i * 0.9f, j * 0.9f + 5f) - 0.5f) * Cell * 0.7f;
                z += (Mathf.PerlinNoise(i * 0.9f + 9f, j * 0.9f) - 0.5f) * Cell * 0.7f;
                var p = new Vector2(x, z);
                inside[i, j] = p.magnitude <= Radius + Cell;
                if (p.magnitude > Radius) p = p.normalized * Radius; // 가장자리는 원 위로 당김
                grid[i, j] = new Vector3(p.x, HeightAt(p.x, p.y), p.y);
            }

            var verts = new List<Vector3>();
            var subTris = new List<int>[GrassShades.Length];
            for (int k = 0; k < subTris.Length; k++) subTris[k] = new List<int>();

            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                if ((a - b).sqrMagnitude < 1e-4f || (b - c).sqrMagnitude < 1e-4f || (a - c).sqrMagnitude < 1e-4f) return;
                var center = (a + b + c) / 3f;
                float pick = Mathf.PerlinNoise(center.x * 0.35f + 100f, center.z * 0.35f) * 0.75f + Random01(center) * 0.25f;
                int shade = Mathf.Clamp((int)(pick * GrassShades.Length), 0, GrassShades.Length - 1);
                int v = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                subTris[shade].Add(v); subTris[shade].Add(v + 1); subTris[shade].Add(v + 2);
            }

            for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < n - 1; j++)
            {
                if (!inside[i, j] && !inside[i + 1, j] && !inside[i, j + 1] && !inside[i + 1, j + 1]) continue;
                var a = grid[i, j]; var b = grid[i, j + 1]; var c = grid[i + 1, j + 1]; var d = grid[i + 1, j];
                if (((i + j) & 1) == 0) { Tri(a, b, c); Tri(a, c, d); }
                else { Tri(a, b, d); Tri(b, c, d); }
            }

            var mesh = new Mesh { name = "IslandTop" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.subMeshCount = subTris.Length;
            for (int k = 0; k < subTris.Length; k++) mesh.SetTriangles(subTris[k], k);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Ground");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mats = new Material[GrassShades.Length];
            for (int k = 0; k < mats.Length; k++) mats[k] = LowPolyModels.Mat(GrassShades[k]);
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            go.AddComponent<MeshCollider>().sharedMesh = mesh; // 탭한 위치 찾기용
        }

        // ---------- 옆면 + 아래 (떠 있는 섬) ----------
        private void BuildSides()
        {
            const int segs = 56;
            // 층: 윗가장자리 → 흙 → 진흙 → 바위 → 아래 뾰족
            float[] radiusK = { 1.0f, 0.97f, 0.86f, 0.62f, 0.30f, 0.0f };
            float[] depth = { 0f, -0.55f, -1.4f, -2.6f, -4.0f, -5.2f };
            Color[] colors = { DirtTop, DirtMid, RockBottom, RockBottom * 0.9f, RockBottom * 0.8f };

            var ringPts = new Vector3[radiusK.Length, segs];
            for (int r = 0; r < radiusK.Length; r++)
            for (int s = 0; s < segs; s++)
            {
                float ang = s * Mathf.PI * 2f / segs;
                float jitter = r == 0 ? 0f : (Mathf.PerlinNoise(s * 0.7f, r * 3.1f) - 0.5f) * 0.9f;
                float rad = Radius * radiusK[r] + jitter * radiusK[r];
                float x = Mathf.Cos(ang) * rad, z = Mathf.Sin(ang) * rad;
                float y = r == 0 ? HeightAt(x, z) : depth[r] + (Mathf.PerlinNoise(s * 1.3f, r * 7f) - 0.5f) * 0.5f;
                ringPts[r, s] = new Vector3(x, y, z);
            }

            var verts = new List<Vector3>();
            var subTris = new List<int>[colors.Length];
            for (int k = 0; k < colors.Length; k++) subTris[k] = new List<int>();
            for (int r = 0; r < radiusK.Length - 1; r++)
            for (int s = 0; s < segs; s++)
            {
                int s2 = (s + 1) % segs;
                var a = ringPts[r, s]; var b = ringPts[r, s2]; var c = ringPts[r + 1, s2]; var d = ringPts[r + 1, s];
                int v = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(a); verts.Add(c); verts.Add(d);
                // 바깥쪽이 앞면이 되도록 감는 방향
                subTris[r].AddRange(new[] { v, v + 1, v + 2, v + 3, v + 4, v + 5 });
            }

            var mesh = new Mesh { name = "IslandSides" };
            mesh.SetVertices(verts);
            mesh.subMeshCount = colors.Length;
            for (int k = 0; k < colors.Length; k++) mesh.SetTriangles(subTris[k], k);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("IslandSides");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mats = new Material[colors.Length];
            for (int k = 0; k < mats.Length; k++) mats[k] = LowPolyModels.Mat(colors[k]);
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        // ---------- 장식 뿌리기 ----------
        private void Scatter()
        {
            var root = new GameObject("Decor").transform;
            root.SetParent(transform, false);
            var rng = new System.Random(5);
            float R() => (float)rng.NextDouble();

            var grassModels = LowPolyModels.LoadModels("Decor/grass");
            var flowerModels = LowPolyModels.LoadModels("Decor/flower");
            Color[] flowerColors = { new Color(1f, 0.80f, 0.42f), new Color(0.95f, 0.70f, 0.85f), new Color(0.78f, 0.72f, 1f), Color.white };
            for (int i = 0; i < 140; i++)
            {
                float ang = R() * Mathf.PI * 2f, rad = Mathf.Sqrt(R()) * (Radius - 0.6f);
                float x = Mathf.Cos(ang) * rad, z = Mathf.Sin(ang) * rad;
                var pos = new Vector3(x, HeightAt(x, z), z);
                float kind = R();
                if (kind < 0.62f)
                {
                    if (grassModels.Length > 0) Decor(root, grassModels[rng.Next(grassModels.Length)], pos, 0.22f + R() * 0.15f, R);
                    else GrassTuft(root, pos, R);
                }
                else if (kind < 0.88f)
                {
                    if (flowerModels.Length > 0) Decor(root, flowerModels[rng.Next(flowerModels.Length)], pos, 0.28f + R() * 0.12f, R);
                    else Flower(root, pos, flowerColors[rng.Next(flowerColors.Length)], R);
                }
                else Pebble(root, pos, R);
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

        private static void GrassTuft(Transform root, Vector3 pos, System.Func<float> R)
        {
            var tuft = new GameObject("Grass").transform;
            tuft.SetParent(root, false);
            tuft.localPosition = pos;
            var c = Color.Lerp(new Color(0.30f, 0.58f, 0.40f), new Color(0.55f, 0.78f, 0.50f), R());
            int blades = 3 + (int)(R() * 3);
            for (int b = 0; b < blades; b++)
            {
                var blade = LowPolyModels.ConeObject(tuft, c, 4);
                blade.localPosition = new Vector3((R() - 0.5f) * 0.25f, 0, (R() - 0.5f) * 0.25f);
                blade.localScale = new Vector3(0.05f, 0.22f + R() * 0.2f, 0.05f);
                blade.localRotation = Quaternion.Euler((R() - 0.5f) * 30f, R() * 360f, (R() - 0.5f) * 30f);
            }
        }

        private static void Flower(Transform root, Vector3 pos, Color c, System.Func<float> R)
        {
            var f = new GameObject("Flower").transform;
            f.SetParent(root, false);
            f.localPosition = pos;
            var stem = LowPolyModels.ConeObject(f, new Color(0.33f, 0.58f, 0.38f), 4);
            stem.localScale = new Vector3(0.025f, 0.22f, 0.025f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(f, false);
            head.transform.localPosition = new Vector3(0, 0.2f, 0);
            head.transform.localScale = new Vector3(0.1f, 0.06f, 0.1f);
            head.GetComponent<Renderer>().sharedMaterial = LowPolyModels.Mat(c);
        }

        private static void Pebble(Transform root, Vector3 pos, System.Func<float> R)
        {
            var p = LowPolyModels.RockObject(root, new Color(0.55f, 0.53f, 0.62f), (int)(R() * 1000));
            p.localPosition = pos;
            p.localScale = Vector3.one * (0.12f + R() * 0.12f);
        }

        private static float Random01(Vector3 p)
        {
            float v = Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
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
            const int count = 28;
            var rng = new System.Random(3);
            _flies = new Transform[count]; _home = new Vector3[count]; _phase = new float[count]; _sr = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f, rad = Mathf.Sqrt((float)rng.NextDouble()) * (radius - 1f);
                _home[i] = new Vector3(Mathf.Cos(ang) * rad, 0.6f + (float)rng.NextDouble() * 1.6f, Mathf.Sin(ang) * rad);
                var go = new GameObject("Firefly");
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * 0.18f;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = UI.UIFactory.CircleSprite;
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
