Shader "CatchFish/Fishing/Tractor Beam"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.position);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = (floor(input.uv * float2(40.0, 48.0)) + 0.5) / float2(40.0, 48.0);
                float edge = lerp(0.47, 0.045, uv.y) - abs(uv.x - 0.5);
                clip(edge);
                float time = _Time.y;
                float scan = step(0.76, frac(uv.y * 6.0 - time * 2.9));
                float rim = 1.0 - step(0.035, edge);
                float light = saturate(scan * 0.65 + rim * 0.42);
                half3 color = lerp(half3(0.12, 0.64, 0.67), half3(0.67, 1.0, 0.87), light);
                float alpha = (0.21 + light * 0.46) * smoothstep(0.0, 0.15, uv.y);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
