Shader "Hidden/Craft/ChartFog"
{
    Properties
    {
        _MainTex ("Exploration", 2D) = "black" {}
        _Paper ("Guild chart", 2D) = "white" {}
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

            sampler2D _MainTex, _Paper;
            float4 _World, _Step;

            // 只取左右两列各两个相邻格心，按六边形距离平滑插值。
            // 权重在相邻列的边缘前归零，交点和斜边也能连续过渡。
            float3 sampleColumn(float2 grid, float x)
            {
                float y = grid.y - frac(x*.5);
                float2 uv = (float2(x,floor(y))+.5)*_Step.zw;
                float2 lo = tex2Dlod(_MainTex,float4(uv,0,0)).rg;
                float2 hi = tex2Dlod(_MainTex,float4(uv + float2(0,_Step.w),0,0)).rg;
                float dx = grid.x-x;
                float2 dy = frac(y)-float2(0,1);
                float2 w = max(0,.74-.75*dx*dx-dy*dy);
                w = w*w*w;
                return float3(lo*w.x+hi*w.y,w.x+w.y);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = i.uv*_World.xy;
                float2 grid = (p-_World.zw)/_Step.xy;
                float x = floor(grid.x);
                float3 total = sampleColumn(grid,x)+sampleColumn(grid,x+1);
                float2 sight = total.xy/max(.0001,total.z);
                float2 chart = p/566.0+float2(-.106,.119);
                float3 paper = tex2D(_Paper,chart).rgb;

                // 羊皮纸上的旧墨线、烫金断面和向地图内侧投下的柔影。
                float grain = sin(p.x*.37+p.y*.18)*sin(p.y*.41-p.x*.07);
                float edge = sight.x-.5+.037*grain+.045*(paper.g-.72);
                float aa = max(.022,.6*fwidth(edge));
                float cover = 1-smoothstep(-aa,aa,edge);
                float rim = 1-smoothstep(.037-aa,.075+aa,abs(edge+.054));
                float keyline = 1-smoothstep(.016-aa,.042+aa,abs(edge+.155));
                paper *= lerp(float3(.68,.54,.42),float3(.96,.94,.89),smoothstep(.03,.48,-edge));
                paper = lerp(paper,float3(.99,.82,.48),rim*.93);
                paper = lerp(paper,float3(.32,.19,.10),keyline*.76);
                float shade = .57*(1-smoothstep(-.08,.48,edge));
                float memory = .51*(1-smoothstep(.05,.95,sight.y));
                float opacity = memory+(1-memory)*shade;
                float3 ink = lerp(float3(.105,.135,.18),float3(.12,.069,.032),shade);
                float alpha = cover+(1-cover)*opacity;
                return fixed4(lerp(ink*opacity,paper,cover)/max(alpha,.0001),alpha);
            }
            ENDCG
        }
    }
}
