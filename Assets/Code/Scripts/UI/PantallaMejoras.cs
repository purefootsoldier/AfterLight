using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // «Subida de nivel / Elige una mejora» (GDD: Experiencia > UI y Menús). Tres cartas con categoría, nombre, nivel
    // actual sobre el máximo, efecto y botón Elegir. La partida queda en pausa hasta confirmar.
    // ← → (A D, cruceta) cambian de carta, Enter (Espacio, botón A) elige; con el mouse, pasar por encima selecciona
    // y hacer clic elige. La carta seleccionada lleva el borde claro y el botón rojo.
    public class PantallaMejoras : MonoBehaviour
    {
        public GameObject Panel;
        public CartaMejora[] Cartas = new CartaMejora[3];
        public TMP_Text MensajeEnlace;
        [Tooltip("Uno al azar en cada subida de nivel")]
        public string[] MensajesEnlace =
        {
            "Cada mejora cambia tu forma de sobrevivir; elige con cabeza.",
            "Elige rápido, Eco-10. Ahí fuera no esperan.",
            "Adapta el equipo a lo que estás enfrentando.",
        };
        [Tooltip("Segundos (reales) en los que no se puede elegir al abrir: evita confirmar sin querer")]
        public float Retardo = 0.35f;

        public static PantallaMejoras Actual { get; private set; }
        public bool Abierta => Panel != null && Panel.activeSelf;

        private readonly List<UpgradeData> _opciones = new List<UpgradeData>();
        private Action<UpgradeData> _alElegir;
        private int _actual;
        private float _abiertaEn;

        private void Awake() => Actual = this;

        private void Start()
        {
            if (Panel != null && !Abierta) Panel.SetActive(false);
            for (int i = 0; i < Cartas.Length; i++) if (Cartas[i] != null) { Cartas[i].Pantalla = this; Cartas[i].Indice = i; }
        }

        public void Abrir(List<UpgradeData> opciones, UpgradeSystem sistema, Action<UpgradeData> alElegir)
        {
            _opciones.Clear();
            _opciones.AddRange(opciones);
            _alElegir = alElegir;
            for (int i = 0; i < Cartas.Length; i++)
            {
                if (Cartas[i] == null) continue;
                bool hay = i < _opciones.Count;
                Cartas[i].gameObject.SetActive(hay);
                if (hay) Cartas[i].Mostrar(_opciones[i], sistema.Nivel(_opciones[i]));
            }
            // Con menos de tres cartas, las que hay quedan centradas.
            float paso = 440f, inicio = -paso * (_opciones.Count - 1) / 2f;
            for (int i = 0; i < _opciones.Count && i < Cartas.Length; i++)
                if (Cartas[i] != null) Cartas[i].Raiz.anchoredPosition = new Vector2(inicio + paso * i, Cartas[i].Raiz.anchoredPosition.y);

            if (MensajeEnlace != null && MensajesEnlace.Length > 0)
                MensajeEnlace.text = "<b>ENLACE</b>  ·  " + MensajesEnlace[UnityEngine.Random.Range(0, MensajesEnlace.Length)];
            _abiertaEn = Time.unscaledTime;
            Seleccionar(_opciones.Count > 1 ? 1 : 0);     // la del centro, como en el diseño
            Panel.SetActive(true);
            Juego.ElegirMejora(true);
        }

        private void Update()
        {
            if (!Abierta) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            bool izq = kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) || pad != null && pad.dpad.left.wasPressedThisFrame;
            bool der = kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) || pad != null && pad.dpad.right.wasPressedThisFrame;
            bool elegir = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                          || pad != null && pad.buttonSouth.wasPressedThisFrame;
            int n = _opciones.Count;
            if (n == 0) return;
            if (izq) Seleccionar((_actual - 1 + n) % n);
            if (der) Seleccionar((_actual + 1) % n);
            if (elegir) Elegir(_actual);
        }

        internal void Seleccionar(int indice)
        {
            if (indice < 0 || indice >= _opciones.Count) return;
            _actual = indice;
            for (int i = 0; i < Cartas.Length; i++) if (Cartas[i] != null) Cartas[i].MostrarSeleccion(i == _actual);
        }

        internal void Elegir(int indice)
        {
            if (!Abierta || indice < 0 || indice >= _opciones.Count || Time.unscaledTime - _abiertaEn < Retardo) return;
            var carta = _opciones[indice];
            var accion = _alElegir;
            _alElegir = null;
            Panel.SetActive(false);
            Juego.ElegirMejora(false);
            accion?.Invoke(carta);
        }
    }
}
