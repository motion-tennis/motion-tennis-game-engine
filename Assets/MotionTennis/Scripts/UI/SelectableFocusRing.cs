using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    public sealed class SelectableFocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Outline ring;
        public void Configure(Outline value) => ring = value;
        public void OnSelect(BaseEventData eventData) { if (ring != null) ring.enabled = true; }
        public void OnDeselect(BaseEventData eventData) { if (ring != null) ring.enabled = false; }
        private void OnDisable() { if (ring != null) ring.enabled = false; }
    }
}
