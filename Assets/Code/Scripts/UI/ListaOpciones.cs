using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // Lista vertical de opciones: ↑ ↓ (o W S, o la cruceta) para moverse y Enter (o Espacio, o el botón A) para elegir.
    // Funciona con el tiempo detenido. Las opciones deshabilitadas se saltan.
    public class ListaOpciones : MonoBehaviour
    {
        public List<OpcionMenu> Opciones = new List<OpcionMenu>();
        public int Inicial;

        private int _actual = -1;
        private int _frameActivada;
        private bool _deLaCarga;     // la lista de error de la pantalla de carga es la única que responde mientras carga

        private bool Bloqueada => Juego.Cargando && !_deLaCarga;

        private void OnEnable()
        {
            _deLaCarga = GetComponentInParent<PantallaCarga>(true) != null;
            foreach (var o in Opciones) if (o != null) o.Lista = this;
            _actual = -1;
            _frameActivada = Time.frameCount;      // la tecla que abrió el menú no elige nada en el mismo fotograma
            Seleccionar(Mathf.Clamp(Inicial, 0, Opciones.Count - 1), 0);
        }

        private void Update()
        {
            if (Time.frameCount == _frameActivada || Bloqueada) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            bool arriba = kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) || pad != null && pad.dpad.up.wasPressedThisFrame;
            bool abajo = kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) || pad != null && pad.dpad.down.wasPressedThisFrame;
            bool elegir = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                          || pad != null && pad.buttonSouth.wasPressedThisFrame;
            if (arriba) Seleccionar(_actual - 1, -1);
            if (abajo) Seleccionar(_actual + 1, +1);
            if (elegir && _actual >= 0) Elegir(Opciones[_actual]);
        }

        // Busca la siguiente opción habilitada en la dirección indicada (0 = la misma o la siguiente).
        private void Seleccionar(int indice, int direccion)
        {
            int n = Opciones.Count;
            if (n == 0) return;
            int paso = direccion == 0 ? 1 : direccion;
            for (int i = 0; i < n; i++)
            {
                int k = ((indice + paso * i) % n + n) % n;
                if (Opciones[k] != null && Opciones[k].Habilitada) { _actual = k; break; }
            }
            for (int k = 0; k < n; k++) if (Opciones[k] != null) Opciones[k].MostrarSeleccion(k == _actual);
        }

        public void Seleccionar(OpcionMenu opcion) => Seleccionar(Opciones.IndexOf(opcion), 0);

        public void Elegir(OpcionMenu opcion)
        {
            if (opcion == null || !opcion.Habilitada || Bloqueada) return;
            opcion.AlElegir.Invoke();
        }
    }
}
