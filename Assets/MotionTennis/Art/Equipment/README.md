# Step 10: rackets, ball and restrained effects

Original editable meshes and FBX exports were generated with Blender **5.3.0**. Runtime presentation is connected to the existing shared world and local keyboard simulator. **Unity compilation/import, left/right attachment, rendered readability and effect acceptance have not been tested by the agent.** The user owns those checks. Source-generated triangle counts are not performance measurements.

Atlas type repair: the canonical `Textures/EquipmentAtlas.png.meta` was incorrectly set to `textureShape: 2` (Cubemap). It now uses shape 1 (Texture2D) with its original GUID. `EquipmentModelImporter` version 2 explicitly enforces 2D for its PNGs, and new generated texture metadata also specifies 2D. This matches the shared URP material's Texture2D reference. The character atlas had the same error; see `../Characters/PLAYER-MOTION.md` for evidence, recovery and user-run regression tests. No Unity import/render checks of this correction were run by the agent.

## Files and assets

| File | Purpose |
| --- | --- |
| `SourceAssets/MotionTennis/Equipment/MotionTennisEquipment.blend` | Editable rackets, proxy and ball meshes with packed atlas |
| `SourceAssets/MotionTennis/Equipment/build_equipment.py` | Reproducible generator; reuses the family geometry helpers in `Characters/build_players.py` |
| `Resources/MotionTennis/Equipment/RacketTeal.fbx` | Team A racket, 2,112 triangles, one material slot |
| `Resources/MotionTennis/Equipment/RacketCoral.fbx` | Team B racket, same topology/material structure and budget |
| `Resources/MotionTennis/Equipment/RacketProxy.fbx` | Neutral 320-triangle preview proxy; never production collision |
| `Resources/MotionTennis/Equipment/TennisBall.fbx` | Ball with opaque readable seam, 1,472 triangles, one material slot |
| `Resources/MotionTennis/Equipment/BallProxy.fbx` | Simpler 384-triangle ball |
| `Textures/EquipmentAtlas.png` / `MT_EquipmentAtlas.mat` | Shared 1K sRGB palette and URP/Lit material; atlas embedded in the final FBXs |
| `Resources/MotionTennis/Equipment/SoftDisc.png` / `SoftEffect.mat` | Small radial texture and referenced URP Unlit material for build inclusion |
| `Resources/MotionTennis/Equipment/EquipmentPresentationSettings.asset` | Visual assistance, optional trail/effects, lifetimes and pool capacity |
| `equipment-manifest.json` | Units, source/export axes, pivots, mount offsets, generated counts and pending acceptance |

The optional **Motion Tennis > Equipment > Create Equipment Prefabs** menu creates editable outer prefabs in `Assets/MotionTennis/Prefabs/Equipment`: the five mesh assets plus a `ContactEffects` prefab. Existing prefab files are preserved. The imported FBX model assets themselves are reusable Model Prefabs. The agent has not run that Unity menu.

## Racket geometry and attachment

Each racket contains a light oval frame, open two-branch throat, dark wrapped grip and contrasting butt cap. Teal/coral accents share the same atlas/material and geometry structure. Strings use an **opaque coarse bed plus five broad strips**; there is no transparent lattice or collection of tiny string cylinders. Front/back bed vertices have separate normal/UV islands. Split-screen aliasing/readability still needs visual review.

The primary pivot is at the intended palm/grip location, at local `(0,0,0)`, rather than the geometric centre. The racket extends approximately from Z=-0.096 m at the butt to Z=+0.647 m at the head; head width is approximately 0.344 m. There is no baked swing pose or character skin.

Unity target local axes are **+Z along the shaft toward the head**, **+Y normal to the racket face**, **+X across the face**. `GripOrigin` marks the attachment location, `FaceCenter` marks `(0,0,0.43 m)`, and `FaceNormalReference` is 0.1 m above that centre in +Y. Three asymmetric one-metre basis markers are included. `EquipmentAssetView.FacingCorrection` derives a proper asset rotation from the imported markers; it does not reflect the world or use negative scale.

Both selected-hand mounts have explicit proposed offsets:

| Hand | Socket | Position offset (m) | Rotation offset (degrees) | Scale |
| --- | --- | --- | --- | --- |
| Left | `TennisPlayerVisual.LeftGrip` | (0,0,0) | (0,0,0), followed by asset-axis correction | (1,1,1) |
| Right | `TennisPlayerVisual.RightGrip` | (0,0,0) | (0,0,0), followed by asset-axis correction | (1,1,1) |

The offsets are prepared for the step 09 sockets, whose +Z follows the hand/shaft and +Y is the neutral face normal. They are editable on `EquipmentAssetView`. Visual confirmation of both hands and overhead deformation remains pending. `TennisPlayerVisual.SetPlayingHand` reparents the independent racket to the chosen socket. Older saved review instances replace their prior separate racket on entering Play mode; fresh Rally Practice instances load the corresponding team asset. Capsule fallback uses the low-cost proxy when available.

Blender asset coordinates are +X anatomical right, +Z up and +Y forward, explicitly reflected from the Unity design coordinates `(x,z,y)`. FBX export uses forward -Z/up Y, scale 1, unit scale enabled and no baked animations. The importer uses file units and baked asset-axis conversion. Do not equate axis names with verified handedness: inspect the metre probes, grip and face after native import. The existing canonical RH match-to-Unity conversion remains unchanged. The character exporter and generated FBXs were refreshed to the same asset-frame convention after the earlier capsule-fallback issue; reimport the character family as well.

The racket meshes and proxy have **no collider or Rigidbody**. Face markers are visual references for future body-relative motion presentation. Production collision/reach/contact definitions remain a Pi-owned contract concern. No Unity motion adapter declares hits.

## Ball and visibility

The source ball has a nominal **0.0335 m radius / 0.067 m diameter**, a bright yellow-green surface and a simple raised opaque seam. The seam extends approximately 0.12 mm above the nominal sphere. There is no baked blur or persistent glow.

`EquipmentWorldPresentation` replaces the old ball renderer with one imported visual child under the existing **single BallRoot**. The source mesh stays metre-scale. A child conversion to the old 0.08 m proxy reference allows the existing shared-world visibility scaling to remain consistent. `SharedMatchWorld.ConfigureVisualBall` controls art radius/assistance only: it never changes `BallState`, the local simulator's radius, legal reach, contact time or outgoing trajectory. Local physics still uses the explicit preview settings, not this art radius.

With **VisibilityAssist** enabled, the existing world minimum visual radius/pixel sizing enlarges the one shared visual for couch readability. It remains a visual aid. Disable it in `EquipmentPresentationSettings.asset` to inspect the nominal ball size. The optional ground marker is a faint radial disc projected onto the configured art-ground Y=0.03 m. Its size/opacity depend on visual ball height; it is a depth aid, not a landing prediction or physical shadow/collision result.

**BallTrail defaults off.** Enable it on the settings asset for a narrow low-alpha trail with an 0.08 s default lifetime and width taper. Trail samples come from the already-presented ball transform. Session changes, rally resets, Ready/Interrupted phases, pauses and large visual jumps clear it. It does not advance physics or predict contact. Shadow/lighting geometry and motion blur are not simulated by the trail.

## Event-driven effects and pool

`ContactEffectEvent` is internal read-only presentation metadata alongside the immutable `PresentationFrame`; it is not a new wire contract. Each entry contains an existing publication identity, explicit origin, contact kind and actual event position in canonical metres. Frame construction validates session/epoch/batch identity and unique effect keys.

- **Local Preview:** only the explicitly unscored practice origin is accepted. `RallyPracticeSimulation` records its actual ball position when a successful contact is decided or a floor bounce occurs. The provider publishes those positions/identities. Too Early, Too Late, cooldown, holding, a wrong-player press, an out-of-reach attempt or an ordinary missed swing cannot generate a racket-contact event. A real bounce may still generate dust during a missed rally; that does not mean a successful hit or point.
- **Connected Session:** the entry must have `AcceptedCommit` origin, a real selected provider and a matching **LegalContact** or **BallBounce** canonical event with the exact same key. Preview-origin entries and unrelated point/animation events are rejected. A future adapter must supply the actual accepted event position; no prediction/animation fallback exists.
- **Identity:** `ContactEffectGate` retains every consumed key for the active session, including disabled or pool-dropped effects. Repeated snapshots and multiple consumers do not spawn another object for that identity. The session owner resets the gate when the active game session changes. It assumes the connected provider has already validated session/publication ordering.
- **Pool:** one `ContactEffectsPresentation` lives on the shared world, with 12 reusable render objects by default. Allocation occurs on initialization, not per contact. Pool exhaustion drops a decorative effect without retrying it or changing gameplay. All objects use shared URP Unlit material/meshes and property blocks; no collision or light is added.

The contact flash is a small three-plane star fading over approximately **0.11 s**, at the accepted/local event position. Dust is a faint small radial puff at a genuine ground bounce, lasting approximately **0.22 s**. Neither effect follows the outgoing ball after emission. They use no large particles, bloom, persistent emission or score logic.

`SharedMatchWorld` writes positions once before the presentation component consumes `LastFrame`. The effect pool then updates once before either camera renders. Both cameras see the same ball, trail and effect objects; no camera callback creates or advances an effect.

## User-owned checks

No Unity compile/import command, tests, screenshots or pose/render inspection were started by the agent. Blender asset generation/export completed successfully; all checks below remain yours.

1. Stop Play mode and wait for compilation/import. Use **Motion Tennis > Players > Reimport Character Family**, then **Motion Tennis > Equipment > Reimport Equipment**. `Players > Report Imported Models` should confirm the character rig/basis after the corrected exports. The optional equipment prefab menu can then be run.
2. Open **MotionTennisRallyPractice**, add four keyboard players and start. Check teal/coral rackets, the new seam ball and subtle depth marker in both views. Deliberately hit, miss and press the wrong player's key: only an actual successful local contact should produce an impact flash. Dust indicates bounce only. No effect awards a point.
3. Use **Motion Tennis > Players > Create Character Review Scene and Prefabs** to open/create the art review. The normal digit keys **3/4/5/6** select forehand/backhand/left-overhead/right-overhead. Inspect both grips, pivot location, face direction and frame visibility. An existing scene is preserved; its runtime review component refreshes its racket references.
4. In that shell-free art review, **E** and **B** explicitly preview **DIAGNOSTIC** flash/dust. The on-screen label says no gameplay hit/point was awarded. This is a manual decorative acceptance harness, not a simulated opponent or a real hit result. Look at both team cameras to check that each effect appears once in the shared scene.
5. Toggle **BallTrail**, **ImpactFlash**, **BounceDust**, **GroundMarker** and **VisibilityAssist** on the settings asset. Inspect nominal size versus assisted size and confirm simulation timing/reach do not change. Check resets do not draw a long teleport trail. Repeat at 1920×1080 and 1280×720; these are preview targets, not performance results.
6. User-run regression tests are in `EquipmentPresentationTests`, within the existing presentation EditMode test assembly: duplicate/repeated identity, replay after thousands of events, origin/canonical gating, imported grip/face positions for both hands, material/triangle limits, nominal ball size and absence of colliders. Use **Motion Tennis > Checks > Run EditMode Checks**. Existing prototype simulation tests can also be rerun after the additional bounce metadata. The agent has run neither suite.

If the new ball/rackets are absent, send the complete import/Console message. The FBX Model Prefabs, their importer script and shared material must all have imported successfully. Render/attachment acceptance is still required even when geometry counts and import metadata exist.

Ground-marker null-reference repair: the `MaterialPropertyBlock` is now created on demand inside the presentation update, rather than in a MonoBehaviour field initializer. The update also restores a lost/destroyed marker renderer, reusing the owned mesh/material and leaving the shared ball/snapshot intact. This covers the reported `EquipmentWorldPresentation.LateUpdate` null access at the former line 78. The exact null operand in the user's Unity session was not inspected. Stop Play, allow compilation, clear the Console and start Rally Practice again; check the depth marker and Console. `EquipmentWorldLifecycleTests` provides an additional user-run PlayMode regression for cache loss, renderer destruction and disable/enable. Compilation, PlayMode and the new test were **not run by the agent**.

## Source regeneration

From the project directory:

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --python-exit-code 1 --python SourceAssets/MotionTennis/Equipment/build_equipment.py
```

The generator recreates generated equipment source/exports; preserve hand-edited source copies before rerunning. Existing settings and the resource effect material are preserved. The source-generation log is `SourceAssets/MotionTennis/Equipment/generation.log`. The venue, Pi engine, transport, scoring and motion-hit authority are unchanged.
