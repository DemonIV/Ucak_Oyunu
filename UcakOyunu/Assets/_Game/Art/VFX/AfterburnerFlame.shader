// Jet egzoz / afterburner alevi: toplamalı (additive), ışıksız, gölgesiz. Mesh AfterburnerFlameMesh (editörde üretilir):
// uv.y lüleden (0) uca (1), vertex alfası katman yoğunluğu. Kenardan bakınca yüzeyler sönümlenir: hacimli görünür.
Shader "UcakOyunu/AfterburnerFlame"
{
    Properties
    {
        _CoreColor ("Çekirdek", Color) = (1, 0.93, 0.8, 1)
        _MidColor ("Orta", Color) = (1, 0.5, 0.12, 1)
        _TipColor ("Uç", Color) = (0.3, 0.38, 1, 1)
        _Intensity ("Yoğunluk", Float) = 1
        _Diamonds ("Şok elmasları", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _TipColor;
                half _Intensity;
                half _Diamonds;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half t = saturate(i.uv.y);
                // Boost'ta sıcak çekirdek uca doğru uzar; normalde kısa mavi-turuncu egzoz.
                half hot = lerp(0.35h, 0.75h, _Diamonds);
                half3 col = lerp(_CoreColor.rgb, _MidColor.rgb, saturate(t / hot));
                col = lerp(col, _TipColor.rgb, saturate((t - hot) / (1.0h - hot)));

                half facing = abs(dot(normalize(i.normalWS), normalize(i.viewWS)));
                // Kovalama kamerası alevi neredeyse kenardan görür: tamamen söndürme, %30 taban kalsın.
                half rim = lerp(0.3h, 1.0h, facing * facing);
                half fade = (1.0h - t) * (1.0h - t * 0.6h);
                half flick = 0.88h + 0.12h * sin(_Time.y * 61.0 + t * 23.0) * sin(_Time.y * 37.0 + i.uv.x * 40.0);
                // Şok elmasları: lüleye yakın parlak halkalar (yalnız boost).
                half diamonds = 1.0h + _Diamonds * 1.8h * pow(saturate(cos(t * 6.2832h * 3.0h)), 10.0h) * saturate(1.0h - t * 1.4h);

                half a = i.color.a * rim * fade * flick * diamonds * _Intensity;
                return half4(col * a, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
