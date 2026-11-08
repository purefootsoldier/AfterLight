using UnityEngine;

namespace AfterLight
{
    // Vida del soldado: la une con la interfaz (barra de vida del HUD y Game Over «Operativo caído») y la regenera.
    // Regeneración natural (GDD: Mecánicas y Economía y Recursos; AfterLight_Stats.xlsx > Supervivencia): tras
    // EsperaRegeneracion segundos sin recibir daño recupera RegeneracionPorSegundo PV/s hasta el máximo. Un golpe
    // nuevo reinicia la espera. Con la partida detenida no avanza (cuenta con Time.time).
    [RequireComponent(typeof(Health))]
    public class PlayerHealth : MonoBehaviour
    {
        [Tooltip("Segundos sin recibir daño antes de empezar a regenerar (propuesta del GDD: 5)")]
        public float EsperaRegeneracion = 5f;
        [Tooltip("PV que recupera por segundo (propuesta del GDD: 2)")]
        public float RegeneracionPorSegundo = 2f;
        [Tooltip("Al recibir un golpe (GDD: avisa que el soldado perdió salud)")]
        public GrupoSonido SonidoDano = new GrupoSonido();
        [Tooltip("Segundos mínimos entre dos sonidos de daño: varios golpes juntos no se amontonan")]
        public float SeparacionSonidoDano = 0.35f;

        public Health Health { get; private set; }
        // Está recuperando vida ahora mismo (el HUD pinta la barra en rosa claro).
        public bool Regenerando { get; private set; }

        private float _ultimoDano = float.NegativeInfinity;
        private float _ultimoSonido = float.NegativeInfinity;
        private AudioSource _fuente;

        private void Awake()
        {
            Health = GetComponent<Health>();
            _fuente = gameObject.AddComponent<AudioSource>();
            _fuente.playOnAwake = false;
            Health.Damaged += (dano, _) =>
            {
                if (dano > 0f) _ultimoDano = Time.time;
                if (dano > 0f && Time.time - _ultimoSonido >= SeparacionSonidoDano)
                {
                    _ultimoSonido = Time.time;
                    Sonido.Reproducir(_fuente, SonidoDano);
                }
                ActualizarHUD();
            };
            Health.Died += AlMorir;
        }

        // Se escribe también en VidaActual/VidaMaxima del HUD: así su Start (que aplica los «valores de prueba») pinta la
        // vida real aunque corra después de este.
        private void Start() => ActualizarHUD();

        private void Update()
        {
            Regenerando = !Juego.EntradaBloqueada && !Health.IsDead && Health.Current < Health.MaxHealth
                          && RegeneracionPorSegundo > 0f && Time.time - _ultimoDano >= EsperaRegeneracion;
            if (Regenerando) Health.Heal(RegeneracionPorSegundo * Time.deltaTime);
        }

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
