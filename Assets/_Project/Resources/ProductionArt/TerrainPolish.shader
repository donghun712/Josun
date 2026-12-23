Shader "Joseon/Terrain Polish"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TextureRect ("Atlas Rect", Vector) = (0,0,1,1)
        _LocalSize ("Local Size", Vector) = (1,1,0,0)
        _WorldSize ("World Size", Vector) = (1,1,0,0)
        _Feather ("Feather Fraction", Vector) = (0,0,0,0)
        _QuietColor ("Quiet Color", Color) = (.4,.4,.4,1)
        _Contrast ("Texture Contrast", Range(0,1)) = .6
        _OrganicEdge ("Authored Patch Edge", Float) = 0
        _RegionalVariation ("Continuous world shading", Float) = .035
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _TextureRect, _LocalSize, _WorldSize, _Feather, _QuietColor, _Color;
            float _Contrast, _OrganicEdge, _RegionalVariation;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float2 local : TEXCOORD1; float4 color : COLOR; float2 world : TEXCOORD2; };
            v2f vert(appdata v)
            {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv;
                o.local = saturate((v.uv - _TextureRect.xy) / _TextureRect.zw);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color * _Color; return o;
            }
            float4 SampleCell(float2 uv)
            {
                // Clamp inside the sprite's own atlas cell, never a neighbouring material.
                float2 inset = _MainTex_TexelSize.xy * .5 / _TextureRect.zw;
                return tex2D(_MainTex, _TextureRect.xy + clamp(uv, inset, 1-inset) * _TextureRect.zw);
            }
            float4 frag(v2f i) : SV_Target
            {
                // Repeat inside one atlas cell on a single quad, instead of hundreds of tiled quads.
                float2 uv = frac(i.local * _WorldSize.xy / 4);
                float2 seam = .5 * (1 - smoothstep(0, .11, min(uv, 1-uv)));
                float4 base = SampleCell(uv);
                float4 alongX = SampleCell(float2(1-uv.x, uv.y));
                float4 alongY = SampleCell(float2(uv.x, 1-uv.y));
                float4 corner = SampleCell(1-uv);
                float4 c = lerp(lerp(base, alongX, seam.x), lerp(alongY, corner, seam.x), seam.y);
                c.rgb = lerp(_QuietColor.rgb, c.rgb, _Contrast);
                float region = sin(i.world.x * .19 + sin(i.world.y * .13)) * .6 + sin(i.world.y * .31 - i.world.x * .07) * .4;
                c.rgb *= 1 + region * _RegionalVariation;
                float2 edge = max(0, min(i.local, 1-i.local));
                float grain = frac(sin(dot(floor(i.local * _WorldSize.xy * 6), float2(12.9898,78.233))) * 43758.5453);
                // World-space banks stay continuous at the join between streamed road chunks.
                float2 bank = i.world.yx;
                float2 meander = .36 * sin(bank * 1.3) + .21 * sin(bank * 3.7) + .12 * sin(bank * 8.3);
                float2 border = _Feather.xy * (1.45 + meander + grain * .65);
                float2 mask = smoothstep(0, max(.00001, border), edge);
                float wear = 4 * mask.x * (1-mask.x) + 4 * mask.y * (1-mask.y);
                c.rgb *= 1 + saturate(wear) * (grain - .60) * .19;
                // A zero feather axis remains opaque, including longitudinal chunk seams.
                if (_Feather.x <= 0) mask.x = 1;
                if (_Feather.y <= 0) mask.y = 1;
                c.a *= mask.x * mask.y;
                if (_OrganicEdge > 0)
                {
                    // Rounded, softly irregular authored dirt/grass/light pools.
                    // The default value remains zero for all legacy/final maps.
                    float radius = min(min(_WorldSize.x, _WorldSize.y) * .45, _OrganicEdge * 1.7);
                    float2 p = (i.local - .5) * _WorldSize.xy;
                    float2 q = abs(p) - (_WorldSize.xy * .5 - radius);
                    float distance = length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
                    float irregular = (sin(p.x * 2.1 + p.y * .7) + sin(p.y * 1.7 - p.x * .5)) * .14;
                    c.a *= 1 - smoothstep(-1.1 * _OrganicEdge, .05, distance + irregular);
                }
                return c * i.color;
            }
            ENDCG
        }
    }
}
