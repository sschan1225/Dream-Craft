using System.Collections.Generic;
using DreamCraft.Core;
using UnityEngine;

namespace DreamCraft.World
{
    public class PlacedItemTag : MonoBehaviour
    {
        public Placement Placement;
    }

    /// <summary>꿈 토템 덕분에 놀러 온 동물 (저장된 배치가 아님)</summary>
    public class VisitorTag : MonoBehaviour
    {
        public string ItemId;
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
        /// <summary>배치 대기/선택이 바뀌면 호출 (버튼 갱신용, 저장은 안 함)</summary>
        public System.Action OnSelectionChanged;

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
            Controls.OnPressStart = PressStart;
            Controls.OnCaptureDrag = MoveDrag;
            Controls.OnCaptureEnd = MoveEnd;
            Controls.OnCaptureCancel = MoveCancel;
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
            Deselect();
            foreach (var go in _spawned) Destroy(go);
            _spawned.Clear();
            var world = _data.GetWorld(_worldId);
            if (world == null) return;
            foreach (var p in world.placements) Spawn(p);
            SpawnVisitor(world);
        }

        /// <summary>토템 근처 빈자리에 놀러 온 동물을 보여줘요. 머리 위엔 금빛 반짝임.</summary>
        /// <summary>겹치지 않게 놓을 수 있는 자리인지 (다른 물건 + 놀러 온 동물 모두 고려)</summary>
        private bool SpotFree(string itemId, float x, float z, float rotY, Placement ignore = null)
        {
            var world = _data.GetWorld(_worldId);
            if (!WorldEditor.IsSpotFree(world, itemId, x, z, rotY, ignore)) return false;
            if (!string.IsNullOrEmpty(_data.visitorItemId) && _visitorGo != null
                && WorldEditor.Overlaps(itemId, x, z, rotY, _data.visitorItemId, _data.visitorX, _data.visitorZ, _data.visitorRotY)) return false;
            return true;
        }

        private GameObject _visitorGo;

        private void SpawnVisitor(WorldSave world)
        {
            if (string.IsNullOrEmpty(_data.visitorItemId)) return;
            Placement totem = null;
            foreach (var p in world.placements) if (p.itemId == SpecialItems.Totem) { totem = p; break; }
            if (totem == null) return;
            if (_data.visitorX == 0 && _data.visitorZ == 0)
            {
                // 토템 둘레에서 다른 물건과 겹치지 않는 자리 찾기
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad, r = 1.8f + (i % 3) * 0.6f;
                    float x = totem.x + Mathf.Cos(a) * r, z = totem.z + Mathf.Sin(a) * r;
                    if (new Vector2(x, z).magnitude > WorldRadius - 1f) continue;
                    float rot = Mathf.Atan2(totem.x - x, totem.z - z) * Mathf.Rad2Deg;
                    if (!WorldEditor.IsSpotFree(world, _data.visitorItemId, x, z, rot)) continue;
                    _data.visitorX = x; _data.visitorZ = z;
                    _data.visitorRotY = Mathf.Atan2(totem.x - x, totem.z - z) * Mathf.Rad2Deg; // 토템을 바라보게
                    break;
                }
                if (_data.visitorX == 0 && _data.visitorZ == 0) { _data.visitorX = totem.x + 1.5f; _data.visitorZ = totem.z; }
            }
            var go = LowPolyModels.Build(_data.visitorItemId, 0);
            go.name = "Visitor";
            _visitorGo = go;
            GroundSnap.Attach(go, _island, _data.visitorItemId);
            go.transform.SetParent(_itemsRoot, false);
            go.transform.localPosition = new Vector3(_data.visitorX, _island.HeightAt(_data.visitorX, _data.visitorZ), _data.visitorZ);
            go.transform.localEulerAngles = new Vector3(0, _data.visitorRotY, 0);
            go.AddComponent<VisitorTag>().ItemId = _data.visitorItemId;
            var animal = go.GetComponent<SleepableAnimal>();
            if (animal != null) animal.WakeInstant();
            // 머리 위 반짝임
            var sparkle = new GameObject("VisitorSparkle");
            sparkle.transform.SetParent(go.transform, false);
            float top = 1.2f;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y - go.transform.position.y + 0.35f);
            sparkle.transform.localPosition = new Vector3(0, top, 0);
            var sr = sparkle.AddComponent<SpriteRenderer>();
            sr.sprite = UI.UIFactory.GlowSprite;
            sr.color = new Color(1f, 0.85f, 0.45f, 0.9f);
            sparkle.transform.localScale = Vector3.one * 0.45f;
            sparkle.AddComponent<FloatingSparkle>();
            _spawned.Add(go);
        }

        private void Spawn(Placement p)
        {
            int variant = Mathf.Abs(Mathf.RoundToInt(p.x * 7f + p.z * 13f)); // 위치마다 다른 모양
            var go = LowPolyModels.Build(p.itemId, variant);
            go.transform.SetParent(_itemsRoot, false);
            go.transform.localPosition = new Vector3(p.x, _island.HeightAt(p.x, p.z), p.z);
            go.transform.localEulerAngles = new Vector3(0, p.rotY, 0);
            go.AddComponent<PlacedItemTag>().Placement = p;
            GroundSnap.Attach(go, _island, p.itemId); // 발/밑동을 실제 땅에 붙이기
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
            if (animal != null) _cinematic = StartCoroutine(SleepLater(animal, duration * 0.62f, duration * 0.25f)); // 카메라가 다가가는 동안 잠들기 시작 → 10초 전에 완전히 잠듦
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

        /// <param name="dir">+1 = 오른쪽(시계 방향), -1 = 왼쪽</param>
        public void RotateNext(int dir = 1) => PlaceRotation = ((PlaceRotation + 45f * dir) % 360f + 360f) % 360f;

        private void HandleTap(Vector2 screenPos)
        {
            if (_cam == null) return;
            var ray = _cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, 200f, _groundLayerMaskAll)) { Deselect(); return; }

            if (CurrentMode == Mode.View)
            {
                // 배치 대기 중: 땅을 탭하면 그 자리로 옮기기
                if (_pending)
                {
                    UpdateDrag(screenPos, false);
                    _ghost.SetActive(true);
                    return;
                }
                // 놓인 물건 탭 → 선택 (돌리기/가방에 넣기), 빈 땅 탭 → 선택 해제
                var visitor = hit.collider.GetComponentInParent<VisitorTag>();
                if (visitor != null) { SelectVisitor(visitor); return; }
                var picked = hit.collider.GetComponentInParent<PlacedItemTag>();
                if (picked != null) Select(picked); else Deselect();
                return;
            }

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
            if (hit.collider.GetComponentInParent<PlacedItemTag>() != null || !SpotFree(SelectedItemId, x, z, PlaceRotation)) { OnMessage?.Invoke("다른 물건과 너무 가까워요"); return; }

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
        private bool _pending;
        private readonly List<Material> _ghostMats = new List<Material>();
        private readonly List<Color> _ghostBase = new List<Color>();
        private static Material _ghostTemplate;

        public bool IsDragging => _ghost != null && !_pending;

        /// <summary>가방에서 아이템을 끌기 시작: 반투명한 미리보기 모델을 만들어요.</summary>
        public void BeginDrag(string itemId)
        {
            CancelDrag();
            Deselect();
            if (Inventory.Get(_data.items, itemId) <= 0) return;
            SetMode(Mode.View);
            _dragItem = itemId;
            _ghost = LowPolyModels.Build(itemId, 0);
            _ghost.name = "DragGhost";
            _ghost.transform.SetParent(_itemsRoot, false);
            GroundSnap.Attach(_ghost, _island, itemId);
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
            _dragValid = !onItem && new Vector2(_dragX, _dragZ).magnitude <= WorldRadius - 0.5f && SpotFree(_dragItem, _dragX, _dragZ, PlaceRotation);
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
            if (!valid)
            {
                CancelDrag();
                if (!overUI) OnMessage?.Invoke("여기에는 놓을 수 없어요");
                OnSelectionChanged?.Invoke();
                return false;
            }
            // 바로 놓지 않고 "배치 대기": 돌리기/취소/배치 확정 버튼으로 마무리
            _pending = true;
            OnSelectionChanged?.Invoke();
            return true;
        }

        public bool HasPending => _pending && _ghost != null;
        public string PendingItemId => HasPending ? _dragItem : null;

        public void RotatePending() => RotatePending(1);
        public void RotatePendingLeft() => RotatePending(-1);
        public void RotatePendingRight() => RotatePending(1);

        public void RotatePending(int dir)
        {
            if (!HasPending) return;
            RotateNext(dir);
            _ghost.transform.localRotation = Quaternion.Euler(0, PlaceRotation, 0);
            // 돌리면 차지하는 자리도 바뀌니까 다시 검사
            _dragValid = new Vector2(_dragX, _dragZ).magnitude <= WorldRadius - 0.5f && SpotFree(_dragItem, _dragX, _dragZ, PlaceRotation);
            SetGhostTint(_dragValid);
        }

        public void CancelPending()
        {
            CancelDrag();
            OnSelectionChanged?.Invoke();
        }

        public void ConfirmPending()
        {
            if (!HasPending) return;
            if (!_dragValid) { OnMessage?.Invoke("다른 물건과 너무 가까워요. 다른 곳을 탭해 옮겨보세요"); return; }
            string item = _dragItem; float x = _dragX, z = _dragZ;
            CancelDrag();
            if (WorldEditor.TryPlace(_data, _worldId, item, x, z, PlaceRotation, out var placement))
            {
                Spawn(placement);
                OnChanged?.Invoke();
            }
            else
            {
                OnMessage?.Invoke("가방에 이 아이템이 없어요. 먼저 제작해주세요");
                OnSelectionChanged?.Invoke();
            }
        }

        // ================= 놓인 물건 선택 =================
        private PlacedItemTag _selected;
        private SpriteRenderer _selectRing;

        public bool HasSelection => _selected != null;
        public string SelectedPlacedItemId => _selected != null ? _selected.Placement.itemId : null;

        private void Select(PlacedItemTag tag)
        {
            if (_selected == tag) return;
            if (_visitorSel != null) { var vo = _visitorSel.GetComponent<SelectionOutline>(); if (vo != null) vo.Remove(); _visitorSel = null; }
            if (_selected != null) { var old = _selected.GetComponent<SelectionOutline>(); if (old != null) old.Remove(); }
            _selected = tag;
            SelectionOutline.Attach(tag.gameObject);
            if (_selectRing == null)
            {
                var go = new GameObject("SelectRing");
                go.transform.SetParent(_itemsRoot, false);
                _selectRing = go.AddComponent<SpriteRenderer>();
                _selectRing.sprite = UI.UIFactory.GlowSprite;
                _selectRing.color = new Color(1f, 0.85f, 0.45f, 0.75f);
                go.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            }
            var b = new Bounds(tag.transform.position, Vector3.zero);
            foreach (var r in tag.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            float size = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 1.6f, 0.8f, 5f);
            _selectRing.gameObject.SetActive(true);
            _selectRing.transform.position = tag.transform.position + Vector3.up * 0.06f;
            _selectRing.transform.localScale = Vector3.one * size / 1.28f;
            OnSelectionChanged?.Invoke();
        }

        // 놀러 온 동물 선택 (데려오기 버튼용)
        private VisitorTag _visitorSel;
        public bool HasVisitorSelection => _visitorSel != null;

        private void SelectVisitor(VisitorTag v)
        {
            Deselect();
            _visitorSel = v;
            SelectionOutline.Attach(v.gameObject);
            OnSelectionChanged?.Invoke();
        }

        public void Deselect()
        {
            if (_visitorSel != null)
            {
                var vo = _visitorSel.GetComponent<SelectionOutline>(); if (vo != null) vo.Remove();
                _visitorSel = null;
                OnSelectionChanged?.Invoke();
            }
            bool had = _selected != null;
            if (_selected != null) { var o = _selected.GetComponent<SelectionOutline>(); if (o != null) o.Remove(); }
            _selected = null;
            if (_selectRing != null) _selectRing.gameObject.SetActive(false);
            if (had) OnSelectionChanged?.Invoke();
        }

        public void RotateSelected() => RotateSelected(1);
        public void RotateSelectedLeft() => RotateSelected(-1);
        public void RotateSelectedRight() => RotateSelected(1);

        public void RotateSelected(int dir)
        {
            if (_selected == null) return;
            var p = _selected.Placement;
            // 돌렸을 때 옆 물건과 겹치면 그 각도는 건너뛰어요 (한 바퀴 다 막히면 그대로)
            for (int i = 1; i < 8; i++)
            {
                float rot = ((p.rotY + 45f * i * dir) % 360f + 360f) % 360f;
                if (!SpotFree(p.itemId, p.x, p.z, rot, p)) continue;
                p.rotY = rot;
                _selected.transform.localEulerAngles = new Vector3(0, p.rotY, 0);
                OnChanged?.Invoke();
                return;
            }
            OnMessage?.Invoke("옆 물건과 너무 가까워서 돌릴 수 없어요");
        }

        public void RemoveSelected()
        {
            if (_selected == null) return;
            var tag = _selected;
            Deselect();
            if (WorldEditor.TryRemove(_data, _worldId, tag.Placement))
            {
                _spawned.Remove(tag.gameObject);
                Destroy(tag.gameObject);
                OnMessage?.Invoke($"{CraftingDatabase.DisplayName(tag.Placement.itemId)}을(를) 가방에 넣었어요");
                OnChanged?.Invoke();
            }
        }

        public void CancelDrag()
        {
            if (_ghost != null) Destroy(_ghost);
            foreach (var m in _ghostMats) if (m != null) Destroy(m);
            _ghostMats.Clear(); _ghostBase.Clear();
            _ghost = null; _dragItem = null; _dragValid = false; _pending = false;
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
            if (_ghost != null && !_pending && !Input.GetMouseButton(0) && Input.touchCount == 0 && Time.unscaledTime - _lastDragTime > 0.5f) CancelDrag();
        }

        // ================= 놓인 물건 / 대기 중 물건 끌어서 옮기기 =================
        private bool _moving;
        private Vector3 _moveStartPos;

        /// <summary>선택된 물건(또는 배치 대기 중 미리보기)을 누르면 끌어서 옮길 수 있어요.</summary>
        private bool PressStart(Vector2 screenPos)
        {
            if (_cam == null || CurrentMode != Mode.View) return false;
            var ray = _cam.ScreenPointToRay(screenPos);
            bool hitAny = Physics.Raycast(ray, out var hit, 200f, _groundLayerMaskAll);
            if (HasPending)
            {
                // 미리보기 근처(1.3m)를 누르면 끌기
                if (!hitAny) return false;
                var local = transform.InverseTransformPoint(hit.point);
                return new Vector2(local.x - _dragX, local.z - _dragZ).magnitude < 1.3f;
            }
            if (_selected == null || !hitAny) return false;
            if (hit.collider.GetComponentInParent<PlacedItemTag>() != _selected) return false;
            _moving = true;
            _moveStartPos = _selected.transform.localPosition;
            foreach (var c in _selected.GetComponentsInChildren<Collider>()) c.enabled = false; // 자기 자신에 광선이 안 걸리게
            return true;
        }

        private void MoveDrag(Vector2 screenPos)
        {
            if (HasPending) { UpdateDrag(screenPos, false); return; }
            if (!_moving || _selected == null) return;
            if (!GroundPoint(screenPos, out float x, out float z, out bool onItem)) return;
            if (new Vector2(x, z).magnitude > WorldRadius - 0.5f) return;
            _selected.transform.localPosition = new Vector3(x, _island.HeightAt(x, z), z);
            if (_selectRing != null) _selectRing.transform.position = _selected.transform.position + Vector3.up * 0.06f;
            bool blocked = onItem || !SpotFree(_selected.Placement.itemId, x, z, _selected.Placement.rotY, _selected.Placement);
            if (_selectRing != null) _selectRing.color = blocked ? new Color(1f, 0.45f, 0.5f, 0.8f) : new Color(1f, 0.85f, 0.45f, 0.75f);
        }

        private void MoveCancel()
        {
            if (_moving && _selected != null)
                foreach (var c in _selected.GetComponentsInChildren<Collider>()) c.enabled = true;
            _moving = false;
        }

        private void MoveEnd(Vector2 screenPos)
        {
            if (HasPending) { UpdateDrag(screenPos, false); OnSelectionChanged?.Invoke(); return; }
            if (!_moving || _selected == null) { _moving = false; return; }
            _moving = false;
            bool ok = GroundPoint(screenPos, out float x, out float z, out bool onItem) && !onItem
                      && new Vector2(x, z).magnitude <= WorldRadius - 0.5f
                      && SpotFree(_selected.Placement.itemId, x, z, _selected.Placement.rotY, _selected.Placement);
            foreach (var c in _selected.GetComponentsInChildren<Collider>()) c.enabled = true;
            if (_selectRing != null) _selectRing.color = new Color(1f, 0.85f, 0.45f, 0.75f);
            if (!ok)
            {
                // 놓을 수 없는 곳이면 원래 자리로
                _selected.transform.localPosition = _moveStartPos;
                if (_selectRing != null) _selectRing.transform.position = _selected.transform.position + Vector3.up * 0.06f;
                OnMessage?.Invoke("다른 물건과 너무 가까워서 원래 자리로 돌아갔어요");
                return;
            }
            var p = _selected.Placement;
            p.x = x; p.z = z;
            _selected.transform.localPosition = new Vector3(x, _island.HeightAt(x, z), z);
            if (_selectRing != null) _selectRing.transform.position = _selected.transform.position + Vector3.up * 0.06f;
            OnChanged?.Invoke(); // 저장
        }
    }

    /// <summary>위아래로 둥실 + 깜빡이는 반짝임 (카메라를 바라봄)</summary>
    public class FloatingSparkle : MonoBehaviour
    {
        private Vector3 _base; private SpriteRenderer _sr;
        private void Start() { _base = transform.localPosition; _sr = GetComponent<SpriteRenderer>(); }
        private void Update()
        {
            float t = Time.time;
            transform.localPosition = _base + Vector3.up * Mathf.Sin(t * 2f) * 0.12f;
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            if (_sr != null) { var c = _sr.color; c.a = 0.55f + 0.4f * Mathf.Sin(t * 3.3f); _sr.color = c; }
        }
    }
}
