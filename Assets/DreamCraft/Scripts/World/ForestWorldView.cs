using System.Collections.Generic;
using DreamCraft.Core;
using UnityEngine;

namespace DreamCraft.World
{
    public class PlacedItemTag : MonoBehaviour
    {
        public Placement Placement;
    }

    /// <summary>
    /// 숲 테마 3D 월드: 땅을 만들고, 저장된 배치를 보여주고, 탭으로 놓기/치우기.
    /// </summary>
    public class ForestWorldView : MonoBehaviour
    {
        public const float WorldRadius = 12f;
        public enum Mode { View, Place, Remove }

        public Mode CurrentMode { get; private set; } = Mode.View;
        public string SelectedItemId { get; private set; }
        public float PlaceRotation { get; private set; }

        /// <summary>배치/회수가 일어나면 호출 (저장 + UI 갱신용)</summary>
        public System.Action OnChanged;
        public System.Action<string> OnMessage;

        private PlayerData _data;
        private string _worldId;
        private Transform _itemsRoot;
        private Camera _cam;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private int _groundLayerMaskAll = ~0;

        public WorldInput Controls { get; private set; }

        private bool _night;           // 잠금 중이면 동물들이 잠들어 있음
        private Coroutine _cinematic;

        public void Init(PlayerData data, string worldId, Camera cam)
        {
            _data = data; _worldId = worldId; _cam = cam;
            BuildEnvironment();
            NightSky.Create(transform, cam);
            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(transform, false);
            Controls = gameObject.AddComponent<WorldInput>();
            Controls.Cam = cam; Controls.Pivot = pivot;
            Controls.OnTap = HandleTap;
            Rebuild();
        }

        private FloatingIsland _island;

        private void BuildEnvironment()
        {
            // 밤하늘에 떠 있는 숲 섬 (울퉁불퉁한 잔디 + 흙/바위층 + 풀·꽃·반딧불)
            var islandGo = new GameObject("FloatingIsland");
            islandGo.transform.SetParent(transform, false);
            _island = islandGo.AddComponent<FloatingIsland>();
            _island.Radius = WorldRadius;
            _island.Build();

            _itemsRoot = new GameObject("Items").transform;
            _itemsRoot.SetParent(transform, false);
        }

        public void Rebuild()
        {
            foreach (var go in _spawned) Destroy(go);
            _spawned.Clear();
            var world = _data.GetWorld(_worldId);
            if (world == null) return;
            foreach (var p in world.placements) Spawn(p);
        }

        private void Spawn(Placement p)
        {
            int variant = Mathf.Abs(Mathf.RoundToInt(p.x * 7f + p.z * 13f)); // 위치마다 다른 모양
            var go = LowPolyModels.Build(p.itemId, variant);
            go.transform.SetParent(_itemsRoot, false);
            go.transform.localPosition = new Vector3(p.x, _island.HeightAt(p.x, p.z), p.z);
            go.transform.localEulerAngles = new Vector3(0, p.rotY, 0);
            go.AddComponent<PlacedItemTag>().Placement = p;
            var animal = go.GetComponent<SleepableAnimal>();
            if (animal != null) { if (_night) animal.SleepInstant(); else animal.WakeInstant(); }
            _spawned.Add(go);
        }

        /// <summary>잠금 시작/끝: 동물을 재우거나 깨우고, 카메라 자동 회전</summary>
        public void SetLockedNight(bool locked)
        {
            if (_night == locked) return;
            StopCinematic();
            _night = locked;
            Controls.AutoOrbit = locked;
            foreach (var go in _spawned)
            {
                var a = go != null ? go.GetComponent<SleepableAnimal>() : null;
                if (a == null) continue;
                if (locked) a.SleepInstant(); else a.WakeInstant();
            }
        }

        /// <summary>
        /// "잠금 포기" 10초 연출: 숲을 한 바퀴 둘러보고, 마지막에 동물이 잠드는 모습을 비춰요.
        /// 동물이 여러 마리면 무작위, 동물이 없으면 무작위 물건, 아무것도 없으면 숲 가운데를 비춰요.
        /// </summary>
        public void PlayGiveUpCinematic(float duration, System.Action onEnd)
        {
            StopCinematic();
            // 동물 중 무작위로 한 마리 (없으면 무작위 물건)
            var animals = new List<GameObject>();
            foreach (var go in _spawned) if (go != null && go.GetComponent<SleepableAnimal>() != null) animals.Add(go);
            GameObject target = null;
            if (animals.Count > 0) target = animals[Random.Range(0, animals.Count)];
            else if (_spawned.Count > 0) target = _spawned[Random.Range(0, _spawned.Count)];

            var pos = target != null ? target.transform.localPosition : Vector3.zero;
            float facing = target != null ? target.transform.localEulerAngles.y : 0f;
            var animal = target != null ? target.GetComponent<SleepableAnimal>() : null;
            if (animal != null) animal.WakeInstant(); // 잠깐 깨어 있다가 마지막에 잠들기

            Controls.PlayTour(pos, facing, duration, onEnd);
            if (animal != null) _cinematic = StartCoroutine(SleepLater(animal, duration * 0.72f, duration * 0.25f));
        }

        private System.Collections.IEnumerator SleepLater(SleepableAnimal animal, float delay, float fallSeconds)
        {
            yield return new WaitForSeconds(delay);
            if (animal != null) animal.FallAsleep(fallSeconds);
            _cinematic = null;
        }

        public void StopCinematic()
        {
            if (_cinematic != null) { StopCoroutine(_cinematic); _cinematic = null; }
            if (Controls != null) Controls.StopTour(); // 카메라를 숲 가운데로 되돌림
            if (_night)
                foreach (var go in _spawned)
                {
                    var a = go != null ? go.GetComponent<SleepableAnimal>() : null;
                    if (a != null && !a.IsAsleep) a.FallAsleep(1.5f);
                }
        }

        public void SetMode(Mode mode, string itemId = null)
        {
            CurrentMode = mode;
            SelectedItemId = mode == Mode.Place ? itemId : null;
        }

        public void RotateNext() => PlaceRotation = (PlaceRotation + 45f) % 360f;

        private void HandleTap(Vector2 screenPos)
        {
            if (_cam == null || CurrentMode == Mode.View) return;
            var ray = _cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, 200f, _groundLayerMaskAll)) return;

            if (CurrentMode == Mode.Remove)
            {
                var tag = hit.collider.GetComponentInParent<PlacedItemTag>();
                if (tag != null && WorldEditor.TryRemove(_data, _worldId, tag.Placement))
                {
                    _spawned.Remove(tag.gameObject);
                    Destroy(tag.gameObject);
                    OnMessage?.Invoke($"{CraftingDatabase.DisplayName(tag.Placement.itemId)}을(를) 가방에 넣었어요");
                    OnChanged?.Invoke();
                }
                return;
            }

            // 놓기 모드: 0.5칸 단위로 맞추고, 월드 밖은 금지
            var local = transform.InverseTransformPoint(hit.point);
            float x = Mathf.Round(local.x * 2f) / 2f, z = Mathf.Round(local.z * 2f) / 2f;
            if (new Vector2(x, z).magnitude > WorldRadius - 0.5f) { OnMessage?.Invoke("땅 안쪽에 놓아주세요"); return; }
            if (hit.collider.GetComponentInParent<PlacedItemTag>() != null) { OnMessage?.Invoke("다른 물건 위에는 놓을 수 없어요"); return; }

            if (WorldEditor.TryPlace(_data, _worldId, SelectedItemId, x, z, PlaceRotation, out var placement))
            {
                Spawn(placement);
                if (Inventory.Get(_data.items, SelectedItemId) <= 0) SetMode(Mode.View);
                OnChanged?.Invoke();
            }
            else
            {
                OnMessage?.Invoke("가방에 이 아이템이 없어요. 먼저 제작해주세요");
                SetMode(Mode.View);
                OnChanged?.Invoke();
            }
        }

        // ================= 끌어서 놓기 =================
        private GameObject _ghost;
        private string _dragItem;
        private bool _dragValid;
        private float _dragX, _dragZ, _lastDragTime;
        private readonly List<Material> _ghostMats = new List<Material>();
        private readonly List<Color> _ghostBase = new List<Color>();
        private static Material _ghostTemplate;

        public bool IsDragging => _ghost != null;

        /// <summary>가방에서 아이템을 끌기 시작: 반투명한 미리보기 모델을 만들어요.</summary>
        public void BeginDrag(string itemId)
        {
            CancelDrag();
            if (Inventory.Get(_data.items, itemId) <= 0) return;
            SetMode(Mode.View);
            _dragItem = itemId;
            _ghost = LowPolyModels.Build(itemId, 0);
            _ghost.name = "DragGhost";
            _ghost.transform.SetParent(_itemsRoot, false);
            foreach (var c in _ghost.GetComponentsInChildren<Collider>()) DestroyImmediate(c); // 땅 찾기 광선에 안 걸리게
            MakeGhost(_ghost);
            _ghost.SetActive(false);
            _lastDragTime = Time.unscaledTime;
        }

        private void MakeGhost(GameObject go)
        {
            if (_ghostTemplate == null) _ghostTemplate = Resources.Load<Material>("Materials/GhostFade");
            _ghostMats.Clear(); _ghostBase.Clear();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    var m = _ghostTemplate != null ? new Material(_ghostTemplate) : new Material(src[i]);
                    var baseColor = src[i] != null && src[i].HasProperty("_Color") ? src[i].color : Color.white;
                    if (src[i] != null && src[i].HasProperty("_MainTex") && src[i].mainTexture != null) m.mainTexture = src[i].mainTexture;
                    dst[i] = m;
                    _ghostMats.Add(m); _ghostBase.Add(baseColor);
                }
                r.sharedMaterials = dst;
            }
            SetGhostTint(true);
        }

        private void SetGhostTint(bool valid)
        {
            for (int i = 0; i < _ghostMats.Count; i++)
            {
                var c = _ghostBase[i];
                if (!valid) c = new Color(1f, 0.45f, 0.5f);
                c.a = valid ? 0.55f : 0.45f;
                _ghostMats[i].color = c;
            }
        }

        /// <summary>끄는 중: 손가락 아래 땅 위로 미리보기를 옮기고, 놓을 수 있는지 색으로 알려줘요.</summary>
        public void UpdateDrag(Vector2 screenPos, bool overUI)
        {
            if (_ghost == null) return;
            _lastDragTime = Time.unscaledTime;
            if (overUI || !GroundPoint(screenPos, out _dragX, out _dragZ, out bool onItem))
            {
                _ghost.SetActive(false);
                _dragValid = false;
                return;
            }
            _ghost.SetActive(true);
            _dragValid = !onItem && new Vector2(_dragX, _dragZ).magnitude <= WorldRadius - 0.5f;
            _ghost.transform.localPosition = new Vector3(_dragX, _island.HeightAt(_dragX, _dragZ) + 0.05f, _dragZ);
            _ghost.transform.localRotation = Quaternion.Euler(0, PlaceRotation, 0);
            SetGhostTint(_dragValid);
        }

        /// <summary>손을 뗐을 때: 놓을 수 있는 곳이면 배치. 배치했으면 true.</summary>
        public bool EndDrag(Vector2 screenPos, bool overUI)
        {
            if (_ghost == null) return false;
            UpdateDrag(screenPos, overUI);
            bool valid = _dragValid && _ghost.activeSelf;
            string item = _dragItem;
            float x = _dragX, z = _dragZ;
            bool wasOverUI = overUI;
            CancelDrag();
            if (!valid)
            {
                if (!wasOverUI) OnMessage?.Invoke("여기에는 놓을 수 없어요");
                return false;
            }
            if (WorldEditor.TryPlace(_data, _worldId, item, x, z, PlaceRotation, out var placement))
            {
                Spawn(placement);
                OnChanged?.Invoke();
                return true;
            }
            OnMessage?.Invoke("가방에 이 아이템이 없어요. 먼저 제작해주세요");
            return false;
        }

        public void CancelDrag()
        {
            if (_ghost != null) Destroy(_ghost);
            foreach (var m in _ghostMats) if (m != null) Destroy(m);
            _ghostMats.Clear(); _ghostBase.Clear();
            _ghost = null; _dragItem = null; _dragValid = false;
        }

        /// <summary>화면 좌표 → 섬 위 위치 (0.5칸 단위). onItem: 이미 놓인 물건 위인지</summary>
        private bool GroundPoint(Vector2 screenPos, out float x, out float z, out bool onItem)
        {
            x = z = 0; onItem = false;
            if (_cam == null) return false;
            var ray = _cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, 200f, _groundLayerMaskAll)) return false;
            onItem = hit.collider.GetComponentInParent<PlacedItemTag>() != null;
            var local = transform.InverseTransformPoint(hit.point);
            x = Mathf.Round(local.x * 2f) / 2f; z = Mathf.Round(local.z * 2f) / 2f;
            return true;
        }

        private void Update()
        {
            // 안전장치: 끄는 도중 손을 뗐는데 끝 신호를 못 받았으면 정리
            if (_ghost != null && !Input.GetMouseButton(0) && Input.touchCount == 0 && Time.unscaledTime - _lastDragTime > 0.5f) CancelDrag();
        }
    }
}
