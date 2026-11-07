using UnityEngine;

namespace AfterLight
{
    // Menú principal: Iniciar despliegue → Carga → Centro Hades. Opciones y Créditos abren su pantalla encima y, al
    // volver, el menú recupera el control. Abandonar sistema cierra el juego.
    public class MenuPrincipal : MonoBehaviour
    {
        public ListaOpciones Lista;

        private void Start()
        {
            Juego.Reiniciar();
            Cursor.visible = true;
            if (Lista == null) Lista = GetComponent<ListaOpciones>();
        }

        public void IniciarDespliegue() => PantallaCarga.Cargar(Juego.EscenaPartida);

        public void AbrirOpciones()
        {
            if (Lista != null) Lista.enabled = false;
            PantallaOpciones.Abrir(Recuperar);
        }

        public void AbrirCreditos()
        {
            if (Lista != null) Lista.enabled = false;
            PantallaCreditos.Abrir(Recuperar);
        }

        private void Recuperar()
        {
            if (Lista != null) Lista.enabled = true;
        }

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
