# Motion Tennis presentation previews

An accepted Pi-mock court match pauses and preserves its rally on actual disconnect/device failure or sustained readiness loss. Focus changes to Console, Inspector or the terminal and isolated timing warnings do not freeze network racket presentation. Background keyboard swings/shortcuts are ignored. Restart the same Python mock command after a disconnect: the same reviewed IDs/persons/hands are reinstalled and resumed only after fresh network evidence, without a new match or outage catch-up. Initial lobby setup and changed assignments still require confirmation. See [the stop/restart check](Design/Pi-Mock-Lobby.md#stoprestart-check-in-a-running-match). This change and its authored regression tests have not been executed by the agent.

Pi-mock rackets on the court: open **Motion Tennis > Network > Open Pi Mock Court Preview** (`Scenes/MotionTennisPiMockCourt.unity`), enter PlayMode and run Python. **Play / Local Preview** now opens the real lobby with **Connect Racket** instead of Add Keyboard Player. Review/confirm the four detected IDs, **Apply Racket Setup**, wait for the installation/resume barriers and select **Start Match**. Defaults suggest 101→A1, 102→A2, 103→B1, 104→B2 with manual selection available. The same separate rackets/athletes, one court/ball and both cameras remain; F/G/K/L still own local ball contacts. See [the lobby handoff](Design/Pi-Mock-Lobby.md) and [the pose/acceptance guide](Design/Pi-Mock-Rackets.md). This remains explicitly Mock, with no production collision or Connected Session fallback. Compilation, tests and visual/deformation checks were **not run by the agent**.

Pi/Unity 0.4 mock exchange: open **Motion Tennis > Network > Open Pi Mock Exchange Scene**, enter Play, then run `python Tools/PiMock/pi_mock.py` from the project root. Confirm the MOCK roster and resume in the Game window. This isolated diagnostic exchanges framed Protobuf over separate control/data TCP sockets, visualizes four racket poses and returns correlated no-contact results. It does not silently replace Rally Practice or claim hardware/gameplay readiness. See [the Python mock handoff](../../Tools/PiMock/README.md) for exact startup, pinned hashes, failure scenarios and user-run tests. Unity compilation, live exchange and tests have not been performed by the agent.

Player appearance/motion update: all imported athlete LODs and saved runtime instances explicitly bind the shared URP atlas material. `PlayerMotionPresentation` is the sole live pose owner in Rally Practice and character review, adding phased idle, snapshot-speed gait, planted-foot IK and bounded strokes for both hands. The simulator still owns root movement and every contact/result. Settings and a German step-by-step user checklist are in [Art/Characters/PLAYER-MOTION.md](Art/Characters/PLAYER-MOTION.md). Animation sources are editable C# plus the shared settings asset; existing Blender source and FBX rigs/LODs are retained. Unity compilation, tests and visual/deformation acceptance for this update were **not run by the agent**.

Step 10 adds **Art/Equipment** and the editable Blender source `SourceAssets/MotionTennis/Equipment/MotionTennisEquipment.blend`. Teal/coral rackets use grip-centred pivots and face markers; a separate 67 mm nominal ball, depth marker, optional short trail and pooled small contact effects are wired into the shared world. Local effects originate from successful simulator contacts/bounces; future connected effects require matching accepted canonical event identities. Use **Motion Tennis > Equipment > Reimport Equipment**; the optional **Create Equipment Prefabs** menu creates outer prefabs. In the character review scene, E/B are explicitly labeled diagnostic flash/dust previews. See `Art/Equipment/README.md` for settings, sockets, visual sizing, event gating and user-owned acceptance. Blender exports completed; no Unity compilation, rendering or tests were started by the agent.

Step 09 adds original rigged athlete assets in **Art/Characters**, with an editable Blender source at `SourceAssets/MotionTennis/Characters/MotionTennisPlayers.blend`. A shared 22-joint skeleton, four silhouette variants, three LODs, a shared 2K atlas and a separate racket are exported as FBX. The existing Rally Practice now uses these models when Unity has imported a valid Humanoid Avatar and a positive asset basis; otherwise it explicitly warns and keeps the capsule. Use **Motion Tennis > Players > Reimport Character Family**, then **Report Imported Models**. **Create Character Review Scene and Prefabs** prepares a user-operated two-team art review. See `Art/Characters/README.md` for source/customization, axes, sockets, limits and pending acceptance. Blender asset generation/export completed; Unity compilation/import, views, skin deformation and grip verification remain user-owned and unrun by the agent.

Step 08 adds **Prototype/MotionTennisRallyPractice.unity**, now the first enabled build scene. It contains an opt-in isolated keyboard simulator, four auto-running capsule avatars with cosmetic rackets, one shared ball and the existing two-camera HUD. Open that scene, choose Play, add four keyboard players and start. F/G/K/L are rising-edge timed inputs; the server presses twice with release between toss and overhead attempt. F1 resets, F2 switches to/from the separate HUD fixtures, and F3 requests 30/60/144 render caps for manual comparison. This is explicitly **Rally Practice**, with no match scoring or automatic returns. All simulator code, settings, scene and deterministic test examples live under `Prototype/`. See `Prototype/RALLY-PRACTICE.md` for tuning, contact assistance, production boundary and the user's test handoff. Implementation has not been compiled or run by the agent; editor, visual and render-rate verification are pending user execution.

Step 07 adds **Scenes/MotionTennisHUD.unity**, now the first enabled build scene. Its shared provider-driven score, serve hints, per-team status, separate timing/point feedback and optional local practice cues are described in `Design/HUD-Handoff.md`. Start through the four-player lobby, then use Previous/Next for HUD fixtures or Timing Practice for the scripted local exercise. Connected mode never shows preview contact predictions. Earlier scenes below remain available as historical previews.

Step 06 adds **Scenes/MotionTennisLobby.unity**, retained as the lobby preview. Play enters an empty four-slot lobby. Select each slot and Add Keyboard Player, or inspect explicitly Mock connection/barrier fixtures. Normal doubles preview requires four ready slots; the disabled Start Match button explains the first unmet condition. Details, hand changes, safe reassignment and reserved-slot reconnects are implemented with a replaceable status/control adapter. See `Design/Lobby-Handoff.md` for behavior, integration limits and verification.

Step 05 adds **Scenes/MotionTennisStart.unity**, retained as the earlier first-use preview. Press Play for the court-backed start interface, keyboard setup, How to Play, working presentation settings and Quit. Play enters the labeled Local Preview lobby. Connected Session shows an explicit unavailable state without a real provider. Arrow keys, Enter, Escape and pointer navigation work across the panels. See `Design/Start-Interface-Handoff.md` for reusable prefabs, settings behavior, checks and remaining desktop verification.

Step 04 adds **Scenes/MotionTennisSplitScreen.unity**, retained as a dedicated camera preview. Open it and press Play for the integrated one-court, four-avatar, one-ball preview with Team A above Team B. Choose Local Preview, open Match and browse the six fixed fixtures, including High ball. Both team cameras consume the same immutable frame; court-end changes move the cameras and preserve team ownership. See `Design/Split-Screen-Handoff.md` for coordinate conversion, serialized camera tuning, render/UI/audio setup, verification and remaining camera work. The original foundation scene described below remains available as a reference.

Step 02 implements a local UI shell in the existing Unity project. It uses the Courtside palette from `Design/motion-tennis-design-tokens.json`, with bundled Liberation Sans SDF as the available TextMeshPro preview font. The detailed screens, models, camera framing, ball simulation and hardware transport remain later tasks.

## Open and run

Open `Assets/MotionTennis/Scenes/MotionTennisPreview.unity` in Unity **6000.2.0f1** and press Play to inspect the original step 02 shell. It is retained in Build Settings with the original sample scene. If regenerating the initial assets in a clean checkout, use **Motion Tennis > Create Presentation Foundation**. The command preserves an already existing preview scene. **Motion Tennis > Split Screen > Create Preview Scene** assembles the integrated step 04 scene from this shell and the Court prefab, preserving an existing integrated scene.

Set the Game view to **Full HD (1920x1080)** or another **16:9** target, then fit its Scale slider to the panel. The scene is authored for the two desktop targets; a narrow Free Aspect editor panel is not the target layout. The first camera renders the shell once; the second camera's rendering is disabled while its snapshot consumer remains active. Actual split-camera rendering belongs to step 04.

- **Play / Local Preview** opens the four-slot mock lobby.
- **Open Match Preview** opens the shared-state inspection view. Both team cameras have snapshot consumers; the 3D views are placeholders.
- The **Ready**, **Rally**, **Paused**, **End change** and **Finished** buttons browse deterministic fixtures. Finished opens Results; Return to Lobby completes the screen flow.
- **Connected Session** visibly fails when its real provider is absent. A mock provider assigned to the connected slot is rejected. There is no automatic fallback.
- In the Rally or End change fixture, F/G/K/L emit local preview intents only. They cannot hit a ball or change a score. Escape returns to the lobby. Arrow keys, Enter and the pointer operate menus. A gamepad south button shares UI Submit and A1's preview action to exercise the release barrier; this is ordinary local input, not ESP32 pairing.

The fixture toolbar is a development control. Browsing may intentionally revisit older fixed versions; it does not model a real committed stream or a valid live match progression. All four lobby slots are fixed and explicitly mocked. Real pairing, calibration and readiness are deferred to step 06.

## Assets and boundaries

| Path | Purpose |
| --- | --- |
| `Scenes/MotionTennisPreview.unity` | Bootstrap, Canvas, EventSystem, four screen roots and two camera consumers |
| `Prefabs/UI/` | Reusable button, panel, status badge and player-slot prefabs |
| `UI/Theme/Courtside.asset` | Editable palette, font and reference typography |
| `UI/Input/MotionTennis.inputactions` | Dedicated UI and Gameplay action maps; template actions remain untouched |
| `Scripts/Data/` | Immutable internal match projection and publication/event identities |
| `Scripts/Input/PresentationInputRouter.cs` | Per-session cloned actions, UI/gameplay ownership and held-confirm release barrier |
| `Scripts/UI/PresentationShell.cs` | Screen flow and one provider read per LateUpdate |
| `Scripts/Presentation/TeamSnapshotConsumer.cs` | Camera-associated consumers of the exact same frame object |
| `Prototype/MockMatchProvider.cs` | Deterministic read-only fixtures; no simulation or networking |
| `Tests/` | EditMode data/identity checks and PlayMode flow, adapter and actual Input System checks |
| `UI/TextMeshPro/` | Unmodified locally bundled TMP Essential Resources, with original metadata and attribution |

The installed packages are URP **17.2.0**, Input System **1.14.1**, uGUI **2.0.0** and Unity Test Framework **1.5.1**. No package upgrade or new downloaded dependency is needed.

The theme supplies the initial authored prefab/scene style and runtime roster colors. Existing authored graphics retain their serialized styles; automatic live theme switching is not implemented in this foundation.

### Provider replacement

Implement `IMatchPresentationProvider` on a separate Unity `MonoBehaviour`, then assign it to the bootstrap's Connected Provider field, or pass it to `SetConnectedProvider`. Return one immutable `PresentationFrame` atomically on the Unity main thread. Cache the frame until a new publication arrives; the shell uses reference identity to avoid presenting an unchanged frame repeatedly. A provider that is unavailable returns false plus an explicit reason. There is no transport in this interface.

The shell polls the selected provider once per LateUpdate and gives both camera consumers the same frame, then updates score, roster and status from that frame. Cameras never poll providers independently. A transport worker must marshal validated publications to the main thread; it must not mutate Unity objects from a worker thread.

The copied state library targets .NET 8/C# 12. Unity uses its .NET Standard-compatible presentation classes instead of directly referencing that binary. This is an explicit projection, not another protocol or state store:

| Existing contract concept | Presentation projection |
| --- | --- |
| `MatchSnapshot` identity/version/tick/duration | `MatchSnapshot.GameSessionId`, `StateVersion`, `SimulationTick`, `TickDurationUs` |
| `MatchSetup.Configuration` and digest; `MatchState` roster/rules revisions | Immutable `MatchConfiguration`, `Players`, `MatchRules`, `ConfigurationSha256` |
| `MatchState.Ball` | Position, velocity, radius and calibration ID in `BallState` |
| `MatchState.Avatars` | Slot, root position, velocity, heading, target, movement mode and coverage owner in `AvatarState` |
| `MatchState.Serve` | All serve fields, stable service/receiving orders and tiebreak server in `ServeState` |
| `MatchState.Rally` | All rally/contact/bounce/point-result fields in `RallyState` |
| `MatchState.Score` | Ordinary/tiebreak points, games, sets and completed-set history in `ScoreState` |
| Match phase, winner, ends and point/time/reference fields | `MatchSnapshot.Phase`, `Winner`, `TeamANearEnd`, `PointId`, `StateTimePiUs`, `PiReferenceSessionId`, `PiReferenceClockId` |
| Publication writer epoch/batch and ordered `RuleEvent` entries | `PresentationFrame`, `VisualEvent`, `VisualEventKey(session, epoch, batch, event_index)` |

Enum values follow the existing shared contract. Wire zero values for an absent team/player become nullable values. Immutable collections are defensively copied. Configuration digests are hexadecimal text in this internal view; a future codec adapter must verify and join the actual setup/state references before presentation. No codec or fixture-to-wire conformance is claimed. Mock digests are visibly documented placeholders, not canonical setup hashes.

Rule-event order and publication identity are checked on frame construction. A bounded 256-key visual history suppresses repeated effects within its retained window. This is presentation deduplication, not commit acceptance or durable event retention; a connected adapter must respect the canonical publication lifecycle and handle gaps/reconnection explicitly. Per-sample decisions, electrical cues and measurement provenance remain the separate service/debug concerns; this step exposes rule events only.

World vectors retain the canonical right-handed metre coordinates. This shell does not convert them into world transforms yet. The later 3D adapter must implement and verify the explicit world-to-Unity handedness/rotation conversion. The cameras currently render no geometry and their UI summaries display the original coordinates.

In the real system the Raspberry Pi calculates ball/avatar/serve/rule/score changes, with the required `ball_state_request` / `ball_state_response` and atomic commit path. The separate C# service stores committed state. This Unity layer only presents that state. Local preview input callbacks are not production commands and cannot replace the continuous ESP32/camera path.

## Input ownership

The router clones the project's scoped action asset for the active shell and explicitly assigns that clone to `InputSystemUIInputModule`. Menus enable UI navigation/submit/cancel and disable Gameplay. A playing local fixture disables UI navigation/submit/cancel, preserves pointer interaction with preview controls and schedules Gameplay activation after the transition. Swings remain disarmed until an input update observes release. A held confirmation cannot become the first swing; a fresh press can. Paused/finished/unavailable/connected states disable preview gameplay actions.

## Task scope and verification

The user explicitly invoked prompt 02 after the design task. This authorizes this bounded UI/presentation slice while the shared ledger remains **S1, incomplete**. Documentation baseline: `45d22bda3720dfe7cc4aacbdc04d95da87be024e`; copied game-state baseline: `af232d580bbef197a7edf1a85c677c94b2212a04`. Neither repository nor its canonical contract is modified. Root Unity assets and the bootstrap Build Settings entry are the implementation scope.

Use **Motion Tennis > Checks > Run EditMode Checks** and **Run PlayMode Checks**. They run only the respective Motion Tennis test assembly and save NUnit XML to `Logs/MotionTennis-EditMode-tests.xml` and `Logs/MotionTennis-PlayMode-tests.xml`. Run these with a saved scene and outside Play mode. Test setup loads the preview scene; the test framework manages its own temporary scene/play state.

Actual verification results and remaining limitations are recorded in `Design/Unity-Presentation-Foundation-Handoff.md` after execution. A successful fixture or editor check does not establish hardware, protocol interoperability, motion processing or frame-rate performance. The next bounded tasks are court blockout (03) and real team-camera presentation (04); detailed menus and gameplay remain in their own prompts.
