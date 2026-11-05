using UnityEngine;

namespace AfterLight
{
    // Estado global de la partida: pausa, fin y carga de escena. Mientras la entrada está bloqueada el jugador no se
    // mueve ni dispara, y con pausa, fin o carga el tiempo queda detenido.
    public static class Juego
    {
        public const string EscenaMenu = "MenuPrincipal";
        public const string EscenaCentroHades = "CentroHades", EscenaPrueba = "SampleScene";
        // La partida es el Centro Hades; si no está en el build (rama solo de interfaz), la escena de prueba.
        public static string EscenaPartida =>
            Application.CanStreamedLevelBeLoaded(EscenaCentroHades) ? EscenaCentroHades : EscenaPrueba;

        public static bool EnPausa { get; private set; }
        public static bool PartidaTerminada { get; private set; }
        // Hay una pantalla de carga encima: la escena de debajo sigue cargada pero no debe moverse ni responder.
        public static bool Cargando { get; private set; }
        public static bool EntradaBloqueada => EnPausa || PartidaTerminada || Cargando;

        public static void Pausar(bool pausa)
        {
            EnPausa = pausa;
            Time.timeScale = EntradaBloqueada ? 0f : 1f;
        }

        public static void Terminar()
        {
            PartidaTerminada = true;
            Time.timeScale = 0f;
        }

        // La carga asíncrona no depende de Time.timeScale, así que la escena de debajo puede quedar congelada.
        public static void EmpezarCarga()
        {
            Cargando = true;
            Time.timeScale = 0f;
        }

        // Al cargar una escena nueva (y al entrar en Play sin recargar el dominio) todo vuelve a empezar.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reiniciar()
        {
            EnPausa = false;
            PartidaTerminada = false;
            Cargando = false;
            Time.timeScale = 1f;
        }
    }
}
