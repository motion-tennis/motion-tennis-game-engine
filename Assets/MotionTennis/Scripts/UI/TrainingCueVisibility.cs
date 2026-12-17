using UnityEngine;

namespace MotionTennis.Presentation
{
    public sealed class TrainingCueVisibility : MonoBehaviour
    {
        [SerializeField] private MenuPreferences preferences;
        [SerializeField] private GameObject[] tips;
        public GameObject[] Tips => tips;
        public void Configure(MenuPreferences value, GameObject[] roots) { preferences = value; tips = roots; }
        private void Awake() { preferences.Changed += Refresh; Refresh(); }
        private void Refresh() { foreach (var tip in tips) if (tip != null) tip.SetActive(preferences.TrainingCues); }
        private void OnDestroy() { if (preferences != null) preferences.Changed -= Refresh; }
    }
}
