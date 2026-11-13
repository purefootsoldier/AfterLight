using UnityEngine;
using UnityEngine.AI;

namespace AfterLight
{
    // Quimera: Vimer pesado cuya prioridad son los generadores (GDD: Contenido > Enemigos y NPC > Quimera).
    // - Va hacia su generador objetivo (el operativo más cercano) y, al alcanzarlo, lo golpea hasta destruirlo; luego
    //   busca el siguiente.
    // - Su zona de peligro es una esfera de RadioPeligro centrada en ella que se mueve con ella. Si el soldado entra,
    //   deja lo que hace con el generador y lo ataca; en cuanto sale, deja de perseguirlo y vuelve a su generador
    //   (camina hacia él o sigue golpeándolo, según la distancia). Un golpe empezado se termina antes de cambiar.
    // - Recibir disparos no la distrae del generador: solo la zona de peligro decide.
    // - Si no queda ningún generador operativo, se comporta como una Cáscara lenta y busca al soldado.
    // - Evasión lateral (GDD: Reglas de evasión): al recibir luz, con la habilidad lista y sin estar atacando, se desplaza
    //   rápido hacia un costado para salir del cono. Prueba un lado al azar y, si está bloqueado, el otro; si los dos lo
    //   están, sigue con lo suyo y no gasta la habilidad. No atraviesa paredes ni obstáculos (se mueve por el NavMesh), no
    //   es invulnerable y la recarga se detiene con la pausa. No interrumpe un golpe empezado.
    // Hereda de la Cáscara la máquina de estados, el golpe con preparación visible, el sonido, el destello, la debilidad
    // por la linterna, la muerte y el aviso Cascara.Eliminada (cristales y racha). Los valores son propuestas.
    public class Quimera : Cascara
    {
        [Header("Quimera")]
        [Tooltip("Propuesta: metros de la zona de peligro. Si el soldado entra, deja el generador y lo ataca")]
        public float RadioPeligro = 6f;
        [Tooltip("Metros de más que tiene que alejarse el soldado para que vuelva al generador (evita que dude en el borde)")]
        public float MargenSalida = 0.5f;
        [Tooltip("Segundos entre búsquedas de un generador operativo cuando no tiene ninguno")]
        public float IntervaloBusquedaGenerador = 1f;

        [Header("Evasión lateral")]
        [Tooltip("Metros que se desplaza hacia el costado")] public float DistanciaEvasion = 3f;
        [Tooltip("Segundos que dura el desplazamiento")] public float DuracionEvasion = 0.35f;
        [Tooltip("Segundos de recarga desde que evade")] public float RecargaEvasion = 6f;

        public bool Evadiendo => _evasionHasta > Time.time;
        protected override bool MovimientoPropio => Evadiendo;
        private float _evasionHasta = -1f, _evasionLista;
        private Vector3 _direccionEvasion;

        public bool JugadorEnZona { get; private set; }

        private Generador _generador;
        private Transform _jugadorCache;
        private Health _vidaJugador;
        private float _siguienteBusqueda;

        protected override bool DejaGeneradorAlSerHerida => false;

        protected override void DecidirObjetivo()
        {
            if (ActualizarEvasion()) return;
            // Zona de peligro: esfera alrededor de la Quimera. Con el soldado dentro va a por él.
            var jugador = Jugador;
            if (jugador != _jugadorCache) { _jugadorCache = jugador; _vidaJugador = jugador != null ? jugador.GetComponentInParent<Health>() : null; }
            bool vivo = jugador != null && (_vidaJugador == null || !_vidaJugador.IsDead);
            if (vivo)
            {
                float d = Vector3.Distance(transform.position, jugador.position);
                JugadorEnZona = d <= (JugadorEnZona ? RadioPeligro + MargenSalida : RadioPeligro);
            }
            else JugadorEnZona = false;

            if (EnAtaque) return;

            if (JugadorEnZona)
            {
                if (ObjetivoGenerador != null || Objetivo != jugador) VolverAlJugador();
                if (Estado != EstadoCascara.Perseguir) Cambiar(EstadoCascara.Perseguir);
                return;
            }

            // Fuera de la zona: su generador (si sigue operativo) o el operativo más cercano.
            // El director la puede haber mandado contra un generador concreto: lo toma como suyo.
            if (_generador == null && ObjetivoGenerador != null && ObjetivoGenerador.Operativo) _generador = ObjetivoGenerador;
            if (_generador == null || !_generador.Operativo)
            {
                _generador = null;
                if (Time.time >= _siguienteBusqueda)
                {
                    _siguienteBusqueda = Time.time + IntervaloBusquedaGenerador;
                    _generador = Generador.MasCercanoOperativo(transform.position);
                }
            }

            if (_generador != null)
            {
                if (ObjetivoGenerador != _generador)
                {
                    AtacarGenerador(_generador);
                    if (Estado != EstadoCascara.Perseguir) Cambiar(EstadoCascara.Perseguir);
                }
            }
            else if (ObjetivoGenerador != null)
            {
                // Ya no hay generadores operativos: busca al soldado.
                VolverAlJugador();
                if (Acechar && jugador != null) Alertar(jugador.position);
            }
        }

        // Devuelve true mientras esquiva (ese fotograma no decide nada más). Time.time no avanza en pausa: la recarga
        // tampoco.
        private bool ActualizarEvasion()
        {
            var agente = Agente;
            if (agente == null || !agente.enabled || !agente.isOnNavMesh) return false;
            if (Evadiendo)
            {
                agente.Move(_direccionEvasion * (DistanciaEvasion / Mathf.Max(DuracionEvasion, 0.01f)) * Time.deltaTime);
                if (!Evadiendo) agente.isStopped = false;
                return true;
            }
            if (agente.isStopped && Estado == EstadoCascara.Perseguir) agente.isStopped = false;   // acaba de terminar
            if (EnAtaque || Health == null || !Health.Iluminada || Time.time < _evasionLista) return false;

            // Hacia un costado respecto a la línea entre el soldado (la luz) y la Quimera.
            Vector3 desdeLuz = Jugador != null ? transform.position - Jugador.position : transform.forward;
            desdeLuz.y = 0f;
            if (desdeLuz.sqrMagnitude < 1e-4f) desdeLuz = transform.forward;
            Vector3 lado = Vector3.Cross(Vector3.up, desdeLuz.normalized);
            if (Random.value < 0.5f) lado = -lado;
            if (!LadoLibre(lado))
            {
                lado = -lado;
                if (!LadoLibre(lado)) return false;          // los dos bloqueados: comportamiento normal, sin gastarla
            }
            _direccionEvasion = lado;
            _evasionHasta = Time.time + DuracionEvasion;
            _evasionLista = Time.time + RecargaEvasion;
            agente.isStopped = true;
            agente.velocity = Vector3.zero;
            return true;
        }

        private bool LadoLibre(Vector3 lado)
        {
            Vector3 desde = transform.position;
            return !NavMesh.Raycast(desde, desde + lado * DistanciaEvasion, out _, NavMesh.AllAreas);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = JugadorEnZona ? new Color(1f, 0.2f, 0.2f, 0.9f) : new Color(1f, 0.55f, 0.1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, RadioPeligro);
        }
    }
}
