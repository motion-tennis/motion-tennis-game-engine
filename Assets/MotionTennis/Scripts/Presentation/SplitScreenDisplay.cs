using UnityEngine;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    [DefaultExecutionOrder(-50)]
    public sealed class SplitScreenDisplay : MonoBehaviour
    {
        [SerializeField] private Camera[] cameras;
        [SerializeField] private RawImage[] viewports;
        private readonly RenderTexture[] targets = new RenderTexture[2];
        public RawImage[] Viewports => viewports;
        public void Configure(Camera[] values, RawImage[] images) { cameras = values; viewports = images; }
        private void OnEnable() { if (cameras != null) foreach (var camera in cameras) camera.enabled = true; }
        private void LateUpdate() => RefreshTargets();
        public void RefreshTargets()
        {
            if (cameras == null) return;
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 2; i++)
            {
                var rect = viewports[i].rectTransform.rect;
                float scale = viewports[i].canvas.scaleFactor;
                int width = Mathf.Max(1, Mathf.RoundToInt(rect.width * scale));
                int height = Mathf.Max(1, Mathf.RoundToInt(rect.height * scale));
                if (targets[i] == null || targets[i].width != width || targets[i].height != height)
                {
                    Release(i);
                    targets[i] = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                    { name = "Team " + (i == 0 ? "A" : "B") + " viewport", antiAliasing = 4 };
                    targets[i].Create(); cameras[i].targetTexture = targets[i]; viewports[i].texture = targets[i];
                }
                cameras[i].aspect = (float)width / height;
            }
        }
        private void OnDisable()
        {
            if (cameras == null) return;
            for (int i = 0; i < 2; i++) { if (cameras[i] != null) cameras[i].enabled = false; Release(i); }
        }
        private void Release(int i)
        {
            // Scene unload order may destroy a camera or its UI before this screen root.
            if (cameras[i] != null) cameras[i].targetTexture = null;
            if (viewports[i] != null) viewports[i].texture = null;
            if (targets[i] == null) return;
            targets[i].Release();
            if (Application.isPlaying) Destroy(targets[i]); else DestroyImmediate(targets[i]);
            targets[i] = null;
        }
    }
}
