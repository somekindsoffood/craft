Shader "Hidden/Craft/ArtisanMedallion"
{
    Properties { _MainTex ("Guild", 2D) = "white" {} }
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
            float4 _Region;
            float _Style; // 0 肖像，1 悬停，2 预留槽

            float disk(float radius,float r,float aa)
            {
                return 1-smoothstep(radius-aa,radius+aa,r);
            }

            // 凸起的黄铜边缘。用同一光源表现外侧亮边和内侧反光。
            float3 brass(float bevel,float light)
            {
                float v=saturate(.46+.23*light+.56*bevel*light);
                float3 c=lerp(float3(.25,.093,.041),float3(.9,.57,.21),saturate(v*1.6));
                return lerp(c,float3(1,.94,.65),saturate((v-.57)*2.24));
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p=i.uv*2-1;
                float r=length(p);
                float2 n=p/max(.001,r);
                float aa=max(.001,fwidth(r)*.60);
                float light=dot(n,float2(-.58,.815));
                float3 dark=float3(.133,.056,.032);
                bool slot=_Style>1.5;
                float hover=slot?0:_Style;
                float inner=slot?.729:.827;
                float width=.955-inner;
                float t=(r-inner)/width;

                // 暖棕色金属包边，内圈留一道窄而深的珐琅槽。
                float3 a=brass(clamp((t-.79)*6,-1,1),light);
                float3 b=brass(clamp((t-.19)*7,-1,1),light);
                float3 metal=lerp(dark,a,disk(.955+(-.075*width),r,aa));
                float3 inlay=lerp(float3(.06,.109,.095),float3(.085,.31,.285),light*.5+.5);
                metal=lerp(metal,dark,disk(inner+.645*width,r,aa));
                metal=lerp(metal,inlay,disk(inner+.575*width,r,aa));
                metal=lerp(metal,b,disk(inner+.35*width,r,aa));
                metal=lerp(metal,dark,disk(inner+.075*width,r,aa));
                metal*=1+hover*.32;

                // 以四枚菱形铆钉锁住大圆框，空技能槽只保留简洁包边。
                if(!slot)
                {
                    float2 q=float2(min(abs(p.x),abs(p.y)),max(abs(p.x),abs(p.y))-.889);
                    float d=q.x+abs(q.y)*1.12;
                    float3 stud=brass(sign(q.y),light);
                    metal=lerp(metal,dark,disk(.091,d,aa));
                    metal=lerp(metal,stud,disk(.078,d,aa));
                    metal=lerp(metal,float3(.09,.22,.188),disk(.046,d,aa));
                    metal=lerp(metal,lerp(float3(.05,.45,.43),float3(.62,.94,.77),step(0,q.y)*.8),disk(.033,d,aa));
                }

                float3 center;
                if(slot)
                {
                    float glow=saturate(1-length(p+float2(0,.24))*.97);
                    center=lerp(float3(.049,.035,.034),float3(.225,.137,.089),glow);
                    center+=float3(.22,.12,.06)*saturate(-light)*disk(.715,r,aa)*(1-disk(.647,r,aa));
                }
                else
                {
                    float3 enamel=lerp(float3(.051,.108,.105),float3(.13,.405,.372),saturate(1.12-r*.94+light*.14));
                    float2 uv=_Region.xy+_Region.zw*clamp(.50+p*.555+float2(0,-.018),.002,.998);
                    float4 face=tex2D(_MainTex,uv);
                    center=lerp(enamel,face.rgb,face.a)*(1+.095*hover);
                    center*=1-.32*smoothstep(.742,.84,r);
                }
                float3 c=lerp(metal,center,disk(inner,r,aa));
                float coverage=disk(.966,r,aa);
                float shadow=.68*(1-smoothstep(.926,1,length(p+float2(-.015,.03))));
                return float4(lerp(float3(.056,.017,.014),c,coverage),max(shadow,coverage));
            }
            ENDCG
        }
    }
}
