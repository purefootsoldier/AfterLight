using UnityEngine;

namespace AfterLight
{
    // Estado global de la partida: pausa, fin y carga de escena. Mientras la entrada está bloqueada el jugador no se
    // mueve ni dispara, y con pausa, fin o carga el tiempo queda detenido.
    public static class Juego
    {
        public const string EscenaMenu = "MenuPrincipal";
        public const string EscenaPartida = "CentroHades";

        public static bool EnPausa { get; private set; }
        public static bool PartidaTerminada { get; private set; }
        // Hay una pantalla de carga encima: la escena de debajo sigue cargada pero no debe moverse ni responder.
        public static bool Cargando { get; private set; }
        // La pantalla «Elige una mejora» está abierta: el tiempo y la simulación se detienen hasta confirmar (GDD).
        public static bool EligiendoMejora { get; private set; }
        public static bool EntradaBloqueada => EnPausa || PartidaTerminada || Cargando || EligiendoMejora;

        public static void Pausar(bool pausa)
        {
            EnPausa = pausa;
            AplicarTiempo();
        }

        public static void ElegirMejora(bool eligiendo)
        {
            EligiendoMejora = eligiendo;
            AplicarTiempo();
        }

        public static void Terminar()
        {
            PartidaTerminada = true;
            AplicarTiempo();
        }

        // La carga asíncrona no depende de Time.timeScale, así que la escena de debajo puede quedar congelada.
        public static void EmpezarCarga()
        {
            Cargando = true;
            AplicarTiempo();
        }

        // Al cargar una escena nueva (y al entrar en Play sin recargar el dominio) todo vuelve a empezar.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reiniciar()
        {
            EnPausa = false;
            PartidaTerminada = false;
            Cargando = false;
            EligiendoMejora = false;
            AplicarTiempo();
        }

        // Con la partida detenida también se detienen los efectos; la música (ignoreListenerPause) sigue.
        private static void AplicarTiempo()
        {
            Time.timeScale = EntradaBloqueada ? 0f : 1f;
            AudioListener.pause = EntradaBloqueada;
        }
    }
}
