# Synchronized team presentation — step 04

The dedicated `Assets/MotionTennis/Scenes/MotionTennisSplitScreen.unity` scene combines the existing court and presentation shell. This is a fixture-driven presentation preview. Player movement, ball flight, contacts and scoring remain supplied state; keyboard presses only produce the existing swing intents.

## Running and tuning

Open the split-screen scene, press Play, choose **Play / Local Preview**, then **Open Match Preview**. Use Ready, Rally, Paused, End change, Finished and High ball to inspect fixed states. Finished opens Results. Connected Session requires a real `IMatchPresentationProvider` and visibly fails without it. It cannot substitute mock data.

Team A owns the upper view and Team B the lower view throughout. The 1920×1080 reference reserves 100 pixels for shared score/navigation and 132 for events/fixture controls. Each camera image occupies the remaining half, with a four-pixel divider. At 1280×720 all UI and image rectangles scale proportionally. These are preview targets, not measured performance claims.

Select each **Team Camera / Snapshot Consumer** object to tune `TeamCameraRig`: distance behind baseline (14 m), elevation (9 m), pitch (20.5°), minimum vertical FOV (29°), positional smoothing (0.18 s) and framing margin (6%). Positions come from the Court prefab's named near/far baseline anchors. FOV widens as needed to include court corners, feet, 2.05 m avatar envelopes and the snapshot ball. A court-end change snaps to the new baseline before rendering. Ordinary position tuning uses smoothing; the root world never rotates or reflects.

The **High ball** fixture places the ball at canonical (0.6, 6, -8) m. This tests framing with a high ball close to the far baseline. It is a frozen sample rather than a trajectory. Additional live trajectories, unusually tall characters, doubles formations and extreme off-court balls will require camera tuning with real match data. The 100° emergency FOV ceiling deliberately does not promise visibility for arbitrary invalid or off-court states.

## One state, one world

`PresentationShell` polls the selected provider at most once per Unity render frame, including UI command frames. A command arriving after that frame's poll is presented on the next frame. The shell passes the same immutable `PresentationFrame` to both team consumers and to `SharedMatchWorld`. The world applies all four avatar poses and the single ball in its LateUpdate, then updates both rigs. Script execution order is shell −100, render-surface sizing −50, world 0. Unity renders afterward. No camera advances simulation or polls the provider.

Court-end changes preserve A1/A2/B1/B2 root identities. `TeamANearEnd` selects the baseline separately for each camera. Score and ordered visual events update once in the shared UI. Repeated publication keys remain deduplicated by the existing history. Essential provider-loss and technical-pause banners are outside the optional Details panel. A missing provider hides stale actors/ball. No hardware tracking state is invented.

## Coordinates and assets

Canonical positions and vectors are right-handed metres. With `S = diag(1,1,-1)`, Unity position is `S p = (x,y,-z)` and rotation is `R_u = S R_c S`. Thus quaternion `(x,y,z,w)` maps to `(-x,-y,z,w)`, normalized. `CourtSpace` implements this explicitly; matching axis names alone would not perform the handedness conversion. The original asymmetric axis/import and rotation-composition checks remain applicable.

Avatar heading is a canonical rotation about +Y. Each avatar root receives its converted quaternion. The existing proxy mesh was authored facing Unity +Z, so its **Visual** child has a fixed local 180° yaw to represent canonical +Z facing after conversion. This correction is confined to the model child. The Court prefab stays at origin, identity rotation and positive unit scale. Input bindings and left/right hand metadata are unchanged.

The unrigged player/racket proxies are reused from the Court review assets. A single ball mesh has an adjustable minimum 0.085 m visual radius and a four-pixel minimum projected diameter in both views. Once per frame its shared visual scale is enlarged for the more distant camera and actual render texture height. It remains one ball at the supplied position; the snapshot retains its original 0.0335 m radius. These are presentation proxies. No colliders, physics, collision dimensions, Pi rules, committed state or transport contracts are added or changed.

## URP, UI and audio

Two base world cameras render once each into cached, resolution-matched render textures. The UI layer is excluded from both. Viewport-relative RawImages display them in one Screen Space Camera Canvas; team labels live under their respective view roots. A third output camera renders only UI, including shared overlays, and holds the sole AudioListener. It never draws the court. All three camera stacks are empty, post-processing is disabled, and the output camera disables shadow rendering. The scene has one shared directional light. There is no duplicated court or second full-world output pass. Render textures are reallocated only on size changes and released on leaving Match.

The target textures use four-sample MSAA as an art-preview setting. Two world visibility/shadow evaluations and compositing are intentional; GPU cost, memory and target hardware still need profiling. Offline review capture explicitly issues additional URP render requests solely to export evidence; that path is not the normal runtime render loop.

## Reproducible verification

Use **Motion Tennis > Checks > Run EditMode Checks** and **Run PlayMode Checks**. The split-screen PlayMode checks cover all fixtures, exact shared frame identity, actor count, ball/feet/head frustums, end changes, converted facing, one provider poll/world application per render frame, event deduplication, one active listener and provider loss with Details hidden.

Use **Motion Tennis > Split Screen > Verify and Capture Both Resolutions** outside Play mode. This opens the integrated scene and runs the real presentation. It exports Rally, EndChange, HighBall and Paused at both target sizes, checking UI bounds and both camera frustums before writing images and `Design/SplitScreen-Previews/verification.json`. Captures are real Unity/URP fixture renders, not design references or simulated gameplay.

Editor verification results are recorded below after running the checks.
