Shader "CatchFish/Hub/City Ambience"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _TrafficSpeed ("Traffic speed", Range(0, 3)) = 1
        _WindowBrightness ("Window brightness", Range(0, 2)) = 1
        _FlickerSpeed ("Window change speed", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            float _TrafficSpeed, _WindowBrightness, _FlickerSpeed;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float box(float2 p, float4 r)
            {
                return step(r.x, p.x) * step(r.y, p.y) * (1-step(r.x+r.z,p.x)) * (1-step(r.y+r.w,p.y));
            }

            void paint(inout float4 outCol, float3 col, float alpha)
            {
                float a = saturate(alpha);
                float total = a + outCol.a * (1-a);
                outCol.rgb = (col*a + outCol.rgb*outCol.a*(1-a)) / max(total, 0.0001);
                outCol.a = total;
            }

            void litWindow(inout float4 col, float2 p, float4 rect, float3 hue, float seed, float t)
            {
                // Individual windows drift between dim and bright, with an occasional light switching off.
                float wave = 0.65 + 0.22*sin(t*0.9 + seed*5.7) + 0.12*sin(t*2.7 + seed*9.1);
                float occupied = smoothstep(-0.88, -0.55, sin(t*0.28 + seed*3.4));
                float brightness = saturate(wave * occupied * _WindowBrightness);
                float inner = box(p, rect);
                float halo = box(p, rect + float4(-1,-1,2,2)) * (1-inner);
                paint(col, hue, halo * brightness * 0.14);
                float3 glass = lerp(float3(0.13,0.15,0.22), hue, brightness);
                // One-pixel muntins and slight variations preserve the facade's pixel-art texture.
                glass *= 0.83 + 0.17 * step(0.5, frac(p.x*0.5));
                paint(col, glass, inner * 0.90);
            }

            void car(inout float4 col, float2 p, float t, float speed, float lane, float phase, float direction, float3 body)
            {
                // Pixel-stepped traffic, with a different speed and phase for each direction/lane.
                float x = 138 + floor(fmod(t*speed + phase, 138));
                if (direction < 0) x = 414 - x;
                float2 q = p - float2(x,lane);
                q.x *= direction;
                float cabin = box(q,float4(-2,-1,4,1));
                float chassis = box(q,float4(-4,0,9,2));
                float underside = box(q,float4(-3,2,6,1));
                paint(col,float3(0.14,0.13,0.22),cabin);
                paint(col,body,chassis);
                paint(col,float3(0.12,0.11,0.23),underside);
                paint(col,float3(0.87,0.92,0.81),box(q,float4(4,0,1,1)));
                paint(col,float3(1,0.24,0.39),box(q,float4(-4,1,1,1)));
                paint(col,float3(0.26,0.86,0.94),box(q,float4(-2,2,4,1))*0.85);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Coordinates refer to the 324 x 576 room plate. The effect quad is just the window.
                float2 p = floor(float2(153,175) + float2(i.uv.x,1-i.uv.y)*float2(102,99));
                float leftPane = box(p,float4(154,177,62,95));
                float upperRight = box(p,float4(226,177,27,18));
                float lowerRight = box(p,float4(224,201,30,71));
                float glass = saturate(leftPane + upperRight + lowerRight);
                float4 col = 0;
                float t = _Time.y;
                float wt = t*_FlickerSpeed;
                float3 cyan = float3(0.30,0.85,0.79);
                float3 pink = float3(0.95,0.27,0.52);
                litWindow(col,p,float4(166,222,6,4),cyan,1,wt);
                litWindow(col,p,float4(157,232,3,4),cyan,2,wt);
                litWindow(col,p,float4(166,242,7,5),pink,3,wt);
                litWindow(col,p,float4(157,222,3,4),float3(0.80,0.62,0.39),4,wt);
                litWindow(col,p,float4(199,226,2,2),pink,5,wt);
                litWindow(col,p,float4(210,208,2,2),cyan,6,wt);
                litWindow(col,p,float4(210,217,2,3),cyan,7,wt);
                litWindow(col,p,float4(207,238,6,5),pink,8,wt);
                litWindow(col,p,float4(207,258,6,5),cyan,9,wt);
                litWindow(col,p,float4(195,238,3,5),float3(0.71,0.64,0.47),10,wt);
                litWindow(col,p,float4(231,238,3,5),pink,11,wt);
                litWindow(col,p,float4(247,214,2,4),cyan,12,wt);
                litWindow(col,p,float4(247,222,2,4),pink,13,wt);
                litWindow(col,p,float4(247,231,2,3),cyan,14,wt);
                // These lanes cross both panes; the opaque mullions clip the traffic.
                float4 traffic = 0;
                car(traffic,p,t*_TrafficSpeed,12,184,9,1,float3(0.34,0.31,0.44));
                car(traffic,p,t*_TrafficSpeed,7,191,70,-1,float3(0.31,0.40,0.49));
                car(traffic,p,t*_TrafficSpeed,9,199,26,1,float3(0.48,0.31,0.40));
                paint(col,traffic.rgb,traffic.a);
                col.a *= glass*i.color.a;
                return float4(col.rgb*i.color.rgb,col.a);
            }
            ENDCG
        }
    }
}
