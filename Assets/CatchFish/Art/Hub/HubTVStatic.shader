Shader "CatchFish/Hub/CRT Static"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _NoiseSpeed ("Noise frames per second", Range(1,30)) = 16
        _NoiseStrength ("Noise contrast", Range(0,1)) = 0.62
        _ScreenColor ("Phosphor color", Color) = (0.32,0.47,0.43,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            float4 _ScreenColor;
            float _NoiseSpeed, _NoiseStrength;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = floor(float2(i.uv.x,1-i.uv.y)*float2(26,27));
                float2 edge = min(p,float2(25,26)-p);
                float mask = step(0,edge.x)*step(0,edge.y)*step(2,edge.x+edge.y);
                float frame = floor(_Time.y*_NoiseSpeed);
                float noise = hash(p+float2(frame*13.0,frame*7.0));
                float coarse = hash(float2(floor(p.x/3),p.y)+float2(frame,frame*17));
                float roll = 1-smoothstep(0,2.4,abs(p.y-fmod(_Time.y*6,31)+2));
                float scan = 0.91 + 0.09*step(0.5,frac(p.y*0.5));
                float lum = (0.78+_NoiseStrength*(noise*0.65+coarse*0.35-0.5)+roll*0.21)*scan;
                float vignette = lerp(0.73,1,saturate(min(edge.x,edge.y)/4.0));
                return float4(_ScreenColor.rgb*lum*vignette*i.color.rgb,mask*i.color.a*0.96);
            }
            ENDCG
        }
    }
}
