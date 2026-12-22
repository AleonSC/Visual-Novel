using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NightShift.UI
{
    /// <summary>Forwards pointer down / drag / up on a UI element to callbacks (for code-built screens).</summary>
    public class PointerRelay : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Action<PointerEventData> Down, Drag, Up;

        public void OnPointerDown(PointerEventData e) => Down?.Invoke(e);
        public void OnDrag(PointerEventData e) => Drag?.Invoke(e);
        public void OnPointerUp(PointerEventData e) => Up?.Invoke(e);
    }
}
