// 선택한 물건 둘레에 금빛 테두리를 그리는 셰이더 (뒷면을 바깥으로 살짝 부풀려 그리는 방식)
Shader "DreamCraft/GoldOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.82, 0.4, 1)
        _Width ("Width", Float) = 0.012
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Width;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                float2 off = TransformViewToProjection(n.xy);
                float len = max(length(off), 1e-4);
                o.pos.xy += off / len * _Width * o.pos.w; // 화면에서 늘 비슷한 두께
                return o;
            }
            fixed4 frag (v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
