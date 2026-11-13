using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AfterLight
{
    // Pantalla «Centro científico de Hades / Preparando despliegue»: carga una escena en segundo plano con su barra
    // y un mensaje de Enlace. Si la escena no se puede cargar muestra «Despliegue interrumpido» con Reintentar y
    // Menú principal. Vive en Resources/UI para poder abrirse desde cualquier escena: PantallaCarga.Cargar("...").
    public class PantallaCarga : MonoBehaviour
    {
        public GameObject PanelCarga, PanelError;
        public RectTransform BarraRelleno;
        public float AnchoBarra = 528f;
        public TMP_Text MensajeEnlace;
        public ListaOpciones OpcionesError;
        public CanvasGroup Grupo;
        [Tooltip("Tiempo mínimo en pantalla, para que se lea el mensaje")] public float TiempoMinimo = 1.5f;
        [TextArea] public string[] Mensajes = { "Eco-10, ilumina al objetivo antes de abrir fuego." };

        private static PantallaCarga _actual;
        public static bool Visible => _actual != null;
        private string _escena;

        public static void Cargar(string escena)
        {
            if (_actual != null) return;
            var prefab = Resources.Load<PantallaCarga>("UI/PantallaCarga");
            if (prefab == null) { Juego.Reiniciar(); SceneManager.LoadScene(escena); return; }
            _actual = Instantiate(prefab);
            DontDestroyOnLoad(_actual.gameObject);
            _actual.Empezar(escena);
        }

        private void Empezar(string escena)
        {
            _escena = escena;
            if (MensajeEnlace != null && Mensajes.Length > 0) MensajeEnlace.text = Mensajes[Random.Range(0, Mensajes.Length)];
            StopAllCoroutines();
            StartCoroutine(CargarEscena());
        }

        private IEnumerator CargarEscena()
        {
            Juego.EmpezarCarga();      // la escena de debajo queda congelada hasta que entre la nueva
            PanelCarga.SetActive(true); PanelError.SetActive(false);
            if (Grupo) Grupo.alpha = 1f;
            Ancho(0f);
            if (!Application.CanStreamedLevelBeLoaded(_escena)) { MostrarError(); yield break; }

            var op = SceneManager.LoadSceneAsync(_escena);
            if (op == null) { MostrarError(); yield break; }
            op.allowSceneActivation = false;
            float t = 0f, mostrado = 0f;
            while (op.progress < 0.9f || t < TiempoMinimo)
            {
                t += Time.unscaledDeltaTime;
                float objetivo = Mathf.Min(op.progress / 0.9f, t / TiempoMinimo);
                mostrado = Mathf.MoveTowards(mostrado, objetivo, Time.unscaledDeltaTime * 2f);
                Ancho(mostrado);
                yield return null;
            }
            Ancho(1f);
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            if (_escena == Juego.EscenaPartida && !PartidaPreparada())
            {
                MostrarError();
                yield break;
            }
            Juego.Reiniciar();

            for (float f = 0f; f < 0.35f; f += Time.unscaledDeltaTime)     // fundido de salida
            {
                if (Grupo) Grupo.alpha = 1f - f / 0.35f;
                yield return null;
            }
            _actual = null;
            Destroy(gameObject);
        }

        private static bool PartidaPreparada()
        {
            var jugador = FindAnyObjectByType<PlayerController>();
            if (jugador == null || jugador.GetComponent<Health>() == null ||
                jugador.GetComponent<BatterySystem>() == null || jugador.GetComponent<InputHandler>() == null)
                return false;

            var combate = jugador.GetComponent<PlayerCombat>();
            var mejoras = jugador.GetComponent<UpgradeSystem>();
            var reloj = RelojPartida.Actual;
            var fin = FinPartida.Actual;
            var director = DirectorIA.Actual;
            return Camera.main != null && HUD.Actual != null &&
                   combate != null && combate.BulletPrefab != null && (combate.BulletOrigin != null || combate.Muzzle != null) &&
                   mejoras != null && mejoras.Catalogo.Exists(carta => carta != null && carta.Disponible) &&
                   reloj != null && reloj.PrefabAscendido != null &&
                   fin != null && fin.PanelVictoria != null && fin.PanelGameOver != null &&
                   director != null && director.Catalogo.Exists(tipo => tipo != null && tipo.Prefab != null) &&
                   Generador.Todos.Count > 0;
        }

        private void Ancho(float t)
        {
            if (BarraRelleno) BarraRelleno.sizeDelta = new Vector2(AnchoBarra * Mathf.Clamp01(t), BarraRelleno.sizeDelta.y);
        }

        private void MostrarError()
        {
            PanelCarga.SetActive(false); PanelError.SetActive(true);
            Cursor.visible = true;
        }

        // Botones de la pantalla de error
        public void Reintentar() => Empezar(_escena);

        public void IrAlMenu()
        {
            if (_escena == Juego.EscenaMenu || !Application.CanStreamedLevelBeLoaded(Juego.EscenaMenu)) { Application.Quit(); return; }
            Empezar(Juego.EscenaMenu);
        }

        private void OnDestroy()
        {
            if (_actual == this) _actual = null;
        }
    }
}
