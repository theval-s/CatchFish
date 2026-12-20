Shader "CatchFish/Hub/Wall Lamp Light"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _LightColor ("Light color", Color) = (1,0.55,0.14,1)
        _Intensity ("Light intensity", Range(0,1)) = 0.52
        _Flicker ("Flicker amount", Range(0,0.2)) = 0.14
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            float4 _LightColor;
            float _Intensity, _Flicker;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // Quantise to the room plate's native pixels so the light doesn't blur the art.
                float2 p = (floor(i.uv*float2(66,92))+0.5)/float2(66,92);
                float2 d = p-float2(0.5,0.55);
                // The shade casts more light downward than upward.
                d *= float2(2.05, d.y>0 ? 3.1 : 1.92);
                float falloff = pow(saturate(1-length(d)),1.6);
                float border = smoothstep(0,0.13,min(min(p.x,1-p.x),min(p.y,1-p.y)));
                // Uneven, gently interpolated fluctuations rather than a repeating pulse.
                float tick = _Time.y*7.0;
                float sampleIndex = floor(tick);
                float a = frac(sin(sampleIndex*127.1+19.7)*43758.5453);
                float b = frac(sin((sampleIndex+1)*127.1+19.7)*43758.5453);
                float jitter = lerp(a,b,smoothstep(0,1,frac(tick)))*2-1;
                float variation = 1+_Flicker*(0.78*jitter+0.22*sin(_Time.y*2.7));
                return float4(_LightColor.rgb*i.color.rgb,falloff*border*_Intensity*variation*_LightColor.a*i.color.a);
            }
            ENDCG
        }
    }
}
