Shader "Joseon/World Ink"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ArtStyle ("Saturation, contrast, brightness, ink", Vector) = (.86,1.025,1.02,0)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment InkFrag
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            float4 _ArtStyle;
            fixed4 InkFrag(v2f input) : SV_Target
            {
                fixed4 color = SampleSpriteTexture(input.texcoord);
                float grey = dot(color.rgb,float3(.299,.587,.114));
                color.rgb = saturate((lerp(grey.xxx,color.rgb,_ArtStyle.x)-.5)*_ArtStyle.y+.5)*_ArtStyle.z;
                color *= input.color; color.rgb *= color.a; return color;
            }
            ENDCG
        }
    }
}
