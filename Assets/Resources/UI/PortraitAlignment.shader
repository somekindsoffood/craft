Shader "Hidden/Craft/PortraitAlignment"
{
    Properties
    {
        _MainTex ("Equipment", 2D) = "white" {}
        _Original ("Expression", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Original;
            float4 _Offset, _Face;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv - _Offset.xy;
                fixed4 gear = tex2D(_MainTex, saturate(uv));
                if (any(uv < 0) || any(uv > 1)) return 0;
                if (_Face.z <= 0) return gear;
                // 只复用眉眼、鼻口。面罩和轮廓仍取自该档装备。
                float2 d = (i.uv - _Face.xy) / _Face.zw;
                float weight = 1 - smoothstep(0.82, 1.06, length(d));
                fixed4 face = tex2D(_Original, i.uv);
                gear.rgb = lerp(gear.rgb, face.rgb, weight * face.a);
                return gear;
            }
            ENDCG
        }
    }
}

