using System.Collections.Generic;
using DreamCraft.Core;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 놓인 물건의 "실제로 가장 낮은 곳"(발끝, 잠든 몸통, 나무 밑동)을 섬 땅에 딱 붙여요.
    /// - 동물은 애니메이션된 실제 모양(BakeMesh)으로 가장 낮은 점을 재요 → 모델 크기 상자(bounds)가 넉넉해서 뜨던 문제 해결
    /// - 땅이 기울어져 있어도 뜨지 않게, 차지하는 자리 네 귀퉁이 중 가장 낮은 땅 높이에 맞춰요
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
        private const float Sink = 0.02f; // 아주 살짝 묻어서 떠 보이지 않게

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

        /// <summary>차지하는 자리(네모) 네 귀퉁이 + 가운데 중 가장 낮은 땅 높이</summary>
        private float GroundUnder(float x, float z, float rotY)
        {
            var (hx, hz) = WorldEditor.Footprint(ItemId);
            hx *= 0.7f; hz *= 0.7f; // 끝부분은 다리/꼬리라 조금 안쪽만
            float r = rotY * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            float min = Island.HeightAt(x, z);
            for (int i = 0; i < 4; i++)
            {
                float lx = (i & 1) == 0 ? -hx : hx, lz = (i & 2) == 0 ? -hz : hz;
                float wx = x + lx * c + lz * s, wz = z - lx * s + lz * c;
                min = Mathf.Min(min, Island.HeightAt(wx, wz));
            }
            return min;
        }

        /// <summary>보이는 모델의 가장 낮은 점 (월드 y). 선택 테두리/글자/빛 같은 건 빼요.</summary>
        private bool LowestWorldY(out float lowest)
        {
            lowest = float.MaxValue;
            bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is SpriteRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (r.gameObject.name == "Outline") continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    if (_bake == null) _bake = new Mesh();
                    try { smr.BakeMesh(_bake, true); }
                    catch (System.Exception)
                    {
                        // 모델이 읽기 금지라 굽지 못하면 상자 크기로 대신 (조금 덜 정확)
                        if (smr.bounds.min.y < lowest) lowest = smr.bounds.min.y;
                        any = true; continue;
                    }
                    _bake.GetVertices(_verts);
                    var t = smr.transform;
                    var m = Matrix4x4.TRS(t.position, t.rotation, Vector3.one); // useScale=true라 크기는 이미 들어가 있음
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
