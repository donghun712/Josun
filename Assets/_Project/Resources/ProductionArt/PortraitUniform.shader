Shader "Joseon/PortraitUniform"
{
    Properties { _MainTex ("Portrait", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UniformPalette.cginc"
            sampler2D _MainTex;
            float _UniformRole;
            float4 _Tint;
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex,i.uv);
                return fixed4(UnitUniform(c.rgb,_UniformRole),c.a)*_Tint;
            }
            ENDCG
        }
    }
}
