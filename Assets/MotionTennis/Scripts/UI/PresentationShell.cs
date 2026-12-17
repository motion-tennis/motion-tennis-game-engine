using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    public enum ShellScreen { Start, Lobby, Match, Results }
    public enum SessionMode { LocalPreview, ConnectedSession }

    [Serializable]
    public sealed class ShellBindings
    {
        public GameObject[] Screens;
        public Button LocalPreview;
        public Button ConnectedSession;
        public Button LobbyBack;
        public Button OpenMatch;
        public Button MatchBack;
        public Button ResultsBack;
        public Button[] FixtureButtons;
        public GameObject FixtureToolbar;
        public TMP_Text Mode;
        public TMP_Text MatchMode;
        public TMP_Text ProviderStatus;
        public TMP_Text Error;
        public GameObject ErrorBanner;
        public TMP_Text Score;
        public TMP_Text SnapshotIdentity;
        public TMP_Text Event;
        public TMP_Text InputHint;
        public TMP_Text Results;
        public PlayerSlotView[] PlayerSlots;
        public TeamSnapshotConsumer TeamA;
        public TeamSnapshotConsumer TeamB;
        public InputSystemUIInputModule InputModule;
        public EventSystem EventSystem;
    }

    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PresentationShell : MonoBehaviour
    {
        [SerializeField] private MotionTennisTheme theme;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MockMatchProvider previewProvider;
        [Tooltip("Optional future adapter implementing IMatchPresentationProvider. Mock providers are rejected here.")]
        [SerializeField] private MonoBehaviour connectedProvider;
        [SerializeField] private ShellBindings view;
        [SerializeField] private PresentationInputRouter input;
        [SerializeField] private SharedMatchWorld world;
        [SerializeField] private LobbyCoordinator lobby;
        private int providerReadFrame = -1;
        private IMatchPresentationProvider provider;
        private MonoBehaviour localPreviewOverride;
        public bool LocalPreviewOverrideActive => localPreviewOverride != null;
        private readonly VisualEventHistory history = new VisualEventHistory();
        public SessionMode Mode { get; private set; }
        public ShellScreen Screen { get; private set; }
        public PresentationFrame LastFrame { get; private set; }
        public int DisplayedEventCount { get; private set; }
        public int PreviewSwingCount { get; private set; }
        public string VisibleError => view.ErrorBanner.activeSelf ? view.Error.text : string.Empty;
        public TeamSnapshotConsumer TeamA => view.TeamA;
        public TeamSnapshotConsumer TeamB => view.TeamB;
        public PresentationInputRouter Input => input;
        public ShellBindings Bindings => view;
        public SharedMatchWorld World => world;
        public event Action BackAtStartRequested;
        public event Action BackAtLobbyRequested;
        public MockMatchProvider PreviewProvider => previewProvider;
        public LobbyCoordinator Lobby => lobby;
        public void ConfigureLobby(LobbyCoordinator value) => lobby = value;
        public bool HasConnectedProvider => connectedProvider != null && connectedProvider is IMatchPresentationProvider adapter && !adapter.IsMock;
        public string ConnectedAvailability => !HasConnectedProvider ? "Unavailable / no real provider configured" :
            Mode == SessionMode.ConnectedSession && LastFrame != null ? "State provider available / hardware unverified" :
            "Provider configured / session state not checked";
        public void ConfigureWorld(SharedMatchWorld value) => world = value;

        public void Configure(MotionTennisTheme value, InputActionAsset actions, MockMatchProvider mock,
            PresentationInputRouter router, ShellBindings bindings)
        { theme = value; inputActions = actions; previewProvider = mock; input = router; view = bindings; }

        private void Awake()
        {
            input.Initialize(inputActions, view.InputModule);
            input.SwingRequested += OnSwing;
            input.BackRequested += OnBack;
            view.LocalPreview.onClick.AddListener(() => { SetSessionMode(SessionMode.LocalPreview); ShowScreen(ShellScreen.Lobby); });
            view.ConnectedSession.onClick.AddListener(() => { SetSessionMode(SessionMode.ConnectedSession); ShowScreen(ShellScreen.Start); });
            view.LobbyBack.onClick.AddListener(() => ShowScreen(ShellScreen.Start));
            view.OpenMatch.onClick.AddListener(() => { if (lobby != null) lobby.RequestStart(); else ShowScreen(ShellScreen.Match); });
            view.MatchBack.onClick.AddListener(() => ShowScreen(ShellScreen.Lobby));
            view.ResultsBack.onClick.AddListener(() => ShowScreen(ShellScreen.Lobby));
            for (int i = 0; i < view.FixtureButtons.Length; i++)
            {
                var fixture = (MockFixture)i;
                view.FixtureButtons[i].onClick.AddListener(() => SelectFixture(fixture));
            }
            SetSessionMode(SessionMode.LocalPreview);
            ShowScreen(ShellScreen.Start);
        }

        public void SetConnectedProvider(MonoBehaviour adapter)
        {
            connectedProvider = adapter;
            if (Mode == SessionMode.ConnectedSession) SetSessionMode(Mode);
        }

        // Explicit local-only replacement. A mock can never become a connected provider.
        public void SetLocalPreviewOverride(MonoBehaviour adapter)
        {
            if (adapter != null && (!(adapter is IMatchPresentationProvider p) || !p.IsMock))
                throw new ArgumentException("A local preview override must be an explicitly mock presentation provider.");
            localPreviewOverride = adapter;
            if (Mode != SessionMode.LocalPreview) return;
            provider = adapter != null ? (IMatchPresentationProvider)adapter : previewProvider;
            ClearPreviewEventHistory();
            UpdateContext();
        }

        public void SetSessionMode(SessionMode mode)
        {
            Mode = mode;
            provider = mode == SessionMode.LocalPreview ?
                (localPreviewOverride != null ? (IMatchPresentationProvider)localPreviewOverride : previewProvider) :
                connectedProvider as IMatchPresentationProvider;
            if (mode == SessionMode.ConnectedSession && provider != null && provider.IsMock) provider = null;
            history.Clear(); DisplayedEventCount = 0; PreviewSwingCount = 0;
            LastFrame = null;
            view.ErrorBanner.SetActive(false);
            if (world != null) world.SetFrame(null);
            view.TeamA.Present(null); view.TeamB.Present(null);
            view.Mode.text = mode == SessionMode.LocalPreview ? "LOCAL PREVIEW / MOCK DATA" : "CONNECTED SESSION";
            if (view.MatchMode != null) view.MatchMode.text = view.Mode.text;
            view.Event.text = "No new visual events";
            input.SetGameplayContext(false);
            RefreshProvider();
            UpdateContext();
        }

        public void ShowScreen(ShellScreen screen)
        {
            if (screen == ShellScreen.Match && lobby != null && !lobby.IsPreparedForFrame()) screen = ShellScreen.Lobby;
            if ((screen == ShellScreen.Match || screen == ShellScreen.Results) && LastFrame == null)
                screen = ShellScreen.Start;
            Screen = screen;
            for (int i = 0; i < view.Screens.Length; i++) view.Screens[i].SetActive(i == (int)screen);
            if (lobby != null)
            {
                var warning = view.ErrorBanner.GetComponent<RectTransform>();
                warning.anchoredPosition = screen == ShellScreen.Start ? new Vector2(48, -1008) :
                    screen == ShellScreen.Lobby ? new Vector2(48, -140) : new Vector2(430, -104);
                warning.sizeDelta = screen == ShellScreen.Start ? new Vector2(1824, 56) :
                    screen == ShellScreen.Lobby ? new Vector2(1824, 64) : new Vector2(1060, 64);
            }
            UpdateContext();
            var focus = screen == ShellScreen.Start ? view.LocalPreview : screen == ShellScreen.Lobby ?
                view.OpenMatch : screen == ShellScreen.Results ? view.ResultsBack : view.MatchBack;
            if (!input.GameplayEnabled && !(screen == ShellScreen.Match && LastFrame?.Snapshot.Phase == MatchPhase.Playing))
                view.EventSystem.SetSelectedGameObject(focus.gameObject);
        }

        public void SelectFixture(MockFixture fixture)
        {
            if (Mode != SessionMode.LocalPreview || !ReferenceEquals(provider, previewProvider)) return;
            previewProvider.SelectFixture(fixture);
            RefreshProvider();
            ShowScreen(fixture == MockFixture.Finished ? ShellScreen.Results : ShellScreen.Match);
        }

        private void LateUpdate()
        {
            RefreshProvider();
            if (lobby != null) view.OpenMatch.interactable = string.IsNullOrEmpty(lobby.FirstUnmet);
        }
        public void PauseLocalPreviewForSetup()
        {
            if (Mode != SessionMode.LocalPreview || Screen != ShellScreen.Lobby) return;
            previewProvider.SelectFixture(MockFixture.Paused); RefreshProvider(); input.SetGameplayContext(false);
        }
        public void ClearPreviewEventHistory() { history.Clear(); DisplayedEventCount = 0; PreviewSwingCount = 0; }

        private void RefreshProvider()
        {
            if (providerReadFrame == Time.frameCount) return;
            providerReadFrame = Time.frameCount;
            if (Mode == SessionMode.ConnectedSession && !HasConnectedProvider) provider = null;
            if (provider == null || !provider.TryGetFrame(out var frame) || frame == null)
            {
                string reason = provider == null ? "Connected Session unavailable: no real state provider is configured." :
                    string.IsNullOrWhiteSpace(provider.UnavailableReason) ? "State provider has no available snapshot." : provider.UnavailableReason;
                view.Error.text = reason;
                view.ErrorBanner.SetActive(true);
                view.ProviderStatus.text = "Unavailable / no mock fallback";
                view.OpenMatch.interactable = false;
                if (LastFrame != null)
                {
                    LastFrame = null;
                    if (world != null) world.SetFrame(null);
                    view.TeamA.Present(null); view.TeamB.Present(null);
                    view.Score.text = "Score unavailable";
                    input.SetGameplayContext(false);
                }
                return;
            }
            if (ReferenceEquals(frame, LastFrame)) return;
            LastFrame = frame;
            if (world != null) world.SetFrame(frame);
            view.ErrorBanner.SetActive(frame.Snapshot.Phase == MatchPhase.Paused);
            view.Error.text = string.IsNullOrEmpty(frame.Hud?.Warning) ? "Technical pause / input unavailable. No point is awarded." : frame.Hud.Warning;
            view.ProviderStatus.text = provider.DisplayName;
            view.OpenMatch.interactable = provider.IsMock || frame.Snapshot.Phase != MatchPhase.Paused;
            ApplyFrame(frame);
            UpdateContext();
        }

        private void ApplyFrame(PresentationFrame frame)
        {
            // One provider read, one immutable frame, two consumers; never poll per camera.
            view.TeamA.Present(frame);
            view.TeamB.Present(frame);
            var snapshot = frame.Snapshot;
            view.Event.text = snapshot.Phase + " / no new visual events";
            foreach (var slot in view.PlayerSlots) slot.gameObject.SetActive(false);
            foreach (var player in snapshot.Configuration.Players)
            {
                int index = (int)player.Slot - 1;
                if (index < 0 || index >= view.PlayerSlots.Length) continue;
                view.PlayerSlots[index].gameObject.SetActive(true);
                view.PlayerSlots[index].Bind(player, theme, provider.IsMock);
            }
            view.Score.text = $"TEAM A    {FormatPoints(snapshot.Score, Team.A)} : {FormatPoints(snapshot.Score, Team.B)}    TEAM B\n" +
                $"Games {snapshot.Score.GamesA}:{snapshot.Score.GamesB}    Sets {snapshot.Score.SetsA}:{snapshot.Score.SetsB}";
            view.SnapshotIdentity.text = $"{snapshot.Phase} / v{snapshot.StateVersion} / tick {snapshot.SimulationTick}\n" +
                $"Server {snapshot.Serve.ServerSlot} / {snapshot.Serve.Phase} / attempt {snapshot.Serve.Attempt}";
            view.Results.text = snapshot.Winner.HasValue ? $"TEAM {snapshot.Winner.Value} WINS\n" +
                $"Sets {snapshot.Score.SetsA}:{snapshot.Score.SetsB}\nCompleted-match fixture" : "No completed-match result in this fixture";
            foreach (var item in frame.OrderedEvents)
            {
                if (!history.TryRemember(item.Key)) continue;
                DisplayedEventCount++;
                view.Event.text = item.Kind == RuleEventKind.LegalContact ? "Ball contact / " + item.Slot :
                    item.Kind == RuleEventKind.EndsChanged ? "Court ends changed / team views preserved" :
                    item.Kind == RuleEventKind.TechnicalPause ? "Technical pause / waiting to resume" : item.Kind.ToString();
            }
        }

        private static string FormatPoints(ScoreState score, Team team)
        {
            if (score.Tiebreak) return (team == Team.A ? score.TiebreakPointsA : score.TiebreakPointsB).ToString();
            var point = team == Team.A ? score.PointsA : score.PointsB;
            return point == PointScore.Love ? "0" : point == PointScore.Fifteen ? "15" :
                point == PointScore.Thirty ? "30" : point == PointScore.Forty ? "40" : "AD";
        }

        private void UpdateContext()
        {
            bool canSwing = Mode == SessionMode.LocalPreview && Screen == ShellScreen.Match &&
                LastFrame != null && (LastFrame.Snapshot.Phase == MatchPhase.Playing ||
                (LocalPreviewOverrideActive || previewProvider.HudPreviewEnabled) && LastFrame.Snapshot.Phase == MatchPhase.Ready);
            previewProvider.PreviewPlaybackActive = !LocalPreviewOverrideActive && Mode == SessionMode.LocalPreview && Screen == ShellScreen.Match;
            input.SetGameplayContext(canSwing);
            view.InputHint.text = canSwing ? LocalPreviewOverrideActive ? "RALLY PRACTICE / F G K L: timed swing / F1: reset / F2: HUD fixtures / Escape: lobby" :
                "F / G / K / L: preview intents only. Escape: lobby. No ball simulation." :
                "UI focus active / swing actions disabled";
            view.FixtureToolbar.SetActive(Mode == SessionMode.LocalPreview && (Screen == ShellScreen.Match || Screen == ShellScreen.Results));
        }

        private void OnSwing(PlayerSlot slot)
        {
            PreviewSwingCount++;
            if (LocalPreviewOverrideActive) return;
            if (Mode == SessionMode.LocalPreview && previewProvider.HudPreviewEnabled) previewProvider.HandlePreviewInput(slot);
            view.InputHint.text = $"{slot}: swing intent {PreviewSwingCount} / no contact or score calculated";
        }

        private void OnBack()
        {
            if (Screen == ShellScreen.Start) { BackAtStartRequested?.Invoke(); return; }
            if (Screen == ShellScreen.Lobby && BackAtLobbyRequested != null) { BackAtLobbyRequested(); return; }
            ShowScreen(Screen == ShellScreen.Lobby ? ShellScreen.Start : ShellScreen.Lobby);
        }

        private void OnDestroy()
        {
            if (input == null) return;
            input.SwingRequested -= OnSwing;
            input.BackRequested -= OnBack;
        }
    }
}
