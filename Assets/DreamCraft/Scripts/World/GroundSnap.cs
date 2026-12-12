using System.Collections.Generic;
using DreamCraft.Core;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 놓인 물건의 "실제로 가장 낮은 곳"(발끝, 잠든 몸통, 나무 밑동)을 섬 땅에 딱 붙여요.
    /// - 동물은 애니메이션된 실제 모양(BakeMesh)으로 가장 낮은 점을 재요 → 모델 크기 상자(bounds)가 넉넉해서 뜨던 문제 해결
    /// - 땅 높이는 차지하는 자리 가운데와 네 귀퉁이의 평균으로 맞춰요
    /// - 자세가 바뀌어도(잠들기/깨기) 계속 조금씩 다시 맞춰요
    /// </summary>
    [DefaultExecutionOrder(1000)] // 동물 잠자기 자세(LateUpdate)가 끝난 뒤에 재야 해서 늦게
    public class GroundSnap : MonoBehaviour
    {
        public FloatingIsland Island;
        public string ItemId;
        private float _offset;      // 땅 높이 기준으로 얼마나 올리거나 내릴지
        private bool _hasOffset;
        private float _nextMeasure;
        private Mesh _bake;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private const float Sink = 0.005f; // 거의 0: 땅에 딱 닿게 (많이 묻으면 발이 파묻혀 보여요)
        // 렌더러별로 "구운 모양에 어떤 크기를 곱해야 진짜 크기인지" 한 번 정해서 기억 (0 = 아직, 1 = 전체 크기 곱함, 2 = 이미 들어 있음)
        private readonly Dictionary<SkinnedMeshRenderer, int> _bakeMode = new Dictionary<SkinnedMeshRenderer, int>();

        public static GroundSnap Attach(GameObject go, FloatingIsland island, string itemId)
        {
            var s = go.GetComponent<GroundSnap>();
            if (s == null) s = go.AddComponent<GroundSnap>();
            s.Island = island; s.ItemId = itemId;
            return s;
        }

        /// <summary>옮긴 직후 등 바로 다시 재고 싶을 때</summary>
        public void Remeasure() => _nextMeasure = 0f;

        private void OnDestroy() { if (_bake != null) Destroy(_bake); }

        private void LateUpdate()
        {
            if (Island == null) return;
            var lp = transform.localPosition;
            float ground = GroundUnder(lp.x, lp.z, transform.localEulerAngles.y);

            if (Time.unscaledTime >= _nextMeasure)
            {
                _nextMeasure = Time.unscaledTime + (_hasOffset ? 0.3f : 0f);
                if (LowestWorldY(out float lowest))
                {
                    // 지금 가장 낮은 점이 땅(로컬)에서 얼마나 떨어져 있는지 → 그만큼 보정
                    var parent = transform.parent;
                    float lowestLocal = parent != null ? parent.InverseTransformPoint(new Vector3(0, lowest, 0)).y : lowest;
                    float target = _offset + (ground - Sink - lowestLocal);
                    _offset = _hasOffset ? Mathf.Lerp(_offset, target, 0.6f) : target;
                    _hasOffset = true;
                }
            }
            transform.localPosition = new Vector3(lp.x, ground + _offset, lp.z);
        }

        /// <summary>차지하는 자리(네모) 네 귀퉁이 + 가운데 땅 높이의 평균 (가장 낮은 곳에 맞추면 비탈에서 파묻혀요)</summary>
        private float GroundUnder(float x, float z, float rotY)
        {
            var (hx, hz) = WorldEditor.Footprint(ItemId);
            hx *= 0.7f; hz *= 0.7f; // 끝부분은 다리/꼬리라 조금 안쪽만
            float r = rotY * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            float sum = Island.HeightAt(x, z) * 2f; // 가운데를 조금 더 중요하게
            for (int i = 0; i < 4; i++)
            {
                float lx = (i & 1) == 0 ? -hx : hx, lz = (i & 2) == 0 ? -hz : hz;
                float wx = x + lx * c + lz * s, wz = z - lx * s + lz * c;
                sum += Island.HeightAt(wx, wz);
            }
            return sum / 6f;
        }

        /// <summary>
        /// Unity 버전/모델에 따라 BakeMesh 결과에 크기가 들어 있기도, 빠져 있기도 해요.
        /// 그래서 처음 한 번 두 방식으로 계산해 보고, 렌더러의 실제 크기 상자(bounds)와 더 비슷한 쪽을 써요.
        /// (크기를 잘못 곱하면 동물이 뜨거나 땅에 파묻혀요)
        /// </summary>
        private Matrix4x4 PickBakeMatrix(SkinnedMeshRenderer smr, Transform t)
        {
            var full = t.localToWorldMatrix;
            var noScale = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            if (!_bakeMode.TryGetValue(smr, out int mode) || mode == 0)
            {
                Vector3 Size(Matrix4x4 mm)
                {
                    var b = new Bounds(mm.MultiplyPoint3x4(_verts[0]), Vector3.zero);
                    foreach (var v in _verts) b.Encapsulate(mm.MultiplyPoint3x4(v));
                    return b.size;
                }
                float target = smr.bounds.size.magnitude;
                float a = Size(full).magnitude, c = Size(noScale).magnitude;
                float ea = Mathf.Abs(Mathf.Log(Mathf.Max(a, 1e-5f) / Mathf.Max(target, 1e-5f)));
                float ec = Mathf.Abs(Mathf.Log(Mathf.Max(c, 1e-5f) / Mathf.Max(target, 1e-5f)));
                mode = ea <= ec ? 1 : 2;
                _bakeMode[smr] = mode;
            }
            return mode == 1 ? full : noScale;
        }

        /// <summary>보이는 모델의 가장 낮은 점 (월드 y). 선택 테두리/글자/빛 같은 건 빼요.</summary>
        private bool LowestWorldY(out float lowest)
        {
            lowest = float.MaxValue;
            bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is SpriteRenderer || r is LineRenderer || r is TrailRenderer) continue; // (파티클 모듈은 프로젝트에 없어서 검사 안 함)
                if (r.gameObject.name == "Outline") continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    if (_bake == null) _bake = new Mesh();
                    try { smr.BakeMesh(_bake, false); } // 크기(스케일) 없이 굽고 → 아래에서 직접 맞는 크기를 곱해요
                    catch (System.Exception)
                    {
                        // 모델이 읽기 금지라 굽지 못하면 상자 크기로 대신 (조금 덜 정확)
                        if (smr.bounds.min.y < lowest) lowest = smr.bounds.min.y;
                        any = true; continue;
                    }
                    _bake.GetVertices(_verts);
                    if (_verts.Count == 0) continue;
                    var t = smr.transform;
                    var m = PickBakeMatrix(smr, t);
                    foreach (var v in _verts) { float y = m.MultiplyPoint3x4(v).y; if (y < lowest) lowest = y; }
                    any = true;
                }
                else if (r is MeshRenderer)
                {
                    // 섬에 놓인 물건은 Y축으로만 돌기 때문에 bounds의 바닥 = 실제 가장 낮은 점
                    // (정점을 직접 읽으면 실제 기기에서 Read/Write가 꺼진 모델은 오류가 나서 bounds 사용)
                    if (r.bounds.min.y < lowest) lowest = r.bounds.min.y;
                    any = true;
                }
            }
            return any;
        }
    }
}
