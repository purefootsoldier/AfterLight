using UnityEngine;
using UnityEngine.EventSystems;

namespace AfterLight
{
    // Botón del diálogo de confirmación: el mouse lo selecciona al pasar por encima y lo pulsa con clic.
    public class BotonDialogo : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public DialogoConfirmacion Dialogo;
        [Tooltip("0 = Cancelar, 1 = Confirmar")] public int Indice;

        public void OnPointerEnter(PointerEventData e) => Dialogo.Seleccionar(Indice);
        public void OnPointerClick(PointerEventData e) { if (Indice == 1) Dialogo.Confirmar(); else Dialogo.Cancelar(); }
    }
}
