using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // Interacción con E fuera de los generadores (GDD: Controles: «la interacción con objetos utiliza E y muestra una
    // indicación cuando hay una acción disponible»):
    // - Registros: pulsar E junto a uno lo recupera.
    // - Terminal de Issac: mantener E prepara la copia, con su avance en la barra de la indicación. Recibir daño la
    //   interrumpe como la reparación; el avance se conserva.
    // Los generadores tienen prioridad: si InteraccionGenerador tiene uno al alcance, este componente no hace nada.
    [DefaultExecutionOrder(10)]       // después de InteraccionGenerador, que oculta la indicación si no tiene generador
    [RequireComponent(typeof(PlayerController))]
    public class InteraccionObjetos : MonoBehaviour
    {
        private InputAction _accion;
        private InteraccionGenerador _generadores;
        private bool _mostrando, _esperaSoltar;

        private void Awake()
        {
            _generadores = GetComponent<InteraccionGenerador>();
            var vida = GetComponent<Health>();
            if (vida != null) vida.Damaged += (dano, _) => { if (dano > 0f) _esperaSoltar = true; };
        }

        private void Start() => _accion = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;

        private void Update()
        {
            var hud = HUD.Actual;
            if (Juego.EntradaBloqueada || hud == null) return;
            if (_generadores != null && _generadores.Actual != null) { _mostrando = false; return; }

            bool pulsada = _accion != null ? _accion.IsPressed() : Keyboard.current != null && Keyboard.current.eKey.isPressed;
            bool recienPulsada = _accion != null ? _accion.WasPressedThisFrame() : Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            if (!pulsada) _esperaSoltar = false;

            var registro = RegistroCercano();
            if (registro != null)
            {
                Mostrar(hud, "Recuperar registro", 0f);
                if (recienPulsada) registro.Recuperar();
                return;
            }

            var terminal = CadenaIssac.Actual != null ? CadenaIssac.Actual.Terminal : null;
            if (terminal != null && terminal.Activa && terminal.ZonaInteraccion.Contains(transform.position))
            {
                if (!terminal.ConEnergia)
                {
                    var g = terminal.Generador;
                    Mostrar(hud, $"Sin energía · Repara el {(string.IsNullOrEmpty(g.Nombre) ? g.name : g.Nombre)}", terminal.Fraccion);
                    return;
                }
                if (pulsada && !_esperaSoltar && terminal.Avanzar(Time.deltaTime)) _esperaSoltar = true;
                Mostrar(hud, _esperaSoltar && pulsada ? "Preparación interrumpida" : "Mantén para preparar la copia", terminal.Fraccion);
                return;
            }

            if (_mostrando) { hud.OcultarInteraccion(); _mostrando = false; }
        }

        private void Mostrar(HUD hud, string texto, float progreso)
        {
            hud.MostrarInteraccion(texto, progreso);
            _mostrando = true;
        }

        private Registro RegistroCercano()
        {
            Registro mejor = null;
            float min = float.PositiveInfinity;
            foreach (var r in Registro.Todos)
            {
                if (r.EstaRecuperado) continue;
                Vector3 d = r.transform.position - transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m <= r.Radio && m < min) { min = m; mejor = r; }
            }
            return mejor;
        }
    }
}
