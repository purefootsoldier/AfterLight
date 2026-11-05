using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AfterLight
{
    // Diálogo «Confirmación requerida» (720 × 317, centrado). Cancelar es la opción predeterminada.
    // ← → (o A D) cambia de botón, Enter confirma y ESC cancela. También responde al mouse.
    public class DialogoConfirmacion : MonoBehaviour
    {
        public TMP_Text Pregunta, Detalle, TextoConfirmar, TextoCancelar;
        public Image FondoCancelar, FondoConfirmar;
        public Sprite SpriteSolido, SpritePanel;

        private Action _alConfirmar, _alCancelar;
        private int _seleccion;          // 0 = Cancelar, 1 = Confirmar
        private int _frameAbierto;

        public bool Abierto => gameObject.activeSelf;
        public int FrameCerrado { get; private set; } = -1;

        public void Abrir(string pregunta, string detalle, string confirmar, Action alConfirmar, Action alCancelar)
        {
            Pregunta.text = pregunta; Detalle.text = detalle; TextoConfirmar.text = confirmar;
            _alConfirmar = alConfirmar; _alCancelar = alCancelar;
            _frameAbierto = Time.frameCount;
            gameObject.SetActive(true);
            Seleccionar(0);
        }

        private void Update()
        {
            if (Time.frameCount == _frameAbierto) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) || pad != null && pad.dpad.left.wasPressedThisFrame) Seleccionar(0);
            if (kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) || pad != null && pad.dpad.right.wasPressedThisFrame) Seleccionar(1);
            if (kb != null && kb.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame) { Cancelar(); return; }
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                || pad != null && pad.buttonSouth.wasPressedThisFrame)
            {
                if (_seleccion == 1) Confirmar(); else Cancelar();
            }
        }

        public void Seleccionar(int i)
        {
            _seleccion = i;
            Estilo(FondoCancelar, TextoCancelar, i == 0);
            Estilo(FondoConfirmar, TextoConfirmar, i == 1);
        }

        // Seleccionado: relleno rojo institucional al 33 %. Sin seleccionar: contorno claro al 20 %.
        private void Estilo(Image fondo, TMP_Text texto, bool seleccionado)
        {
            fondo.sprite = seleccionado ? SpriteSolido : SpritePanel;
            fondo.type = Image.Type.Sliced;
            fondo.color = seleccionado ? new Color32(0xB5, 0x2D, 0x3A, 0x54) : new Color(1f, 1f, 1f, 1f);
            texto.color = seleccionado ? (Color)new Color32(0xEC, 0xEA, 0xE4, 0xFF) : new Color32(0xC9, 0xC9, 0xC9, 0xFF);
        }

        public void Confirmar() { FrameCerrado = Time.frameCount; gameObject.SetActive(false); _alConfirmar?.Invoke(); }
        public void Cancelar() { FrameCerrado = Time.frameCount; gameObject.SetActive(false); _alCancelar?.Invoke(); }
    }
}
