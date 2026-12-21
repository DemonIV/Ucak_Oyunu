// Efekt parçacıkları: önceden çarpılmış alfa (One, OneMinusSrcAlpha) ile hem duman (örten) hem ateş/parlama (toplamalı)
// tek karışımla çizilir. _Additive = 0: duman gibi örter, 1: yalnızca ışık ekler. Doku rengi × parçacık rengi; alfa = yoğunluk.
// _Brightness > 1 ateşi bloom eşiğinin üstüne çıkarır. Sis: örten kısım sis rengine, ışık kısmı siyaha (söner) karışır.
Shader "UcakOyunu/Particle"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Brightness ("Parlaklık", Float) = 1
        _Additive ("Toplamalı (0 örten, 1 ışık)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Particle"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Brightness;
                half _Additive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                half3 rgb = c.rgb * c.a * _Brightness;
                half coverage = c.a * (1.0h - _Additive);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    half visibility = ComputeFogIntensity(i.fog);
                    rgb = lerp(unity_FogColor.rgb * coverage, rgb, visibility);
                #endif
                return half4(rgb, coverage);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
