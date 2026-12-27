Shader "Hidden/Craft/SceneOutline"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "white" {}
        _Mask ("Silhouette", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Cell;
            float _Hover, _Station;
            sampler2D _MainTex, _Mask;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = (i.uv - _Cell.xy) / _Cell.zw;
                // The lower part of a bench cutout includes a pale studio floor.
                // Remove its low-alpha matte without clipping smoke, glass or fire above.
                if (_Station < -.5)
                {
                    fixed4 paint = tex2D(_MainTex, i.uv);
                    float ground = 1 - smoothstep(.23, .39, p.y);
                    paint.a = lerp(paint.a, smoothstep(.86, .976, paint.a), ground);
                    float edge = tex2Dlod(_MainTex, float4(i.uv,0,2)).a;
                    edge = lerp(edge, smoothstep(.84,.97,edge), ground);
                    float rim = smoothstep(.26,.66,edge) * (1 - paint.a) * _Hover;
                    paint.rgb = lerp(paint.rgb, fixed3(1,.84,.44), rim + .12 * _Hover);
                    paint.a = max(paint.a, rim);
                    return paint;
                }
                float a = tex2D(_Mask, p).a;
                float fringe = tex2Dlod(_Mask, float4(p,0,3)).a;
                float shadow = tex2Dlod(_Mask, float4(p,0,4)).a;
                fixed3 rgb = tex2D(_MainTex, i.uv).rgb;
                // Soft overlap with the room preserves the painted contact shadows.
                float blend = smoothstep(.06, .48, shadow);
                float coverage = max(a, blend) * _Station;
                float rim = smoothstep(.09, .34, fringe) * (1 - smoothstep(.68, .93, fringe)) * _Hover;
                rgb = lerp(rgb, fixed3(1,.86,.45), .13 * _Hover * a);
                return fixed4(lerp(rgb, fixed3(1,.86,.45), rim), max(coverage, max(rim, a * _Hover)));
            }
            ENDCG
        }
    }
}
