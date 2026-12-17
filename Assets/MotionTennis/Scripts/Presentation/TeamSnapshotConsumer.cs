using TMPro;
using UnityEngine;

namespace MotionTennis.Presentation
{
    [RequireComponent(typeof(Camera))]
    public sealed class TeamSnapshotConsumer : MonoBehaviour
    {
        [SerializeField] private Team team;
        [SerializeField] private TMP_Text summary;
        public PresentationFrame LastFrame { get; private set; }
        public Team Team => team;

        public void Configure(Team value, TMP_Text label) { team = value; summary = label; }

        public void Present(PresentationFrame frame)
        {
            LastFrame = frame;
            if (summary == null) return;
            if (frame == null) { summary.text = "No snapshot / provider unavailable"; return; }
            var snapshot = frame.Snapshot;
            bool near = team == Team.A ? snapshot.TeamANearEnd : !snapshot.TeamANearEnd;
            summary.text = $"TEAM {team}  /  {(near ? "NEAR" : "FAR")} END";
        }
    }
}
