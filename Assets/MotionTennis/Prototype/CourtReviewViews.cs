using UnityEngine;
using UnityEngine.InputSystem;

namespace MotionTennis.Presentation
{
    public sealed class CourtReviewViews : MonoBehaviour
    {
        public Camera[] Views;
        private InputActionMap input;

        private void OnEnable()
        {
            input = new InputActionMap("CourtArtReview");
            for (int i = 0; i < 3; i++)
            {
                int view = i;
                input.AddAction("View" + (i + 1), InputActionType.Button, "<Keyboard>/" + (i + 1))
                    .performed += _ => ShowView(view);
            }
            input.Enable();
        }

        public void ShowView(int index)
        {
            for (int i = 0; i < Views.Length; i++) if (Views[i] != null) Views[i].enabled = i == index;
        }

        private void OnDisable() { input?.Disable(); input?.Dispose(); input = null; }
    }
}
