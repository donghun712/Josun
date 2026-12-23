Shader "Joseon/Attack Motion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [MaterialToggle] PixelSnap ("Pixel Snap", Float) = 0
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        _Motion ("Cosmetic offset/rotation", Vector) = (0,0,0,0)
        _FrameBlend ("Walking frame transition", Float) = 1
        _PreviousUv ("Previous frame UV transform", Vector) = (1,1,0,0)
        _Gait ("Phase, weight, body center, side", Vector) = (0,0,0.5,0)
        _GaitRect ("Gait atlas UV rect", Vector) = (0,0,1,1)
        _GaitAspect ("Gait height/width", Float) = 1
        _ArtStyle ("Saturation, contrast, brightness, inner ink", Vector) = (1,1,1,0)
        _FootTween ("Boot pose interpolation", Vector) = (0,0,0,0)
        _FootRegion ("Boot floor, top, center, width", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex MotionVert
            #pragma fragment MotionFrag
            #pragma multi_compile _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            float4 _Motion;
            float _UniformRole;
            #include "UniformPalette.cginc"
            float _FrameBlend;
            float4 _PreviousUv;
            float4 _Gait, _GaitRect;
            float _GaitAspect;
            float4 _ArtStyle;
            float4 _MainTex_TexelSize;
            float4 _FootTween, _FootRegion;
            fixed4 MotionFrag(v2f input) : SV_Target
            {
                float2 uv = input.texcoord;
                if (_Gait.y > .001)
                {
                    float2 local = (uv - _GaitRect.xy) / max(_GaitRect.zw, .001);
                    float leg = 1 - smoothstep(.12, .38, local.y);
                    float side = smoothstep(_Gait.z - .035, _Gait.z + .035, local.x) * 2 - 1;
                    float stride = sin(_Gait.x) * side * _Gait.y;
                    local.x -= stride * leg * _GaitAspect * lerp(.018, .035, _Gait.w);
                    local.y -= max(0, stride) * leg * .015;
                    uv = _GaitRect.xy + clamp(local, .001, .999) * _GaitRect.zw;
                }
                fixed4 color = SampleSpriteTexture(uv);
                if (_FrameBlend < .999)
                    color = lerp(SampleSpriteTexture(input.texcoord * _PreviousUv.xy + _PreviousUv.zw), color, saturate(_FrameBlend));
                color.rgb = UnitUniform(color.rgb, _UniformRole);
                float grey = dot(color.rgb, float3(.299,.587,.114));
                color.rgb = saturate((lerp(grey.xxx, color.rgb, _ArtStyle.x) - .5) * _ArtStyle.y + .5) * _ArtStyle.z;
                if (_ArtStyle.w > .001)
                {
                    float neighbour = min(min(SampleSpriteTexture(uv + float2(_MainTex_TexelSize.x,0)).a,
                        SampleSpriteTexture(uv - float2(_MainTex_TexelSize.x,0)).a),
                        min(SampleSpriteTexture(uv + float2(0,_MainTex_TexelSize.y)).a, SampleSpriteTexture(uv - float2(0,_MainTex_TexelSize.y)).a));
                    color.rgb *= 1 - (1 - neighbour) * _ArtStyle.w;
                }
                color *= input.color; color.rgb *= color.a; return color;
            }
            v2f MotionVert(appdata_t input)
            {
                v2f output = SpriteVert(input);
                float4 vertex = UnityFlipSprite(input.vertex, _Flip);
                float boot = 1 - smoothstep(_FootRegion.x, max(_FootRegion.x + .001, _FootRegion.y), input.vertex.y);
                boot *= 1 - smoothstep(_FootRegion.w * 2.4, _FootRegion.w * 3.25, abs(input.vertex.x - _FootRegion.z));
                float side = smoothstep(_FootRegion.z - _FootRegion.w, _FootRegion.z + _FootRegion.w, input.vertex.x);
                vertex.xy += lerp(_FootTween.xy, _FootTween.zw, side) * _Flip.xy * boot;
                float s = sin(_Motion.z), c = cos(_Motion.z);
                vertex.xy = float2(vertex.x*c-vertex.y*s, vertex.x*s+vertex.y*c) + _Motion.xy;
                output.vertex = UnityObjectToClipPos(vertex); return output;
            }
            ENDCG
        }
    }
}
