using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 동물 잠자기 모션: 몸을 낮추고, 다리를 접고, 고개를 떨구고, 눈을 감고, 숨쉬면서 "Z"가 올라가요.
    /// 깨어 있을 때는 살짝 숨쉬듯 들썩여요.
    /// </summary>
    /// <summary>잠들 수 있는 동물 (코드 모델/리깅된 모델 공통)</summary>
    public abstract class SleepableAnimal : MonoBehaviour
    {
        public abstract bool IsAsleep { get; }
        public abstract void SleepInstant();
        public abstract void WakeInstant();
        public abstract void FallAsleep(float seconds);

        /// <summary>머리 위로 둥실 떠오르는 "Z"</summary>
        protected void SpawnZ(Vector3 localPos)
        {
            var go = new GameObject("Z");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = "Z";
            tm.font = UI.UIFactory.Font;
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.fontSize = 64;
            tm.characterSize = 0.05f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(1f, 0.92f, 0.7f, 1f);
            go.AddComponent<FloatingZ>();
        }
    }

    public class AnimalSleep : SleepableAnimal
    {
        private Transform _body, _head;
        private Transform[] _eyes, _legs;
        private Vector3 _bodyPos, _headPos;
        private Vector3[] _eyeScale, _legScale;
        private float _bodyDrop, _headDrop, _zzzHeight;

        private float _sleep;          // 0 = 깨어 있음, 1 = 잠듦
        private float _target;
        private float _speed = 1f;
        private float _zTimer;
        private float _seed;

        public override bool IsAsleep => _target >= 1f;

        public void Setup(Transform body, Transform head, Transform[] eyes, Transform[] legs, float bodyDrop, float headDrop, float zzzHeight)
        {
            _body = body; _head = head; _eyes = eyes ?? new Transform[0]; _legs = legs ?? new Transform[0];
            _bodyPos = body.localPosition; _headPos = head.localPosition;
            _eyeScale = new Vector3[_eyes.Length];
            for (int i = 0; i < _eyes.Length; i++) _eyeScale[i] = _eyes[i].localScale;
            _legScale = new Vector3[_legs.Length];
            for (int i = 0; i < _legs.Length; i++) _legScale[i] = _legs[i].localScale;
            _bodyDrop = bodyDrop; _headDrop = headDrop; _zzzHeight = zzzHeight;
            _seed = Random.value * 10f;
        }

        public override void SleepInstant() { _target = _sleep = 1f; }
        public override void WakeInstant() { _target = _sleep = 0f; }

        /// <summary>seconds 동안 천천히 잠들기</summary>
        public override void FallAsleep(float seconds)
        {
            _target = 1f;
            _speed = 1f / Mathf.Max(0.1f, seconds);
        }

        private void Update()
        {
            if (_body == null) return;
            _sleep = Mathf.MoveTowards(_sleep, _target, _speed * Time.deltaTime);
            float s = Mathf.SmoothStep(0f, 1f, _sleep);
            float t = Time.time + _seed;

            // 숨쉬기: 깨어 있을 땐 빠르고 작게, 잘 땐 느리고 깊게
            float breath = Mathf.Lerp(Mathf.Sin(t * 3f) * 0.015f, Mathf.Sin(t * 1.3f) * 0.035f, s);

            _body.localPosition = _bodyPos + Vector3.down * (_bodyDrop * s);
            _body.localScale = new Vector3(1f + breath * 0.5f, 1f + breath, 1f + breath * 0.5f);
            _head.localPosition = _headPos + Vector3.down * (_headDrop * s);
            _head.localRotation = Quaternion.Euler(28f * s, 0f, 14f * s); // 고개를 숙이고 살짝 기울임

            for (int i = 0; i < _eyes.Length; i++)
            {
                var sc = _eyeScale[i];
                _eyes[i].localScale = new Vector3(sc.x * (1f + 0.3f * s), sc.y * Mathf.Lerp(1f, 0.15f, s), sc.z);
            }
            for (int i = 0; i < _legs.Length; i++)
            {
                var sc = _legScale[i];
                _legs[i].localScale = new Vector3(sc.x, sc.y * Mathf.Lerp(1f, 0.25f, s), sc.z);
            }

            if (_sleep >= 0.98f)
            {
                _zTimer -= Time.deltaTime;
                if (_zTimer <= 0f) { _zTimer = 1.4f; SpawnZ(new Vector3(0.15f, _zzzHeight, 0.2f)); }
            }
        }
    }

    /// <summary>위로 둥실 올라가며 사라지는 "Z"</summary>
    public class FloatingZ : MonoBehaviour
    {
        private float _t;
        private TextMesh _tm;
        private Vector3 _start;

        private void Start() { _tm = GetComponent<TextMesh>(); _start = transform.localPosition; }

        private void Update()
        {
            _t += Time.deltaTime;
            float k = _t / 2.6f;
            if (k >= 1f) { Destroy(gameObject); return; }
            transform.localPosition = _start + new Vector3(Mathf.Sin(_t * 2.5f) * 0.12f, k * 0.9f, 0);
            transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.3f, k);
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation; // 항상 카메라를 보게
            var c = _tm.color; c.a = 1f - k; _tm.color = c;
        }
    }
}
