Shader "CatchFish/Fishing/Surface Pixel Art"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }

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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                SetUpSpriteInstanceProperties();
                output.positionCS = TransformObjectToHClip(UnityFlipSprite(input.positionOS, unity_SpriteProps.xy));
                output.uv = input.uv;
                output.color = input.color * unity_SpriteColor;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 texel = input.uv * _MainTex_TexelSize.zw;
                float2 footprint = clamp(fwidth(texel), 0.0001, 1.0);
                float2 boundary = floor(texel + 0.5);

                // Keep texel interiors flat. Blend across each boundary over one render pixel.
                float2 sampleTexel = boundary + clamp((texel - boundary) / footprint, -0.5, 0.5);
                float2 sampleUV = sampleTexel * _MainTex_TexelSize.xy;

                // Choose the mip level from the original UVs, before the texel-center remap.
                return input.color * SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, sampleUV,
                    ddx(input.uv), ddy(input.uv));
            }
            ENDHLSL
        }
    }
}
