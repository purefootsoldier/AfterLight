using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AfterLight
{
    // Pausa «Sistema en espera»: ESC (o Start en el mando) detiene la partida. Reanudar, Opciones,
    // Reiniciar partida y Abandonar sistema; las dos últimas piden confirmación. El resumen sale del HUD.
    public class MenuPausa : MonoBehaviour
    {
        public GameObject Panel;
        public ListaOpciones Lista;
        public DialogoConfirmacion Dialogo;
        public TMP_Text ResumenReloj, ResumenNivel, ResumenRacha, ResumenGeneradores;

        private void Start() => Panel.SetActive(false);

        private void Update()
        {
            if (Juego.PartidaTerminada || Juego.Cargando || Juego.EligiendoMejora) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            bool tecla = kb != null && kb.escapeKey.wasPressedThisFrame || pad != null && pad.startButton.wasPressedThisFrame;
            if (!tecla) return;
            // ESC en el diálogo solo lo cancela (lo maneja el diálogo), aunque se haya cerrado en este mismo fotograma
            if (Dialogo != null && (Dialogo.Abierto || Dialogo.FrameCerrado == Time.frameCount)) return;
            // Igual con Opciones: su ESC solo la cierra y vuelve a la pausa.
            if (PantallaOpciones.Abierta != null || PantallaOpciones.FrameCerrado == Time.frameCount) return;
            if (Panel.activeSelf) Reanudar(); else Abrir();
        }

        public void Abrir()
        {
            Juego.Pausar(true);
            ActualizarResumen();
            Panel.SetActive(true);
        }

        public void Reanudar()
        {
            if (Dialogo != null && Dialogo.Abierto) Dialogo.Cancelar();
            Panel.SetActive(false);
            Juego.Pausar(false);
        }

        public void AbrirOpciones()
        {
            Lista.enabled = false;
            PantallaOpciones.Abrir(() => { if (Lista != null) Lista.enabled = true; });
        }

        public void ReiniciarPartida() => Confirmar("¿REINICIAR LA PARTIDA?", "Se perderán el tiempo, las mejoras y los cristales.", "REINICIAR",
            () => PantallaCarga.Cargar(SceneManager.GetActiveScene().name));

        public void AbandonarSistema() => Confirmar("¿ABANDONAR LA PARTIDA?", "Se perderá el progreso de esta partida.", "ABANDONAR",
            () => PantallaCarga.Cargar(Juego.EscenaMenu));

        private void Confirmar(string pregunta, string detalle, string boton, System.Action accion)
        {
            Lista.enabled = false;
            Dialogo.Abrir(pregunta, detalle, boton, accion, () => Lista.enabled = true);
        }

        private void ActualizarResumen()
        {
            var hud = HUD.Actual;
            if (hud == null) return;
            if (ResumenReloj && hud.Reloj) ResumenReloj.text = hud.Reloj.text;
            if (ResumenNivel) ResumenNivel.text = hud.NivelActual.ToString();
            if (ResumenRacha) ResumenRacha.text = hud.RachaActual.ToString();
            if (ResumenGeneradores)
            {
                int operativos = 0;
                foreach (var e in hud.EstadosGenerador) if (e == EstadoGenerador.Operativo) operativos++;
                ResumenGeneradores.text = $"{operativos}/{hud.EstadosGenerador.Length}";
            }
        }
    }
}
