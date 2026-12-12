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
        private float _height, _drop, _tilt;
        private Vector3 _hipPivot;
        private readonly List<Joint> _joints = new List<Joint>(); // 부모 → 자식 순서
        private bool _applied;

        private float _sleep, _target, _speed = 1f, _zTimer, _seed;

        private static readonly Dictionary<string, Solution> Cache = new Dictionary<string, Solution>();

        private class Solution
        {
            public float DropRatio;                       // 엉덩이 높이 대비 내려가는 비율
            public float Tilt;                            // 몸 앞쪽을 숙이는 각도 (사슴처럼 앞이 높은 동물)
            public readonly Dictionary<string, float> Angles = new Dictionary<string, float>();
        }

        public override bool IsAsleep => _target >= 1f;

        private string _cacheKey;
        private bool _tuckFront, _solved;
        private int _framesSeen;

        /// <param name="tuckFrontLegs">말/사슴처럼 앞다리를 가슴 아래로 접어 넣기 (false면 고양이처럼 앞으로 뻗기)</param>
        public void Setup(Transform pose, Animator animator, float height, string cacheKey, bool tuckFrontLegs)
        {
            _pose = pose; _animator = animator; _height = height;
            _cacheKey = cacheKey; _tuckFront = tuckFrontLegs;
            _seed = Random.value * 10f;
        }

        /// <summary>
        /// 실제 대기 애니메이션 자세를 기준으로 접는 각도를 계산 (처음 몇 프레임 뒤에 한 번).
        /// 뼈대 기본 자세로 계산하면 애니메이션 자세와 달라서 다리가 들려 보였어요.
        /// </summary>
        private void SolveNow()
        {
            _solved = true;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in _pose.GetComponentsInChildren<Transform>())
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;

            if (!bones.TryGetValue("thigh.L", out var thigh)) return; // 뼈 구조가 다르면 그대로
            // 말/사슴처럼 thigh 위에 골반 뼈(shoulder.L)가 있으면 그 높이를 엉덩이 높이로
            var hip = thigh.parent != null && thigh.parent.name.StartsWith("shoulder") ? thigh.parent : thigh;
            float hipY = Local(hip).y;

            if (!Cache.TryGetValue(_cacheKey, out var sol))
            {
                sol = Solve(bones, hipY);
                Cache[_cacheKey] = sol;
            }
            _drop = hipY * sol.DropRatio;
            _tilt = sol.Tilt;
            var hl = Local(hip); _hipPivot = new Vector3(0f, hl.y, hl.z);

            // 다리/꼬리/목 뼈에 각도 연결
            foreach (var kv in sol.Angles)
                if (bones.TryGetValue(kv.Key, out var b) && !_joints.Exists(j => j.Bone == b))
                    _joints.Add(new Joint { Bone = b, Angle = kv.Value });
            // 부모가 먼저 회전되도록 깊이 순서로 정렬
            _joints.Sort((a, b) => Depth(a.Bone).CompareTo(Depth(b.Bone)));
        }

        private Vector3 Local(Transform t) => transform.InverseTransformPoint(t.position);

        private static int Depth(Transform t) { int d = 0; while (t.parent != null) { d++; t = t.parent; } return d; }

        // ---------------- 자세 계산 (처음 한 번, 동물 종류별로 캐시) ----------------

        private Solution Solve(Dictionary<string, Transform> bones, float hipY)
        {
            var sol = new Solution();
            var thigh = bones["thigh.L"];
            var hipBone = thigh.parent != null && thigh.parent.name.StartsWith("shoulder") ? thigh.parent : thigh;
            var hipPt = new Vector2(Local(hipBone).y, Local(hipBone).z);
            // (높이, 앞뒤). 몸을 숙이는 경우 엉덩이를 축으로 숙인 뒤의 위치
            Vector2 P(Transform t) { var p = Local(t); return Rot(new Vector2(p.y, p.z), hipPt, sol.Tilt); }

            // 앞다리 뿌리 (호랑이: shoulder.L / 말·사슴·강아지: front_shoulder.L)
            Transform frontRoot = null;
            if (bones.TryGetValue("front_thigh.L", out var frontThigh) && frontThigh.parent != null
                && frontThigh.parent != thigh && !IsAncestorOrSelf(frontThigh.parent, hipBone))
                frontRoot = frontThigh.parent;
            bool quadruped = frontRoot != null;

            // 사슴처럼 가슴이 엉덩이보다 높으면, 엎드릴 때 앞쪽을 숙여서 가슴도 땅에 닿게 (안 그러면 앞다리를 든 것처럼 보임)
            if (quadruped && _tuckFront)
            {
                var f = new Vector2(Local(frontRoot).y, Local(frontRoot).z);
                float dy = f.x - hipPt.x, dz = f.y - hipPt.y;
                if (dz > 0.01f && dy > 0.03f * hipY) sol.Tilt = Mathf.Min(22f, Mathf.Atan2(dy, dz) * Mathf.Rad2Deg * 0.9f);
            }

            // 꼬리 뿌리: 꼬리 끝("spine")에서 올라가다 엉덩이 쪽 몸통에 닿기 직전 뼈 (네발 동물만)
            Transform tailRoot = null;
            if (quadruped && bones.TryGetValue("spine", out var tip))
                for (var t = tip; t != null && t.parent != null; t = t.parent)
                    if (IsAncestorOrSelf(t.parent, hipBone.parent)) { tailRoot = t; break; }

            // 목 뿌리: 머리에서 올라가다 가슴(앞다리 뿌리의 부모)에 닿기 직전 뼈 (네발 동물만)
            Transform neckRoot = null;
            if (quadruped)
            {
                Transform head = null;
                foreach (var h in new[] { "jaw", "scull", "head" }) if (bones.TryGetValue(h, out head)) break;
                if (head != null)
                    for (var t = head; t != null && t.parent != null; t = t.parent)
                        if (t.parent == frontRoot.parent) { neckRoot = t; break; }
            }

            // 몸통 뼈가 땅에 박히지 않을 만큼만 낮추기 (꼬리/목/다리 제외)
            float drop = hipY * 0.55f;
            foreach (var kv in bones)
            {
                var t = kv.Value;
                if (!kv.Key.StartsWith("spine")) continue;
                if (tailRoot != null && IsAncestorOrSelf(tailRoot, t)) continue;
                if (neckRoot != null && IsAncestorOrSelf(neckRoot, t)) continue;
                drop = Mathf.Min(drop, P(t).x - hipY * 0.05f);
            }
            drop = Mathf.Max(0f, drop);
            sol.DropRatio = hipY > 0.0001f ? drop / hipY : 0f;

            // 왼쪽/오른쪽 다리를 따로 계산 (대기 자세에서 양쪽 다리 위치가 달라서)
            foreach (var side in new[] { ".L", ".R" })
            {
                // 뒷다리: 무릎은 앞으로, 발목은 뒤로 접어서 땅에 깔기
                if (bones.TryGetValue("thigh" + side, out var th))
                {
                    var hind = Chain(th, "shin" + side, "foot" + side, "toe" + side);
                    if (hind.Count >= 3)
                    {
                        var pts = new List<Vector2>(); foreach (var t in hind) pts.Add(P(t));
                        var best = SearchChain(pts, drop, hipY, front: false, tuck: false);
                        for (int i = 0; i < hind.Count - 1; i++) sol.Angles[hind[i].name] = best[i];
                    }
                }

                // 앞다리: 고양이과는 앞으로 뻗고, 말·사슴은 가슴 아래로 접어 넣기
                if (quadruped && bones.TryGetValue("front_thigh" + side, out var fth) && fth.parent != null)
                {
                    var front = new List<Transform> { fth.parent };
                    front.AddRange(Chain(fth, "front_shin" + side, "front_foot" + side, "front_toe" + side));
                    if (front.Count >= 3)
                    {
                        var pts = new List<Vector2>(); foreach (var t in front) pts.Add(P(t));
                        var best = SearchChain(pts, drop, hipY, front: true, tuck: _tuckFront);
                        for (int i = 0; i < front.Count - 1; i++) sol.Angles[front[i].name] = best[i];
                    }
                }
            }

            // 꼬리/목: 땅에 박히면 필요한 만큼만 들어 올리기
            if (tailRoot != null) sol.Angles[tailRoot.name] = LiftAngle(tailRoot, drop, hipY, +1, P);
            if (neckRoot != null) sol.Angles[neckRoot.name] = LiftAngle(neckRoot, drop, hipY, -1, P);
            return sol;
        }

        /// <summary>뼈와 그 아래 모든 뼈가 땅 위에 있도록 하는 가장 작은 회전 (sign: +1 꼬리는 뒤로 들기, -1 목은 위로 들기)</summary>
        private float LiftAngle(Transform root, float drop, float hipY, int sign, System.Func<Transform, Vector2> P)
        {
            var c = P(root);
            var pts = new List<Vector2>();
            foreach (var t in root.GetComponentsInChildren<Transform>()) pts.Add(P(t));
            for (int a = 0; a <= 90; a += 5)
            {
                float minY = float.MaxValue;
                foreach (var p in pts) minY = Mathf.Min(minY, Rot(p, c, a * sign).x - drop);
                if (minY >= hipY * 0.03f) return a * sign;
            }
            return 90f * sign;
        }

        private static bool IsAncestorOrSelf(Transform ancestor, Transform t)
        {
            for (; t != null; t = t.parent) if (t == ancestor) return true;
            return false;
        }

        /// <summary>start부터 이름 순서대로 "직접 자식"인 뼈만 이어서 다리 사슬 만들기</summary>
        private static List<Transform> Chain(Transform start, params string[] names)
        {
            var list = new List<Transform> { start };
            var cur = start;
            foreach (var n in names)
            {
                Transform next = null;
                foreach (Transform child in cur) if (child.name == n) { next = child; break; }
                if (next == null) break;
                list.Add(next); cur = next;
            }
            return list;
        }

        private static Vector2 Rot(Vector2 p, Vector2 c, float deg)
        {
            float a = deg * Mathf.Deg2Rad, y = p.x - c.x, z = p.y - c.y;
            return new Vector2(c.x + y * Mathf.Cos(a) - z * Mathf.Sin(a), c.y + y * Mathf.Sin(a) + z * Mathf.Cos(a));
        }

        /// <summary>각도를 바꿔가며 "땅에 자연스럽게 엎드린" 자세에 가장 가까운 걸 찾아요</summary>
        private static float[] SearchChain(List<Vector2> chain, float drop, float hipY, bool front, bool tuck)
        {
            int n = chain.Count - 1;
            var best = new float[n];
            float bestCost = float.MaxValue;
            var cur = new float[n];
            var pts = new Vector2[chain.Count];
            int step = (front || n >= 4) ? 15 : 10;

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
                        float target = (k == 1 ? (tuck ? 0.15f : front ? 0.09f : 0.13f) : 0.04f) * hipY;
                        cost += (pts[k].x - target) * (pts[k].x - target);
                    }
                    if (tuck && pts.Length > 3)
                    {
                        // 말·사슴: 무릎(손목)은 팔꿈치보다 앞, 발굽은 무릎 뒤로 접어 넣기
                        if (pts[2].y < pts[1].y + 0.05f * hipY) cost += 1f;
                        if (pts[pts.Length - 1].y > pts[2].y - 0.1f * hipY) cost += 1f;
                    }
                    else
                    if (!front)
                    {
                        if (pts[1].y < pts[0].y + 0.08f * hipY) cost += 1f;                       // 무릎은 엉덩이보다 앞
                        if (pts.Length > 2 && pts[2].y > pts[1].y - 0.13f * hipY) cost += 1f;     // 발목은 무릎보다 뒤
                        if (pts.Length > 3 && pts[3].y < pts[2].y) cost += 1f;                    // 발가락은 발목보다 앞
                    }
                    else
                    {
                        if (pts[pts.Length - 1].y < pts[1].y + 0.2f * hipY) cost += 0.5f;           // 앞발은 팔꿈치보다 앞
                        cost += Mathf.Max(0f, pts[pts.Length - 1].y - (pts[0].y + 0.55f * hipY)) * 2f; // 너무 멀리 뻗지 않기
                    }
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
            if (!_solved)
            {
                // 애니메이터가 대기 자세를 한두 번 적용한 뒤에 계산
                if (++_framesSeen < 3) return;
                SolveNow();
            }
            _sleep = Mathf.MoveTowards(_sleep, _target, _speed * Time.deltaTime);
            float s = Mathf.SmoothStep(0f, 1f, _sleep);

            // 대기 애니메이션이 느려지다가 잠들면 거의 멈춤
            if (_animator != null) _animator.speed = Mathf.Lerp(1f, 0f, s); // 완전히 잠들면 멈춤 (다리 들썩임 방지)

            // 몸 낮추기 + 깊은 숨
            float breath = s * Mathf.Sin((Time.time + _seed) * 1.3f) * 0.025f;
            // 엉덩이를 축으로 앞쪽 숙이기 + 낮추기
            var tiltRot = Quaternion.AngleAxis(_tilt * s, Vector3.right);
            _pose.localRotation = tiltRot;
            _pose.localPosition = Vector3.down * (_drop * s) + (_hipPivot - tiltRot * _hipPivot);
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
