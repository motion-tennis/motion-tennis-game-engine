using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    [RequireComponent(typeof(Outline))]
    public sealed class ButtonFocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public void OnSelect(BaseEventData eventData) => GetComponent<Outline>().enabled = true;
        public void OnDeselect(BaseEventData eventData) => GetComponent<Outline>().enabled = false;
        private void OnDisable() { var ring = GetComponent<Outline>(); if (ring != null) ring.enabled = false; }
    }
}
