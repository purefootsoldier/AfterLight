using UnityEngine;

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

        public bool JugadorEnZona { get; private set; }

        private Generador _generador;
        private Transform _jugadorCache;
        private Health _vidaJugador;
        private float _siguienteBusqueda;

        protected override bool DejaGeneradorAlSerHerida => false;

        protected override void DecidirObjetivo()
        {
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

        private void OnDrawGizmos()
        {
            Gizmos.color = JugadorEnZona ? new Color(1f, 0.2f, 0.2f, 0.9f) : new Color(1f, 0.55f, 0.1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, RadioPeligro);
        }
    }
}
