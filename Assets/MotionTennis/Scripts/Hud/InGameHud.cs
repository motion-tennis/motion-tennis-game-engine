using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    [Serializable]
    public sealed class TeamHudBindings
    {
        public TMP_Text TeamLabel, SlotOne, SlotTwo, Server, InputHint, Timing;
        public RectTransform WorldImage, ContactIndicator, LandingMarker;
        public Image ContactProgress;
    }
    [Serializable]
    public sealed class InGameHudBindings
    {
        public TeamHudBindings[] Teams;
        public TMP_Text PointFeedback, FixtureLabel, DiagnosticsText;
        public GameObject Diagnostics;
        public Button Previous, Next, Practice, Cues, Details, HideDetails;
    }
    [DefaultExecutionOrder(30)]
    public sealed class InGameHud : MonoBehaviour
    {
        [SerializeField] private PresentationShell shell;
        [SerializeField] private MenuPreferences preferences;
        [SerializeField] private InGameHudBindings view;
        private readonly HudFeedbackBuffer feedback = new HudFeedbackBuffer();
        private string lastNetworkWarning="";
        private double networkWarningUntil;
        public InGameHudBindings Bindings => view;
        public HudFeedbackBuffer Feedback => feedback;
        public PresentationFrame LastFrame { get; private set; }
        public double? ReviewFeedbackSeconds { get; set; }
        public void Configure(PresentationShell value, MenuPreferences settings, InGameHudBindings bindings)
        { shell = value; preferences = settings; view = bindings; }
        private void Awake()
        {
            view.Previous.onClick.AddListener(() => Cycle(-1)); view.Next.onClick.AddListener(() => Cycle(1));
            view.Practice.onClick.AddListener(() => SelectFixture(HudFixture.Practice));
            view.Cues.onClick.AddListener(() => preferences.SetTrainingCues(!preferences.TrainingCues));
            view.Details.onClick.AddListener(() => view.Diagnostics.SetActive(!view.Diagnostics.activeSelf));
            view.HideDetails.onClick.AddListener(() => view.Diagnostics.SetActive(false));
            view.Diagnostics.SetActive(false);
        }
        private void LateUpdate() => Refresh();
        public void SelectFixture(HudFixture fixture)
        { if (shell.Mode == SessionMode.LocalPreview && !shell.LocalPreviewOverrideActive) shell.PreviewProvider.SelectHudFixture(fixture); }
        private void Cycle(int direction)
        {
            int count = Enum.GetValues(typeof(HudFixture)).Length;
            SelectFixture((HudFixture)(((int)shell.PreviewProvider.HudSimulation.Fixture + direction + count) % count));
        }
        public void Refresh()
        {
            LastFrame = shell.LastFrame; var frame = LastFrame; bool local = shell.Mode == SessionMode.LocalPreview;
            feedback.Present(frame, ReviewFeedbackSeconds ?? Time.unscaledTimeAsDouble);
            view.PointFeedback.text = frame?.Hud?.UnscoredPractice == true ? frame.Hud.Notice : feedback.PointText;
            view.FixtureLabel.text = local ? "LOCAL PREVIEW / " + (frame?.Hud?.Scenario ?? "waiting") : "CONNECTED SESSION";
            view.Practice.interactable = local && !shell.LocalPreviewOverrideActive; view.Cues.interactable = local;
            view.Cues.GetComponentInChildren<TMP_Text>().text = preferences.TrainingCues ? "Practice Cues: On" : "Practice Cues: Off";
            view.Previous.interactable = local && !shell.LocalPreviewOverrideActive; view.Next.interactable = local && !shell.LocalPreviewOverrideActive;
            string warning = frame?.Hud?.Warning ?? "";
            if (frame?.Snapshot.Phase == MatchPhase.Paused && string.IsNullOrEmpty(warning)) warning = "Technical pause / waiting for provider resume.";
            for (int i = 0; i < 2; i++)
            {
                var team = view.Teams[i];
                if (frame == null)
                {
                    team.SlotOne.text = i == 0 ? "A1 / Unavailable" : "B1 / Unavailable";
                    team.SlotTwo.text = i == 0 ? "A2 / Unavailable" : "B2 / Unavailable";
                    team.Server.text = "Server unavailable"; team.InputHint.text = "Input unavailable"; team.Timing.text = "";
                    team.ContactIndicator.gameObject.SetActive(false); team.LandingMarker.gameObject.SetActive(false); continue;
                }
                var snapshot = frame.Snapshot; bool near = i == 0 ? snapshot.TeamANearEnd : !snapshot.TeamANearEnd;
                team.TeamLabel.text = (i == 0 ? frame.Hud?.TeamAName ?? "Team A" : frame.Hud?.TeamBName ?? "Team B") + " / " + (near ? "NEAR" : "FAR");
                team.SlotOne.text = SlotText(frame, (PlayerSlot)(i * 2 + 1), local, ref warning);
                team.SlotTwo.text = SlotText(frame, (PlayerSlot)(i * 2 + 2), local, ref warning);
                var serve = snapshot.Serve; string attempt = serve.Attempt == 1 ? "1st Serve" : serve.Attempt == 2 ? "2nd Serve" : "Serve " + serve.Attempt;
                team.Server.text = "SERVER " + serve.ServerSlot + "\n" + attempt;
                bool ownServer = ((int)serve.ServerSlot <= 2 ? 0 : 1) == i;
                team.InputHint.text = local ? serve.Phase == ServePhase.Ready ? ownServer ? "Press " + PlayerSlotView.KeyFor(serve.ServerSlot) + " to Toss" : "Waiting for server" :
                    serve.Phase == ServePhase.Toss || serve.Phase == ServePhase.Contact ? ownServer ? "Time Your Serve" : "Receiving serve" : "Time your assigned swing" : "Serve phase: " + serve.Phase;
                if (frame.Hud?.UnscoredPractice == true && serve.Phase != ServePhase.Ready && serve.Phase != ServePhase.Toss)
                {
                    var active = frame.Hud.Practice?.ActiveSlot;
                    team.InputHint.text = serve.Phase == ServePhase.Interrupted ? "Rally resetting\nNo match points" :
                        active.HasValue && ((int)active.Value <= 2 ? 0 : 1) == i ?
                        "Prepare " + PlayerSlotView.KeyFor(active.Value) + " / " + active.Value + "\nTime Your Swing" : "Cover / wait for next ball";
                }
                team.Timing.text = i == 0 ? feedback.TeamAText : feedback.TeamBText;
                if(snapshot.Phase==MatchPhase.Paused) { team.InputHint.text="PAUSED / waiting to resume";team.Timing.text=""; }
                UpdateCues(team, shell.World.Cameras[i].Camera, frame, local);
            }
            if (frame != null)
            {
                shell.Bindings.Score.text = HudText.Score(frame.Snapshot, frame.Hud);
                if (feedback.Backlog && string.IsNullOrEmpty(warning)) warning = "Feedback backlog / open diagnostics.";
                if(local&&shell.Lobby!=null&&shell.Lobby.UsesNetworkRackets)
                {
                    // Hold TEXT after recovery; this never holds simulation or an avatar pose.
                    double now=Time.unscaledTimeAsDouble;
                    if(!string.IsNullOrEmpty(warning)) { lastNetworkWarning=warning;networkWarningUntil=now+3; }
                    else if(now<networkWarningUntil)warning="Recovered / previous warning: "+lastNetworkWarning;
                    var image=shell.Bindings.ErrorBanner.GetComponent<Image>();
                    if(image!=null)image.color=frame.Snapshot.Phase==MatchPhase.Paused?new Color32(137,53,63,245):new Color32(92,69,21,245);
                }
                else { lastNetworkWarning="";networkWarningUntil=0; }
                shell.Bindings.ErrorBanner.SetActive(!string.IsNullOrEmpty(warning)); shell.Bindings.Error.text = warning;
            }
            // Essential warnings stay outside the optional diagnostics panel and the ball-path image.
            var banner = shell.Bindings.ErrorBanner.GetComponent<RectTransform>(); banner.anchoredPosition = new Vector2(24, -904); banner.sizeDelta = new Vector2(1872, 64);
            shell.Bindings.Error.fontSize = 22;
            view.DiagnosticsText.text = frame == null ? "Provider unavailable. Latency: Unavailable / Battery: Unavailable" :
                "State v" + frame.Snapshot.StateVersion + " / tick " + frame.Snapshot.SimulationTick + " / events " + feedback.AcceptedEvents + "\n" +
                string.Join("\n", Enumerable.Range(1, 4).Select(n =>
                {
                    var status = frame.Hud?.For((PlayerSlot)n);
                    return (PlayerSlot)n + "  Latency: " + HudText.Measurement(status?.LatencyMs, " ms") + "  Battery: " + HudText.Measurement(status?.BatteryPercent, "%");
                }));
        }
        private string SlotText(PresentationFrame frame, PlayerSlot slot, bool local, ref string warning)
        {
            var status = frame.Hud?.For(slot);
            var health = status?.Health ?? InputHealth.Unavailable;
            if (local && status == null && shell.Lobby?.Snapshot?.At(slot)?.Stage == LobbyStage.Ready) health = InputHealth.Ready;
            if (health != InputHealth.Ready && string.IsNullOrEmpty(warning)) warning = slot + ": " + HudText.Health(health) + ". Input must be revalidated.";
            string hint = status?.InputLabel ?? "Input unavailable";
            if (hint.Length > 18) hint = hint.Substring(0, 15) + "...";
            string activePrefix = frame.Hud?.UnscoredPractice == true &&
                (frame.Snapshot.Rally.ContactSlotMask & (1u << ((int)slot - 1))) != 0 ? "HIT " : "";
            return activePrefix + slot + (local ? "  [" + PlayerSlotView.KeyFor(slot) + "] Swing" : "  " + hint) + "\n" + HudText.Health(health);
        }
        private void UpdateCues(TeamHudBindings team, Camera camera, PresentationFrame frame, bool local)
        {
            var practice = frame.Hud?.Practice;
            bool visible = local && (shell.LocalPreviewOverrideActive || shell.PreviewProvider.HudPreviewEnabled) && preferences.TrainingCues && practice != null;
            team.ContactIndicator.gameObject.SetActive(visible); team.LandingMarker.gameObject.SetActive(visible);
            if (!visible) return;
            var avatar = frame.Snapshot.Avatars.FirstOrDefault(a => a.Slot == practice.ActiveSlot);
            if (avatar == null) { team.ContactIndicator.gameObject.SetActive(false); team.LandingMarker.gameObject.SetActive(false); return; }
            Position(team.ContactIndicator, team.WorldImage, camera, CourtSpace.ToUnity(avatar.PositionM) + Vector3.up * 3);
            Position(team.LandingMarker, team.WorldImage, camera, CourtSpace.ToUnity(practice.LandingPosition));
            // Directly sampled from provider simulation time, with no UI tween or real-session prediction.
            float size = 16 + practice.Approach * 24;
            team.ContactIndicator.sizeDelta = Vector2.one * size; team.ContactProgress.fillAmount = 1 - practice.Approach;
        }
        private static void Position(RectTransform marker, RectTransform image, Camera camera, Vector3 world)
        {
            var p = camera.WorldToViewportPoint(world); marker.anchorMin = marker.anchorMax = Vector2.zero; marker.pivot = new Vector2(.5f, .5f);
            marker.anchoredPosition = new Vector2(p.x * image.rect.width, p.y * image.rect.height);
            marker.gameObject.SetActive(p.z > 0 && p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1);
        }
    }
}
