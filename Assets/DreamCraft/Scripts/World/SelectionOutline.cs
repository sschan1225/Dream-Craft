using System.Collections.Generic;
using UnityEngine;

namespace DreamCraft.World
{
    /// <summary>
    /// 선택한 물건 강조: 금빛 테두리(은은하게 숨 쉬듯 반짝) + 선택 순간 살짝 통통 튀는 효과.
    /// 원래 모델은 건드리지 않고, 같은 모양의 "테두리 전용" 복사본을 겹쳐 그려요.
    /// </summary>
    public class SelectionOutline : MonoBehaviour
    {
        private static Material _template;
        private Material _mat;
        private readonly List<GameObject> _parts = new List<GameObject>();
        private Vector3 _baseScale;
        private float _t;

        public static SelectionOutline Attach(GameObject target)
        {
            var o = target.GetComponent<SelectionOutline>();
            if (o == null) o = target.AddComponent<SelectionOutline>();
            return o;
        }

        private void Awake()
        {
            if (_template == null) _template = Resources.Load<Material>("Materials/GoldOutline");
            if (_template == null) { enabled = false; return; }
            _mat = new Material(_template);
            _baseScale = transform.localScale;

            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r is MeshRenderer mr)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var go = new GameObject("Outline");
                    go.transform.SetParent(mr.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var nr = go.AddComponent<MeshRenderer>();
                    nr.sharedMaterials = Fill(mf.sharedMesh.subMeshCount);
                    nr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    nr.receiveShadows = false;
                    _parts.Add(go);
                }
                else if (r is SkinnedMeshRenderer sr && sr.sharedMesh != null)
                {
                    // 움직이는(뼈가 있는) 동물: 같은 뼈를 쓰는 테두리 전용 렌더러
                    var go = new GameObject("Outline");
                    go.transform.SetParent(sr.transform.parent, false);
                    go.transform.localPosition = sr.transform.localPosition;
                    go.transform.localRotation = sr.transform.localRotation;
                    go.transform.localScale = sr.transform.localScale;
                    var nr = go.AddComponent<SkinnedMeshRenderer>();
                    nr.sharedMesh = sr.sharedMesh;
                    nr.bones = sr.bones;
                    nr.rootBone = sr.rootBone;
                    nr.updateWhenOffscreen = true;
                    nr.sharedMaterials = Fill(sr.sharedMesh.subMeshCount);
                    nr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _parts.Add(go);
                }
            }
        }

        private Material[] Fill(int n)
        {
            var arr = new Material[Mathf.Max(1, n)];
            for (int i = 0; i < arr.Length; i++) arr[i] = _mat;
            return arr;
        }

        private void OnEnable() { _t = 0f; }

        private void Update()
        {
            _t += Time.deltaTime;
            if (_mat != null)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(_t * 4f);
                _mat.SetFloat("_Width", Mathf.Lerp(0.008f, 0.014f, k));
                _mat.SetColor("_Color", Color.Lerp(new Color(1f, 0.74f, 0.30f), new Color(1f, 0.93f, 0.62f), k));
            }
            // 선택 순간 통통 (0.35초)
            float pop = _t < 0.35f ? Mathf.Sin(_t / 0.35f * Mathf.PI) * 0.08f : 0f;
            transform.localScale = _baseScale * (1f + pop);
        }

        public void Remove()
        {
            transform.localScale = _baseScale;
            foreach (var p in _parts) if (p != null) Destroy(p);
            if (_mat != null) Destroy(_mat);
            Destroy(this);
        }
    }
}
