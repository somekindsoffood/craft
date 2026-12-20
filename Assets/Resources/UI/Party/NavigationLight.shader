Shader "Hidden/Craft/NavigationLight"
{
    Properties { _MainTex ("Symbol", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 frag(v2f_img i) : SV_Target
            {
                half4 pixel = tex2D(_MainTex, i.uv);
                // 提升暗面和中间调，保留原有亮部、暗轮廓和透明度。
                half3 c = pixel.rgb;
                c += c * (1.0h - c) * (0.94h - 0.45h * c);
                return half4(c, pixel.a);
            }
            ENDCG
        }
    }
}
