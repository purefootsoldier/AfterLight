using UnityEngine;

namespace AfterLight
{
    // Cristal violeta que sueltan los enemigos (GDD: Objetos y Coleccionables > Cristal). Flota y gira; cuando el
    // soldado entra en el radio de recolección vuela hacia él y suma al contador de nivel. Desaparece a los 20 s si
    // nadie lo recoge y parpadea en sus últimos 5 s. Con la partida detenida no avanza (usa Time.deltaTime).
    public class Cristal : MonoBehaviour
    {
        public int Valor = 1;
        [Tooltip("Segundos antes de desaparecer")] public float Vida = 20f;
        [Tooltip("Segundos finales en los que parpadea")] public float Parpadeo = 5f;
        [Tooltip("Velocidad (m/s) con la que vuela hacia el soldado")] public float VelocidadAtraccion = 9f;
        public Transform Visual;

        private float _edad;
        private bool _atraido;
        private Transform _jugador;
        private Renderer[] _renderers;
        private Light _luz;
        private float _fase;

        private void Start()
        {
            var p = ProgressionSystem.Actual;
            if (p != null) _jugador = p.transform;
            if (Visual == null && transform.childCount > 0) Visual = transform.GetChild(0);
            _renderers = GetComponentsInChildren<Renderer>();
            _luz = GetComponentInChildren<Light>();
            _fase = Random.value * 10f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _edad += dt;
            if (!_atraido && _edad >= Vida) { Destroy(gameObject); return; }

            if (Visual != null)
            {
                Visual.localPosition = new Vector3(0f, 0.45f + Mathf.Sin((_edad + _fase) * 2.5f) * 0.08f, 0f);
                Visual.Rotate(Vector3.up, 90f * dt, Space.World);
            }

            bool visible = _atraido || _edad < Vida - Parpadeo || Mathf.Repeat(_edad * 6f, 1f) < 0.6f;
            foreach (var r in _renderers) r.enabled = visible;
            if (_luz) _luz.enabled = visible;

            var p = ProgressionSystem.Actual;
            if (_jugador == null || p == null) return;
            Vector3 destino = _jugador.position + Vector3.up * 0.6f;
            Vector3 hacia = destino - transform.position;
            Vector3 plano = new Vector3(hacia.x, 0f, hacia.z);
            if (!_atraido && plano.magnitude <= p.Radio) _atraido = true;
            if (!_atraido) return;

            float paso = VelocidadAtraccion * dt;
            if (hacia.magnitude <= Mathf.Max(paso, 0.35f))
            {
                p.SumarCristales(Valor);
                Destroy(gameObject);
                return;
            }
            transform.position += hacia.normalized * paso;
        }
    }
}
