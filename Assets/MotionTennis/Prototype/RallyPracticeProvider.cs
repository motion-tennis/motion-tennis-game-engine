using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MotionTennis.Presentation
{
    [DefaultExecutionOrder(-80)]
    [DisallowMultipleComponent]
    public sealed class RallyPracticeProvider : MonoBehaviour, IMatchPresentationProvider
    {
        [SerializeField] private PresentationShell shell;
        [SerializeField] private RallyPracticeSettings settings;
        [SerializeField] private bool startOnEnteringMatch = true;
        private static RallyPracticeProvider owner;
        private RallyPracticeSimulation simulation;
        private RallyPracticeSettings runtimeSettings;
        private CourtArtSettings runtimeCourt;
        private MatchSnapshot basis;
        private MatchConfiguration configuration;
        private PresentationFrame published;
        private Guid session;
        private ulong publication;
        private double inputOrigin, inputHorizon;
        private bool suppressAutoStart, failed, subscribed;
        private bool paused;
        private bool windowFocused=true;
        private double keyboardFocusSince;
        private string pauseReason = "";
        private string unavailable = "Rally Practice is not active.";
        private RallyPracticeVisuals visuals;
        private int rateIndex, previousFrameRate, previousVSync;
        private bool rateChanged;
        private readonly int[] renderRates = { 30, 60, 144 };
        public string DisplayName => shell!=null&&shell.Lobby!=null&&shell.Lobby.UsesNetworkRackets?
            "LOCAL PREVIEW / Physics UDP rackets / keyboard ball contacts":"LOCAL PREVIEW / Rally Practice / isolated keyboard simulator";
        public bool IsMock => true;
        public string UnavailableReason => unavailable;
        public RallyPracticeSimulation Simulation => simulation;
        public bool Active => simulation != null;
        public bool Paused => Active && paused;
        public string PauseReason => pauseReason;
        public string LastPauseReason { get; private set; }="";
        public uint PauseCount { get; private set; }
        private bool NetworkRacketPreview => shell!=null&&shell.Lobby!=null&&shell.Lobby.UsesNetworkRackets;
        private bool KeyboardFocused => windowFocused&&Application.isFocused;
        private bool PracticeRosterReady() => Active&&shell.Lobby!=null&&shell.Lobby.UsesNetworkRackets&&shell.Lobby.RacketAdapter.CanContinueMatch||
            shell.Lobby==null||shell.Lobby.IsMock&&shell.Lobby.Snapshot!=null&&
            shell.Lobby.Snapshot.Slots.Count==4&&shell.Lobby.Snapshot.Slots.All(s=>s.Stage==LobbyStage.Ready&&
                (s.Input==LobbyInput.Keyboard||shell.Lobby.UsesNetworkRackets&&
                    (s.Input==LobbyInput.MockController&&s.HasValidBarriers||s.HasLocalPreviewEvidence)));
        public bool TryGetPlayerVisual(PlayerSlot slot,out TennisPlayerVisual player,out PlayerMotionPresentation driver)
        {
            if(visuals!=null)return visuals.TryGetPlayer(slot,out player,out driver);
            player=null;driver=null;return false;
        }

        private void OnEnable()
        {
            windowFocused=Application.isFocused;keyboardFocusSince=InputState.currentTime;
            if (shell == null) return;
            shell.Input.PreviewKeyboardEdge += OnKeyboardEdge; subscribed = true;
            InputSystem.onBeforeUpdate += CaptureInputHorizon;
            inputHorizon = InputState.currentTime;
        }
        private void CaptureInputHorizon()
        {
            // Advance only through the beginning of a processed Dynamic input update. Wall time
            // sampled later in MonoBehaviour.Update could overtake a not-yet-delivered native event.
            if (InputState.currentUpdateType == InputUpdateType.Dynamic) inputHorizon = InputState.currentTime;
        }
        // A camera/provider read has no side effects and can never advance the simulator.
        public bool TryGetFrame(out PresentationFrame frame)
        { frame = published; return frame != null && shell != null && shell.Mode == SessionMode.LocalPreview && shell.Screen == ShellScreen.Match; }
        private void Update()
        {
            if (shell == null) return;
            if (shell.Mode != SessionMode.LocalPreview || shell.Screen != ShellScreen.Match)
            {
                if (Active || failed) StopPractice();
                suppressAutoStart = false; return;
            }
            // Poll the immutable network proof before advancing, including while unfocused.
            // The lobby adapter can reinstall/resume the SAME reviewed mock IDs in this match.
            shell.Lobby?.Poll();
            // Network presentation continues in the background. No keyboard events are
            // accepted there, so this clock can advance without waiting for keyboard input.
            if(NetworkRacketPreview&&!KeyboardFocused)inputHorizon=Math.Max(inputHorizon,InputState.currentTime);
            var keyboard = Keyboard.current;
            string blocked = !PracticeRosterReady() ? shell.Lobby?.RacketAdapter?.RecoveryNotice ??
                "Paused / waiting for all four reserved local inputs to become ready." :
                keyboard == null&&!NetworkRacketPreview ? "Paused / keyboard disconnected. Reconnect it to continue." :
                !KeyboardFocused&&!NetworkRacketPreview ? "Paused / return to the Game view to continue." : "";
            if (Active && blocked.Length > 0) { PausePractice(blocked); return; }
            if (blocked.Length > 0) return;
            if (Paused) { ResumePractice(); return; }
            if (KeyboardFocused && keyboard != null && keyboard.f2Key.wasPressedThisFrame)
            {
                if (Active || failed) { StopPractice(); suppressAutoStart = true; }
                else { suppressAutoStart = false; BeginPractice(); }
                return;
            }
            if (!Active && !failed && startOnEnteringMatch && !suppressAutoStart) BeginPractice();
            if (!Active) return;
            if (KeyboardFocused && keyboard != null && keyboard.f1Key.wasPressedThisFrame) { ResetPractice(); return; }
            if (KeyboardFocused && keyboard != null && keyboard.f3Key.wasPressedThisFrame) CycleRenderRate();
            double target = Math.Max(simulation.Seconds, inputHorizon - inputOrigin);
            simulation.AdvanceTo(target, runtimeSettings.MaximumStepsPerFrame);
            Publish(target - simulation.Seconds > simulation.StepSeconds * 2 ?
                "Preview simulation catching up. No fixed ticks or timestamped inputs were discarded." :
                simulation.RejectedOldInputs > 0 ? "Late input delivery: " + simulation.RejectedOldInputs + " old events rejected. Inspect input update mode." : "");
        }
        public void BeginPractice()
        {
            if (Active || failed || shell == null || shell.Mode != SessionMode.LocalPreview || shell.Screen != ShellScreen.Match) return;
            if (owner != null && owner != this) { Fail("Only one Rally Practice simulator may be active."); return; }
            if (shell.LastFrame == null) return;
            basis = shell.LastFrame.Snapshot;
            configuration = basis.Configuration;
            if (!PracticeRosterReady())
            { unavailable = "Waiting for the four reserved preview inputs to become ready."; return; }
            if (InputSystem.settings.updateMode != InputSettings.UpdateMode.ProcessEventsInDynamicUpdate)
            { Fail("Rally Practice requires Input System events in Dynamic Update for timestamped keyboard input."); return; }
            try
            {
                if (settings == null) throw new InvalidOperationException("Assign RallyPracticeSettings to the local provider.");
                settings.ValidateSettings();
                runtimeSettings = Instantiate(settings); // Freeze the tuning for this diagnostic session.
                runtimeCourt = Instantiate(settings.CourtArt); runtimeSettings.CourtArt = runtimeCourt;
                simulation = new RallyPracticeSimulation(runtimeSettings);
                owner = this; session = Guid.NewGuid(); publication = 0;PauseCount=0;LastPauseReason="";
                inputOrigin = InputState.currentTime;
                for (int i = 1; i <= 4; i++)
                    if (KeyHeld((PlayerSlot)i)) simulation.BlockUntilRelease((PlayerSlot)i);
                visuals = new RallyPracticeVisuals(shell.World, basis.Configuration.Players);
                Publish("");
                shell.SetLocalPreviewOverride(this);
                unavailable = "";
            }
            catch (Exception exception) { Fail("Rally Practice unavailable: " + exception.Message); }
        }
        private static bool KeyHeld(PlayerSlot slot)
        {
            var k = Keyboard.current;
            if (k == null) return false;
            return slot == PlayerSlot.A1 ? k.fKey.isPressed : slot == PlayerSlot.A2 ? k.gKey.isPressed :
                slot == PlayerSlot.B1 ? k.kKey.isPressed : k.lKey.isPressed;
        }
        private void OnKeyboardEdge(PlayerSlot slot, double timestamp, bool down)
        {
            if (!Active || Paused || !KeyboardFocused || timestamp<keyboardFocusSince || !PracticeRosterReady() ||
                shell.Mode != SessionMode.LocalPreview || shell.Screen != ShellScreen.Match) return;
            simulation.Enqueue(slot, timestamp - inputOrigin, down);
        }
        private void PausePractice(string reason)
        {
            if (!Active || paused && pauseReason == reason) return;
            if (!paused)
            {
                simulation.ClearPendingInput();PauseCount++;LastPauseReason=reason;
                Debug.LogWarning("Rally Practice paused ("+PauseCount+"): "+reason,this);
            }
            paused = true; pauseReason = reason;
            // Keep simulation, session, tick, ball, roster, visuals and contact opportunity.
            Publish(reason);
        }
        private void ResumePractice()
        {
            // Exclude the entire interruption from simulation time. Never catch up the outage
            // or replay input received while menus/technical pause had gameplay disabled.
            inputOrigin = inputHorizon - simulation.Seconds;
            simulation.ClearPendingInput();
            for (int i = 1; i <= 4; i++)
                if (KeyHeld((PlayerSlot)i)) simulation.BlockUntilRelease((PlayerSlot)i);
            paused = false; pauseReason = "";
            if(shell.Lobby!=null&&shell.Lobby.UsesNetworkRackets)
            {
                // Refresh source metadata after the new ACK, preserving slot/avatar/hand and
                // this local game's identity. Fixture hashes still claim no canonical setup.
                configuration=new MatchConfiguration(shell.Lobby.Snapshot.RosterRevision,configuration.RulesRevision,
                    configuration.ConfigurationSha256,shell.Lobby.Snapshot.Slots.Select(s=>s.ToPreviewBinding()),configuration.Rules);
            }
            Publish("");
        }
        private void LateUpdate()
        {
            if (Active && shell.Mode == SessionMode.LocalPreview && shell.Screen == ShellScreen.Match)
                visuals?.Present(simulation);
        }
        public void ResetPractice()
        {
            if (!Active) return;
            StopPractice(); suppressAutoStart = false; BeginPractice();
        }
        public void StopPractice()
        {
            visuals?.Dispose(); visuals = null;
            simulation = null; published = null; failed = paused = false; pauseReason = "";
            if (runtimeSettings != null) Destroy(runtimeSettings); runtimeSettings = null;
            if (runtimeCourt != null) Destroy(runtimeCourt); runtimeCourt = null;
            if (owner == this) owner = null;
            if (shell != null) shell.SetLocalPreviewOverride(null);
            if (rateChanged)
            { Application.targetFrameRate = previousFrameRate; QualitySettings.vSyncCount = previousVSync; rateChanged = false; }
            unavailable = "Rally Practice is not active.";
        }
        private void Fail(string message)
        {
            StopPractice(); failed = true; unavailable = message;
            shell.SetLocalPreviewOverride(this); // Visible failure; no mock-fixture fallback while selected.
            Debug.LogError(message, this);
        }
        private void CycleRenderRate()
        {
            if (!rateChanged) { previousFrameRate = Application.targetFrameRate; previousVSync = QualitySettings.vSyncCount; rateChanged = true; rateIndex = 0; }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = renderRates[rateIndex++ % renderRates.Length];
            Debug.Log("Rally Practice requested render cap " + Application.targetFrameRate + ". Actual render rate must be measured by the tester.", this);
        }
        private void Publish(string warning)
        {
            var networkWarning=shell.Lobby?.RacketAdapter?.MatchWarning;
            if(!paused&&!string.IsNullOrEmpty(networkWarning))warning=string.IsNullOrEmpty(warning)?networkWarning:warning+" "+networkWarning;
            if (!string.IsNullOrEmpty(visuals?.Warning)) warning = string.IsNullOrEmpty(warning) ? visuals.Warning : warning + " " + visuals.Warning;
            ulong batch = ++publication;
            var avatars = new List<AvatarState>();
            var statuses = new List<SlotHudStatus>();
            foreach (var binding in configuration.Players)
            {
                PlayerSlot slot = binding.Slot;
                bool eligible = simulation.EligibleSlot == slot;
                var mode = simulation.Phase == PracticePhase.Ready || simulation.Phase == PracticePhase.Toss ?
                    slot == simulation.Server ? MovementMode.Serving : slot == simulation.FirstReceiver ? MovementMode.Receiving : MovementMode.Covering :
                    eligible ? MovementMode.Intercepting : MovementMode.Covering;
                avatars.Add(new AvatarState(slot, World(simulation.Position(slot)), World(paused ? Vector3.zero : simulation.Velocity(slot)),
                    (int)slot <= 2 ? Mathf.PI : 0, World(simulation.Target(slot)), mode, simulation.EligibleSlot ?? slot));
                var lobbySlot = shell.Lobby?.Snapshot?.At(slot);
                var health = shell.Lobby != null && shell.Lobby.UsesNetworkRackets && lobbySlot?.Stage != LobbyStage.Ready ?
                    shell.Lobby.RacketAdapter.CanContinueMatch ? InputHealth.AwaitingReadiness :
                    lobbySlot?.Stage == LobbyStage.Disconnected ? InputHealth.Disconnected : InputHealth.AwaitingReadiness : InputHealth.Ready;
                statuses.Add(new SlotHudStatus(slot, health, "Keyboard " + PlayerSlotView.KeyFor(slot)));
            }
            var events = new List<VisualEvent>(); var timing = new List<TimingFeedback>(); var contacts = new List<ContactEffectEvent>(); uint index = 0;
            foreach (var item in simulation.DrainFeedback())
            {
                var key = new VisualEventKey(session, 1, batch, index++);
                if (item.Outcome == PracticeOutcome.GoodTiming || item.Outcome == PracticeOutcome.FloorBounce)
                    contacts.Add(new ContactEffectEvent(key,item.Outcome == PracticeOutcome.GoodTiming ? ContactEffectKind.RacketContact : ContactEffectKind.GroundBounce,
                        ContactEffectOrigin.LocalPreview,World(item.Position),item.Outcome==PracticeOutcome.GoodTiming?item.Slot:(PlayerSlot?)null));
                TimingResult? result = item.Outcome == PracticeOutcome.GoodTiming ? TimingResult.GoodTiming :
                    item.Outcome == PracticeOutcome.TooEarly ? TimingResult.TooEarly :
                    item.Outcome == PracticeOutcome.TooLate ? TimingResult.TooLate : (TimingResult?)null;
                if (result.HasValue) timing.Add(new TimingFeedback(key, item.Slot, result.Value));
                RuleEventKind? kind = item.Outcome == PracticeOutcome.Tossed ? RuleEventKind.TossStarted :
                    item.Outcome == PracticeOutcome.TossCancelled ? RuleEventKind.TossCancelled : (RuleEventKind?)null;
                if (kind.HasValue) events.Add(new VisualEvent(key, kind.Value, simulation.RallyId, item.Slot,
                    null, false, 0, (ulong)(item.Seconds / simulation.StepSeconds), 1));
            }
            var serve = new ServeState(simulation.Phase == PracticePhase.Ready ? ServePhase.Ready :
                simulation.Phase == PracticePhase.Toss ? ServePhase.Toss : simulation.Phase == PracticePhase.Resetting ? ServePhase.Interrupted :
                simulation.FirstReturnPending ? ServePhase.InFlight : ServePhase.Rally,
                simulation.Server, simulation.FirstReceiver, ServiceSide.Deuce, 1, simulation.StrokeAttempted, false,
                simulation.TossId, basis.Serve.ServiceOrder, basis.Serve.ReceivingOrder, 0, simulation.Server);
            var score = new ScoreState(PointScore.Love, PointScore.Love, 0, 0, 0, 0, false, 0, 0, Array.Empty<CompletedSet>());
            var snapshot = new MatchSnapshot(session, batch, simulation.Tick, (uint)runtimeSettings.TickDurationUs,
                configuration, new BallState(World(simulation.BallPosition), World(simulation.BallVelocity), runtimeSettings.BallRadius, 1),
                avatars, serve, new RallyState(simulation.RallyId, simulation.LastHitter, simulation.LastBounceTeam,
                    simulation.BounceCount, false, simulation.FirstReturnPending,
                    simulation.EligibleSlot.HasValue ? 1u << ((int)simulation.EligibleSlot.Value - 1) : 0u,
                    simulation.ContactId, simulation.BounceId, null), score, true,
                paused ? MatchPhase.Paused : simulation.Phase == PracticePhase.Ready ? MatchPhase.Ready : MatchPhase.Playing, null,
                simulation.RallyId, simulation.Tick * (uint)runtimeSettings.TickDurationUs, Guid.Empty, 0);
            PracticeSample cue = !paused && simulation.ContactSeconds.HasValue ? new PracticeSample(simulation.Seconds,
                simulation.ContactSeconds.Value, simulation.EligibleSlot.Value, World(simulation.ContactPosition), World(simulation.LandingPosition)) : null;
            string rate = rateChanged ? " / requested render cap " + Application.targetFrameRate : "";
            published = new PresentationFrame(snapshot, 1, batch, events, new HudProjection("Rally Practice", statuses, timing,
                cue, warning, unscoredPractice: true, notice: paused ? "PAUSED / rally preserved / automatic reconnect" : simulation.Notice + rate),contacts);
        }
        private static WorldVector World(Vector3 value) => new WorldVector(value.x, value.y, value.z);
        private void OnApplicationFocus(bool focus)
        {
            windowFocused=focus;
            if(focus)keyboardFocusSince=InputState.currentTime;
            if(!Active)return;
            if(NetworkRacketPreview)
            {
                // Focus is not Pi liveness. Retire keyboard edges without resetting the
                // rally, external racket targets, avatar pose or network readiness.
                simulation.ClearPendingInput();
                if(focus)for(int i=1;i<=4;i++)if(KeyHeld((PlayerSlot)i))simulation.BlockUntilRelease((PlayerSlot)i);
                return;
            }
            if(!focus)PausePractice("Paused / return to the Game view to continue.");
        }
        private void OnDisable()
        {
            if (subscribed && shell != null) shell.Input.PreviewKeyboardEdge -= OnKeyboardEdge;
            if (subscribed) InputSystem.onBeforeUpdate -= CaptureInputHorizon;
            subscribed = false; if (Active || failed) StopPractice();
        }
    }
}
