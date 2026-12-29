namespace Picofon.Core.Auth.Components
{
    using UnityEngine;
    using UnityEngine.EventSystems;

    /// <summary>
    /// Se queda con la pulsación de un botón colocado dentro de un campo de texto.
    /// Sin esto llega también al campo, que se activa y abre el teclado.
    /// </summary>
    public class PressShield : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public void OnPointerDown(PointerEventData eventData) { }

        public void OnPointerUp(PointerEventData eventData) { }

        public void OnBeginDrag(PointerEventData eventData) { }

        public void OnDrag(PointerEventData eventData) { }

        public void OnEndDrag(PointerEventData eventData) { }
    }
}
