using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AfterLight
{
    // Pantallas de fin de partida: Game Over («Operativo caído» / «Sin luz») con Reintentar y Menú principal, y
    // Victoria («Información recuperada» / «Ni uno más») con Volver al menú. Las abren PlayerHealth y BatterySystem
    // (derrota) y RelojPartida al derrotar al Ascendido (victoria). En «Ni uno más» el mensaje es de Issac.
    // El resumen usa el tiempo de RelojPartida y los registros recuperados sobre 28; sin ellos, los valores de prueba.
    // En el editor y en builds de desarrollo, F9 abre Game Over y F10 Victoria para probarlas.
    public class FinPartida : MonoBehaviour
    {
        public GameObject PanelGameOver, PanelVictoria;
        public TMP_Text GameOverTitulo, GameOverCausa;
        public TMP_Text VictoriaAntetitulo, VictoriaTitulo, VictoriaMensaje;
        public TMP_Text[] ResumenGameOver = new TMP_Text[4], ResumenVictoria = new TMP_Text[4];   // tiempo, nivel, registros, generadores

        [Header("Valores de prueba del resumen")]
        public string Tiempo = "07:36"; public string Registros = "4/28";

        public static FinPartida Actual { get; private set; }

        private void Awake() => Actual = this;

        private void Start()
        {
            PanelGameOver.SetActive(false);
            PanelVictoria.SetActive(false);
        }

        public void MostrarGameOver(bool sinLuz = false)
        {
            if (Juego.PartidaTerminada || Juego.Cargando) return;
            Juego.Terminar();
            GameOverTitulo.text = sinLuz ? "SIN LUZ" : "OPERATIVO CAÍDO";
            GameOverCausa.text = sinLuz ? "La batería agotó el periodo de tolerancia." : "La salud del soldado llegó a cero.";
            Resumen(ResumenGameOver);
            PanelGameOver.SetActive(true);
        }

        public void MostrarVictoria(bool niUnoMas = false, string mensajeEnlace = null)
        {
            if (Juego.PartidaTerminada || Juego.Cargando) return;
            Juego.Terminar();
            VictoriaTitulo.text = niUnoMas ? "NI UNO MÁS" : "INFORMACIÓN RECUPERADA";
            if (mensajeEnlace != null) VictoriaMensaje.text = mensajeEnlace;
            // Quién habla: Enlace en «Información recuperada», Issac en «Ni uno más».
            var hablante = PanelVictoria.transform.Find("Enlace");
            var texto = hablante != null ? hablante.GetComponent<TMP_Text>() : null;
            if (texto != null) texto.text = niUnoMas ? "ISSAC" : "ENLACE";
            Resumen(ResumenVictoria);
            PanelVictoria.SetActive(true);
        }

        private void Resumen(TMP_Text[] campos)
        {
            var hud = HUD.Actual;
            var reloj = RelojPartida.Actual;
            string[] valores =
            {
                reloj != null ? RelojPartida.Formato(reloj.Transcurrido) : Tiempo,
                hud != null ? hud.NivelActual.ToString() : "1",
                reloj != null ? $"{Registro.CantidadRecuperados}/{Registro.Total}" : Registros,
                hud != null ? $"{System.Array.FindAll(hud.EstadosGenerador, e => e == EstadoGenerador.Operativo).Length}/{hud.EstadosGenerador.Length}" : "0/3",
            };
            for (int i = 0; i < campos.Length && i < valores.Length; i++) if (campos[i]) campos[i].text = valores[i];
        }

        public void Reintentar() => PantallaCarga.Cargar(SceneManager.GetActiveScene().name);
        public void IrAlMenu() => PantallaCarga.Cargar(Juego.EscenaMenu);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || Juego.EnPausa || Juego.EligiendoMejora) return;   // con la pausa abierta quedarían dos menús respondiendo
            if (kb.f9Key.wasPressedThisFrame) MostrarGameOver();
            if (kb.f10Key.wasPressedThisFrame) MostrarVictoria();
        }
#endif
    }
}
