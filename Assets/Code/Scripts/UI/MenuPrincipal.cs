using UnityEngine;

namespace AfterLight
{
    // Menú principal: Iniciar despliegue → Carga → Centro Hades. Opciones y Créditos aún no tienen pantalla y se
    // muestran deshabilitados. Abandonar sistema cierra el juego.
    public class MenuPrincipal : MonoBehaviour
    {
        private void Start()
        {
            Juego.Reiniciar();
            Cursor.visible = true;
        }

        public void IniciarDespliegue() => PantallaCarga.Cargar(Juego.EscenaPartida);

        public void AbandonarSistema()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
