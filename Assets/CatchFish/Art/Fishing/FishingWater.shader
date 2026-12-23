Shader "CatchFish/Fishing/Water"
{
    Properties
    {
        _SurfaceLight ("Surface Light", Color) = (0.36, 0.9, 0.9, 1)
        _ShallowWater ("Shallow Water", Color) = (0.08, 0.43, 0.64, 1)
        _DeepWater ("Deep Water", Color) = (0.03, 0.07, 0.17, 1)
        _DarkestDepth ("Darkest Depth", Float) = 300
        [HideInInspector] _RearJet ("Rear Jet", Vector) = (0, 0, 0, 0)
        [HideInInspector] _FrontJet ("Front Jet", Vector) = (0, 0, 0, 0)
    }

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

            CBUFFER_START(UnityPerMaterial)
                half4 _SurfaceLight;
                half4 _ShallowWater;
                half4 _DeepWater;
                float _DarkestDepth;
                float4 _RearJet;
                float4 _FrontJet;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 positionWS : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.positionWS = world.xy;
                return output;
            }

            // A shallow dimple at the center of each jet and waves travelling away from it.
            float2 JetRipples(float x, float time, float2 jet)
            {
                float distanceFromJet = abs(x - jet.x);
                float strength = jet.y * (1.0 - smoothstep(0.05, 1.15, distanceFromJet));
                float ring = sin(distanceFromJet * 16.0 - time * 10.0);
                float dimple = 1.0 - smoothstep(0.0, 0.26, distanceFromJet);
                return strength * float2(ring * 0.085 - dimple * 0.13, saturate(ring) * 0.9);
            }

            // Stagger short horizontal glints in discrete rows beneath the surface.
            float WaterGlints(float2 pixel, float time)
            {
                float row = floor(pixel.y * 4.0);
                float rowPosition = frac(pixel.y * 4.0);
                float offset = frac(row * 0.618);
                float cycle = frac(pixel.x * 0.85 + offset + time * 0.09);
                float length = 0.12 + offset * 0.23;
                return step(rowPosition, 0.17) * step(cycle, length) * step(0.22, offset);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // World-space pixels keep the wave steps consistent as the camera follows the hook.
                float2 pixel = (floor(input.positionWS * 24.0) + 0.5) / 24.0;
                float depth = max(0.0, -pixel.y);
                half3 body = lerp(_ShallowWater.rgb, _DeepWater.rgb, saturate(depth / _DarkestDepth));
                float time = _Time.y;
                float current = WaterGlints(pixel * float2(0.46, 0.27), time * 0.4);
                body = lerp(body, _SurfaceLight.rgb, current * 0.035 * exp2(-depth / 75.0));
                if (depth > 8.0)
                {
                    return half4(body, 1.0);
                }

                float2 jets = JetRipples(pixel.x, time, _RearJet.xy) + JetRipples(pixel.x, time, _FrontJet.xy);
                float wave = 0.095 * sin(pixel.x * 2.7 - time * 1.6)
                    + 0.045 * sin(pixel.x * 5.3 + time * 1.1) + jets.x;
                float belowWave = wave - pixel.y;
                clip(belowWave);

                float topLight = saturate(1.0 - belowWave / 2.6);
                float glints = WaterGlints(pixel, time) * topLight;
                float edge = 1.0 - step(0.073, belowWave);
                float band = 1.0 - step(0.22, belowWave);
                float foam = band * saturate(jets.y) * step(0.5, frac(pixel.x * 6.0 - time * 2.2));
                float light = saturate(topLight * 0.13 + glints * 0.19 + band * 0.17 + edge * 0.43 + foam * 0.75);
                return half4(lerp(body, _SurfaceLight.rgb, light), 1.0);
            }
            ENDHLSL
        }
    }
}
