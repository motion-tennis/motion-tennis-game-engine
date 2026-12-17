using TMPro;
using UnityEngine;

namespace MotionTennis.Presentation
{
    // Optional text in the existing overlay; the skin atlas contains no baked slot text.
    [DefaultExecutionOrder(40)]
    public sealed class AvatarNameplateOverlay : MonoBehaviour
    {
        [SerializeField] private Camera[] cameras;
        [SerializeField] private Transform[] anchors;
        [SerializeField] private TMP_Text[] labels;
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private bool showLabels = true;
        public bool ShowLabels { get => showLabels; set => showLabels = value; }
        public void Configure(Camera[] views, Transform[] targets, TMP_Text[] text, RectTransform canvas)
        { cameras = views; anchors = targets; labels = text; canvasRect = canvas; }
        private void LateUpdate()
        {
            if (cameras == null || anchors == null || labels == null || canvasRect == null) return;
            for (int view = 0; view < cameras.Length; view++) for (int slot = 0; slot < anchors.Length; slot++)
            {
                int index = view * anchors.Length + slot;
                if (index >= labels.Length || labels[index] == null) continue;
                var label = labels[index];
                if (!showLabels || anchors[slot] == null) { label.gameObject.SetActive(false); continue; }
                var p = cameras[view].WorldToViewportPoint(anchors[slot].position);
                bool visible = p.z > 0 && p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1;
                label.gameObject.SetActive(visible); if (!visible) continue;
                var rect = cameras[view].rect;
                label.rectTransform.anchoredPosition = new Vector2((rect.x + p.x * rect.width) * canvasRect.rect.width,
                    (rect.y + p.y * rect.height) * canvasRect.rect.height);
            }
        }
    }
}
