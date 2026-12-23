// Katkılı parıltı: deniz feneri huzmesi ve kutup ışıkları (aurora). Sis uygulanmaz (gökyüzündeymiş gibi).
// Renk = _Color * vertex rengi * vertex alfası * doku (kaydırılan perde deseni) * _Intensity.
Shader "UcakOyunu/Glow Additive"
{
    Properties
    {
        _Color ("Renk", Color) = (1, 1, 1, 1)
        _Intensity ("Güç", Range(0, 8)) = 1
        _NoiseTex ("Perde dokusu (gri)", 2D) = "white" {}
        _Scroll ("Kayma (u, v / sn)", Vector) = (0, 0, 0, 0)
        _Pulse ("Dalgalanma (hız, genlik)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                float4 _NoiseTex_ST;
                float4 _Scroll;
                float4 _Pulse;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _NoiseTex) + _Scroll.xy * _Time.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half pattern = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, input.uv).r;
                half pulse = 1.0h + _Pulse.y * sin(_Time.y * _Pulse.x + input.uv.x * 6.2831h);
                half3 color = _Color.rgb * input.color.rgb * (input.color.a * pattern * pulse * _Intensity);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
