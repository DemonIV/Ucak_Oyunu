// Blender'da üretilen haritalar için URP gölgelendiricisi.
// Vertex rengi = albedo (sRGB), alfa = parlaklık. UV0.x = pişmiş güneş görünürlüğü (dağ gölgeleri), UV0.y = ortam kapanması.
// Gerçek zamanlı gölge yalnız 50 m içinde çizildiği için dağ ölçeğindeki gölgeler Blender'da pişirilir;
// _UO_BakedSun (MapEnvironment) gece 0 olur: ay başka yönden vurur.
// Yüzey ayrıntısı: dünya uzayında üç düzlemli (triplanar) gri doku, iki ölçekte (yakın taneler + geniş lekeler).
Shader "UcakOyunu/Vertex Color Lit"
{
    Properties
    {
        _BaseColor ("Renk çarpanı", Color) = (1, 1, 1, 1)
        _DetailMap ("Ayrıntı dokusu (gri, döşenir)", 2D) = "grey" {}
        _DetailScale ("Yakın ayrıntı ölçeği (m)", Float) = 14
        _MacroScale ("Geniş desen ölçeği (m)", Float) = 190
        _DetailStrength ("Ayrıntı gücü", Range(0, 1)) = 0.35
        _SmoothnessScale ("Parlaklık çarpanı", Range(0, 1.5)) = 1
        _Specular ("Parıltı gücü", Range(0, 2)) = 1
        _AmbientScale ("Ortam ışığı çarpanı", Range(0, 3)) = 1
        _EmissionStrength ("Işıma (gece pencereleri, fener)", Range(0, 10)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _DetailMap_ST;
            float _DetailScale;
            float _MacroScale;
            half _DetailStrength;
            half _SmoothnessScale;
            half _Specular;
            half _AmbientScale;
            half _EmissionStrength;
        CBUFFER_END

        float _UO_BakedSun;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half2 bake : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                half4 color = input.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color.rgb = SRGBToLinear(color.rgb);
                #endif
                output.color = color;
                output.bake = input.uv;
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half Triplanar(float3 positionWS, half3 weights, float scale)
            {
                float3 p = positionWS / scale;
                half x = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.zy).r;
                half y = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xz).r;
                half z = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xy).r;
                return x * weights.x + y * weights.y + z * weights.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 weights = normalWS * normalWS;
                weights /= max(weights.x + weights.y + weights.z, 1e-4h);

                half detail = Triplanar(input.positionWS, weights, _DetailScale) * 0.6h
                            + Triplanar(input.positionWS, weights, _MacroScale) * 0.4h;
                half3 albedo = input.color.rgb * _BaseColor.rgb * lerp(1.0h, detail * 2.0h, _DetailStrength);
                half smoothness = saturate(input.color.a * _SmoothnessScale);
                half sunVisibility = lerp(1.0h, input.bake.x, (half)_UO_BakedSun);
                // Dar boğazda bile gökyüzünden ve karşı duvardan sekme ışığı gelir: kapanma yumuşatılır.
                half occlusion = lerp(0.45h, 1.0h, input.bake.y);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation * sunVisibility;
                half ndotl = saturate(dot(normalWS, mainLight.direction));
                half3 direct = mainLight.color * (ndotl * shadow);
                half3 ambient = SampleSH(normalWS) * occlusion * _AmbientScale;
                half3 color = albedo * (direct + ambient);

                // Parıltı (kar, buz, ıslak kaya) + pürüzsüz yüzeyde gökyüzü yansıması
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 halfDir = SafeNormalize(mainLight.direction + viewWS);
                half power = exp2(10.0h * smoothness + 1.0h);
                half spec = pow(saturate(dot(normalWS, halfDir)), power) * (power + 8.0h) * 0.0016h * smoothness;
                color += mainLight.color * spec * shadow * ndotl * _Specular;

                half nv = saturate(dot(normalWS, viewWS));
                half fresnel = 0.04h + 0.96h * pow(1.0h - nv, 5.0h);
                half3 reflection = GlossyEnvironmentReflection(reflect(-viewWS, normalWS),
                    PerceptualSmoothnessToPerceptualRoughness(smoothness), occlusion);
                color += reflection * fresnel * smoothness * smoothness * _Specular;

                color += input.color.rgb * _EmissionStrength;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(DepthAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half4 DepthFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return half4(positionCS.z, 0, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            NormalsVaryings NormalsVert(NormalsAttributes input)
            {
                NormalsVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormal = PackNormalOctQuadEncode(normalWS);
                    return half4(PackFloat2To888(saturate(octNormal * 0.5 + 0.5)), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
