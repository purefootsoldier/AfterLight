using UnityEngine;

namespace AfterLight
{
    // Uno de los cuatro brazos suspendidos del Ascendido (GDD: Enemigos y NPC > Ascendido: «los brazos son entidades
    // separadas vinculadas al jefe»). No recibe daño ni bloquea las balas (no tiene colisionadores): el cuerpo lo mueve
    // pieza a pieza durante sus ataques y, en reposo, lo deja flotando junto a su anclaje cerca de los hombros.
    // El objeto es la base del brazo; su eje +Z apunta hacia la punta. Para poner el modelo definitivo basta con
    // sustituir el hijo «Modelo» por la malla del brazo con la misma orientación y ajustar Largo.
    public class AscendidoBrazo : MonoBehaviour
    {
        [Tooltip("Punto de reposo del brazo, hijo del cuerpo del Ascendido")] public Transform Ancla;
        [Tooltip("Metros de la base a la punta")] public float Largo = 2.2f;
        [Tooltip("Amplitud (m) del balanceo en reposo")] public float Balanceo = 0.12f;
        [Tooltip("Desfase del balanceo, para que los cuatro no se muevan a la vez")] public float Desfase;

        public Vector3 Punta => transform.position + transform.forward * Largo;

        private Vector3 _escalaInicial;

        private void Awake() => _escalaInicial = transform.localScale;

        // Coloca el brazo de golpe (los ataques calculan la pose de cada fotograma).
        public void Colocar(Vector3 posicion, Quaternion rotacion)
        {
            transform.SetPositionAndRotation(posicion, rotacion);
        }

        // Acerca el brazo a una pose; rapidez en 1/s (más alto = llega antes).
        public void Acercar(Vector3 posicion, Quaternion rotacion, float rapidez)
        {
            float k = 1f - Mathf.Exp(-rapidez * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, posicion, k),
                                             Quaternion.Slerp(transform.rotation, rotacion, k));
        }

        // Pose de reposo: en el anclaje, con un balanceo lento.
        public void PoseReposo(out Vector3 posicion, out Quaternion rotacion)
        {
            float t = Time.time * 1.3f + Desfase;
            posicion = Ancla != null ? Ancla.position + new Vector3(0f, Mathf.Sin(t) * Balanceo, Mathf.Cos(t * 0.7f) * Balanceo * 0.5f)
                                     : transform.position;
            rotacion = Ancla != null ? Ancla.rotation * Quaternion.Euler(Mathf.Sin(t * 0.9f) * 4f, 0f, 0f) : transform.rotation;
        }

        public void Reposar(float rapidez = 6f)
        {
            PoseReposo(out var p, out var r);
            Acercar(p, r, rapidez);
        }

        // Absorción por el halo al morir: 0 = tamaño normal, 1 = desaparecido.
        public void Encoger(float t) => transform.localScale = _escalaInicial * Mathf.Clamp01(1f - t);
    }
}
