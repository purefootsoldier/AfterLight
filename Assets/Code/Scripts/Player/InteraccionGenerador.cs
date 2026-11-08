using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // Reparación de generadores por el soldado (GDD: Mecánica 03, tecla E). Junto al panel de un generador que lo
    // necesita aparece «E Mantén para reparar» con su avance; mientras se mantiene E suma VelocidadReparacion puntos
    // por segundo (10 base, + CAR-019). Si el soldado recibe daño la reparación se interrumpe y hay que volver a pulsar E;
    // el progreso se conserva. Al dejarlo operativo cura CuracionAlRestaurar PV (CAR-021).
    // Si el generador está en enfriamiento (Generador.EnfriamientoReparacion) el aviso dice cuánto falta y E no hace nada.
    [RequireComponent(typeof(PlayerController))]
    public class InteraccionGenerador : MonoBehaviour
    {
        [Tooltip("Puntos de reparación por segundo")] public float VelocidadReparacion = 10f;
        [Tooltip("PV que cura al dejar operativo un generador (CAR-021)")] public float CuracionAlRestaurar;
        [Tooltip("Metros de margen alrededor de la zona del panel del generador")] public float Margen = 0.8f;

        public Generador Actual { get; private set; }
        public bool Reparando { get; private set; }

        private InputAction _accion;
        private Health _vida;
        private bool _esperaSoltar;

        private void Awake()
        {
            _vida = GetComponent<Health>();
            if (_vida != null) _vida.Damaged += (dano, _) => { if (dano > 0f) _esperaSoltar = true; };
        }

        private void Start() => _accion = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;

        private void Update()
        {
            var hud = HUD.Actual;
            if (Juego.EntradaBloqueada) { Reparando = false; return; }

            Actual = Buscar();
            bool pulsada = _accion != null ? _accion.IsPressed() : Keyboard.current != null && Keyboard.current.eKey.isPressed;
            if (!pulsada) _esperaSoltar = false;
            Reparando = Actual != null && pulsada && !_esperaSoltar && !Actual.EnEnfriamiento;

            if (Reparando && Actual.Reparar(VelocidadReparacion * Time.deltaTime))
            {
                if (CuracionAlRestaurar > 0f && _vida != null) _vida.Heal(CuracionAlRestaurar);
                _esperaSoltar = true;             // terminada: no sigue «reparando» la integridad recién llena
            }

            if (hud == null) return;
            if (Actual == null) { hud.OcultarInteraccion(); return; }
            if (Actual.EnEnfriamiento)
            {
                hud.MostrarInteraccion($"Disponible en {Mathf.CeilToInt(Actual.EnfriamientoRestante)} s", Actual.FraccionEnfriamiento);
                return;
            }
            string texto = _esperaSoltar && pulsada ? "Reparación interrumpida" : Actual.Operativo ? "Mantén para restaurar" : "Mantén para reparar";
            hud.MostrarInteraccion(texto, Actual.Fraccion);
        }

        private Generador Buscar()
        {
            Generador mejor = null;
            float min = float.PositiveInfinity;
            foreach (var g in Generador.Todos)
            {
                if (!g.NecesitaReparacion && !g.EnEnfriamiento) continue;     // en enfriamiento avisa cuánto falta
                var zona = g.ZonaInteraccion;
                zona.Expand(new Vector3(Margen * 2f, 2f, Margen * 2f));
                if (!zona.Contains(transform.position)) continue;
                float d = (zona.center - transform.position).sqrMagnitude;
                if (d < min) { min = d; mejor = g; }
            }
            return mejor;
        }

        private void OnDisable()
        {
            if (HUD.Actual != null) HUD.Actual.OcultarInteraccion();
        }
    }
}
