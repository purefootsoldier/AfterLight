using UnityEngine;

namespace AfterLight
{
    // Terminal de comunicaciones de la petición «Fuera de su alcance» (GDD: Misiones y Desafíos > Cadena opcional de Issac).
    // Solo responde cuando Issac la ha pedido (CadenaIssac). Necesita su generador operativo: si está averiado o destruido,
    // el aviso pide repararlo. Preparar la copia se hace manteniendo E durante SegundosPreparacion; si se suelta, se recibe
    // daño o el generador se cae, el avance se conserva y basta con volver a mantener E. Una vez preparada, el progreso no
    // se pierde aunque vuelvan a destruir el generador.
    public class TerminalIssac : MonoBehaviour
    {
        [Tooltip("Generador que la alimenta")] public Generador Generador;
        [Tooltip("Propuesta: segundos manteniendo E")] public float SegundosPreparacion = 6f;
        [Tooltip("Zona en la que se puede usar. Vacío = el hijo con «Interaccion» en el nombre")] public Collider Zona;
        [Tooltip("Metros de margen alrededor de la zona")] public float Margen = 0.6f;
        [Tooltip("Luz de la pantalla: se enciende cuando hay energía y la petición está activa")] public Light LuzPantalla;

        public float Progreso { get; private set; }
        public bool Completada { get; private set; }
        public bool Activa => CadenaIssac.Actual != null && CadenaIssac.Actual.Etapa == EtapaIssac.FueraDeSuAlcance && !Completada;
        public bool ConEnergia => Generador == null || Generador.Operativo;
        public float Fraccion => SegundosPreparacion > 0f ? Progreso / SegundosPreparacion : 1f;

        public Bounds ZonaInteraccion
        {
            get
            {
                var b = Zona != null ? Zona.bounds : new Bounds(transform.position + transform.forward * 0.8f, new Vector3(1.4f, 2f, 1.2f));
                b.Expand(new Vector3(Margen * 2f, 2f, Margen * 2f));
                return b;
            }
        }

        private void Awake()
        {
            if (Zona != null) return;
            foreach (var c in GetComponentsInChildren<Collider>())
                if (c.name.Contains("Interaccion")) { Zona = c; return; }
            foreach (var c in GetComponentsInChildren<Collider>())
                if (c.isTrigger) { Zona = c; return; }
        }

        private void Update()
        {
            if (LuzPantalla != null) LuzPantalla.enabled = Activa && ConEnergia;
        }

        // Devuelve true el fotograma en que queda preparada.
        public bool Avanzar(float segundos)
        {
            if (!Activa || !ConEnergia) return false;
            Progreso = Mathf.Min(SegundosPreparacion, Progreso + segundos);
            if (Progreso < SegundosPreparacion) return false;
            Completada = true;
            if (CadenaIssac.Actual != null) CadenaIssac.Actual.TerminalPreparada();
            return true;
        }
    }
}
