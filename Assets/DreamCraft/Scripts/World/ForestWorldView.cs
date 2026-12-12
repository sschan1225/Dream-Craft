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

        private void BuildEnvironment()
        {
            // 땅 (탭 위치를 찾기 위한 콜라이더 포함)
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "Ground";
            ground.transform.SetParent(transform, false);
            ground.transform.localScale = new Vector3(WorldRadius * 2f, 0.1f, WorldRadius * 2f);
            ground.transform.localPosition = new Vector3(0, -0.1f, 0);
            Destroy(ground.GetComponent<Collider>());
            var box = ground.AddComponent<BoxCollider>(); // 원기둥 기본 콜라이더(캡슐)는 바닥이 둥글어서 박스로 교체
            box.size = new Vector3(1f, 2f, 1f);
            ground.GetComponent<Renderer>().sharedMaterial = LowPolyModels.Mat(LowPolyModels.Grass);

            // 흙 테두리
            var dirt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dirt.name = "Dirt";
            Destroy(dirt.GetComponent<Collider>());
            dirt.transform.SetParent(transform, false);
            dirt.transform.localScale = new Vector3(WorldRadius * 2f + 0.2f, 0.6f, WorldRadius * 2f + 0.2f);
            dirt.transform.localPosition = new Vector3(0, -0.75f, 0);
            dirt.GetComponent<Renderer>().sharedMaterial = LowPolyModels.Mat(new Color(0.42f, 0.30f, 0.20f));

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
            var go = LowPolyModels.Build(p.itemId);
            go.transform.SetParent(_itemsRoot, false);
            go.transform.localPosition = new Vector3(p.x, 0, p.z);
            go.transform.localEulerAngles = new Vector3(0, p.rotY, 0);
            go.AddComponent<PlacedItemTag>().Placement = p;
            _spawned.Add(go);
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
    }
}
