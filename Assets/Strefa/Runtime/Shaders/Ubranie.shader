// Ubranie z fałdami w ruchu (mapy zmarszczek z generatora ubrań, notatka docs/design/faldy-ubran.md).
// Oświetlenie proste (Lambert + SH + główne światło z cieniami + dodatkowe światła, przez UniversalFragmentBlinnPhong bez
// odbić), bo obraz i tak będzie pikselowany. Normalna: baza + Σ m_i · (n_i − baza) na xy (kolejność map bez znaczenia),
// m_i = dot(maska, _WrinkleWeights_i), z z długości. Wagi ustawia gra co klatkę (Equipment.UpdateWrinkles, MaterialPropertyBlock).
// Shader jest wymienny (placeholder grafiki): nowy musi mieć te same nazwy właściwości.
Shader "Strefa/Ubranie"
{
    Properties
    {
        [MainTexture] _BaseMap("Wzór tkaniny (RGB)", 2D) = "white" {}
        [MainColor] _BaseColor("Kolor", Color) = (1, 1, 1, 1)
        [Normal][NoScaleOffset] _NormalMap("Normal mapa (baza)", 2D) = "bump" {}
        _NormalStrength("Siła normal mapy", Range(0.0, 2.0)) = 1.0
        [NoScaleOffset] _WrinkleMask("Maska stref (liniowa: R lewa góra, G prawa góra, B lewa noga, A prawa noga)", 2D) = "black" {}
        [Normal][NoScaleOffset] _WrinkleMap0("Zmarszczki 0", 2D) = "bump" {}
        [Normal][NoScaleOffset] _WrinkleMap1("Zmarszczki 1", 2D) = "bump" {}
        [Normal][NoScaleOffset] _WrinkleMap2("Zmarszczki 2", 2D) = "bump" {}
        _WrinkleWeights0("Wagi kanałów maski, mapa 0", Vector) = (0, 0, 0, 0)
        _WrinkleWeights1("Wagi kanałów maski, mapa 1", Vector) = (0, 0, 0, 0)
        _WrinkleWeights2("Wagi kanałów maski, mapa 2", Vector) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "SimpleLit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        // Wspólne dla wszystkich przebiegów: ten sam CBUFFER UnityPerMaterial (SRP Batcher) i próbkowanie normalnej.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // SurfaceInput: _BaseMap + sampler_BaseMap, SampleAlbedoAlpha, Alpha, SurfaceData (potrzebne też przebiegom URP).
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _NormalStrength;
            float4 _WrinkleWeights0;
            float4 _WrinkleWeights1;
            float4 _WrinkleWeights2;
        CBUFFER_END

        TEXTURE2D(_NormalMap);      SAMPLER(sampler_NormalMap);
        TEXTURE2D(_WrinkleMask);    SAMPLER(sampler_WrinkleMask);
        TEXTURE2D(_WrinkleMap0);
        TEXTURE2D(_WrinkleMap1);
        TEXTURE2D(_WrinkleMap2);

        // Normalna w przestrzeni stycznej: xy = baza + Σ m_i (n_i − baza), z = sqrt(1 − |xy|²), potem siła skaluje xy.
        // Mapy zmarszczek są w tym samym UV i formacie co baza: jeden sampler (sampler_NormalMap).
        half3 SampleClothNormalTS(float2 uv)
        {
            half2 baseXY = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv)).xy;
            half4 mask = SAMPLE_TEXTURE2D(_WrinkleMask, sampler_WrinkleMask, uv);
            half m0 = dot(mask, half4(_WrinkleWeights0));
            half m1 = dot(mask, half4(_WrinkleWeights1));
            half m2 = dot(mask, half4(_WrinkleWeights2));
            half2 xy = baseXY;
            xy += m0 * (UnpackNormal(SAMPLE_TEXTURE2D(_WrinkleMap0, sampler_NormalMap, uv)).xy - baseXY);
            xy += m1 * (UnpackNormal(SAMPLE_TEXTURE2D(_WrinkleMap1, sampler_NormalMap, uv)).xy - baseXY);
            xy += m2 * (UnpackNormal(SAMPLE_TEXTURE2D(_WrinkleMap2, sampler_NormalMap, uv)).xy - baseXY);
            half z = sqrt(saturate(half(1.0) - dot(xy, xy)));
            return half3(xy * _NormalStrength, z);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ClothVertex
            #pragma fragment ClothFragment

            // Słowa kluczowe URP (jak Simple Lit w URP 17.6), bez lightmap: postać jest dynamiczna.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS        : POSITION;
                float3 normalOS          : NORMAL;
                float4 tangentOS         : TANGENT;
                float2 texcoord          : TEXCOORD0;
                float2 staticLightmapUV  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv                : TEXCOORD0;
                float3 positionWS        : TEXCOORD1;
                half4 normalWS           : TEXCOORD2;    // xyz: normalna, w: viewDir.x
                half4 tangentWS          : TEXCOORD3;    // xyz: styczna, w: viewDir.y
                half4 bitangentWS        : TEXCOORD4;    // xyz: dwunormalna, w: viewDir.z
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5; // x: mgła, yzw: światła wierzchołkowe
            #else
                half fogFactor           : TEXCOORD5;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord       : TEXCOORD6;
            #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 7);
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion    : TEXCOORD8;
            #endif
                float4 positionCS        : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ClothVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

            #if defined(_FOG_FRAGMENT)
                half fogFactor = 0;
            #else
                half fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #endif

                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionWS = vertexInput.positionWS;
                output.positionCS = vertexInput.positionCS;

                half3 viewDirWS = GetWorldSpaceViewDir(vertexInput.positionWS);
                output.normalWS = half4(normalInput.normalWS, viewDirWS.x);
                output.tangentWS = half4(normalInput.tangentWS, viewDirWS.y);
                output.bitangentWS = half4(normalInput.bitangentWS, viewDirWS.z);

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);

            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
            #else
                output.fogFactor = fogFactor;
            #endif

            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                return output;
            }

            void ClothFragment(
                Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData = (SurfaceData)0;
                half4 albedoAlpha = SampleAlbedoAlpha(input.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
                surfaceData.albedo = albedoAlpha.rgb * _BaseColor.rgb;
                surfaceData.alpha = half(1.0);
                surfaceData.metallic = half(0.0);
                surfaceData.specular = half3(0.0, 0.0, 0.0); // bez _SPECULAR_COLOR: same rozproszenie (Lambert)
                surfaceData.smoothness = half(0.0);
                surfaceData.normalTS = SampleClothNormalTS(input.uv);
                surfaceData.occlusion = half(1.0);
                surfaceData.emission = half3(0.0, 0.0, 0.0);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
            #if defined(DEBUG_DISPLAY)
                inputData.positionCS = input.positionCS;
            #endif
                half3 viewDirWS = half3(input.normalWS.w, input.tangentWS.w, input.bitangentWS.w);
                inputData.tangentToWorld = half3x3(input.tangentWS.xyz, input.bitangentWS.xyz, input.normalWS.xyz);
                inputData.normalWS = TransformTangentToWorld(surfaceData.normalTS, inputData.tangentToWorld);
                inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
                inputData.viewDirectionWS = SafeNormalize(viewDirWS);

            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif

            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.fogCoord = InitializeInputDataFog(float4(inputData.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
            #else
                inputData.fogCoord = InitializeInputDataFog(float4(inputData.positionWS, 1.0), input.fogFactor);
                inputData.vertexLighting = half3(0, 0, 0);
            #endif
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // Światło otoczenia: sondy (APV albo SH), jak Simple Lit bez lightmap.
            #if !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                inputData.bakedGI = SAMPLE_GI(input.vertexSH,
                    GetAbsolutePositionWS(inputData.positionWS),
                    inputData.normalWS,
                    inputData.viewDirectionWS,
                    input.positionCS.xy,
                    input.probeOcclusion,
                    inputData.shadowMask);
            #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #endif

                half4 color = UniversalFragmentBlinnPhong(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = half(1.0);
                outColor = color;

            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            // Kierunkowe i punktowe światła liczą odchylenie normalnej inaczej (ApplyShadowBias w ShadowCasterPass).
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            // Przebieg URP: GetShadowPositionHClip (ApplyShadowBias + ApplyShadowClamping); alfa (_ALPHATEST_ON) nieużywana.
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        // Normalne do _CameraNormalsTexture (SSAO itp.): z tymi samymi zmarszczkami co ForwardLit.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ClothDepthNormalsVertex
            #pragma fragment ClothDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            struct DepthNormalsAttributes
            {
                float4 positionOS   : POSITION;
                float4 tangentOS    : TANGENT;
                float3 normalOS     : NORMAL;
                float2 texcoord     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthNormalsVaryings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD1;
                half3 normalWS      : TEXCOORD2;
                half3 tangentWS     : TEXCOORD3;
                half3 bitangentWS   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthNormalsVaryings ClothDepthNormalsVertex(DepthNormalsAttributes input)
            {
                DepthNormalsVaryings output = (DepthNormalsVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = half3(normalInput.normalWS);
                output.tangentWS = half3(normalInput.tangentWS);
                output.bitangentWS = half3(normalInput.bitangentWS);
                return output;
            }

            void ClothDepthNormalsFragment(
                DepthNormalsVaryings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 normalTS = SampleClothNormalTS(input.uv);
                half3 normalWS = TransformTangentToWorld(normalTS, half3x3(input.tangentWS, input.bitangentWS, input.normalWS));
                normalWS = NormalizeNormalPerPixel(normalWS);

            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(float3(normalWS)); // [-1, 1], fp32
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);  // [0, 1]
                outNormalWS = half4(PackFloat2To888(remappedOctNormalWS), 0.0);
            #else
                outNormalWS = half4(normalWS, 0.0);
            #endif

            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
