using System.Collections.Generic;
using UnityEngine;

namespace AfterLight
{
    // Efecto debilitante de la linterna (GDD: los enemigos iluminados reciben +25 % de daño y la debilidad persiste 0.5 s
    // al salir del haz). Cada fotograma marca como iluminadas las entidades con Health dentro del cono y a la vista.
    // Valores a escala del prototipo (AfterLight_Stats.xlsx, hoja del prototipo: 8 m y 60°). La batería todavía no
    // existe, así que la linterna está siempre encendida. Las cartas CAR-008 a CAR-011 cambian estos valores, y el
    // alcance y la apertura también agrandan la luz visible.
    public class FlashlightSystem : MonoBehaviour
    {
        [Tooltip("Luz focal del soldado (hijo «Linterna»)")] public Light Luz;
        [Tooltip("Metros")] public float Range = 8f;
        [Tooltip("Apertura total del haz, en grados")] public float BeamAngle = 60f;
        [Tooltip("Daño extra que reciben las entidades iluminadas (0.25 = +25 %)")] public float DamageBonus = 0.25f;
        [Tooltip("Segundos de debilidad después de salir del haz")] public float WeaknessPersistence = 0.5f;

        private float _rangoBase, _anguloBase, _luzRangoBase, _luzAnguloBase;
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
            if (Luz != null) { _luzRangoBase = Luz.range; _luzAnguloBase = Luz.spotAngle; }
        }

        // La luz visible crece lo mismo que el área de efecto.
        public void AplicarMejoras(float extraAlcance, float extraApertura)
        {
            Range = _rangoBase + extraAlcance;
            BeamAngle = _anguloBase + extraApertura;
            if (Luz == null) return;
            Luz.range = _luzRangoBase + extraAlcance;
            Luz.spotAngle = Mathf.Min(179f, _luzAnguloBase + extraApertura);
        }

        private void Update()
        {
            if (Juego.EntradaBloqueada || (Luz != null && !Luz.enabled)) return;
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
