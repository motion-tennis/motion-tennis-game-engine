# In-game HUD and optional practice cues — prompt 07

## Scope and baseline

The user authorized prompt 07 and explicitly skipped prompt 06's outstanding image review on 2026-12-01. The lobby retains its earlier 29 EditMode / 17 PlayMode results; skipping the images is not a new visual acceptance result. Central status remains **S1, incomplete**. Documentation baseline `45d22bda3720dfe7cc4aacbdc04d95da87be024e`; game-engine baseline `af232d580bbef197a7edf1a85c677c94b2212a04`. This authorized later presentation slice does not advance the global stage or alter Pi/store/protocol code.

Unity 6000.2.0f1, URP 17.2.0, Input System 1.14.1 and uGUI 2.0.0 are unchanged. Open `Assets/MotionTennis/Scenes/MotionTennisHUD.unity`, press Play, enter Local Preview, assign four keyboard players and Start Match. Earlier scenes are retained; runtime navigation still uses one scene with screen roots.

## HUD and controls

The single shared scoreboard formats provider team names, sets, games and 0/15/30/40/AD points, Deuce, Advantage and numeric tie-break values. It never awards points, chooses service order or determines a winner. Team A remains above Team B. Slot/key, readiness, server and first/second serve information occupy side gutters, leaving the central court render unobstructed. Reusable UI groups are in `Prefabs/UI/HUD`.

Previous/Next browses 19 explicitly named fixtures: Ready, ServeToss, ServeTiming, SecondServe, Rally, Deuce, Advantage, TieBreak, Fault, Let, TechnicalPause, PointTeamA, GoodTiming, TooEarly, TooLate, Practice, Disconnected, Stale and TrackingLost. Fixture changes may jump between example scores; they do not represent a played match. Local Preview remains visible.

In Ready, only the provider-selected server's assigned F/G/K/L key starts the scripted toss. The hint then becomes Time Your Serve. A subsequent server press produces a source timing result and a Rally sample; it does not calculate contact or a tennis point. SecondServe retains its server/attempt throughout the toss. Connected presentation displays the provider's actual serve phase.

## Events, health and prediction boundary

`PresentationFrame.Hud` is an optional immutable internal projection, not a wire-contract extension. Canonical ordered Fault, Let and Point events feed one shared match-event queue; source TimingFeedback identities feed only the relevant team's timing queue. Repeated identities are suppressed, messages have brief display durations and timing cannot create points. New sessions/epochs clear old feedback. A feedback backlog is explicitly signaled.

Disconnect, stale input, tracking loss, missing readiness and technical pauses remain visible independently of Details. Unknown latency/battery reads Unavailable; genuinely supplied zero remains zero. Future adapters must publish validated status and native-clock freshness. This HUD does not infer Pi-clock staleness from animation time. A missing connected provider never falls back to mock data.

Timing Practice explicitly enters the scripted local fixture. Practice Cues: On/Off uses the existing training preference. Cues are hidden outside practice and in every connected session, even if a connected frame contains practice-shaped metadata. `PreviewHudSimulation` supplies simulation seconds, one ball's kinematic arc, a scheduled contact time and an explicit landing position. The HUD directly samples these for the small approaching indicator above the active avatar and landing cross; there is no UI tween driving contact or landing prediction.

The practice window is a proposed ±0.15 s preview setting, not a measured latency claim. Only the active slot receives one timing result per cycle. Scores stay unchanged; other slots do not become computer opponents. This is not tennis physics, live contact detection, movement simulation or motion-controlled racket/serve implementation. Those remain separate tasks/provider responsibilities.

## Checks and exports

`Scripts/Hud` contains formatting, queues and presenter; `Prototype/PreviewHudSimulation.cs` contains local source behavior. The MockMatchProvider opts into this slice only in the new scene. The input router preserves menu/gameplay separation and held-confirm release while making unchanged contexts idempotent, so streaming samples do not repeatedly restart input arming.

Use Motion Tennis > Checks > Run EditMode Checks and Run PlayMode Checks for score projection, event deduplication, timing/point separation, server-only toss, source time, warning persistence, optional cues, streaming keyboard input and connected cue exclusion alongside earlier regressions. Motion Tennis > HUD > Verify and Capture HUD Fixtures checks all 19 fixtures at 1920×1080 and 1280×720, verifies text/control bounds, overflow, shared frame identity and feet/head/ball frustums, and writes real Unity renders to `Design/HUD-Previews`.

Offline exports pin source and feedback clocks while capturing and restore the training preference on exit. Normal practice uses the provider clock; brief feedback uses unscaled display time. One shared world, two cached world-camera textures and one UI-only camera/AudioListener are retained. Offline render requests are separate from the normal runtime render loop. No hardware, timing accuracy or measured performance is claimed. Editor results are pending until verification completes.
