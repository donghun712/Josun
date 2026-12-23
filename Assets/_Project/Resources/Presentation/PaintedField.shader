Shader "Joseon/Painted Battlefield"
{
    Properties { [PerRendererData] _MainTex ("Ground painting", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Cull Off ZWrite Off 
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Raster { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            Raster vert(Vertex input)
            {
                Raster output;
                output.pos = UnityObjectToClipPos(input.pos);
                output.uv = input.uv; output.color = input.color;
                return output;
            }
            fixed4 frag(Raster input) : SV_Target
            {
                fixed3 ground = tex2D(_MainTex, input.uv).rgb * input.color.rgb;
                // A soft verge marks the existing 40 m playable square on the 48 m painting.
                float2 distance = abs(input.uv - .5) * 2;
                float verge = smoothstep(.798, .865, max(distance.x, distance.y));
                ground *= lerp(1, .68, verge);
                return fixed4(ground, 1);
            }
            ENDCG
        }
    }
}
