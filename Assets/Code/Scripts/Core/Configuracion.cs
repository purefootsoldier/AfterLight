using UnityEngine;

namespace AfterLight
{
    // Ajustes de la pantalla Opciones (GDD: Guardado y Configuración). Solo se conserva la configuración, en PlayerPrefs.
    // Dónde se aplica cada ajuste: volumen general (AudioListener), música (MusicaPartida), efectos (Sonido), voces
    // (Sonido.ReproducirVoz, en las líneas con voz de ComunicacionHUD), brillo y filtro VHS (AjustesImagenFeature, en el
    // PC_Renderer), subtítulos (ComunicacionHUD: oculta el texto solo de las líneas con voz), tamaño de texto (mensajes de
    // Enlace del HUD y panel de comunicaciones), resolución y pantalla completa (Screen). Hoy no hay diálogos grabados, así
    // que voces y subtítulos todavía no cambian nada en partida.
    public static class Configuracion
    {
        public static float VolumenGeneral { get; private set; } = 0.8f;
        public static float Musica { get; private set; } = 0.6f;
        public static float Efectos { get; private set; } = 0.9f;
        public static float Voces { get; private set; } = 1f;
        public static float Brillo { get; private set; } = 0.5f;
        public static bool FiltroVHS { get; private set; } = true;
        public static bool Subtitulos { get; private set; } = true;
        public static bool TextoGrande { get; private set; }

        private const string Prefijo = "AfterLight.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Cargar()
        {
            VolumenGeneral = PlayerPrefs.GetFloat(Prefijo + "VolumenGeneral", 0.8f);
            Musica = PlayerPrefs.GetFloat(Prefijo + "Musica", 0.6f);
            Efectos = PlayerPrefs.GetFloat(Prefijo + "Efectos", 0.9f);
            Voces = PlayerPrefs.GetFloat(Prefijo + "Voces", 1f);
            Brillo = PlayerPrefs.GetFloat(Prefijo + "Brillo", 0.5f);
            FiltroVHS = PlayerPrefs.GetInt(Prefijo + "FiltroVHS", 1) == 1;
            Subtitulos = PlayerPrefs.GetInt(Prefijo + "Subtitulos", 1) == 1;
            TextoGrande = PlayerPrefs.GetInt(Prefijo + "TextoGrande", 0) == 1;
            AudioListener.volume = VolumenGeneral;
        }

        public static void SetVolumenGeneral(float v) { VolumenGeneral = Mathf.Clamp01(v); AudioListener.volume = VolumenGeneral; Guardar("VolumenGeneral", VolumenGeneral); }
        public static void SetMusica(float v) { Musica = Mathf.Clamp01(v); Guardar("Musica", Musica); }
        public static void SetEfectos(float v) { Efectos = Mathf.Clamp01(v); Guardar("Efectos", Efectos); }
        public static void SetVoces(float v) { Voces = Mathf.Clamp01(v); Guardar("Voces", Voces); }
        public static void SetBrillo(float v) { Brillo = Mathf.Clamp01(v); Guardar("Brillo", Brillo); }
        public static void SetFiltroVHS(bool v) { FiltroVHS = v; Guardar("FiltroVHS", v ? 1 : 0); }
        public static void SetSubtitulos(bool v) { Subtitulos = v; Guardar("Subtitulos", v ? 1 : 0); }
        public static void SetTextoGrande(bool v) { TextoGrande = v; Guardar("TextoGrande", v ? 1 : 0); }

        // Unity ya recuerda la resolución y el modo de pantalla entre sesiones; aquí solo se cambian.
        public static bool PantallaCompleta => Screen.fullScreenMode != FullScreenMode.Windowed;

        public static void SetPantallaCompleta(bool v)
        {
            Screen.fullScreenMode = v ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        public static void SetResolucion(int ancho, int alto)
        {
            Screen.SetResolution(ancho, alto, Screen.fullScreenMode);
        }

        private static void Guardar(string clave, float v) { PlayerPrefs.SetFloat(Prefijo + clave, v); PlayerPrefs.Save(); }
        private static void Guardar(string clave, int v) { PlayerPrefs.SetInt(Prefijo + clave, v); PlayerPrefs.Save(); }
    }
}
