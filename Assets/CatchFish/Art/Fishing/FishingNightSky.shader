Shader "CatchFish/Fishing/Night Sky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 world : TEXCOORD0;
            };

            Varyings Vertex(float3 position : POSITION)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(world);
                output.world = world.xy;
                return output;
            }

            float CellHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                const float cellPixels = 16.0;
                float2 pixel = floor(input.world * 24.0);
                float2 cell = floor(pixel / cellPixels);
                float variation = CellHash(cell);
                float2 local = pixel - cell * cellPixels;
                float2 center = 3.0 + floor(float2(CellHash(cell + 19.0), CellHash(cell - 43.0)) * 10.0);
                float2 offset = abs(local - center);
                float singlePixel = step(max(offset.x, offset.y), 0.0);
                float cross = step(offset.x + offset.y, 1.0) * step(0.94, variation);
                float star = step(0.80, variation) * max(singlePixel, cross * 0.52);
                float twinkle = 0.79 + 0.21 * sin(_Time.y * 1.4 + variation * 80.0);
                float height = max(0.0, input.world.y);
                half3 night = lerp(half3(0.012, 0.021, 0.065), half3(0.003, 0.005, 0.018),
                    saturate(height / 21.0));
                return half4(lerp(night, half3(0.68, 0.78, 0.98), star * twinkle *
                    smoothstep(0.6, 2.2, height) * (0.23 + 0.55 * step(0.94, variation))), 1.0);
            }
            ENDHLSL
        }
    }
}
