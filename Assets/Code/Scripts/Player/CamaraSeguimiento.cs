using UnityEngine;

namespace AfterLight
{
    // Cámara cenital inclinada que sigue al jugador. El desplazamiento por defecto es el encuadre de SampleScene
    // (4.75 m por encima, 1.23 m por detrás, mirando 66° hacia abajo).
    public class CamaraSeguimiento : MonoBehaviour
    {
        public Transform Objetivo;
        public Vector3 Desplazamiento = new Vector3(0f, 4.75f, -1.23f);
        [Tooltip("Cuanto más alto, más rápido alcanza al jugador")] public float Suavizado = 10f;
        [Tooltip("Segundos que dura una sacudida")] public float DuracionSacudida = 0.25f;

        private float _sacudida, _sacudidaHasta;

        // Sacudida breve (al recibir daño). La intensidad son metros de desplazamiento máximo.
        public void Sacudir(float intensidad)
        {
            _sacudida = Mathf.Max(_sacudida * Mathf.Clamp01((_sacudidaHasta - Time.time) / DuracionSacudida), intensidad);
            _sacudidaHasta = Time.time + DuracionSacudida;
        }

        private void Start()
        {
            if (Objetivo != null) transform.position = Objetivo.position + Desplazamiento;
        }

        private void LateUpdate()
        {
            if (Objetivo == null) return;
            Vector3 destino = Objetivo.position + Desplazamiento;
            transform.position = Vector3.Lerp(transform.position, destino, 1f - Mathf.Exp(-Suavizado * Time.unscaledDeltaTime));
            // La sacudida usa el tiempo de juego: con la pausa se congela y no se mueve la cámara.
            float resto = (_sacudidaHasta - Time.time) / DuracionSacudida;
            if (resto > 0f && Time.timeScale > 0f)
            {
                Vector2 r = Random.insideUnitCircle * _sacudida * resto;
                transform.position += transform.right * r.x + transform.up * r.y;
            }
        }
    }
}
