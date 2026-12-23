Shader "Joseon/Ground Marker"
{
    Properties { _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color*_Color; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float distance = length((i.uv-.5)*2);
                float ring = smoothstep(.67,.77,distance) * (1-smoothstep(.86,1,distance));
                float core = (1-smoothstep(.2,.9,distance)) * .13;
                return float4(i.color.rgb, i.color.a * saturate(ring+core));
            }
            ENDCG
        }
    }
}
