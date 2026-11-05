using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterLight
{
    // Una carta de «Elige una mejora» (400 × 500 en el diseño). Normal: borde tenue y botón Elegir gris con contorno.
    // Seleccionada: borde claro y botón rojo. Responde al mouse además del teclado (ver PantallaMejoras).
    public class CartaMejora : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public RectTransform Raiz;
        public Image Fondo, Icono, Boton;
        public Image[] Borde = new Image[0], BotonBorde = new Image[0];
        public TMP_Text Categoria, Nombre, Nivel, Efecto, BotonTexto;

        public static readonly Color FondoNormal = new Color32(0x0A, 0x0A, 0x0A, 0xFF);
        public static readonly Color FondoSeleccionada = new Color32(0x10, 0x10, 0x10, 0xFF);
        public static readonly Color BordeNormal = new Color32(0x26, 0x26, 0x26, 0xFF);
        public static readonly Color BordeSeleccionada = new Color32(0xE6, 0xC8, 0xCB, 0xFF);
        public static readonly Color BotonNormal = new Color32(0x0A, 0x0A, 0x0A, 0xFF);
        public static readonly Color BotonSeleccionado = new Color32(0x4A, 0x1A, 0x1F, 0xFF);
        public static readonly Color ContornoBoton = new Color32(0x3A, 0x3A, 0x3A, 0xFF);

        internal PantallaMejoras Pantalla;
        internal int Indice;

        public void Mostrar(UpgradeData carta, int nivelActual)
        {
            if (Categoria) Categoria.text = carta.Categoria.ToUpperInvariant();
            if (Nombre) Nombre.text = carta.Nombre;
            if (Nivel) Nivel.text = $"NIVEL {nivelActual}/{carta.NivelMaximo}";
            if (Efecto) Efecto.text = carta.TextoEfecto;
            if (Icono)
            {
                Icono.sprite = carta.Icono;
                Icono.enabled = carta.Icono != null;
            }
        }

        public void MostrarSeleccion(bool seleccionada)
        {
            if (Fondo) Fondo.color = seleccionada ? FondoSeleccionada : FondoNormal;
            foreach (var b in Borde) if (b) b.color = seleccionada ? BordeSeleccionada : BordeNormal;
            if (Icono) Icono.color = seleccionada ? HUD.Rosa : HUD.Rojo;
            if (Boton) Boton.color = seleccionada ? BotonSeleccionado : BotonNormal;
            foreach (var b in BotonBorde) if (b) b.enabled = !seleccionada;
            if (BotonTexto) BotonTexto.color = seleccionada ? HUD.Blanco : HUD.Gris;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Pantalla != null) Pantalla.Seleccionar(Indice);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Pantalla != null) Pantalla.Elegir(Indice);
        }
    }
}
