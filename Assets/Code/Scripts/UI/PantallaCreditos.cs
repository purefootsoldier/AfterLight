using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // Pantalla «AfterLight / Créditos» (GDD: UI y Menús): responsable del proyecto, equipo y guía del GDD.
    // Se abre desde el menú principal con PantallaCreditos.Abrir(alCerrar); Volver, Enter o ESC la cierran.
    // Vive en Resources/UI. Los nombres salen de Roles y Responsabilidades del GDD.
    public class PantallaCreditos : MonoBehaviour
    {
        public static PantallaCreditos Abierta { get; private set; }

        public ListaOpciones Lista;

        private Action _alCerrar;
        private int _frameAbierta;

        public static void Abrir(Action alCerrar)
        {
            var prefab = Resources.Load<PantallaCreditos>("UI/PantallaCreditos");
            if (prefab == null)
            {
                Debug.LogWarning("[Créditos] Falta Resources/UI/PantallaCreditos. Ejecuta AfterLight > Construir opciones y créditos.");
                alCerrar?.Invoke();
                return;
            }
            var p = Instantiate(prefab);
            p.name = prefab.name;
            p._alCerrar = alCerrar;
            Abierta = p;
        }

        private void Start() => _frameAbierta = Time.frameCount;

        private void OnDestroy()
        {
            if (Abierta == this) Abierta = null;
        }

        private void Update()
        {
            if (Time.frameCount == _frameAbierta) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame) Cerrar();
        }

        public void Cerrar()
        {
            if (this == null || !gameObject.activeSelf) return;
            gameObject.SetActive(false);
            Abierta = null;
            Destroy(gameObject);
            var alCerrar = _alCerrar; _alCerrar = null;
            alCerrar?.Invoke();
        }
    }
}
