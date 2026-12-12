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
        private static readonly Dictionary<int, Mesh> ConeMeshes = new Dictionary<int, Mesh>();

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

        /// <summary>
        /// 플레이 시작마다 캐시 비우기. (Unity 6은 "Domain Reload"를 끈 채로 플레이하면
        /// static 값이 이전 플레이에서 남아 있어서, 이미 지워진 머티리얼을 쓰다 분홍색이 될 수 있어요)
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            MatCache.Clear(); ConeMeshes.Clear(); RockMeshes.Clear(); ModelCache.Clear();
            _baseMat = null; _kayKit = null; _whiteTigerMat = null;
        }

        public static Material Mat(Color c)
        {
            // Unity에서는 플레이를 멈추면 코드로 만든 머티리얼이 지워질 수 있어서 "살아 있는지"까지 확인 (분홍색 땅 버그 원인)
            if (MatCache.TryGetValue(c, out var m) && m != null) return m;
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

        /// <summary>아이템별 목표 높이 (외부 3D 모델 크기를 맞출 때 사용)</summary>
        private static float TargetHeight(string itemId)
        {
            switch (itemId)
            {
                case "pine_tree": return 2.6f;
                case "bush": return 0.8f;
                case "rock": return 0.75f;
                case "mushroom": return 0.5f;
                case "log_bench": return 0.45f;
                case "torch": return 1.2f;
                default: return 1f;
            }
        }

        /// <summary>
        /// Resources/Models/{itemId} 에 3D 모델(FBX 등)이 있으면 그걸 쓰고, 없으면 코드로 만든 임시 모델을 써요.
        /// 동물은 잠자는 모션 때문에 지금은 코드 모델을 써요.
        /// </summary>
        private static readonly Dictionary<string, GameObject[]> ModelCache = new Dictionary<string, GameObject[]>();

        /// <summary>Resources/{folder} 안의 3D 모델들 (여러 개면 변형으로 사용)</summary>
        public static GameObject[] LoadModels(string folder)
        {
            if (ModelCache.TryGetValue(folder, out var list)) return list;
            list = Resources.LoadAll<GameObject>(folder);
            System.Array.Sort(list, (a, b) => string.CompareOrdinal(a.name, b.name));
            ModelCache[folder] = list;
            return list;
        }

        /// <summary>외부 모델을 목표 높이에 맞추고 바닥을 y=0에 붙여서 만들기 (콜라이더 없음)</summary>
        public static GameObject InstantiateFitted(GameObject prefab, Transform parent, float targetHeight)
        {
            var root = new GameObject(prefab.name);
            if (parent != null) root.transform.SetParent(parent, false);
            var model = Object.Instantiate(prefab, root.transform, false);
            model.name = "Model";
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            var renderers = model.GetComponentsInChildren<Renderer>();
            Retint(renderers);
            if (renderers.Length > 0)
            {
                var b = WorldBounds(renderers);
                float scale = b.size.y > 0.001f ? targetHeight / b.size.y : 1f;
                model.transform.localScale *= scale;
                b = WorldBounds(renderers);
                var basePos = root.transform.position;
                model.transform.position += new Vector3(basePos.x - b.center.x, basePos.y - b.min.y, basePos.z - b.center.z);
            }
            return root;
        }

        /// <summary>
        /// Kenney 모델의 잎/풀/나무껍질 색을 밤 조명 아래에서도 따뜻한 초록/갈색으로 보이게 바꿔요.
        /// (원래 색은 청록빛이라 보랏빛 조명을 받으면 파랗게 보여요)
        /// </summary>
        public static void Retint(Renderer[] renderers)
        {
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name.StartsWith("forest")) { mats[i] = KayKitMat(); changed = true; continue; } // KayKit 숲 팩 (텍스처 한 장)
                    var c = TintFor(mats[i].name);
                    if (c.HasValue) { mats[i] = Mat(c.Value); changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static Material _kayKit;

        /// <summary>KayKit Forest Nature Pack(CC0) 모델이 같이 쓰는 색 텍스처 머티리얼</summary>
        public static Material KayKitMat()
        {
            if (_kayKit != null) return _kayKit;
            _kayKit = new Material(Mat(Color.white));
            _kayKit.color = Color.white;
            _kayKit.mainTexture = Resources.Load<Texture2D>("KayKit/forest_texture");
            if (_kayKit.HasProperty("_Glossiness")) _kayKit.SetFloat("_Glossiness", 0.12f);
            return _kayKit;
        }

        private static Color? TintFor(string name)
        {
            if (name.StartsWith("leafsDark")) return new Color(0.22f, 0.46f, 0.32f);
            if (name.StartsWith("leafsGreen") || name.StartsWith("leafs")) return new Color(0.36f, 0.62f, 0.35f);
            if (name.StartsWith("grass")) return new Color(0.34f, 0.60f, 0.34f);
            if (name.StartsWith("woodBarkDark")) return new Color(0.36f, 0.26f, 0.22f);
            if (name.StartsWith("woodBark")) return new Color(0.50f, 0.36f, 0.27f);
            return null;
        }

        private static Bounds WorldBounds(Renderer[] renderers)
        {
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private static GameObject TryBuildFromAsset(string itemId, int variant)
        {
            var models = LoadModels("Models/" + itemId);
            if (models.Length == 0) return null;
            var prefab = models[Mathf.Abs(variant) % models.Length];
            var root = InstantiateFitted(prefab, null, TargetHeight(itemId));
            root.name = itemId;
            if (itemId == "torch") AddTorchLight(root, new Vector3(0, TargetHeight(itemId) * 0.95f, 0));
            AddBoundsCollider(root);
            return root;
        }

        private static void AddTorchLight(GameObject root, Vector3 pos)
        {
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = pos;
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.color = Flame; l.range = 5f; l.intensity = 1.8f;
            lightGo.AddComponent<Flicker>();
        }

        /// <param name="variant">같은 아이템도 모양이 조금씩 다르게 (모델이 여러 개일 때)</param>
        /// <summary>동물 아이템 → Resources/Animals 안의 리깅된 모델 이름</summary>
        private static string RiggedAnimalPrefab(string itemId)
        {
            switch (itemId)
            {
                case "tiger": return "Animals/Tiger_001";
                case "white_tiger": return "Animals/Tiger_001"; // 전설: 같은 모델을 흰색으로
                case "deer": return "Animals/Deer_001";
                case "kitty": return "Animals/Kitty_001";
                case "dog": return "Animals/Dog_001";
                case "horse": return "Animals/Horse_001";
                case "penguin": return "Animals/Pinguin_001";
                case "chicken": return "Animals/Chicken_001";
                default: return null; // 판다는 아직 무료 모델이 없어서 코드 모델
            }
        }

        private static float AnimalHeight(string itemId)
        {
            switch (itemId)
            {
                case "deer": return 1.5f;
                case "horse": return 1.8f;
                case "dog": return 0.8f;
                case "kitty": return 0.5f;
                case "penguin": return 0.7f;
                case "chicken": return 0.5f;
                default: return 1.1f; // 호랑이
            }
        }

        private static Material _whiteTigerMat;

        /// <summary>
        /// 백호: 호랑이 모델의 색 팔레트 텍스처에서 주황·노랑 칸만 푸른빛 도는 흰색으로 바꾼 복사본을 써요.
        /// (텍스처가 읽기 전용이라 RenderTexture로 복사해서 읽음) + 은은한 푸른 빛과 반짝이.
        /// </summary>
        private static void MakeWhiteTiger(GameObject root, Renderer[] renderers)
        {
            if (_whiteTigerMat == null && renderers.Length > 0 && renderers[0].sharedMaterial != null)
            {
                var src = renderers[0].sharedMaterial;
                _whiteTigerMat = new Material(src) { name = "WhiteTiger" };
                var tex = src.mainTexture;
                if (tex != null)
                {
                    var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    var prev = RenderTexture.active;
                    Graphics.Blit(tex, rt);
                    RenderTexture.active = rt;
                    var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, true);
                    copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(rt);

                    var px = copy.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        var c = (Color)px[i];
                        Color.RGBToHSV(c, out float h, out float sat, out float val);
                        // 주황~노랑 (호랑이 털) → 흰 털. 검은 줄무늬는 채도가 낮아서 그대로 남아요.
                        if (h > 0.02f && h < 0.17f && sat > 0.35f && val > 0.35f)
                        {
                            float k = Mathf.Lerp(0.82f, 1f, val);
                            px[i] = new Color(0.93f * k, 0.95f * k, 1f * k, c.a);
                        }
                    }
                    copy.SetPixels32(px);
                    copy.Apply(true);
                    copy.wrapMode = tex.wrapMode;
                    copy.filterMode = tex.filterMode;
                    _whiteTigerMat.mainTexture = copy;
                }
                _whiteTigerMat.color = Color.white;
            }
            if (_whiteTigerMat != null)
                foreach (var r in renderers)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = _whiteTigerMat;
                    r.sharedMaterials = mats;
                }

            var glow = new GameObject("LegendGlow");
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0, 0.8f, 0);
            var l = glow.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.65f, 0.85f, 1f); l.range = 3.5f; l.intensity = 1.2f;
        }

        private static GameObject TryBuildRiggedAnimal(string itemId)
        {
            var path = RiggedAnimalPrefab(itemId);
            if (path == null) return null;
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return null;

            var root = new GameObject(itemId);
            var pose = new GameObject("Pose").transform;
            pose.SetParent(root.transform, false);

            // 비활성 상태에서 만들어서 팩에 들어 있는 조작 스크립트(키보드 이동 등)가 실행되기 전에 제거
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            var model = Object.Instantiate(prefab, holder.transform, false);
            // 뒤에 붙은 것부터 지워야 RequireComponent 의존 순서 문제가 없어요 (MovePlayerInput → CreatureMover)
            var scripts = model.GetComponents<MonoBehaviour>();
            for (int i = scripts.Length - 1; i >= 0; i--) Object.DestroyImmediate(scripts[i]);
            foreach (var cc in model.GetComponents<CharacterController>()) Object.DestroyImmediate(cc);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var animator = model.GetComponent<Animator>();
            if (animator != null) animator.applyRootMotion = false;

            // 크기 맞추기: 동물마다 목표 높이
            float targetHeight = AnimalHeight(itemId);
            model.transform.SetParent(pose, false);
            Object.Destroy(holder);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                if (b.size.y > 0.001f) model.transform.localScale *= targetHeight / b.size.y;
                b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                model.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
            }

            if (itemId == "white_tiger") MakeWhiteTiger(root, renderers);

            var sleep = root.AddComponent<RiggedAnimalSleep>();
            sleep.Setup(pose, animator, targetHeight, path, tuckFrontLegs: itemId == "horse" || itemId == "deer");
            AddBoundsCollider(root);
            return root;
        }

        public static GameObject Build(string itemId, int variant = 0)
        {
            var rigged = TryBuildRiggedAnimal(itemId);
            if (rigged != null) return rigged;

            if (itemId != "panda" && itemId != "tiger")
            {
                var fromAsset = TryBuildFromAsset(itemId, variant);
                if (fromAsset != null) return fromAsset;
            }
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
                {
                    var big = RockObject(root.transform, RockGray, 11);
                    big.localPosition = new Vector3(0, 0.2f, 0); big.localScale = new Vector3(0.55f, 0.4f, 0.45f);
                    var small = RockObject(root.transform, RockGray * 0.88f, 23);
                    small.localPosition = new Vector3(0.38f, 0.1f, 0.22f); small.localScale = new Vector3(0.25f, 0.2f, 0.22f);
                }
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
                    AddTorchLight(root, new Vector3(0, 1.1f, 0));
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
                case "totem": // 꿈 토템: 동물을 부르는 나무 기둥 (유료 아이템)
                {
                    var wood = new Color(0.45f, 0.30f, 0.24f);
                    var lav = new Color(0.60f, 0.52f, 0.92f);
                    var gold = new Color(1f, 0.80f, 0.42f);
                    Part(root, PrimitiveType.Cube, wood * 0.8f, new Vector3(0, 0.08f, 0), new Vector3(0.62f, 0.16f, 0.62f));
                    Part(root, PrimitiveType.Cube, wood, new Vector3(0, 0.42f, 0), new Vector3(0.46f, 0.52f, 0.46f));
                    Part(root, PrimitiveType.Cube, lav, new Vector3(0, 0.95f, 0), new Vector3(0.5f, 0.5f, 0.5f));
                    Part(root, PrimitiveType.Cube, gold, new Vector3(0, 1.42f, 0), new Vector3(0.44f, 0.42f, 0.44f));
                    // 날개
                    Part(root, PrimitiveType.Cube, gold, new Vector3(-0.42f, 1.45f, 0), new Vector3(0.42f, 0.12f, 0.22f), new Vector3(0, 0, 18f));
                    Part(root, PrimitiveType.Cube, gold, new Vector3(0.42f, 1.45f, 0), new Vector3(0.42f, 0.12f, 0.22f), new Vector3(0, 0, -18f));
                    // 얼굴 (각 층마다 눈)
                    foreach (var y in new[] { 0.5f, 1.02f, 1.46f })
                    {
                        Part(root, PrimitiveType.Sphere, Color.white, new Vector3(-0.1f, y, 0.23f), new Vector3(0.1f, 0.1f, 0.05f));
                        Part(root, PrimitiveType.Sphere, Color.white, new Vector3(0.1f, y, 0.23f), new Vector3(0.1f, 0.1f, 0.05f));
                        Part(root, PrimitiveType.Sphere, new Color(0.15f, 0.12f, 0.25f), new Vector3(-0.1f, y, 0.25f), new Vector3(0.05f, 0.05f, 0.03f));
                        Part(root, PrimitiveType.Sphere, new Color(0.15f, 0.12f, 0.25f), new Vector3(0.1f, y, 0.25f), new Vector3(0.05f, 0.05f, 0.03f));
                    }
                    Part(root, PrimitiveType.Sphere, new Color(0.85f, 0.95f, 1f), new Vector3(0, 1.78f, 0), new Vector3(0.22f, 0.26f, 0.22f)); // 꿈 구슬
                    var gl = new GameObject("Glow"); gl.transform.SetParent(root.transform, false); gl.transform.localPosition = new Vector3(0, 1.8f, 0);
                    var l = gl.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.72f, 0.66f, 1f); l.range = 4f; l.intensity = 1.6f;
                    gl.AddComponent<Flicker>();
                    break;
                }
                case "moon_lantern": // 달빛 랜턴: 7일 연속 성공 보상
                {
                    var iron = new Color(0.20f, 0.18f, 0.28f);
                    var glow = new Color(1f, 0.93f, 0.66f);
                    Part(root, PrimitiveType.Cylinder, iron, new Vector3(0, 0.03f, 0), new Vector3(0.36f, 0.03f, 0.36f));
                    Part(root, PrimitiveType.Cylinder, iron, new Vector3(0, 0.75f, 0), new Vector3(0.07f, 0.75f, 0.07f));
                    Part(root, PrimitiveType.Cube, iron, new Vector3(0.2f, 1.48f, 0), new Vector3(0.44f, 0.05f, 0.05f));
                    Part(root, PrimitiveType.Cylinder, iron, new Vector3(0.38f, 1.38f, 0), new Vector3(0.015f, 0.1f, 0.015f));
                    Part(root, PrimitiveType.Cube, iron, new Vector3(0.38f, 1.24f, 0), new Vector3(0.24f, 0.04f, 0.24f));
                    Part(root, PrimitiveType.Cube, glow, new Vector3(0.38f, 1.08f, 0), new Vector3(0.18f, 0.26f, 0.18f));
                    Part(root, PrimitiveType.Cube, iron, new Vector3(0.38f, 0.93f, 0), new Vector3(0.22f, 0.04f, 0.22f));
                    Part(root, PrimitiveType.Sphere, new Color(1f, 0.85f, 0.4f), new Vector3(0.38f, 1.32f, 0), new Vector3(0.12f, 0.08f, 0.12f));
                    // 초승달 장식
                    Part(root, PrimitiveType.Sphere, glow, new Vector3(0, 1.62f, 0), new Vector3(0.18f, 0.18f, 0.04f));
                    Part(root, PrimitiveType.Sphere, iron, new Vector3(0.05f, 1.65f, 0.005f), new Vector3(0.15f, 0.15f, 0.045f));
                    var gl = new GameObject("Light"); gl.transform.SetParent(root.transform, false); gl.transform.localPosition = new Vector3(0.38f, 1.08f, 0);
                    var l = gl.AddComponent<Light>(); l.type = LightType.Point; l.color = glow; l.range = 5f; l.intensity = 2f;
                    gl.AddComponent<Flicker>();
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
            go.AddComponent<MeshFilter>().sharedMesh = ConeMesh(6);
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c);
        }

        /// <summary>반지름 1·높이 1 원뿔 오브젝트 (풀잎 등 장식용)</summary>
        public static Transform ConeObject(Transform parent, Color c, int sides)
        {
            var go = new GameObject("Cone");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ConeMesh(sides);
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c);
            return go.transform;
        }

        /// <summary>울퉁불퉁한 로우폴리 돌 (반지름 약 1)</summary>
        public static Transform RockObject(Transform parent, Color c, int seed)
        {
            var go = new GameObject("Rock");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = RockMesh(seed % 8);
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c);
            return go.transform;
        }

        private static readonly Dictionary<int, Mesh> RockMeshes = new Dictionary<int, Mesh>();

        private static Mesh RockMesh(int variant)
        {
            if (RockMeshes.TryGetValue(variant, out var m) && m != null) return m;
            // 정이십면체 꼭짓점을 랜덤하게 흔들어서 각진 돌 모양
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] f =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            var rng = new System.Random(variant * 97 + 13);
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i].normalized * (0.8f + (float)rng.NextDouble() * 0.4f);
                if (p.y < -0.3f) p.y = -0.3f - (p.y + 0.3f) * 0.2f; // 바닥은 평평하게
                v[i] = p;
            }
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < f.Length; i += 3)
            {
                int b = verts.Count;
                verts.Add(v[f[i]]); verts.Add(v[f[i + 1]]); verts.Add(v[f[i + 2]]); // 바깥쪽이 앞면
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }
            m = new Mesh { name = "LowPolyRock" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            RockMeshes[variant] = m;
            return m;
        }

        /// <summary>반지름 1, 높이 1의 로우폴리 원뿔 (면마다 정점을 따로 둬서 각진 느낌)</summary>
        private static Mesh ConeMesh(int sides)
        {
            if (ConeMeshes.TryGetValue(sides, out var cached) && cached != null) return cached;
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
            var mesh = new Mesh { name = "LowPolyCone" + sides };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ConeMeshes[sides] = mesh;
            return mesh;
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

    /// <summary>횃불 불빛이 일렁이게</summary>
    public class Flicker : MonoBehaviour
    {
        private Light _l; private float _base; private float _seed;
        private void Start() { _l = GetComponent<Light>(); _base = _l.intensity; _seed = Random.value * 10f; }
        private void Update() { _l.intensity = _base * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 3f, _seed)); }
    }
}
