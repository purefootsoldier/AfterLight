using UnityEngine;

namespace AfterLight
{
    // Batería de la linterna (GDD: Economía y Recursos; AfterLight_Stats.xlsx > Batería).
    // - Capacidad 100. La linterna, siempre encendida, gasta 0.5/s (200 s con la batería llena).
    // - Se recarga solo cerca de un generador operativo (su radio y velocidad de recarga).
    // - Vacía, la linterna deja de debilitar pero sigue proyectando un poco de luz (GDD), y empieza un margen de 5 s:
    //   si sigue vacía, Game Over «Sin luz».
    //   Recuperar algo de carga cancela y reinicia ese margen.
    // Las cartas CAR-004, CAR-005 y CAR-007 cambian capacidad, consumo y margen (UpgradeSystem).
    public class BatterySystem : MonoBehaviour
    {
        [Tooltip("Energía máxima")] public float Capacity = 100f;
        [Tooltip("Energía por segundo con la linterna encendida")] public float Consumption = 0.5f;
        [Tooltip("Segundos con la batería vacía antes de la derrota")] public float EmptyGrace = 5f;
        public FlashlightSystem Linterna;

        public float Charge { get; private set; }
        public float Fraction => Capacity > 0f ? Charge / Capacity : 0f;
        public bool Empty => Charge <= 0f;
        public bool Recharging { get; private set; }
        public float ConsumptionMultiplier { get; set; } = 1f;     // CAR-005
        // Segundos que quedan del margen con la batería vacía antes de «Sin luz»; -1 si no está vacía.
        public float GraceRemaining => _vaciaDesde >= 0f ? Mathf.Max(0f, EmptyGrace - (Time.time - _vaciaDesde)) : -1f;

        private float _vaciaDesde = -1f;

        private void Awake()
        {
            if (Linterna == null) Linterna = GetComponent<FlashlightSystem>();
            Charge = Capacity;
        }

        // CAR-004: más capacidad sin rellenar la batería.
        public void SetCapacity(float capacidad)
        {
            Capacity = Mathf.Max(1f, capacidad);
            Charge = Mathf.Min(Charge, Capacity);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!Juego.EntradaBloqueada && dt > 0f)
            {
                var generador = GeneradorCercano();
                Recharging = generador != null && Charge < Capacity;
                if (generador != null) Charge = Mathf.Min(Capacity, Charge + generador.VelocidadRecarga * dt);
                else Charge = Mathf.Max(0f, Charge - Consumption * ConsumptionMultiplier * dt);

                if (Empty)
                {
                    if (_vaciaDesde < 0f) _vaciaDesde = Time.time;
                    if (Time.time - _vaciaDesde >= EmptyGrace) SinLuz();
                }
                else _vaciaDesde = -1f;
            }
            if (Linterna != null) Linterna.SinCarga = Empty;
            ActualizarHUD();
        }

        private Generador GeneradorCercano()
        {
            foreach (var g in Generador.Todos)
            {
                if (!g.Operativo) continue;
                Vector3 d = g.transform.position - transform.position; d.y = 0f;
                if (d.magnitude <= g.RadioRecarga) return g;
            }
            return null;
        }

        private void SinLuz()
        {
            _vaciaDesde = -1f;
            if (FinPartida.Actual != null) FinPartida.Actual.MostrarGameOver(true);
            else Juego.Terminar();
        }

        private void ActualizarHUD()
        {
            var hud = HUD.Actual;
            if (hud == null) return;
            int pct = Mathf.CeilToInt(Fraction * 100f - 0.001f);
            hud.BateriaPorcentaje = pct;          // también en los «valores de prueba»: el Start del HUD los pinta
            hud.SetBateria(pct);
            hud.SetBateriaEstado(Recharging, Empty ? GraceRemaining : -1f);
        }
    }
}
