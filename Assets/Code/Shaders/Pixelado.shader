// Reduce la imagen de la cámara a baja resolución y limita sus colores (posterizado con tramado Bayer 4×4).
// Lo usa PixeladoCamaraFeature: este pase escribe en la textura pequeña y luego se amplía sin filtrar.
Shader "Hidden/AfterLight/Pixelado"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Reducir"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Niveles;   // tonos por canal; 0 = sin posterizar
            float _Tramado;   // 0..1, fuerza del tramado entre tonos
            float _Suavizado; // 0 = un solo texel (más dentado), 1 = promedia el bloque (titila menos al moverse)

            static const float Bayer4[16] =
            {
                 0.0,  8.0,  2.0, 10.0,
                12.0,  4.0, 14.0,  6.0,
                 3.0, 11.0,  1.0,  9.0,
                15.0,  7.0, 13.0,  5.0
            };

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                // Cada píxel de destino cubre un bloque de la imagen original: se promedian cuatro muestras dentro
                // del bloque para que los bordes no titilen tanto al girar la cámara.
                float2 bloque = float2(abs(ddx(uv.x)), abs(ddy(uv.y))) * 0.25 * _Suavizado;
                float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(-bloque.x, -bloque.y)).rgb
                         + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2( bloque.x, -bloque.y)).rgb
                         + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(-bloque.x,  bloque.y)).rgb
                         + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2( bloque.x,  bloque.y)).rgb;
                c *= 0.25;

                if (_Niveles >= 2.0)
                {
                    // Se posteriza en espacio sRGB para que los escalones sean parejos a la vista.
                    #if UNITY_COLORSPACE_GAMMA
                    float3 g = saturate(c);
                    #else
                    float3 g = LinearToSRGB(saturate(c));
                    #endif
                    uint2 p = (uint2)input.positionCS.xy & 3;
                    float umbral = (Bayer4[p.y * 4 + p.x] + 0.5) / 16.0 - 0.5;
                    float n = _Niveles - 1.0;
                    g = saturate(floor(g * n + 0.5 + umbral * _Tramado) / n);
                    #if UNITY_COLORSPACE_GAMMA
                    c = g;
                    #else
                    c = SRGBToLinear(g);
                    #endif
                }
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
