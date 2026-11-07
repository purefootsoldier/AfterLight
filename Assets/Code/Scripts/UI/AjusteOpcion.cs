using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterLight
{
    // Una fila ajustable de la pantalla Opciones: etiqueta, valor y, en los volúmenes y el brillo, una barra.
    // PantallaOpciones decide qué hace cada Clave; aquí solo se pinta la selección y se pasan el mouse y los clics.
    public class AjusteOpcion : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public string Clave;
        public TMP_Text Etiqueta, Valor;
        public RectTransform Barra, Relleno;     // solo en los ajustes con barra
        public Graphic Marca;                     // línea roja a la izquierda de la fila seleccionada

        public static readonly Color ColorEtiqueta = new Color32(0xEC, 0xEA, 0xE4, 0xFF);

        internal PantallaOpciones Pantalla;

        public bool TieneBarra => Barra != null && Relleno != null;

        public void MostrarSeleccion(bool seleccionada)
        {
            var c = seleccionada ? OpcionMenu.ColorSeleccionada : ColorEtiqueta;
            if (Etiqueta) Etiqueta.color = c;
            if (Valor) Valor.color = c;
            if (Marca) Marca.enabled = seleccionada;
        }

        public void SetBarra(float t)
        {
            if (!TieneBarra) return;
            Relleno.sizeDelta = new Vector2(Barra.rect.width * Mathf.Clamp01(t), Relleno.sizeDelta.y);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (Pantalla != null) Pantalla.Seleccionar(this);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (Pantalla == null) return;
            // En la barra el clic fija el valor donde se hizo; en el resto de la fila cambia al siguiente valor.
            if (TieneBarra && RectTransformUtility.ScreenPointToLocalPointInRectangle(Barra, e.position, e.pressEventCamera, out var p))
            {
                var r = Barra.rect;
                if (p.x >= r.xMin - 4f && p.x <= r.xMax + 4f && p.y >= r.yMin - 12f && p.y <= r.yMax + 12f)
                {
                    Pantalla.FijarBarra(this, Mathf.InverseLerp(r.xMin, r.xMax, p.x));
                    return;
                }
            }
            Pantalla.Cambiar(this, +1);
        }
    }
}
