Shader "Joseon/NavalOcean"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; };
            struct v2f { float4 vertex:SV_POSITION; float2 world:TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.world=mul(unity_ObjectToWorld,v.vertex).xy; return o; }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 p=i.world; float t=_Time.y*.20;
                float n=noise(p*.65+float2(t,-t*.4));
                float ripple=sin(p.y*10+p.x*2.3+n*3-t*3)*.5+.5;
                float foam=smoothstep(.90,.99,ripple)*smoothstep(.30,.9,n);
                float swell=noise(p*.07+float2(t*.07,0));
                float3 sea=lerp(float3(.035,.17,.23),float3(.055,.26,.33),swell);
                sea+=foam*float3(.045,.075,.075);
                return fixed4(sea,1);
            }
            ENDCG
        }
    }
}
