using System.Collections.Generic;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 임시 로우폴리 모델을 코드로 만들어요 (기본 도형 조합).
    /// 나중에 에셋스토어/AI 3D 모델로 바꿀 때는 Build()에서 프리팹을 Instantiate 하도록만 바꾸면 돼요.
    /// </summary>
    public static class LowPolyModels
    {
        private static readonly Dictionary<Color, Material> MatCache = new Dictionary<Color, Material>();
        private static Material _baseMat;
        private static Mesh _coneMesh;

        public static readonly Color Grass = new Color(0.45f, 0.72f, 0.35f);
        static readonly Color Bark = new Color(0.45f, 0.30f, 0.18f);
        static readonly Color Pine = new Color(0.18f, 0.50f, 0.30f);
        static readonly Color BushGreen = new Color(0.30f, 0.62f, 0.28f);
        static readonly Color RockGray = new Color(0.55f, 0.56f, 0.58f);
        static readonly Color White = new Color(0.96f, 0.96f, 0.94f);
        static readonly Color Black = new Color(0.12f, 0.12f, 0.13f);
        static readonly Color Orange = new Color(0.95f, 0.55f, 0.15f);
        static readonly Color Flame = new Color(1f, 0.75f, 0.25f);
        static readonly Color MushRed = new Color(0.85f, 0.22f, 0.20f);
        static readonly Color Cream = new Color(0.95f, 0.90f, 0.78f);

        public static Material Mat(Color c)
        {
            if (MatCache.TryGetValue(c, out var m)) return m;
            if (_baseMat == null)
            {
                // 기본 도형의 기본 머티리얼을 복사해서 쓰면 빌드에서 셰이더가 빠지는 문제를 피할 수 있어요.
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _baseMat = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
                Object.Destroy(tmp);
            }
            m = new Material(_baseMat) { color = c };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            MatCache[c] = m;
            return m;
        }

        public static GameObject Build(string itemId)
        {
            var root = new GameObject(itemId);
            switch (itemId)
            {
                case "pine_tree":
                    Part(root, PrimitiveType.Cylinder, Bark, new Vector3(0, 0.4f, 0), new Vector3(0.25f, 0.4f, 0.25f));
                    Cone(root, Pine, new Vector3(0, 0.7f, 0), 0.8f, 1.0f);
                    Cone(root, Pine, new Vector3(0, 1.2f, 0), 0.62f, 0.9f);
                    Cone(root, Pine, new Vector3(0, 1.65f, 0), 0.42f, 0.8f);
                    break;
                case "bush":
                    Part(root, PrimitiveType.Sphere, BushGreen, new Vector3(0, 0.3f, 0), new Vector3(0.8f, 0.6f, 0.8f));
                    Part(root, PrimitiveType.Sphere, BushGreen, new Vector3(0.3f, 0.25f, 0.1f), new Vector3(0.5f, 0.45f, 0.5f));
                    Part(root, PrimitiveType.Sphere, BushGreen, new Vector3(-0.25f, 0.22f, -0.15f), new Vector3(0.45f, 0.4f, 0.45f));
                    break;
                case "rock":
                    Part(root, PrimitiveType.Cube, RockGray, new Vector3(0, 0.25f, 0), new Vector3(0.8f, 0.5f, 0.6f), new Vector3(10, 25, 8));
                    Part(root, PrimitiveType.Cube, RockGray * 0.9f, new Vector3(0.3f, 0.15f, 0.25f), new Vector3(0.4f, 0.3f, 0.35f), new Vector3(-12, 50, 15));
                    break;
                case "mushroom":
                    Part(root, PrimitiveType.Cylinder, Cream, new Vector3(0, 0.15f, 0), new Vector3(0.15f, 0.15f, 0.15f));
                    Cone(root, MushRed, new Vector3(0, 0.3f, 0), 0.3f, 0.25f);
                    break;
                case "log_bench":
                    Part(root, PrimitiveType.Cylinder, Bark, new Vector3(0, 0.25f, 0), new Vector3(0.3f, 0.6f, 0.3f), new Vector3(0, 0, 90));
                    Part(root, PrimitiveType.Cube, Bark * 0.85f, new Vector3(-0.4f, 0.1f, 0), new Vector3(0.15f, 0.2f, 0.3f));
                    Part(root, PrimitiveType.Cube, Bark * 0.85f, new Vector3(0.4f, 0.1f, 0), new Vector3(0.15f, 0.2f, 0.3f));
                    break;
                case "torch":
                    Part(root, PrimitiveType.Cylinder, Bark, new Vector3(0, 0.45f, 0), new Vector3(0.1f, 0.45f, 0.1f));
                    Part(root, PrimitiveType.Sphere, Flame, new Vector3(0, 1.0f, 0), new Vector3(0.2f, 0.28f, 0.2f));
                    var lightGo = new GameObject("Light");
                    lightGo.transform.SetParent(root.transform, false);
                    lightGo.transform.localPosition = new Vector3(0, 1.1f, 0);
                    var l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point; l.color = Flame; l.range = 4f; l.intensity = 1.5f;
                    break;
                case "panda":
                {
                    var body = Group(root, "Body", Vector3.zero);
                    Part(body, PrimitiveType.Sphere, White, new Vector3(0, 0.4f, 0), new Vector3(0.7f, 0.65f, 0.6f));
                    Part(body, PrimitiveType.Sphere, Black, new Vector3(0, 0.3f, 0), new Vector3(0.72f, 0.3f, 0.62f));
                    var head = Group(body, "Head", new Vector3(0, 0.85f, 0.1f));
                    Part(head, PrimitiveType.Sphere, White, Vector3.zero, new Vector3(0.5f, 0.45f, 0.45f));
                    Part(head, PrimitiveType.Sphere, Black, new Vector3(-0.18f, 0.2f, 0), new Vector3(0.15f, 0.15f, 0.1f));
                    Part(head, PrimitiveType.Sphere, Black, new Vector3(0.18f, 0.2f, 0), new Vector3(0.15f, 0.15f, 0.1f));
                    Part(head, PrimitiveType.Sphere, Black, new Vector3(-0.1f, 0.03f, 0.2f), new Vector3(0.11f, 0.13f, 0.06f));
                    Part(head, PrimitiveType.Sphere, Black, new Vector3(0.1f, 0.03f, 0.2f), new Vector3(0.11f, 0.13f, 0.06f));
                    var e1 = Part(head, PrimitiveType.Sphere, White, new Vector3(-0.1f, 0.04f, 0.23f), new Vector3(0.04f, 0.05f, 0.02f));
                    var e2 = Part(head, PrimitiveType.Sphere, White, new Vector3(0.1f, 0.04f, 0.23f), new Vector3(0.04f, 0.05f, 0.02f));
                    var anim = root.AddComponent<AnimalSleep>();
                    anim.Setup(body, head, new[] { e1.transform, e2.transform }, null, bodyDrop: 0.12f, headDrop: 0.12f, zzzHeight: 1.25f);
                    break;
                }
                case "tiger":
                {
                    var body = Group(root, "Body", Vector3.zero);
                    Part(body, PrimitiveType.Cube, Orange, new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.4f, 0.9f));
                    for (int i = 0; i < 3; i++)
                        Part(body, PrimitiveType.Cube, Black, new Vector3(0, 0.67f, -0.25f + i * 0.25f), new Vector3(0.47f, 0.05f, 0.06f));
                    Part(body, PrimitiveType.Cube, Orange, new Vector3(0, 0.6f, -0.6f), new Vector3(0.06f, 0.06f, 0.4f), new Vector3(-30, 0, 0));
                    var head = Group(body, "Head", new Vector3(0, 0.65f, 0.55f));
                    Part(head, PrimitiveType.Cube, Orange, Vector3.zero, new Vector3(0.4f, 0.38f, 0.35f));
                    Part(head, PrimitiveType.Cube, White, new Vector3(0, -0.07f, 0.18f), new Vector3(0.25f, 0.15f, 0.05f));
                    Part(head, PrimitiveType.Cube, Orange, new Vector3(-0.14f, 0.22f, 0), new Vector3(0.1f, 0.1f, 0.06f));
                    Part(head, PrimitiveType.Cube, Orange, new Vector3(0.14f, 0.22f, 0), new Vector3(0.1f, 0.1f, 0.06f));
                    var e1 = Part(head, PrimitiveType.Cube, Black, new Vector3(-0.1f, 0.06f, 0.18f), new Vector3(0.06f, 0.06f, 0.02f));
                    var e2 = Part(head, PrimitiveType.Cube, Black, new Vector3(0.1f, 0.06f, 0.18f), new Vector3(0.06f, 0.06f, 0.02f));
                    var legs = new System.Collections.Generic.List<Transform>();
                    foreach (var p in new[] { new Vector3(-0.15f, 0.25f, 0.3f), new Vector3(0.15f, 0.25f, 0.3f), new Vector3(-0.15f, 0.25f, -0.3f), new Vector3(0.15f, 0.25f, -0.3f) })
                    {
                        // 다리는 위쪽 끝을 기준으로 접히도록 그룹으로 감쌈
                        var leg = Group(root, "Leg", p);
                        Part(leg, PrimitiveType.Cube, Orange, new Vector3(0, -0.125f, 0), new Vector3(0.12f, 0.25f, 0.12f));
                        legs.Add(leg);
                    }
                    var anim = root.AddComponent<AnimalSleep>();
                    anim.Setup(body, head, new[] { e1.transform, e2.transform }, legs.ToArray(), bodyDrop: 0.2f, headDrop: 0.22f, zzzHeight: 1.05f);
                    break;
                }
                default:
                    Part(root, PrimitiveType.Cube, Color.magenta, new Vector3(0, 0.25f, 0), Vector3.one * 0.5f);
                    break;
            }
            AddBoundsCollider(root);
            return root;
        }

        private static Transform Group(GameObject root, string name, Vector3 pos) => Group(root.transform, name, pos);

        private static Transform Group(Transform parent, string name, Vector3 pos)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            return g;
        }

        private static GameObject Part(GameObject root, PrimitiveType type, Color c, Vector3 pos, Vector3 scale, Vector3 euler = default)
            => Part(root.transform, type, c, pos, scale, euler);

        private static GameObject Part(Transform parent, PrimitiveType type, Color c, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go;
        }

        private static void Cone(GameObject root, Color c, Vector3 basePos, float radius, float height)
        {
            var go = new GameObject("Cone");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = basePos;
            go.transform.localScale = new Vector3(radius, height, radius);
            go.AddComponent<MeshFilter>().sharedMesh = ConeMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c);
        }

        /// <summary>반지름 1, 높이 1의 6각 로우폴리 원뿔 (면마다 정점을 따로 둬서 각진 느낌)</summary>
        private static Mesh ConeMesh()
        {
            if (_coneMesh != null) return _coneMesh;
            const int sides = 6;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var apex = new Vector3(0, 1, 0);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                int v = verts.Count;
                verts.Add(p0); verts.Add(apex); verts.Add(p1);       // 옆면
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                v = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(Vector3.zero); // 바닥
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            }
            _coneMesh = new Mesh { name = "LowPolyCone" };
            _coneMesh.SetVertices(verts);
            _coneMesh.SetTriangles(tris, 0);
            _coneMesh.RecalculateNormals();
            _coneMesh.RecalculateBounds();
            return _coneMesh;
        }

        private static void AddBoundsCollider(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var col = root.AddComponent<BoxCollider>();
            col.center = root.transform.InverseTransformPoint(b.center);
            col.size = b.size;
        }
    }
}
