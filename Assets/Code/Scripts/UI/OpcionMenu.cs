using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterLight
{
    // Una opción de menú con los dos estados del diseño: seleccionada (Inter Bold 26, rosa claro, con destellos)
    // o sin seleccionar (Inter Regular 22, gris, entre guiones). Responde al mouse además del teclado.
    public class OpcionMenu : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public TMP_Text Etiqueta;
        public Graphic DestelloIzq, DestelloDer, GuionIzq, GuionDer;
        public TMP_FontAsset FuenteNormal, FuenteSeleccionada;
        public bool Habilitada = true;
        public UnityEvent AlElegir = new UnityEvent();

        public static readonly Color ColorSeleccionada = new Color32(0xFF, 0xD9, 0xDC, 0xFF);
        public static readonly Color ColorNormal = new Color32(0xC9, 0xC9, 0xC9, 0xCC);
        public static readonly Color ColorDeshabilitada = new Color32(0x8A, 0x8A, 0x8A, 0x55);

        internal ListaOpciones Lista;
        // Para opciones sueltas, sin ListaOpciones (Volver en Opciones): quién se entera de que el mouse pasó encima.
        public System.Action<OpcionMenu> AlPasar;

        public void MostrarSeleccion(bool seleccionada)
        {
            if (Etiqueta != null)
            {
                Etiqueta.font = seleccionada && FuenteSeleccionada != null ? FuenteSeleccionada : FuenteNormal != null ? FuenteNormal : Etiqueta.font;
                Etiqueta.fontSize = seleccionada ? 26 : 22;
                Etiqueta.color = !Habilitada ? ColorDeshabilitada : seleccionada ? ColorSeleccionada : ColorNormal;
            }
            if (DestelloIzq) DestelloIzq.enabled = seleccionada;
            if (DestelloDer) DestelloDer.enabled = seleccionada;
            if (GuionIzq) GuionIzq.enabled = !seleccionada;
            if (GuionDer) GuionDer.enabled = !seleccionada;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Habilitada) return;
            if (Lista != null) Lista.Seleccionar(this);
            else AlPasar?.Invoke(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Habilitada) return;
            if (Lista != null) Lista.Elegir(this);
            else if (AlPasar != null) AlElegir.Invoke();
        }
    }
}
