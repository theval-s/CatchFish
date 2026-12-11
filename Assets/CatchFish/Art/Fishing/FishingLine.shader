Shader "CatchFish/Fishing/Line"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float across : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.across = input.uv.y;
                output.color = input.color;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // The visible line occupies the middle third of the generated strip.
                // Measure how much of this screen pixel it covers, even below one pixel wide.
                float pixelWidth = max(fwidth(input.across), 0.0001);
                float halfPixel = pixelWidth * 0.5;
                float coverage = min(input.across + halfPixel, 2.0 / 3.0)
                    - max(input.across - halfPixel, 1.0 / 3.0);
                return half4(input.color.rgb, input.color.a * saturate(coverage / pixelWidth));
            }
            ENDHLSL
        }
    }
}
