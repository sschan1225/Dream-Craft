using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 애니메이션이 있는 외부 동물 모델(ithappy 호랑이 등)의 잠자기 모션.
    /// 팩에 잠자는 애니메이션이 없어서 코드로 만들어요:
    /// 대기 동작이 점점 느려지며 멈추고 → 고양이처럼 옆으로 스르륵 누워서 → 천천히 숨 쉬며 "Z".
    /// </summary>
    public class RiggedAnimalSleep : SleepableAnimal
    {
        private Transform _pose;       // 눕히는 회전을 담당하는 중간 오브젝트
        private Animator _animator;
        private Renderer[] _renderers;
        private float _height;

        private float _sleep, _target, _speed = 1f, _zTimer, _seed;

        public override bool IsAsleep => _target >= 1f;

        public void Setup(Transform pose, Animator animator, float height)
        {
            _pose = pose; _animator = animator; _height = height;
            _renderers = pose.GetComponentsInChildren<Renderer>();
            _seed = Random.value * 10f;
        }

        public override void SleepInstant() { _target = _sleep = 1f; }
        public override void WakeInstant() { _target = _sleep = 0f; }
        public override void FallAsleep(float seconds) { _target = 1f; _speed = 1f / Mathf.Max(0.1f, seconds); }

        private void LateUpdate()
        {
            if (_pose == null) return;
            _sleep = Mathf.MoveTowards(_sleep, _target, _speed * Time.deltaTime);
            float s = Mathf.SmoothStep(0f, 1f, _sleep);

            // 대기 애니메이션이 느려지다가 잠들면 거의 멈춤
            if (_animator != null) _animator.speed = Mathf.Lerp(1f, 0.05f, s);

            // 옆으로 눕기 (몸통 방향 축으로 굴림) + 깊은 숨
            float breath = s * Mathf.Sin((Time.time + _seed) * 1.3f) * 0.03f;
            _pose.localRotation = Quaternion.Euler(0f, 0f, 78f * s);
            _pose.localScale = new Vector3(1f + breath, 1f + breath, 1f);
            _pose.localPosition = Vector3.zero;

            // 누우면서 땅에 붙도록 바닥 높이 맞추기
            if (_renderers.Length > 0 && s > 0.001f)
            {
                var b = _renderers[0].bounds;
                foreach (var r in _renderers) b.Encapsulate(r.bounds);
                float groundY = transform.position.y;
                _pose.position += Vector3.up * (groundY - b.min.y);
            }

            if (_sleep >= 0.98f)
            {
                _zTimer -= Time.deltaTime;
                if (_zTimer <= 0f) { _zTimer = 1.4f; SpawnZ(new Vector3(0f, _height * 0.6f, 0.3f)); }
            }
        }
    }
}
