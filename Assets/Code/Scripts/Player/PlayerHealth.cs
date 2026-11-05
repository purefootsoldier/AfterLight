using UnityEngine;

namespace AfterLight
{
    // Une la vida del soldado con la interfaz: la barra de vida del HUD y el Game Over «Operativo caído».
    [RequireComponent(typeof(Health))]
    public class PlayerHealth : MonoBehaviour
    {
        public Health Health { get; private set; }

        private void Awake()
        {
            Health = GetComponent<Health>();
            Health.Damaged += (_, __) => ActualizarHUD();
            Health.Died += AlMorir;
        }

        // Se escribe también en VidaActual/VidaMaxima del HUD: así su Start (que aplica los «valores de prueba») pinta la
        // vida real aunque corra después de este.
        private void Start() => ActualizarHUD();

        private void ActualizarHUD()
        {
            var hud = HUD.Actual;
            if (hud == null) return;
            hud.VidaActual = Mathf.CeilToInt(Health.Current);
            hud.VidaMaxima = Mathf.CeilToInt(Health.MaxHealth);
            hud.SetVida(hud.VidaActual, hud.VidaMaxima);
        }

        private void AlMorir()
        {
            if (FinPartida.Actual != null) FinPartida.Actual.MostrarGameOver();
            else Juego.Terminar();
        }
    }
}
