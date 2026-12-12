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
        /// <summary>누르는 순간 호출. true를 돌려주면 이번 드래그는 카메라 회전 대신 물건 옮기기에 써요.</summary>
        public System.Func<Vector2, bool> OnPressStart;
        public System.Action<Vector2> OnCaptureDrag, OnCaptureEnd;
        public System.Action OnCaptureCancel;
        private bool _capturing;
        public bool InputEnabled = true;
        /// <summary>잠금 중: 카메라가 숲을 천천히 돌아요</summary>
        public bool AutoOrbit;

        // ---- 연출(투어) ----
        private bool _touring;
        private float _tourT, _tourDur;
        private Vector3 _tourTarget;
        private float _tourTargetYaw;
        private float _startYaw, _startPitch, _startDist;
        private Vector3 _startPivot;
        private System.Action _tourEnd;
        public bool IsTouring => _touring;

        private float _yaw = 45f, _pitch = 28f, _distance = 30f;
        /// <summary>섬 윗면보다 조금 아래를 바라봐서, 섬이 화면 위쪽에 오고 아래(빙산 같은 바위)까지 보이게</summary>
        private const float PivotDropPerDistance = 0.14f;
        private float _dropBlend = 1f;
        private Vector2 _downPos, _lastPos;
        private float _downTime;
        private bool _dragging, _pointerDown, _downOverUI;
        private float _lastPinch;

        private void LateUpdate()
        {
            if (_touring) UpdateTour();
            else
            {
                if (InputEnabled) HandleInput();
                if (AutoOrbit) _yaw += 4f * Time.deltaTime;
            }
            ApplyCamera();
        }

        /// <summary>
        /// duration 동안: 앞 70%는 숲을 크게 돌며 구경, 뒤 30%는 target(동물)에게 다가가서 얼굴 쪽을 비춰요.
        /// targetFacingYaw: 대상이 바라보는 방향(도)
        /// </summary>
        public void PlayTour(Vector3 target, float targetFacingYaw, float duration, System.Action onEnd)
        {
            _touring = true;
            _tourT = 0f; _tourDur = duration;
            _tourTarget = target;
            _tourTargetYaw = targetFacingYaw + 180f + 30f; // 정면에서 살짝 비스듬히
            _startYaw = _yaw; _startPitch = _pitch; _startDist = _distance;
            _startPivot = Pivot.localPosition;
            _tourEnd = onEnd;
        }

        public void StopTour()
        {
            _touring = false;
            _tourEnd = null;
            Pivot.localPosition = Vector3.zero;
            _pitch = 28f; _distance = 30f;
        }

        private void UpdateTour()
        {
            _tourT += Time.deltaTime;
            float split = _tourDur * 0.55f;          // 앞 55%: 숲 둘러보기
            float arrive = _tourDur * 0.75f;         // 75%까지 동물에게 다가가고, 그 뒤로는 그 자리에 머물러요
            const float midPitch = 26f, midDist = 12f, sweep = 220f;
            if (_tourT < split)
            {
                float u = Mathf.SmoothStep(0f, 1f, _tourT / split);
                _yaw = _startYaw + sweep * u;
                _pitch = Mathf.Lerp(_startPitch, midPitch, u);
                _distance = Mathf.Lerp(_startDist, midDist, u) + Mathf.Sin(u * Mathf.PI) * 3f; // 살짝 멀어졌다 다가옴
                Pivot.localPosition = Vector3.Lerp(_startPivot, Vector3.zero, u);
            }
            else
            {
                float v = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_tourT - split) / (arrive - split)));
                _yaw = Mathf.LerpAngle(_startYaw + sweep, _tourTargetYaw, v);
                _pitch = Mathf.Lerp(midPitch, 16f, v);
                _distance = Mathf.Lerp(midDist, 4.2f, v);
                Pivot.localPosition = Vector3.Lerp(Vector3.zero, _tourTarget + Vector3.up * 0.5f, v);
            }

            if (_tourT >= _tourDur)
            {
                _touring = false;
                var end = _tourEnd; _tourEnd = null;
                end?.Invoke(); // 카메라는 마지막 장면에 머물러요
            }
        }

        private void HandleInput()
        {
            if (Input.touchCount >= 2)
            {
                var t0 = Input.GetTouch(0); var t1 = Input.GetTouch(1);
                float d = Vector2.Distance(t0.position, t1.position);
                if (t1.phase == TouchPhase.Began) _lastPinch = d;
                _distance = Mathf.Clamp(_distance - (d - _lastPinch) * 0.03f, 6f, 45f);
                _lastPinch = d;
                if (_capturing) { _capturing = false; OnCaptureCancel?.Invoke(); }
                _pointerDown = false; // 핀치 중엔 탭/회전 취소
                return;
            }

            // 마우스 휠 / 맥북 트랙패드 두 손가락 위아래 스크롤
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f) _distance = Mathf.Clamp(_distance - scroll * 1.5f, 6f, 45f);
            // 키보드: + / - (에디터 테스트용, 누르고 있으면 계속)
            float key = 0f;
            if (Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.Plus) || Input.GetKey(KeyCode.KeypadPlus)) key -= 1f;
            if (Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus)) key += 1f;
            if (key != 0f) _distance = Mathf.Clamp(_distance + key * 18f * Time.deltaTime, 6f, 45f);

            if (Input.GetMouseButtonDown(0))
            {
                _pointerDown = true;
                _dragging = false;
                _downOverUI = IsPointerOverUI();
                _downPos = _lastPos = Input.mousePosition;
                _downTime = Time.unscaledTime;
                _capturing = !_downOverUI && OnPressStart != null && OnPressStart(Input.mousePosition);
            }
            else if (Input.GetMouseButton(0) && _pointerDown && !_downOverUI)
            {
                Vector2 pos = Input.mousePosition;
                if (!_dragging && Vector2.Distance(pos, _downPos) > Screen.dpi * 0.08f + 8f) _dragging = true;
                if (_dragging && _capturing) OnCaptureDrag?.Invoke(pos);
                else if (_dragging)
                {
                    var delta = pos - _lastPos;
                    _yaw += delta.x * 0.25f;
                    _pitch = Mathf.Clamp(_pitch - delta.y * 0.15f, 12f, 80f);
                }
                _lastPos = pos;
            }
            else if (Input.GetMouseButtonUp(0) && _pointerDown)
            {
                _pointerDown = false;
                if (_capturing && _dragging) { _capturing = false; OnCaptureEnd?.Invoke(Input.mousePosition); return; }
                if (_capturing) OnCaptureCancel?.Invoke(); // 누르기만 하고 안 끌었음
                _capturing = false;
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
            _dropBlend = Mathf.MoveTowards(_dropBlend, _touring ? 0f : 1f, Time.deltaTime * 0.6f);
            var center = Pivot.position + Vector3.down * (_distance * PivotDropPerDistance * _dropBlend);
            var rot = Quaternion.Euler(_pitch, _yaw, 0);
            Cam.transform.position = center + rot * new Vector3(0, 0, -_distance);
            Cam.transform.rotation = rot;
        }
    }
}
