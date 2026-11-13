using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // Reloj de la partida y combate final (GDD: Reglas y Estados del Juego; Estructura del Contenido > Progresión temporal).
    // - Cuenta el tiempo de juego (se detiene con la pausa, la selección de mejoras y la carga) y lo muestra en el reloj
    //   del HUD, que la pausa usa en su resumen.
    // - Al llegar a SegundosHastaAscendido aparece el Ascendido en PuntoAparicion, una sola vez; el director se pausa
    //   mientras vive y Enlace avisa. Cumplir el tiempo no termina la partida: hay que derrotarlo.
    // - Cuando el Ascendido termina de ser absorbido por su halo, la imagen funde a negro y se abre Victoria:
    //   «Ni uno más» si la cadena de Issac está completa (CadenaIssac) e «Información recuperada» si no.
    // En el editor y en builds de desarrollo, F8 adelanta el reloj hasta 5 s antes de la aparición.
    public class RelojPartida : MonoBehaviour
    {
        public static RelojPartida Actual { get; private set; }

        [Tooltip("GDD: 10 minutos de supervivencia")] public float SegundosHastaAscendido = 600f;
        public Ascendido PrefabAscendido;
        [Tooltip("Dónde emerge: el foso del núcleo")] public Transform PuntoAparicion;
        [Tooltip("Nombre de la zona de aparición en el aviso del HUD")] public string ZonaAparicion = "Núcleo del complejo";

        [Header("Mensajes")]
        [TextArea] public string MensajeInicio = "Eco-10, aquí Enlace. Confirma recepción… Te recibo. Has cruzado el acceso. Mantén la luz sobre lo que se mueva y revisa el sector. Necesitamos recuperar la energía.";
        [TextArea] public string MensajeAparicion = "Es el Ascendido. Lee sus movimientos y derríbalo, Eco-10.";
        [TextArea] public string MensajeVictoria = "Eco-10, objetivo neutralizado. Información asegurada. Procede al punto de extracción.";
        [TextArea] public string MensajeNiUnoMas = "La copia está fuera de su alcance. Ya no podrán decir que no lo sabían.";
        [Tooltip("Segundos del fundido a negro antes del resultado")] public float FundidoVictoria = 1.2f;

        // Segundos de partida, incluido el combate final.
        public float Transcurrido { get; private set; }
        public bool AscendidoAparecio { get; private set; }
        public float Restante => Mathf.Max(0f, SegundosHastaAscendido - Transcurrido);

        private bool _mensajeInicioEnviado;

        private void Awake() => Actual = this;
        private void OnEnable() => Ascendido.Derrotado += AlDerrotarAscendido;
        private void OnDisable() => Ascendido.Derrotado -= AlDerrotarAscendido;
        private void OnDestroy() { if (Actual == this) Actual = null; }

        private void Update()
        {
            var kb = Keyboard.current;
            if (Debug.isDebugBuild && kb != null && kb.f8Key.wasPressedThisFrame && !AscendidoAparecio && !Juego.EntradaBloqueada)
                Transcurrido = Mathf.Max(Transcurrido, SegundosHastaAscendido - 5f);
            if (Juego.EntradaBloqueada) return;

            if (!_mensajeInicioEnviado && !PantallaCarga.Visible && ComunicacionHUD.Actual != null)
            {
                _mensajeInicioEnviado = true;
                if (!string.IsNullOrWhiteSpace(MensajeInicio))
                    ComunicacionHUD.Actual.Encolar("Enlace", MensajeInicio);
            }

            Transcurrido += Time.deltaTime;
            if (HUD.Actual != null) HUD.Actual.SetReloj(Restante, SegundosHastaAscendido);
            if (!AscendidoAparecio && Transcurrido >= SegundosHastaAscendido) Aparecer();
        }

        private void Aparecer()
        {
            AscendidoAparecio = true;
            if (DirectorIA.Actual != null) DirectorIA.Actual.PausarPorJefe(true);
            if (PrefabAscendido == null) { Debug.LogWarning("RelojPartida: falta el prefab del Ascendido"); return; }
            Vector3 punto = PuntoAparicion != null ? PuntoAparicion.position : Vector3.zero;
            if (NavMesh.SamplePosition(punto, out var hit, 4f, NavMesh.AllAreas)) punto = hit.position;
            Quaternion rot = PuntoAparicion != null ? PuntoAparicion.rotation : Quaternion.identity;
            Instantiate(PrefabAscendido, punto, rot);
            if (HUD.Actual != null) HUD.Actual.MostrarEnlace(MensajeAparicion, 7f);
        }

        private void AlDerrotarAscendido(Ascendido a) => StartCoroutine(Victoria());

        private IEnumerator Victoria()
        {
            var jefe = JefeHUD.Actual;
            if (jefe != null) yield return jefe.FundirANegro(FundidoVictoria);
            bool niUnoMas = CadenaIssac.Completa;
            if (FinPartida.Actual != null) FinPartida.Actual.MostrarVictoria(niUnoMas, niUnoMas ? MensajeNiUnoMas : MensajeVictoria);
        }

        public static string Formato(float segundos)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(segundos));
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
