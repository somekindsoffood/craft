Shader "Craft/MapLandscape"
{
    SubShader
    {
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        float4 _MapView, _SunView, _ProjectionScale;
        sampler2D _SunHeights;
        float4 _SunHeights_TexelSize;
        struct Vertex
        {
            float4 p : POSITION;
            float3 n : NORMAL;
            float4 color : COLOR;
            float2 kind : TEXCOORD0;
        };
        struct Pixel
        {
            float4 clip : SV_POSITION;
            float3 p : TEXCOORD0;
            float3 n : TEXCOORD1;
            float3 color : TEXCOORD2;
            float2 kind : TEXCOORD3;
        };
        float4 project(float2 screen, float depth)
        {
            #if UNITY_UV_STARTS_AT_TOP
            screen.y = -screen.y;
            #endif
            #if defined(UNITY_REVERSED_Z)
            depth = 1.0 - depth;
            #endif
            return float4(screen, depth, 1);
        }
        float2 sun(float3 p)
        {
            return (p.xz + float2(.66,-.44)*p.y - _SunView.xy)/_SunView.zw + .5;
        }
        // Interpolated value noise in world units, stable when panning and zooming.
        float hash(float2 p)
        {
            float3 q = frac(float3(p.xyx)*float3(.1031,.1030,.0973));
            q += dot(q,q.yzx+33.33);
            return frac((q.x+q.y)*q.z);
        }
        float grain(float2 p)
        {
            float2 i = floor(p), t = frac(p);
            t = t*t*(3-2*t);
            return lerp(lerp(hash(i),hash(i+float2(1,0)),t.x),
                        lerp(hash(i+float2(0,1)),hash(i+1),t.x),t.y)-.5;
        }
        ENDCG

        // Store sun-facing and vertical heights in separate channels for shadows and contact shading.
        Pass
        {
            ZWrite Off ZTest Always
            Blend One One
            BlendOp Max
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct LightPixel { float4 clip : SV_POSITION; float height : TEXCOORD0; };
            LightPixel vert(Vertex v)
            {
                LightPixel o;
                o.clip = project(sun(v.p.xyz)*2-1,.5);
                o.height = v.p.y;
                return o;
            }
            float4 frag(LightPixel i) : SV_Target { return float4(max(0,i.height),0,0,0); }
            ENDCG
        }

        Pass
        {
            ZWrite Off ZTest Always
            Blend One One
            BlendOp Max
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct LightPixel { float4 clip : SV_POSITION; float height : TEXCOORD0; };
            LightPixel vert(Vertex v)
            {
                LightPixel o;
                o.clip = project((v.p.xz-_SunView.xy)*2/_SunView.zw,.5);
                o.height = v.p.y;
                return o;
            }
            float4 frag(LightPixel i) : SV_Target { return float4(0,max(0,i.height),0,0); }
            ENDCG
        }

        Pass
        {
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.p = v.p.xyz;
                float2 xy = o.p.xz*_ProjectionScale.xy;
                xy.y += (o.p.y-_ProjectionScale.w)*_ProjectionScale.z;
                o.clip = project((xy-_MapView.xy)*2/_MapView.zw, .5+.001*(o.p.z*.743-o.p.y*.669));
                o.n = v.n;
                o.color = v.color.rgb;
                o.kind = v.kind;
                return o;
            }
            float shade(float2 uv,float h)
            {
                return smoothstep(.009,.053,tex2D(_SunHeights,uv).r-h);
            }
            float contact(float2 uv,float h)
            {
                float delta = tex2D(_SunHeights,uv).g-h;
                return smoothstep(.015,.125,delta);
            }
            float3 water(float2 p, float depth, float n)
            {
                float ripples = grain(p*float2(10,65)+n*1.5);
                float d = depth + n*.016 + ripples*.005;
                float3 sea = lerp(float3(.39,.82,.75),float3(.12,.61,.69),smoothstep(0,.075,d));
                sea = lerp(sea,float3(.10,.30,.515),smoothstep(.05,.22,d));
                float detail = 1-saturate(fwidth(p.y)*15);
                sea += .04*n + detail*(ripples*.033 + .156*smoothstep(.338,.472,ripples));
                float foam = 1-smoothstep(.002,.012,abs(d-.008));
                return lerp(sea,float3(.91,.97,.84),foam*.78);
            }
            float4 frag(Pixel i) : SV_Target
            {
                float3 p = i.p;
                float2 uv = sun(p);
                // Filter the depth comparisons, keeping the penumbra continuous across shadow texels.
                float2 k = abs(_SunHeights_TexelSize.xy)*.93;
                float2 a = float2(k.x,0), b = float2(0,k.y);
                float shadow = (4*shade(uv,p.y)
                    +2*(shade(uv+a,p.y)+shade(uv-a,p.y)+shade(uv+b,p.y)+shade(uv-b,p.y))
                    +shade(uv+k,p.y)+shade(uv-k,p.y)+shade(uv+a-b,p.y)+shade(uv-a+b,p.y))*.0625;
                float2 overhead = (p.xz-_SunView.xy)/_SunView.zw+.5;
                float2 s = .043/_SunView.zw;
                float ao = (contact(overhead,p.y)*2 + contact(overhead+s,p.y) + contact(overhead-s,p.y)
                     + contact(overhead+float2(s.x,-s.y),p.y) + contact(overhead+float2(-s.x,s.y),p.y))/6;
                float3 n = normalize(i.n);
                float light = dot(n,normalize(float3(-.66,1,.44)));
                float3 col = i.color;
                float kind = i.kind.x;
                if (kind<.5)
                {
                    float2 q = p.xz;
                    float brush = grain(q*5.3)+grain(q*float2(16,28))*.55;
                    float fine = grain(q*float2(45,63)+brush*.6);
                    col += (brush*.078+fine*.056)*float3(1,.87,.52);
                    col *= .68+.41*saturate(light);
                    col += .08*(light-.75)*float3(1,.7,.05);
                }
                else if (kind>1.5 && kind<2.5)
                {
                    col = water(p.xz,i.kind.y,grain(p.xz*10));
                }
                else if (kind>4.5 && kind<5.5)
                {
                    float waves = grain(p.xz*float2(17,63));
                    col = col*(.93+grain(p.xz*9)*.24+waves*.18);
                    col += .19*smoothstep(.22,.46,waves);
                }
                else if (kind<1.5 || kind>3.5)
                {
                    float diffuse = saturate(.23+.77*light);
                    float up = saturate(n.y);
                    float3 shadeColor = float3(.57,.62,.72)+.13*up;
                    col = col*(shadeColor+diffuse*float3(.52,.46,.30));
                    col += float3(.053,.043,.016)*diffuse*diffuse;
                    // Masonry and metal only occur on model surfaces. Fade fine joints
                    // at map scale to avoid shimmer during panning.
                    if (kind>7.5)
                    {
                        float gleam = pow(saturate(dot(n,normalize(float3(-.32,.94,-.19)))),14);
                        col += (.17*gleam+.025*up)*float3(1,.92,.67);
                    }
                    else if (kind>6.5)
                    {
                        float2 plane = float2(dot(p.xz,normalize(float2(n.z,-n.x)+.0001)),p.y);
                        float2 block = plane*float2(11,23);
                        float fade = (1-saturate(max(fwidth(block.x),fwidth(block.y))*1.6))
                            * (1-smoothstep(.55,.92,abs(n.y)));
                        block.x += floor(block.y)*.5;
                        float2 edge = abs(frac(block)-.5);
                        float joint = smoothstep(.382,.49,max(edge.x*.95,edge.y));
                        col *= 1+fade*(.135*(hash(floor(block))-.5)-.192*joint);
                    }
                    else if (kind>5.5)
                    {
                        // Soft bands along the eaves, with fine color differences between shingles.
                        float rows = p.y*31;
                        float tile = floor(dot(p.xz,normalize(n.zx*float2(1,-1)+.00001))*18+floor(rows)*.5);
                        float edge = smoothstep(.72,1,frac(rows));
                        col *= 1+(.09*(hash(float2(tile,floor(rows)))-.5)-.14*edge)
                            * (1-saturate(fwidth(rows)*1.5));
                    }
                    else if (kind>3.5)
                        col += float3(.068,.074,.012)*saturate(n.y+.1)*i.kind.y;
                    col += .037*grain(p.xz*56+p.y*31)+.037*grain(p.xz*17+p.y*18);
                }
                if (abs(kind-3)>.1)
                {
                    col *= lerp(float3(1,1,1),float3(.68,.76,.84),shadow);
                    col *= lerp(float3(1,1,1),float3(.68,.73,.75),ao);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
                #endif
                return float4(col,1);
            }
            ENDCG
        }
    }
}
