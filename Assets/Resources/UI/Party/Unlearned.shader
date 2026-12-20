Shader "Hidden/Craft/UnlearnedSkill"
{
    Properties { _MainTex ("Skill", 2D) = "white" {} }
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
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 pixel = tex2D(_MainTex, i.uv);
                half grey = dot(pixel.rgb, half3(0.299, 0.587, 0.114));
                return fixed4(grey.xxx * 0.62, pixel.a * 0.72);
            }
            ENDCG
        }
    }
}
