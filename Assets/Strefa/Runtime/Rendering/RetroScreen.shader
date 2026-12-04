// Obraz retro (pełnoekranowy przebieg URP, FullScreenPassRendererFeature w rendererze kamery gracza):
// niska rozdzielczość bez wygładzania, ograniczona paleta z ditheringiem Bayera 4×4, drżenie wierszy (ból),
// wygładzenie (leki). Parametry globalne ustawia RetroScreen.cs; bez nich (_StrefaRetroOn = 0) obraz przechodzi bez zmian.
Shader "Strefa/RetroScreen"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "RetroScreen"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _StrefaRetroOn;
            float4 _StrefaRetroRes;    // xy: rozdzielczość obrazu retro
            float4 _StrefaRetroParams; // x: poziomy na kanał, y: dithering, z: drżenie wierszy, w: gładkość

            static const float BayerMatrix[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            float Bayer4(float2 p)
            {
                uint x = (uint)p.x & 3u;
                uint y = (uint)p.y & 3u;
                return BayerMatrix[y * 4u + x] / 16.0;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                if (_StrefaRetroOn < 0.5)
                    return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);

                float2 res = max(_StrefaRetroRes.xy, 1.0);
                float2 px = floor(uv * res);

                // Ból: część wierszy przeskakuje o piksel w bok (losowo, kilkanaście razy na sekundę).
                float jitter = _StrefaRetroParams.z;
                if (jitter > 0.0)
                {
                    float h = Hash(float2(px.y, floor(_Time.y * 14.0)));
                    px.x += h < jitter * 0.5 ? -1.0 : (h < jitter ? 1.0 : 0.0);
                }

                float2 suv = (px + 0.5) / res;
                float3 c = saturate(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, suv).rgb);
                #if !UNITY_COLORSPACE_GAMMA
                c = LinearToSRGB(c);
                #endif

                // Paleta: poziomy na kanał z ditheringiem w siatce pikseli retro.
                float levels = max(_StrefaRetroParams.x, 2.0) - 1.0;
                float t = (Bayer4(px) - 0.5) * _StrefaRetroParams.y;
                float3 q = saturate(floor(c * levels + 0.5 + t) / levels);
                c = lerp(q, c, saturate(_StrefaRetroParams.w));

                #if !UNITY_COLORSPACE_GAMMA
                c = SRGBToLinear(c);
                #endif
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
