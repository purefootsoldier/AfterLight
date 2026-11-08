using UnityEngine;

namespace AfterLight
{
    // Música de la escena en bucle con el volumen de Música de Opciones. Sigue sonando en pausa y en la pantalla de
    // mejoras (el resto del audio se detiene con el juego, ver Juego).
    [RequireComponent(typeof(AudioSource))]
    public class MusicaPartida : MonoBehaviour
    {
        public AudioClip Tema;
        [Range(0f, 1f)] public float Volumen = 0.7f;
        [Tooltip("Segundos de entrada al empezar la escena")] public float FundidoEntrada = 2f;

        private AudioSource _fuente;
        private float _inicio;

        private void Awake()
        {
            _fuente = GetComponent<AudioSource>();
            _fuente.clip = Tema;
            _fuente.loop = true;
            _fuente.spatialBlend = 0f;
            _fuente.playOnAwake = false;
            _fuente.ignoreListenerPause = true;
            _fuente.volume = 0f;
        }

        private void Start()
        {
            _inicio = Time.unscaledTime;
            if (Tema != null) _fuente.Play();
        }

        private void Update()
        {
            float entrada = FundidoEntrada > 0f ? Mathf.Clamp01((Time.unscaledTime - _inicio) / FundidoEntrada) : 1f;
            _fuente.volume = Volumen * Configuracion.Musica * entrada;
        }
    }
}
