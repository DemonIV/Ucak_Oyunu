// Gece gökyüzü: enlem-boylam panorama (yıldızlar, Samanyolu, ay) + isteğe bağlı kutup ışıkları (aurora).
// Kutup ışıkları gökyüzünün parçası olarak çizilir: dağların hep arkasında kalır, uzak kırpmadan etkilenmez, sis almaz.
// Panorama eşlemesi Skybox/Panoramic ile aynıdır (u = 0.5 - atan2(z, x) / 2π, v = 1 - acos(y) / π).
Shader "UcakOyunu/Night Sky"
{
    Properties
    {
        _MainTex ("Panorama (sRGB)", 2D) = "black" {}
        _Exposure ("Pozlama", Range(0, 4)) = 1
        [Header(Kutup isiklari)]
        _AuroraTex ("Perde dokusu (gri, u döşenir)", 2D) = "white" {}
        _AuroraLow ("Alt renk", Color) = (0.25, 1, 0.55, 1)
        _AuroraHigh ("Üst renk", Color) = (0.45, 0.35, 1, 1)
        _AuroraIntensity ("Güç (0 = kapalı)", Range(0, 4)) = 0
        _AuroraAzimuth ("Merkez yönü (derece, 0 = kuzey)", Float) = 0
        _AuroraWidth ("Yay genişliği (derece)", Range(20, 180)) = 120
        _AuroraSpeed ("Kayma hızı", Float) = 0.004
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_AuroraTex);
            SAMPLER(sampler_AuroraTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _AuroraTex_ST;
                half _Exposure;
                half4 _AuroraLow;
                half4 _AuroraHigh;
                half _AuroraIntensity;
                float _AuroraAzimuth;
                float _AuroraWidth;
                float _AuroraSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            // Tek perde: azimuta göre dalgalanan alt kenar, yukarı doğru sönen ışınlar.
            half3 Curtain(float azimuth, float elevation, float base, float height, float phase, float speed)
            {
                float t = _Time.y;
                float edge = base + 0.035 * sin(azimuth * 3.1 + phase + t * 0.05) + 0.018 * sin(azimuth * 7.3 - phase * 2.0 + t * 0.09);
                float h = height * (0.8 + 0.2 * sin(azimuth * 2.3 + phase * 1.7));
                float v = (elevation - edge) / h;
                if (v < -0.05 || v > 1.0) return 0;
                float u = azimuth * 1.6 + phase + t * speed;
                half rays = SAMPLE_TEXTURE2D(_AuroraTex, sampler_AuroraTex, float2(u, 0.5)).r;
                half fold = SAMPLE_TEXTURE2D(_AuroraTex, sampler_AuroraTex, float2(u * 0.23 - t * speed * 0.5, 0.5)).r;
                half profile = smoothstep(-0.05, 0.06, v) * pow(saturate(1.0 - v), 1.6);
                half3 color = lerp(_AuroraLow.rgb, _AuroraHigh.rgb, saturate(v * 1.3));
                return color * profile * (0.35 + rays * 0.9) * (0.55 + fold * 0.6);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float2 uv = float2(0.5 - atan2(d.z, d.x) / (2.0 * PI), 1.0 - acos(clamp(d.y, -1.0, 1.0)) / PI);
                half3 color = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb * _Exposure;

                if (_AuroraIntensity > 0.001 && d.y > 0.0)
                {
                    float azimuth = atan2(d.x, d.z) - radians(_AuroraAzimuth);   // 0 = kuzey (+z)
                    azimuth = atan2(sin(azimuth), cos(azimuth));
                    float elevation = asin(d.y);
                    half arc = smoothstep(radians(_AuroraWidth) * 0.5, radians(_AuroraWidth) * 0.3, abs(azimuth));
                    if (arc > 0.0)
                    {
                        half3 aurora = Curtain(azimuth, elevation, 0.20, 0.30, 0.0, _AuroraSpeed)
                                     + Curtain(azimuth, elevation, 0.28, 0.22, 2.7, -_AuroraSpeed * 0.7) * 0.6
                                     + Curtain(azimuth, elevation, 0.15, 0.18, 5.1, _AuroraSpeed * 1.4) * 0.45;
                        color += aurora * arc * _AuroraIntensity;
                    }
                }
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
