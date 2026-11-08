using System.Collections.Generic;
using UnityEngine;

namespace AfterLight
{
    // Linterna (GDD: Mecánicas > Linterna y batería; Entornos > Iluminación). Siempre encendida y orientada con el apuntado.
    // - Efecto: las entidades con Health dentro del cono y a la vista quedan debilitadas (+25 % de daño) mientras las
    //   ilumina y 0.5 s después de salir del haz.
    // - Alcance y apertura base: 8 m y 60° (AfterLight_Stats.xlsx). Se suman las cartas CAR-008 a CAR-011 y, como propone
    //   el GDD, 1 m y 5° por cada generador operativo.
    // - La luz visible sigue al área de efecto: crece lo mismo que el alcance y la apertura. Su centro intenso (ángulo
    //   interior) es exactamente la apertura del efecto; el resto del cono de la luz es un halo tenue que llega al suelo
    //   junto al arma, así el haz nace en el cañón aunque vaya inclinado hacia delante.
    // - Sin carga (BatterySystem) deja de debilitar, pero sigue proyectando un poco de luz.
    public class FlashlightSystem : MonoBehaviour
    {
        [Tooltip("Luz focal del soldado (hijo «Linterna»)")] public Light Luz;
        [Tooltip("Metros")] public float Range = 8f;
        [Tooltip("Apertura total del haz, en grados")] public float BeamAngle = 60f;
        [Tooltip("Daño extra que reciben las entidades iluminadas (0.25 = +25 %)")] public float DamageBonus = 0.25f;
        [Tooltip("Segundos de debilidad después de salir del haz")] public float WeaknessPersistence = 0.5f;

        [Header("Generadores (propuesta del GDD)")]
        [Tooltip("Metros de alcance que suma cada generador operativo")] public float AlcancePorGenerador = 1f;
        [Tooltip("Grados de apertura que suma cada generador operativo")] public float AperturaPorGenerador = 5f;

        [Header("Sin carga")]
        [Tooltip("Fracción de la intensidad que conserva la luz con la batería vacía")]
        [Range(0f, 1f)] public float IntensidadSinCarga = 0.15f;
        [Tooltip("Fracción del alcance de la luz con la batería vacía")]
        [Range(0f, 1f)] public float AlcanceSinCarga = 0.5f;

        // Lo pone BatterySystem: con la batería vacía la luz se queda tenue y no debilita.
        public bool SinCarga { get; set; }

        private float _rangoBase, _anguloBase, _luzRangoBase, _luzAnguloBase, _luzIntensidadBase;
        private float _extraAlcance, _extraApertura;
        private bool _listo;      // valores base guardados (Awake)
        private readonly Collider[] _cercanos = new Collider[48];
        private readonly HashSet<Health> _vistas = new HashSet<Health>();
        private Health _propia;

        private void Awake()
        {
            if (Luz == null)
            {
                var t = transform.Find("Linterna");
                if (t != null) Luz = t.GetComponent<Light>();
            }
            _propia = GetComponent<Health>();
            _rangoBase = Range; _anguloBase = BeamAngle;
            if (Luz != null)
            {
                _luzRangoBase = Luz.range; _luzAnguloBase = Luz.spotAngle;
                _luzIntensidadBase = Luz.intensity;
            }
            _listo = true;
        }

        // Cartas de la linterna (UpgradeSystem): alcance y apertura que se suman a la base.
        public void AplicarMejoras(float extraAlcance, float extraApertura)
        {
            _extraAlcance = extraAlcance;
            _extraApertura = extraApertura;
            Recalcular();
        }

        private void Recalcular()
        {
            if (!_listo) return;
            int generadores = 0;
            foreach (var g in Generador.Todos) if (g != null && g.Operativo) generadores++;
            float alcance = _extraAlcance + generadores * AlcancePorGenerador;
            float apertura = _extraApertura + generadores * AperturaPorGenerador;
            Range = _rangoBase + alcance;
            BeamAngle = _anguloBase + apertura;
            if (Luz == null) return;
            Luz.enabled = true;
            float halo = Mathf.Max(0f, _luzAnguloBase - _anguloBase);      // grados de halo alrededor del efecto
            Luz.spotAngle = Mathf.Min(179f, BeamAngle + halo);
            Luz.innerSpotAngle = Mathf.Min(Luz.spotAngle, BeamAngle);
            Luz.range = (_luzRangoBase + alcance) * (SinCarga ? AlcanceSinCarga : 1f);
            Luz.intensity = _luzIntensidadBase * (SinCarga ? IntensidadSinCarga : 1f);
        }

        private void Update()
        {
            Recalcular();
            if (Juego.EntradaBloqueada || SinCarga) return;
            Vector3 origen = Luz != null ? Luz.transform.position : transform.position + Vector3.up * 1.3f;
            Vector3 frente = transform.forward;      // la linterna apunta hacia donde mira el soldado, en horizontal
            frente.y = 0f; frente.Normalize();

            _vistas.Clear();
            int n = Physics.OverlapSphereNonAlloc(transform.position, Range, _cercanos, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var vida = _cercanos[i].GetComponentInParent<Health>();
                if (vida == null || vida == _propia || vida.IsDead || !_vistas.Add(vida)) continue;
                Vector3 centro = _cercanos[i].bounds.center;
                Vector3 hacia = centro - transform.position; hacia.y = 0f;
                if (hacia.magnitude > Range || Vector3.Angle(frente, hacia) > BeamAngle * 0.5f) continue;
                if (Tapado(origen, centro, vida.transform)) continue;
                vida.Iluminar(DamageBonus, WeaknessPersistence);
            }
        }

        private bool Tapado(Vector3 desde, Vector3 hasta, Transform objetivo)
        {
            Vector3 d = hasta - desde;
            float dist = d.magnitude;
            if (dist < 1e-3f) return false;
            return Physics.Raycast(desde, d / dist, out var hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   && !hit.collider.transform.IsChildOf(objetivo) && !hit.collider.transform.IsChildOf(transform);
        }
    }
}
