# Motion Tennis: Unity UI, 3D Assets and Keyboard Preview Prompts

Prepared on 2026-11-05 from the local project copies. These are prompts for future work; no game implementation or 3D assets are delivered by this document.

## How to use this pack

Copy the **shared context** and then **one numbered prompt** into your coding or design tool. Complete and review one task before starting the next. The model prompts can also be used as briefs for Blender or a 3D generation tool; a rendered image is only a reference, not a Unity-ready 3D model.

Suggested working order:

1. Define the visual direction with prompt 01 and establish the Unity foundation with 02.
2. Build a simple court with 03 and the split-screen cameras with 04.
3. Implement the local keyboard preview with 08 using placeholder characters and rackets.
4. Build the start screen, lobby and HUD with 05, 06 and 07.
5. Replace placeholders using 09 and 10; add the animation layers with 11.
6. Add recovery and results with 12, then review the complete preview with 13.

### Inspected baseline and task boundary

- Documentation revision: `45d22bda3720dfe7cc4aacbdc04d95da87be024e`.
- Game-engine revision: `af232d580bbef197a7edf1a85c677c94b2212a04`.
- Central status at inspection: **S1, isolated component slices, incomplete**. This pack plans a bounded UI/asset/local-preview slice requested by the user. It does not release a later shared stage or claim integrated gameplay.
- The Unity project is at the workspace root, alongside the copied `documentation` and `motion-tennis-game-engine` folders. Do not create a second Unity project inside a copied repository.
- Local Unity configuration: **6000.2.0f1**, URP **17.2.0**, Input System **1.14.1**, uGUI **2.0.0**. These are inspected configuration values, not evidence of a successful editor build.
- The inspected Unity assets contain the URP template, a sample scene and template input actions. The copied game-engine repository contains a C# state-store library. A playable renderer and real controller integration are not established by these files.
- The copied schema/profile are the compatibility references, not private extensions. At inspection their SHA-256 values were `fddbb9d6adb73612ed1bd6681c4fa3c7d6d645b92786e9b1d685d2f96319d3c0` and `fd0d339d941cbaa0e6e94fcbef248616d486ec3469a6a5472be8c1e9bc1bd271`, respectively. Recheck before future integration; do not substitute historical ledger hashes for current file bytes.
- Current deliverable: this English prompt pack. Deferred: executing the prompts, hardware networking, controller firmware, tracking, Pi integration, authoritative rule changes and measured performance acceptance.

Read the current versions of these files before executing a Unity coding task:

- [Documentation contributor instructions](documentation/AGENTS.md)
- [Game-engine contributor instructions](motion-tennis-game-engine/AGENTS.md)
- [Central project status](documentation/docs/project-status.md)
- [Contribution workflow](documentation/docs/contribution-workflow.md)
- [Gameplay](documentation/docs/gameplay.md)
- [Player assignment](documentation/docs/player-assignment.md)
- [Game presentation and state ownership](documentation/docs/game-engine.md)
- [Coordinates and time](documentation/docs/coordinates-and-time.md)
- [Shared contract](documentation/spec/motion.proto) and [reference profile](documentation/spec/reference-profile.json)

## Shared context — prepend to each prompt

```text
We are building Motion Tennis in an existing Unity project on Windows. Inspect the actual project and applicable AGENTS.md files first. Keep all project code, comments, identifiers, documentation and visible UI text in English. Preserve existing work and use the installed Unity/URP/Input System versions; do not upgrade packages as part of a visual task.

GAME EXPERIENCE
- Four human-controlled players play doubles: Team A has A1 and A2; Team B has B1 and B2. Preserve these identities through movement, serving, front/back role changes and court-end changes.
- Interaction is inspired by the accessible timing and automatic positioning of Wii Tennis. Create an original visual identity, characters, models, icons and sounds.
- Avatars automatically run into position. Humans control swing timing and, later, body-relative racket gestures. Do not add manual running controls or automatic successful returns.
- Use one shared 3D court, one ball and two simultaneous elevated cameras behind the respective teams. For this preview, use a horizontal split: Team A above, Team B below. This layout is a proposed preview default, not a change to the shared specification.
- Each team sees its own players near the camera and opponents farther away. Court-end changes move the cameras while each team's viewport and player identities remain stable.
- Start with one keyboard swing button per slot: A1 = F, A2 = G, B1 = K, B2 = L. Make bindings configurable. Only a fresh press counts. There are no movement buttons.
- In the local preview, the assigned server presses their button once to toss, then again at the correct time to strike. Later, the real game uses a controller lift followed by an overhead swing.

PRESENTATION AND FUTURE MOTION
- Use an original, cheerful, restrained stylized 3D style: clear silhouettes, rounded forms, readable materials, limited clutter and strong ball visibility.
- Proposed art palette: navy UI, warm off-white panels, teal Team A, coral Team B and a bright yellow-green ball. Always pair team colors with A/B and A1/A2/B1/B2 labels.
- Characters need an in-place humanoid animation setup, a separate racket asset, left/right hand grip sockets and a body-relative motion layer. Avatar court translation and local arm/racket motion are separate responsibilities.
- Physical players remain at calibrated stations. Physical body translation does not move avatars around the virtual court. Webcam-first tracking remains constrained 2.5D; 3D graphics do not establish true 3D motion capture.
- Provide suitable hooks for future local pose/racket presentation without implementing IMU fusion, hardware discovery or authoritative contact detection in Unity rendering.

LOCAL PREVIEW AND PRODUCTION BOUNDARY
- The first playable artifact is explicitly labeled Local Preview. Its keyboard players, connection statuses and simulation are mocks.
- A local-only preview simulator may supply movement, ball trajectories and hit/miss examples to make the visual prototype playable. Keep it isolated under Assets/MotionTennis/Prototype, disconnected from real sessions and never active in production mode.
- Unity presentation reads snapshots and events through a replaceable provider. Use the existing typed match concepts and slot identities; any presentation DTOs or keyboard intents are internal adapters, not a new wire protocol.
- In the real system, ESP32 motion and webcam input are processed by the Raspberry Pi. The Pi calculates ball motion, avatar roots, hits, serve/rules and score. A separate C# service stores the committed state; Unity displays it. Keep the required ball_state_request/ball_state_response and atomic commit path intact.
- A future motion adapter must preserve that distributed path. Do not simply send a Unity-generated Hit command or replace the continuous controller stream with button events.
- Both cameras render the same snapshot and event sequence. Visual interpolation, racket animations and effects never award hits or points.
- Technical failures are distinct from ordinary mistimed swings. Tracking loss, stale state and controller disconnects do not award points. A per-swing miss alone is not necessarily a lost tennis point.

DELIVERY
Implement only the selected prompt. Put new Unity content under Assets/MotionTennis, preserving metadata and references. Inspect the existing UI system; use uGUI and TextMeshPro where available for a consistent preview. Keep tuning in serialized settings or ScriptableObjects. Use reusable prefabs and URP-compatible materials. Do not edit the copied backend or canonical contracts for a presentation task. Report actual changed files, setup steps, checks performed, known gaps and mocks. Never claim editor, device or performance checks that were not run. Record this as the requested local presentation/preview slice without advancing the central stage.
```

## 01 — Visual direction and interface design system

**Use with:** a UI designer, visual design model or Unity design agent.

```text
Using the shared Motion Tennis context, establish one coherent visual direction for the game's UI and 3D presentation.

Design an original approachable sports game with a stylized community tennis venue, rounded athletic avatars and a clear, compact interface. Make the experience readable from a couch and during a fast rally. Prioritize the ball, racket silhouette, player identity and service boxes.

Deliver a compact design sheet containing:
1. A palette with hex values, semantic status colors and Team A/Team B treatments.
2. Typography roles, spacing, corner radii, button states, icons, focus states and motion guidelines.
3. Matching wireframes for the start screen, four-player controller lobby, horizontal split-screen HUD, pause/reconnect overlay and match result screen.
4. A small art guide for court, characters, racket, ball and background props.
5. A proposed desktop layout at 1920x1080 and its adaptation to 1280x720. These are preview targets, not measured performance claims.

Show all four player slots and clear English labels. Use text and icons alongside color. Keep gameplay information separate from optional diagnostic details. Essential disconnect and tracking warnings must remain visible when diagnostics are hidden.

Use concise UI copy such as Play, Controller Setup, Local Preview, Ready, Waiting for Players and Press F to Swing. Do not add motion controls that cannot yet work. Present three key screens in the same style, and list the reusable Unity components needed to implement them. If producing images, describe them as design references, not implemented Unity screens.
```

## 02 — Unity presentation foundation and replaceable preview data

**Use with:** a Unity coding agent. **Dependency:** 01, or use the shared palette.

```text
Create the smallest reusable foundation for Motion Tennis UI and presentation in the existing Unity project. This task establishes a preview shell, not gameplay simulation or hardware networking.

Inspect the scene, input actions, packages and existing scripts. Create organized folders below Assets/MotionTennis for Scenes, Prefabs, Scripts, UI, Art, Materials and Prototype. Keep new input actions scoped to Motion Tennis instead of reusing template movement controls. Configure UI navigation and gameplay action maps so menu confirmation cannot also trigger a swing.

Provide a minimal bootstrap and screen flow for Start, Lobby, Match and Results. A small project may use one bootstrap scene with screen roots; avoid unnecessary scene-loading infrastructure. Add a theme asset and shared button, panel, status badge and player-slot prefabs.

Define a narrow read-only presentation provider for the full match snapshot and ordered visual events. Reuse the existing state concepts where practical, with an explicit mapping to player slots, ball, avatar roots, serve state and score. Keep this layer independent of transport. Add a clearly named MockMatchProvider with deterministic fixtures for ready, rally, paused, end-change and finished states.

Make Local Preview versus Connected Session explicit. Connected mode must fail visibly if its real provider is absent; it must never silently fall back to mock state. Ensure the selected provider can be replaced without rewriting the HUD, player views or cameras.

Acceptance: enter play mode into a readable preview shell, switch fixture states without null-reference errors, and show that both camera consumers receive the same snapshot. Report editor verification honestly. Defer ball simulation, networking and detailed screens to their separate prompts.
```

## 03 — Modular 3D tennis court and venue

**Use with:** Blender, a 3D asset tool or a Unity environment agent. **Dependency:** 01.

```text
Create an original stylized doubles tennis court and a small modular venue for Motion Tennis, intended for Unity URP and two elevated rear-team cameras.

The playable surface must clearly show the baseline, doubles sidelines, singles sidelines, service lines, center service line and center marks. Include a visually readable net with posts and a slight center sag. Keep court markings flush with the surface and prevent z-fighting. Use the project's configured geometry where present. If dimensions are absent, list proposed visual dimensions in a separate art configuration for review; do not invent or change authoritative collision geometry.

Create separate named objects for court surface, markings, net, posts, fence segments, benches, light poles and a few restrained background elements. Use a symmetrical, uncluttered venue so both teams receive comparable visibility. Keep fences, trees and spectators outside the main camera sightlines. Use simplified distant scenery, with no expensive crowd simulation or large open world.

Deliver real editable meshes and Unity-compatible exports where supported, with an asset manifest describing units, transforms, origins, materials and textures. Target 1 Unity unit = 1 metre after import. Keep the court centered at its geometric center and expose baseline/net anchors for camera and placement setup. Verify the import-axis conversion explicitly; asset-space orientation must not redefine the shared world frame.

Use a small shared URP material palette. Proposed preview budget: at most 60,000 triangles for the venue excluding characters, mostly 1K textures and 2K only for large surfaces if needed. These are art targets subject to profiling. Provide a simpler distant LOD for repeated props.

Include previews from behind both teams and an overhead layout. Deliver a Court prefab or a clear assembly guide. Acceptance: lines, net, players and ball remain readable in each half-height viewport, with no foreground obstruction. Separate visual geometry from any future Pi collision definition.
```

## 04 — Two synchronized team cameras and split-screen layout

**Use with:** a Unity coding agent. **Dependencies:** 02 and a court blockout.

```text
Implement the Motion Tennis two-team split-screen presentation using one court, one ball and four avatar roots.

Use a horizontal split by default: Team A in the upper viewport, Team B in the lower viewport. Each elevated camera sits behind its team's baseline and looks toward the opposite side. Frame the baseline players, net and relevant ball arc within the reduced viewport height. Expose camera distance, elevation, pitch, field of view and smoothing as serialized settings.

Keep each viewport assigned to its team for the entire match. When a fixture changes court ends, move the cameras to their teams' new ends. Do not rotate, mirror or duplicate the world or change input handedness. Add stable Team A and Team B labels and a subtle divider.

Update the world presentation once from one snapshot per render frame, then let both cameras render that same state. Do not advance simulation independently per camera. Verify the canonical right-handed world-to-Unity conversion explicitly, including rotations. Do not assume that matching axis names establish matching handedness.

Use viewport-relative UI roots for per-team indicators and a separate overlay for shared information. Prevent clipping and incorrect anchoring when switching between 1920x1080 and 1280x720. Configure URP cameras, lighting and audio so the setup has one active AudioListener and avoids duplicate UI rendering or unintended extra scene passes.

Acceptance: both views agree on ball contacts and score events; each team stays near its own camera; court-end changes preserve Team A above and Team B below; near players and high balls remain visible. Use fixture state for this task and document any camera tuning still required.
```

## 05 — Start screen and first-use interface

**Use with:** a Unity UI coding agent or UI design tool. **Dependencies:** 01 and 02.

```text
Create the Motion Tennis start interface in the existing visual style. Use a calm live or static court background, an original Motion Tennis wordmark and a clear menu hierarchy.

Primary actions: Play, Controller Setup, How to Play, Settings and Quit. In this development copy, Play enters a visibly labeled Local Preview setup. Show a separate Connected Session entry only with an honest availability state; it must not imply real hardware support exists.

Build a short How to Play panel explaining: four players, two teams, avatars run automatically, press your assigned swing button at the right moment, and only the server starts a toss. Show the current F/G/K/L keyboard bindings. Include a separate Coming Later note for controller-lift toss, overhead motion serve and motion-controlled rackets. Do not display a motion gesture as an active requirement for the keyboard preview.

Create keyboard and pointer navigation, clear focus and pressed states, a working back action and sensible default selection. Provide basic settings for volume, fullscreen/window mode, reduced motion and optional training cues. Only expose settings that actually work in this slice.

Use responsive anchors and a consistent Canvas Scaler. Keep readable contrast over the background. Use restrained transitions that do not delay input. Preserve the theme through the menu, help panels and settings.

Deliver reusable prefabs and connected navigation, not a flattened screenshot. Acceptance: a new user can open the game, understand automatic movement, identify the preview controls and reach the lobby without a dead-end button. Show how this flow behaves if the connected-session provider is unavailable.
```

## 06 — Four-player controller lobby, assignment and readiness

**Use with:** a Unity UI coding agent. **Dependencies:** 02 and 05.

```text
Build the Motion Tennis startup lobby where controllers can be connected and assigned to four stable slots: Team A contains A1/A2; Team B contains B1/B2.

Show two team panels, each with two player cards. Each card contains avatar preview, slot label, player name, selected hand, input source, connection status, calibration status and readiness. Put advanced controller/session information behind a details control. Identify teams with labels and color together.

In Local Preview, provide Add Keyboard Player and display the assigned key for each slot. Simulated controller discovery and failure scenarios must be explicitly labeled Mock. Allow all four keyboard slots on one keyboard for preview; a one-person practice harness may drive one selected slot but must be labeled diagnostic and must not silently add computer opponents.

Represent the future connected workflow honestly: discover controller, select team/slot and hand, identify the person through a guided gesture, explicitly confirm the binding, await association installation acknowledgement, then await the valid resume/readiness barrier. Show candidate, connecting, awaiting confirmation, calibrating, ready, disconnected and error states. Do not mark a real slot ready merely because a UI button was clicked.

Reject duplicate controller/person assignments, occupied slots and full teams. Discovery order and camera position must not select a team. Require four ready slots for normal doubles. Explain the first unmet start condition beside the disabled Start Match button. Local mock readiness must remain visibly distinct from real readiness.

Provide Reassign, Change Hand, Retry and Back actions in safe setup/paused states. A reconnect must preserve the reserved slot and request revalidation rather than silently transferring identity.

Deliver the lobby with mock success and failure fixtures and a replaceable status/control adapter. Acceptance includes four ready slots, only three ready slots, duplicate assignment, rejected confirmation, disconnect and reconnect. Hardware Wi-Fi discovery, pairing firmware and camera matching remain separate tasks.
```

## 07 — In-game HUD and optional timing practice cues

**Use with:** a Unity UI coding agent. **Dependencies:** 02 and 04.

```text
Create a compact Motion Tennis in-game HUD for the two-team split-screen. Keep the ball path, players and net unobstructed.

Provide one shared scoreboard showing team names, sets, games and current points. Render ordinary points as 0/15/30/40/AD, include Deuce and Advantage states, and switch to numeric points for a tie-break fixture. Read all values from the match provider; the HUD never calculates points, serving order or a match winner.

Within each team viewport, show A1/A2 or B1/B2 markers, their current swing keys/input hints and essential connection/readiness indicators. Mark the active server and first/second serve. During keyboard preview, show Press [key] to Toss, then Time Your Serve. Later connected mode displays the provider's actual serve phase.

Add brief, event-driven feedback such as Good Timing, Too Early, Too Late, Fault, Let and Point Team A. A swing-timing result and a tennis point result are different messages. Display each event once by identity, even if a snapshot is repeated. Do not award a point from a local animation or an ordinary missed swing.

For Local Preview only, add an optional training cue near the active avatar: a small approaching contact indicator and ball landing marker. It must be driven by preview simulation time, not a UI tween. Hide it by default outside practice; do not invent future-contact predictions for real connected mode.

Keep Local Preview visible. Make essential disconnect/stale/tracking warnings persist, with optional detailed diagnostics behind a toggle. Unknown latency or battery is shown as unavailable, never as a healthy zero.

Acceptance: check ready/serve/rally/deuce/tie-break/fault/let/technical-pause fixtures at both preview resolutions and verify that neither viewport receives duplicate or contradictory feedback.
```

## 08 — Local keyboard prototype: auto-running and timed swings

**Use with:** a Unity gameplay coding agent. **Dependencies:** 02, 03 blockout and 04.

```text
Implement a small playable, explicitly isolated Local Preview for Motion Tennis. This task is a visual interaction sandbox, not the authoritative production physics engine. Keep all simulator code under Assets/MotionTennis/Prototype and prevent it from running against real sessions.

Use a single local simulator and one shared match provider. Begin with capsule avatars, a visible racket and one ball. Four keyboard slots use F/G/K/L; a rising-edge press creates one timestamped local swing attempt for that slot. Holding or spamming a key must not create continuous contact. Add a configurable cooldown and clear rearming behavior.

Avatars run automatically. Predict a reachable interception target, assign one teammate to intercept, and let the partner cover useful space. Use bounded acceleration and speed, clamp targets to legal preview movement areas and stabilize arbitration so teammates do not swap targets every frame. Preserve server and designated first receiver roles. No WASD movement, teleporting or automatic racket contact.

Use a fixed-step preview simulation with gravity, floor bounce, net checks and a configurable return trajectory. A successful return requires the correct eligible player, a fresh swing, legal reach and an appropriate timing window around a defined contact opportunity. Evaluate timestamped input in simulation time, including events between ticks; do not make success depend on render frame rate or an animation frame. Define the contact opportunity and any assistance explicitly. Every successful outgoing trajectory comes from the preview simulator, never the racket animation.

Expose proposed tuning values for run speed, acceleration, reach, early/late windows, cooldown and return assistance in one preview settings asset. Add deterministic examples for early, successful and late swings, an out-of-reach attempt and both teammates pressing together. Use generous initial assistance while requiring a deliberate timed press. No press means no return. A noneligible player's press must not steal the contact.

Implement a minimal server-only two-press flow: first press tosses, second press attempts the overhead strike. Distinguish cancelled toss and attempted miss. Provide a diagnostic reset. If full rule simulation is absent, label the mode Rally Practice and reset rallies without inventing a normal scored match; exercise the scoreboard with separate fixtures.

Connect keyboard intents only to this simulator. Document the future production path: ESP32 plus webcam to Pi, required state query/response, accepted commit, then Unity presentation. Do not implement a Unity motion adapter that declares authoritative hits.

Acceptance: four avatars position automatically, deliberate timing changes results, holding a key cannot auto-return, both views show one ball/result, and results are consistent when the preview is exercised at different render rates. Report which checks were actually run and all rule/physics simplifications.
```

## 09 — Original player models, customization and humanoid rigs

**Use with:** Blender, a character artist or a 3D generation tool. **Dependency:** 01.

```text
Create an original stylized tennis player model family for Motion Tennis. The game shows four automatically moving athletes in half-height split-screen views, so prioritize silhouette, racket-hand readability and clear team identification.

Use rounded athletic proportions, friendly neutral faces, simple tennis clothing and readable shoes. Provide one reusable base mesh/rig with four visibly distinct variants through hair, clothing details and accessories. Both teammates share their team's teal or coral accents but retain individual identifiers. Add A1/A2/B1/B2 as optional Unity nameplates or replaceable patches rather than baking text permanently into a shared texture. Do not reproduce Nintendo/Mii characters or branded clothing.

Deliver a clean humanoid skeleton in a consistent reference pose, with sensible shoulder, elbow and wrist deformation for forehand, backhand and overhead reach. Provide feet suitable for in-place locomotion, two hand grip sockets, a neutral body/torso reference and an independent visual/rig hierarchy under an avatar root. Keep the racket separate. Support a chosen playing hand without mirroring the entire world or assuming negative scale is safe.

Proposed preview asset budget: 8,000-15,000 triangles per main character, at most three skinned material slots, one shared 1K or 2K atlas where practical, and simpler distant LODs. These are art targets, not proof of runtime performance.

Export editable source and FBX or another verified Unity-compatible format, with textures and clear unit/axis/scale notes. Use nonoverlapping UVs and URP-compatible material inputs. Put the root at the feet; document character height and socket axes. If the generation tool cannot deliver a usable rig, explicitly label its output as an unrigged mesh and provide the rigging handoff instead of claiming animation readiness.

Acceptance: inspect the model from both team camera distances, test shoulder/wrist deformation with an overhead pose, verify both racket grips, and ensure four variants remain distinguishable without relying only on color.
```

## 10 — Separate rackets, ball and restrained contact effects

**Use with:** a 3D artist, Blender or Unity asset agent. **Dependency:** 01; align with 09 sockets.

```text
Create a coordinated racket and ball asset set for Motion Tennis, ready for later body-relative motion control.

Make an original lightweight stylized tennis racket with a readable head, frame, throat, grip and butt cap. Keep it a separate asset from the character. Put the primary attachment pivot at the intended grip location, document local axes and provide a racket-face/contact-center marker plus a grip orientation reference. Confirm both left- and right-hand attachment with explicit offsets. Do not put the pivot at the mesh center or bake an overhead swing into the mesh.

Use teal and coral accent variants with a shared material structure. Simplify strings for the actual camera distance; avoid many tiny cylinders and transparency that disappears or aliases in split-screen. Proposed racket target: 1,000-3,000 triangles, at most two material slots. Keep a lightweight proxy representation for preview visualization; production collision geometry remains a Pi-owned contract concern.

Create a bright yellow-green ball with a simple readable seam, consistent real-world scale and no baked motion blur. Keep the visual mesh scale separate from the simulator's configured collision radius. Add a subtle ground/contact shadow or marker for depth. Any visibility assist must be explicitly visual and must not alter reach, ball state or hit timing.

Provide optional short ball trail, small impact flash and dust puff using pooled URP-compatible effects. Effects trigger from accepted or explicitly local-preview events, once per event identity. Avoid persistent glow or large particles that hide the ball or imply a successful hit before the result exists.

Deliver source meshes, exports, textures/materials and Unity prefabs or import notes. Acceptance: racket face, grip direction, ball and effects remain readable from both team cameras during forehand, backhand and overhead poses, with no doubled effects from split-screen rendering.
```

## 11 — In-place animation and future racket-motion presentation

**Use with:** a Unity animation agent. **Dependencies:** 02, 09 and 10; placeholders are acceptable initially.

```text
Build the Motion Tennis avatar presentation rig and animation controller around automatic movement and later motion-driven racket gestures.

Use a hierarchy with separate responsibilities: AvatarRoot for provider-supplied court position/heading, VisualRoot for the skinned character and cosmetic adjustments, a humanoid rig, hand/grip sockets and an independently attached racket. Disable animation root motion as a source of court translation. Use a locomotion blend tree driven by provider velocity, with idle, ready stance, forward/back/side movement and recovery.

Add upper-body or appropriate full-body presentation for toss, overhead serve, forehand, backhand, volley, mistimed swing, brief point celebration and technical pause. Blend layers so running and swings can coexist. Support playing-hand configuration and bounded shoulder/elbow/wrist IK. Prevent visible arm stretching beyond the configured rig limits.

For keyboard preview, trigger a canned swing from the local attempt and align its displayed contact phase with the preview result time. Account for animation lead-in; a button press must not always play a late-looking strike after a successful contact. Do not delay simulation to wait for an animation. Misses play an attempted stroke without a fabricated impact. Racket animation events cannot create a hit, bounce or score.

Define a future presentation seam for calibrated body-local arm/racket pose, validity and timestamp information. It may replace or blend with canned arm animation while provider-controlled avatar roots remain independent. The real Pi remains responsible for fusion and contacts; constrained webcam input is not arbitrary measured 3D wrist depth. Stale or invalid pose must produce a visible safe presentation state, never restore hit eligibility locally.

Acceptance: running does not slide because of root-motion duplication, both hands attach correctly, overhead motion has clean deformation, swing animation never advances the avatar root, and all impact effects follow the provider result. Document any missing clips and all placeholder animation.
```

## 12 — Pause, technical recovery and match results

**Use with:** a Unity UI coding agent. **Dependencies:** 02, 06 and 07.

```text
Create pause, reconnect and result interfaces for Motion Tennis using the established theme.

Provide a shared pause overlay above both team views with Resume, Controls, Settings and Return to Lobby. Represent resume as a request to the active provider/control adapter. In Local Preview it controls the local simulator; in a connected session it must await an accepted state transition rather than changing only Unity timeScale.

Create a distinct technical interruption panel for controller disconnect, tracking unavailable, stale state, calibration required and unavailable session provider. Name the affected player and give a clear recovery action. Preserve team/slot identity and already committed score. Keep other roster cards visible. Do not convert a technical interruption into Miss, Fault or a lost point.

For reconnect fixtures, show reserved slot, reconnecting, identity confirmation required, calibration/association pending, ready to resume and failure/retry. A new device or tracker session must not silently reuse an old confirmed identity. Real readiness and resume barriers remain backend-owned; this task implements the UI and mock adapter scenarios.

Build a result screen driven by a finished-match fixture: winner, final set/game breakdown and actions for Rematch and Return to Lobby. Show timing or hit statistics only if the data exists with a clear definition. Do not invent accuracy percentages or latency measurements. Rally Practice has a separate session summary and must not claim a normally scored match winner.

Prevent gameplay inputs while menus have focus, and consume the closing confirmation so it cannot become a swing or serve toss. Acceptance: interruption during a rally does not fabricate a point, reconnect preserves identities, failed resume stays paused, and a result can be opened without duplicate celebration events.
```

## 13 — Integrate and review the complete local visual preview

**Use with:** a Unity coding/review agent. **Dependencies:** the completed subset of 01-12.

```text
Integrate the completed Motion Tennis presentation slices into one reviewable Local Preview. Inspect what actually exists; do not claim missing tasks have been implemented or expand into hardware integration.

Make the complete preview path work: Start -> four-slot keyboard lobby -> auto-running split-screen rally practice or implemented local match -> pause/recovery fixture -> result or practice summary -> lobby. Preserve a clear Local Preview label. Missing production providers remain visibly unavailable.

Replace available blockout assets with the approved court, players, rackets and ball. Check import scale, rig mappings, grip sockets, URP materials, shader compatibility, camera clipping, court markings, ball contrast and HUD safe areas. Use one shared world update and snapshot for both cameras. Confirm the world-to-Unity conversion instead of silently changing shared axes.

Exercise the critical interaction cases: four ready slots versus three; early/correct/late/no swing; held and repeated keys; simultaneous teammate swings; toss then overhead attempt; automatic movement without manual controls; end-change fixture; ordinary miss versus technical interruption; paused input; reconnect; duplicate visual events; deuce/tie-break scoreboard fixtures; unavailable connected mode.

Review the UI at 1920x1080 and 1280x720. Profile the two-camera preview if editor access permits, recording the machine, settings and actual observations. Address demonstrated issues such as duplicate UI passes, excessive transparent strings, unbounded allocations or offscreen balls. A target of 60 FPS is not a verified result without measurement.

Deliver exact run/setup instructions for the implemented preview, actual changed files, screenshots from the start/lobby/match screens if obtainable, checks performed and remaining limits. State which parts use fixtures, which rules are simplified and what needs the real ESP32/webcam/Pi/state-service chain. Keep the copied contracts and central stage ledger unchanged unless separately authorized. Do not commit or publish the work as part of this prompt.
```

## Completion of this prompt-writing task

This pack covers start/menu UI, controller assignment, two team cameras, in-game UI, the local keyboard timing interaction, court/environment models, rigged players, separate rackets/ball, animation, recovery and final visual review. The proposed palette, horizontal layout, keyboard bindings and art budgets are preview choices. The shared doubles design and production state ownership remain the existing project requirements.

No Unity scripts, scenes, package versions, backend files or canonical specifications were changed by preparing these prompts. Future implementations must report their own actual build, editor, asset-import and functional checks.
