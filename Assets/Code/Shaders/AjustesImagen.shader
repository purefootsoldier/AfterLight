// Ajustes de imagen de Opciones (GDD: Guardado y Configuración > Video): brillo y filtro VHS.
// Lo usa AjustesImagenFeature después del pixelado, así que la interfaz (Canvas Overlay) queda fuera y siempre legible.
// - Brillo: curva de gamma; 0.5 deja la imagen igual, por debajo oscurece y por encima aclara las sombras.
// - Filtro VHS: líneas de barrido, desfase de color, grano, una banda de seguimiento que baja despacio y viñeta.
//   Es leve a propósito (GDD: UX y Flujo del Jugador, el filtro no debe impedir leer).
Shader "Hidden/AfterLight/AjustesImagen"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "AjustesImagen"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Gamma;       // 1 = sin cambio
            float _VHS;         // 0 = apagado, 1 = encendido
            float _Lineas;      // líneas de barrido en el alto de la imagen
            float _Desfase;     // desfase de rojo y azul, en fracción del ancho
            float _Grano;       // fuerza del grano
            float _Banda;       // fuerza de la banda de seguimiento
            float _Vineta;      // fuerza de la viñeta
            float _Tiempo;      // segundos (tiempo real: el filtro sigue vivo en pausa)

            float Ruido(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 c;

                if (_VHS > 0.5)
                {
                    // Banda de seguimiento: una franja que baja y desplaza un poco la imagen en horizontal.
                    float y = frac(uv.y - _Tiempo * 0.07);
                    float banda = smoothstep(0.0, 0.02, y) * (1.0 - smoothstep(0.02, 0.06, y));
                    float temblor = (Ruido(float2(floor(uv.y * _Lineas), floor(_Tiempo * 24.0))) - 0.5);
                    float2 uvB = uv + float2((banda * 0.006 + temblor * 0.0008) * _Banda, 0.0);

                    c.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uvB + float2(_Desfase, 0.0)).r;
                    c.g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uvB).g;
                    c.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uvB - float2(_Desfase, 0.0)).b;

                }
                else
                {
                    c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                }

                // El resto se calcula en sRGB: así las líneas y el grano pesan igual en las sombras que en la luz y no
                // tapan los detalles oscuros.
                #if UNITY_COLORSPACE_GAMMA
                float3 s = saturate(c);
                #else
                float3 s = LinearToSRGB(saturate(c));
                #endif

                if (_VHS > 0.5)
                {
                    float y = frac(uv.y - _Tiempo * 0.07);
                    float banda = smoothstep(0.0, 0.02, y) * (1.0 - smoothstep(0.02, 0.06, y));

                    // Líneas de barrido: oscurecen un poco una fila de cada dos.
                    float linea = 0.5 + 0.5 * cos(uv.y * _Lineas * 6.2831853);
                    s *= lerp(1.0, 0.96, linea);
                    s += banda * 0.03 * _Banda;

                    // Grano que cambia en cada fotograma de vídeo (24 por segundo); más leve en el negro puro.
                    float g = Ruido(input.positionCS.xy * 0.37 + floor(_Tiempo * 24.0)) - 0.5;
                    s += g * _Grano * (0.35 + 0.65 * saturate(dot(s, float3(0.299, 0.587, 0.114)) * 4.0));

                    // Viñeta suave.
                    float2 d = uv - 0.5;
                    s *= 1.0 - dot(d, d) * _Vineta;
                }

                // Brillo: gamma; 0.5 en Opciones deja la imagen igual.
                s = pow(saturate(s), _Gamma);
                #if UNITY_COLORSPACE_GAMMA
                c = s;
                #else
                c = SRGBToLinear(s);
                #endif
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
