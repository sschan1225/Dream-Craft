using UnityEngine;
using UnityEngine.EventSystems;

namespace DreamCraft.World
{
    /// <summary>
    /// 한 손가락 드래그 = 회전, 두 손가락 핀치(에디터는 마우스 휠) = 확대/축소,
    /// 짧게 탭 = OnTap 이벤트. UI 위를 누른 경우는 무시해요.
    /// </summary>
    public class WorldInput : MonoBehaviour
    {
        public Transform Pivot;
        public Camera Cam;
        public System.Action<Vector2> OnTap;
        public bool InputEnabled = true;

        private float _yaw = 45f, _pitch = 40f, _distance = 18f;
        private Vector2 _downPos, _lastPos;
        private float _downTime;
        private bool _dragging, _pointerDown, _downOverUI;
        private float _lastPinch;

        private void LateUpdate()
        {
            if (InputEnabled) HandleInput();
            ApplyCamera();
        }

        private void HandleInput()
        {
            if (Input.touchCount >= 2)
            {
                var t0 = Input.GetTouch(0); var t1 = Input.GetTouch(1);
                float d = Vector2.Distance(t0.position, t1.position);
                if (t1.phase == TouchPhase.Began) _lastPinch = d;
                _distance = Mathf.Clamp(_distance - (d - _lastPinch) * 0.03f, 6f, 30f);
                _lastPinch = d;
                _pointerDown = false; // 핀치 중엔 탭/회전 취소
                return;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f) _distance = Mathf.Clamp(_distance - scroll * 1.5f, 6f, 30f);

            if (Input.GetMouseButtonDown(0))
            {
                _pointerDown = true;
                _dragging = false;
                _downOverUI = IsPointerOverUI();
                _downPos = _lastPos = Input.mousePosition;
                _downTime = Time.unscaledTime;
            }
            else if (Input.GetMouseButton(0) && _pointerDown && !_downOverUI)
            {
                Vector2 pos = Input.mousePosition;
                if (!_dragging && Vector2.Distance(pos, _downPos) > Screen.dpi * 0.08f + 8f) _dragging = true;
                if (_dragging)
                {
                    var delta = pos - _lastPos;
                    _yaw += delta.x * 0.25f;
                    _pitch = Mathf.Clamp(_pitch - delta.y * 0.15f, 15f, 80f);
                }
                _lastPos = pos;
            }
            else if (Input.GetMouseButtonUp(0) && _pointerDown)
            {
                _pointerDown = false;
                if (!_dragging && !_downOverUI && Time.unscaledTime - _downTime < 0.4f)
                    OnTap?.Invoke(Input.mousePosition);
            }
        }

        private static bool IsPointerOverUI()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (Input.touchCount > 0) return es.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return es.IsPointerOverGameObject();
        }

        private void ApplyCamera()
        {
            if (Cam == null || Pivot == null) return;
            var rot = Quaternion.Euler(_pitch, _yaw, 0);
            Cam.transform.position = Pivot.position + rot * new Vector3(0, 0, -_distance);
            Cam.transform.rotation = rot;
        }
    }
}
