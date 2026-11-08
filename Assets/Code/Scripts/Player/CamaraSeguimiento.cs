using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // Cámara alta e inclinada que sigue al jugador.
    // - Encuadre de la escena (por defecto): coloca y gira la cámara a mano en la Scene, respecto al jugador, y guarda la
    //   escena. Al empezar la partida toma esa posición y ese ángulo relativos al jugador y los mantiene al seguirlo.
    // - Sin él, el encuadre sale de Inclinacion, Distancia y Giro (ajustables en el Inspector, también en Play).
    //
    // Adelanto: la cámara se adelanta hacia donde está el cursor (hasta Adelanto metros con el cursor en el borde de la
    // pantalla), así apuntar también mueve la vista y se ve más de lo que hay hacia donde mira el soldado. Se calcula con
    // la posición del cursor en pantalla, no con el punto del suelo al que apunta: el suelo bajo el cursor se mueve con la
    // cámara y se retroalimentaría.
    public class CamaraSeguimiento : MonoBehaviour
    {
        public Transform Objetivo;

        [Header("Encuadre")]
        [Tooltip("Usa la posición y el ángulo con que dejaste la cámara en la escena, respecto al jugador. " +
                 "Desmarcado: el encuadre sale de Inclinacion, Distancia y Giro")]
        public bool EncuadreDeLaEscena = true;
        [Tooltip("Grados que mira hacia abajo (90 = cenital). Con menos se ve el escenario más en perspectiva y más lejos hacia arriba")]
        [Range(30f, 90f)] public float Inclinacion = 56f;
        [Tooltip("Metros de la cámara al punto que mira, junto al jugador")]
        [Min(1f)] public float Distancia = 4.4f;
        [Tooltip("Giro horizontal en grados. 0 = el norte del mapa arriba. WASD es relativo a la cámara, así que cualquier giro funciona")]
        public float Giro = 0f;
        [Tooltip("Metros sobre el pivote del jugador (centro de la cápsula, 1 m sobre el suelo) al que mira la cámara")]
        public float AlturaFoco = 0f;
        [Tooltip("Cuanto más alto, más rápido alcanza al jugador")] public float Suavizado = 10f;

        [Header("Adelanto hacia el cursor")]
        [Tooltip("Metros que la cámara se adelanta hacia el cursor cuando está en el borde de la pantalla. 0 = sin adelanto")]
        [Min(0f)] public float Adelanto = 1.6f;
        [Tooltip("Parte central de la pantalla (0-1, del centro al borde) donde el cursor no mueve la cámara")]
        [Range(0f, 0.9f)] public float ZonaMuerta = 0.15f;
        [Tooltip("Rapidez con que el adelanto sigue al cursor. Más bajo = más suave")] public float SuavizadoAdelanto = 4f;

        [Header("Sacudida")]
        [Tooltip("Segundos que dura una sacudida")] public float DuracionSacudida = 0.25f;

        private float _sacudida, _sacudidaHasta;
        private Vector3 _foco, _adelanto;
        private Vector3 _desplazamiento;            // cámara respecto al foco, tomado de la escena
        private Quaternion _rotacionEscena = Quaternion.identity;
        private bool _encuadreTomado;

        private bool UsaEscena => EncuadreDeLaEscena && _encuadreTomado;
        private Quaternion Rotacion => UsaEscena ? _rotacionEscena : Quaternion.Euler(Inclinacion, Giro, 0f);
        private Vector3 Desplazamiento => UsaEscena ? _desplazamiento : Rotacion * Vector3.back * Distancia;
        private float GiroActual => UsaEscena ? _rotacionEscena.eulerAngles.y : Giro;

        // Guarda dónde está la cámara respecto al jugador (posición y ángulo puestos a mano en la escena).
        private void TomarEncuadre()
        {
            if (Objetivo == null) return;
            _desplazamiento = transform.position - (Objetivo.position + Vector3.up * AlturaFoco);
            _rotacionEscena = transform.rotation;
            _encuadreTomado = true;
        }

        // Sacudida breve (al recibir daño). La intensidad son metros de desplazamiento máximo.
        public void Sacudir(float intensidad)
        {
            _sacudida = Mathf.Max(_sacudida * Mathf.Clamp01((_sacudidaHasta - Time.time) / DuracionSacudida), intensidad);
            _sacudidaHasta = Time.time + DuracionSacudida;
        }

        // Coloca la cámara de golpe sobre el objetivo, sin suavizado ni adelanto. Con el encuadre de la escena, la primera
        // vez lo toma de donde está la cámara, así que no la mueve.
        [ContextMenu("Colocar sobre el objetivo")]
        public void Colocar()
        {
            if (Objetivo == null) return;
            if (EncuadreDeLaEscena && !_encuadreTomado) TomarEncuadre();
            _foco = Objetivo.position + Vector3.up * AlturaFoco;
            _adelanto = Vector3.zero;
            transform.SetPositionAndRotation(_foco + Desplazamiento, Rotacion);
        }

        // Sin objetivo asignado (prefab puesto a mano en una escena) sigue al jugador que encuentre.
        private void Start()
        {
            if (Objetivo == null)
            {
                var jugador = FindAnyObjectByType<PlayerController>();
                if (jugador != null) Objetivo = jugador.transform;
            }
            Colocar();
        }

        private void LateUpdate()
        {
            if (Objetivo == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 destino = Objetivo.position + Vector3.up * AlturaFoco;
            _foco = Vector3.Lerp(_foco, destino, 1f - Mathf.Exp(-Suavizado * dt));
            // En pausa, fin de partida o elección de mejora el adelanto se queda donde estaba.
            if (!Juego.EntradaBloqueada)
                _adelanto = Vector3.Lerp(_adelanto, AdelantoCursor(), 1f - Mathf.Exp(-SuavizadoAdelanto * dt));

            Quaternion rot = Rotacion;
            Vector3 posicion = _foco + _adelanto + Desplazamiento;
            // La sacudida usa el tiempo de juego: con la pausa se congela y no se mueve la cámara.
            float resto = (_sacudidaHasta - Time.time) / DuracionSacudida;
            if (resto > 0f && Time.timeScale > 0f)
            {
                Vector2 r = Random.insideUnitCircle * _sacudida * resto;
                posicion += rot * new Vector3(r.x, r.y, 0f);
            }
            transform.SetPositionAndRotation(posicion, rot);
        }

        // Desplazamiento en el suelo hacia el cursor. La pantalla se mide en medias alturas desde el centro, así el adelanto
        // es igual en horizontal y en vertical; en pantallas anchas el borde lateral satura antes.
        private Vector3 AdelantoCursor()
        {
            if (Adelanto <= 0f || Mouse.current == null || Screen.height <= 0) return Vector3.zero;
            Vector2 cursor = Mouse.current.position.ReadValue();
            Vector2 v = (cursor - new Vector2(Screen.width, Screen.height) * 0.5f) / (Screen.height * 0.5f);
            float largo = v.magnitude;
            if (largo <= ZonaMuerta) return Vector3.zero;
            float fuerza = Mathf.Clamp01((largo - ZonaMuerta) / (1f - ZonaMuerta));
            Vector2 dir = v / largo * fuerza * Adelanto;
            Quaternion giro = Quaternion.Euler(0f, GiroActual, 0f);
            return giro * new Vector3(dir.x, 0f, dir.y);
        }
    }
}
