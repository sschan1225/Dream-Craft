using System.Collections.Generic;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 애니메이션이 있는 외부 동물 모델(ithappy 동물들)의 잠자기 모션.
    /// 팩에 잠자는 애니메이션이 없어서 뼈(본)를 코드로 접어요:
    /// 몸을 낮추면서 뒷다리 무릎을 굽혀 깔고 앉고, 앞다리는 앞으로 뻗어 엎드리고, 꼬리는 땅 위로 들어 올려요.
    /// 다리를 접는 각도는 동물마다 뼈 위치를 보고 자동으로 계산해요 (호랑이, 고양이, 강아지, 사슴, 말 공통).
    /// </summary>
    public class RiggedAnimalSleep : SleepableAnimal
    {
        private class Joint
        {
            public Transform Bone;
            public float Angle;          // 완전히 누웠을 때 회전 각도 (오른쪽 축 기준, +면 아래쪽이 뒤로)
            public Quaternion Saved;     // 이번 프레임 애니메이션 값 (다음 프레임에 되돌리기용)
        }

        private Transform _pose;
        private Animator _animator;
        private float _height, _drop;
        private readonly List<Joint> _joints = new List<Joint>(); // 부모 → 자식 순서
        private bool _applied;

        private float _sleep, _target, _speed = 1f, _zTimer, _seed;

        private static readonly Dictionary<string, Solution> Cache = new Dictionary<string, Solution>();

        private class Solution
        {
            public float DropRatio;                       // 엉덩이 높이 대비 내려가는 비율
            public readonly Dictionary<string, float> Angles = new Dictionary<string, float>();
        }

        public override bool IsAsleep => _target >= 1f;

        public void Setup(Transform pose, Animator animator, float height, string cacheKey)
        {
            _pose = pose; _animator = animator; _height = height;
            _seed = Random.value * 10f;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in pose.GetComponentsInChildren<Transform>())
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;

            if (!bones.TryGetValue("thigh.L", out var hip)) return; // 뼈 구조가 다르면 몸만 살짝 낮춤
            float hipY = Local(hip).y;

            if (!Cache.TryGetValue(cacheKey, out var sol))
            {
                sol = Solve(bones, hipY);
                Cache[cacheKey] = sol;
            }
            _drop = hipY * sol.DropRatio;

            // 각 다리/꼬리 뼈에 각도 연결 (L/R 같은 각도)
            foreach (var kv in sol.Angles)
                foreach (var side in new[] { ".L", ".R", "" })
                {
                    var name = kv.Key.EndsWith(".L") ? kv.Key.Substring(0, kv.Key.Length - 2) + side : (side == "" ? kv.Key : null);
                    if (name == null || !bones.TryGetValue(name, out var b)) continue;
                    if (_joints.Exists(j => j.Bone == b)) continue;
                    _joints.Add(new Joint { Bone = b, Angle = kv.Value });
                }
            // 부모가 먼저 회전되도록 깊이 순서로 정렬
            _joints.Sort((a, b) => Depth(a.Bone).CompareTo(Depth(b.Bone)));
        }

        private Vector3 Local(Transform t) => transform.InverseTransformPoint(t.position);

        private static int Depth(Transform t) { int d = 0; while (t.parent != null) { d++; t = t.parent; } return d; }

        // ---------------- 자세 계산 (처음 한 번, 동물 종류별로 캐시) ----------------

        private Solution Solve(Dictionary<string, Transform> bones, float hipY)
        {
            var sol = new Solution();
            Vector2 P(string n) { var p = Local(bones[n]); return new Vector2(p.y, p.z); } // (높이, 앞뒤)

            // 몸통/머리 뼈 중 가장 낮은 곳이 땅에 박히지 않을 만큼만 낮추기
            float drop = hipY * 0.55f;
            foreach (var kv in bones)
            {
                string n = kv.Key;
                if (n == "jaw" || (n.StartsWith("spine") && !IsTail(bones, n)))
                    drop = Mathf.Min(drop, Local(kv.Value).y - hipY * 0.05f);
            }
            drop = Mathf.Max(0f, drop);
            sol.DropRatio = hipY > 0.0001f ? drop / hipY : 0f;

            // 뒷다리: 무릎은 앞으로, 발목은 뒤로 접어서 땅에 깔기
            var hind = Chain(bones, "thigh.L", "shin.L", "foot.L", "toe.L");
            if (hind.Count >= 3)
            {
                var pts = new List<Vector2>(); foreach (var n in hind) pts.Add(P(n));
                var best = SearchChain(pts, drop, hipY, front: false);
                for (int i = 0; i < hind.Count - 1; i++) sol.Angles[hind[i]] = best[i];
            }

            // 앞다리: 팔꿈치를 굽혀 땅에 대고 앞발은 앞으로
            var frontChain = Chain(bones, "shoulder.L", "front_thigh.L", "front_shin.L", "front_foot.L", "front_toe.L");
            if (frontChain.Count >= 3)
            {
                var pts = new List<Vector2>(); foreach (var n in frontChain) pts.Add(P(n));
                var best = SearchChain(pts, drop, hipY, front: true);
                for (int i = 0; i < frontChain.Count - 1; i++) sol.Angles[frontChain[i]] = best[i];
            }

            // 꼬리: 땅에 박히지 않게 들어 올리기
            string tailRoot = TailRoot(bones);
            if (tailRoot != null)
            {
                var tailPts = new List<Vector2>();
                var rootPos = P(tailRoot);
                foreach (var t in bones[tailRoot].GetComponentsInChildren<Transform>())
                { var p = Local(t); tailPts.Add(new Vector2(p.y, p.z)); }
                for (int a = 0; a <= 90; a += 5)
                {
                    float minY = float.MaxValue;
                    foreach (var p in tailPts) minY = Mathf.Min(minY, Rot(p, rootPos, a).x - drop);
                    if (minY >= hipY * 0.03f) { sol.Angles[tailRoot] = a + 10f; break; }
                    if (a == 90) sol.Angles[tailRoot] = 90f;
                }
            }
            return sol;
        }

        private static List<string> Chain(Dictionary<string, Transform> bones, params string[] names)
        {
            var list = new List<string>();
            foreach (var n in names) { if (bones.ContainsKey(n)) list.Add(n); else break; }
            return list;
        }

        private static bool IsTail(Dictionary<string, Transform> bones, string name)
        {
            var root = TailRoot(bones);
            if (root == null) return false;
            for (var t = bones[name]; t != null; t = t.parent) if (t.name == root) return true;
            return false;
        }

        /// <summary>꼬리 끝(뼈 이름 "spine")에서 엉덩이(thigh.L의 부모)까지 올라가서, 엉덩이 바로 아래 뼈</summary>
        private static string TailRoot(Dictionary<string, Transform> bones)
        {
            if (!bones.TryGetValue("spine", out var tip) || !bones.TryGetValue("thigh.L", out var thigh)) return null;
            var hips = thigh.parent;
            for (var t = tip; t != null && t.parent != null; t = t.parent)
                if (t.parent == hips) return t.name;
            return null;
        }

        private static Vector2 Rot(Vector2 p, Vector2 c, float deg)
        {
            float a = deg * Mathf.Deg2Rad, y = p.x - c.x, z = p.y - c.y;
            return new Vector2(c.x + y * Mathf.Cos(a) - z * Mathf.Sin(a), c.y + y * Mathf.Sin(a) + z * Mathf.Cos(a));
        }

        /// <summary>각도를 바꿔가며 "땅에 자연스럽게 엎드린" 자세에 가장 가까운 걸 찾아요</summary>
        private static float[] SearchChain(List<Vector2> chain, float drop, float hipY, bool front)
        {
            int n = chain.Count - 1;
            var best = new float[n];
            float bestCost = float.MaxValue;
            var cur = new float[n];
            var pts = new Vector2[chain.Count];
            int step = front ? 15 : 10;

            void Recurse(int idx)
            {
                if (idx == n)
                {
                    for (int k = 0; k < chain.Count; k++) pts[k] = new Vector2(chain[k].x - drop, chain[k].y);
                    for (int j = 0; j < n; j++)
                        for (int k = j + 1; k < pts.Length; k++) pts[k] = Rot(pts[k], pts[j], cur[j]);

                    float cost = 0f;
                    for (int k = 1; k < pts.Length; k++)
                    {
                        if (pts[k].x < 0f) return; // 땅 아래 금지
                        float target = (k == 1 ? (front ? 0.09f : 0.13f) : 0.04f) * hipY;
                        cost += (pts[k].x - target) * (pts[k].x - target);
                    }
                    if (!front)
                    {
                        if (pts[1].y < pts[0].y + 0.08f * hipY) cost += 1f;                       // 무릎은 엉덩이보다 앞
                        if (pts.Length > 2 && pts[2].y > pts[1].y - 0.13f * hipY) cost += 1f;     // 발목은 무릎보다 뒤
                        if (pts.Length > 3 && pts[3].y < pts[2].y) cost += 1f;                    // 발가락은 발목보다 앞
                    }
                    else if (pts[pts.Length - 1].y < pts[1].y + 0.2f * hipY) cost += 0.5f;        // 앞발은 팔꿈치보다 앞
                    for (int k = 0; k < n; k++) cost += Mathf.Abs(cur[k]) * 0.00001f;             // 덜 꺾인 자세 선호
                    if (cost < bestCost) { bestCost = cost; System.Array.Copy(cur, best, n); }
                    return;
                }
                int lim = idx == n - 1 ? 120 : 150;
                for (int a = -lim; a <= lim; a += step) { cur[idx] = a; Recurse(idx + 1); }
            }
            Recurse(0);
            return best;
        }

        // ---------------- 재생 ----------------

        public override void SleepInstant() { _target = _sleep = 1f; }
        public override void WakeInstant() { _target = _sleep = 0f; }
        public override void FallAsleep(float seconds) { _target = 1f; _speed = 1f / Mathf.Max(0.1f, seconds); }

        private void Update()
        {
            // 지난 프레임에 꺾은 뼈를 원래대로 (애니메이션이 없는 뼈가 계속 꺾이는 것 방지)
            if (_applied) foreach (var j in _joints) j.Bone.localRotation = j.Saved;
            _applied = false;
        }

        private void LateUpdate()
        {
            if (_pose == null) return;
            _sleep = Mathf.MoveTowards(_sleep, _target, _speed * Time.deltaTime);
            float s = Mathf.SmoothStep(0f, 1f, _sleep);

            // 대기 애니메이션이 느려지다가 잠들면 거의 멈춤
            if (_animator != null) _animator.speed = Mathf.Lerp(1f, 0.08f, s);

            // 몸 낮추기 + 깊은 숨
            float breath = s * Mathf.Sin((Time.time + _seed) * 1.3f) * 0.025f;
            _pose.localPosition = Vector3.down * (_drop * s);
            _pose.localScale = new Vector3(1f + breath, 1f + breath * 0.6f, 1f);

            // 다리 접기: 부모 뼈부터 몸의 오른쪽 축으로 회전
            if (s > 0.001f)
            {
                var axis = transform.right;
                foreach (var j in _joints) j.Saved = j.Bone.localRotation;
                foreach (var j in _joints) j.Bone.Rotate(axis, j.Angle * s, Space.World);
                _applied = true;
            }

            if (_sleep >= 0.98f)
            {
                _zTimer -= Time.deltaTime;
                if (_zTimer <= 0f) { _zTimer = 1.4f; SpawnZ(new Vector3(0f, _height * 0.55f, 0.3f)); }
            }
        }
    }
}
