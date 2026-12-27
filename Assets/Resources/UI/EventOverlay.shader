Shader "Hidden/Craft/EventOverlay"
{
    Properties { _MainTex ("Portrait", 2D) = "white" {} }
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

            sampler2D _MainTex;
            // 以行高为单位的终点、弧高及悬停状态。零向量表示只裁切肖像下沿。
            float4 _Route;

            fixed4 frag(v2f_img i) : SV_Target
            {
                if (_Route.x <= 0)
                {
                    fixed4 col = tex2D(_MainTex,i.uv);
                    float2 v = float2(i.uv.x-.5, min(0,i.uv.y-.53));
                    float d = length(v)-.51;
                    float aa = max(.001,fwidth(d)*.65);
                    col.a *= 1-smoothstep(-aa,aa,d);
                    return col;
                }

                float2 tip = _Route.xy;
                float2 p = float2(i.uv.x*(tip.x+.16)-.08, (.5-i.uv.y)*2.5);
                float t = saturate(p.x/tip.x);
                float lift = 4*_Route.z;
                float y = t*(tip.y-lift*(1-t));
                float slope = (tip.y+lift*(2*t-1))/tip.x;
                float shaft = abs(p.y-y)*rsqrt(1+slope*slope)-.036;
                // 箭身和箭头共享一条曲线的端点与切线，按像素距离统一描边。
                float2 axis = normalize(float2(tip.x,tip.y+lift));
                float2 q = tip-p;
                float along = dot(q,axis);
                float side = abs(dot(q,float2(-axis.y,axis.x)));
                float len = min(.244,tip.x*.43);
                float head = max(max(-along,along-len),(side-.54*along)*.88);
                shaft = max(shaft,max(-p.x,len*.55-along));
                float dist = min(shaft,head);
                float w = max(.001,fwidth(dist)*.64);
                float3 gold = lerp(float3(1,.805,.26),float3(1,1,.92),_Route.w);
                float3 rgb = lerp(gold,float3(.18,.119,.057),smoothstep(-w,w,dist));
                return fixed4(rgb,1-smoothstep(.023-w,.023+w,dist));
            }
            ENDCG
        }
    }
}
