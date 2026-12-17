# Unity presentation foundation — step 02 handoff

Completed on 2026-11-05 in the existing root Unity project. The user explicitly invoked prompt 02 following the Courtside design task.

## Delivered result

- `Assets/MotionTennis/Scenes/MotionTennisPreview.unity` is a saved, runnable bootstrap scene with Start, Lobby, Match and Results roots.
- `Assets/MotionTennis/Prefabs/UI/` contains reusable Button, Panel, StatusBadge and PlayerSlot prefabs with TextMeshPro text and visible keyboard focus.
- `Assets/MotionTennis/UI/Theme/Courtside.asset` supplies the authored palette, bundled preview font and reference settings. Live theme switching is deferred; existing scene graphics retain their serialized styles.
- `Assets/MotionTennis/UI/Input/MotionTennis.inputactions` contains separate UI and Gameplay maps. No movement action or template-action dependency was added.
- `IMatchPresentationProvider` exposes immutable full-match projections and ordered rule events independently of transport. Both camera consumers receive the same frame object after one provider poll per LateUpdate.
- `MockMatchProvider` supplies fixed Ready, Rally, Paused, End change and Finished fixtures. There is no ball integration, avatar AI, contact/rules calculation or networking.
- Connected Session shows an explicit unavailable error without a real provider and rejects a mock assigned to that slot. A synthetic replacement-provider test verifies that the presentation can consume another provider without UI changes.
- The new scene is first in Build Settings. The sample scene and the template input asset are retained.

## Entry point

Open [MotionTennisPreview.unity](../Assets/MotionTennis/Scenes/MotionTennisPreview.unity) and press Play. Use Full HD (1920x1080) or another 16:9 Game view target and fit the view's Scale slider.

Choose Play / Local Preview, open the match preview, then browse the five fixture buttons. Finished opens Results. Connected Session demonstrates the explicit missing-provider failure. See the [implementation README](../Assets/MotionTennis/README.md) for the adapter field mapping, controls and test menu commands.

## Executed verification

| Check | Actual outcome |
| --- | --- |
| Unity compilation | Runtime, editor and both test assemblies compiled in the existing Unity 6000.2.0f1 editor |
| Initial scene/prefab generation | Executed through Motion Tennis > Create Presentation Foundation; saved scene and four prefab assets inspected on disk |
| Manual Play mode startup | Entered Play mode in the generated scene and observed the initial UI without a null-reference error |
| EditMode suite | 8 passed, 0 failed, 0 skipped; XML at `Logs/MotionTennis-EditMode-tests.xml` |
| PlayMode suite | 4 passed, 0 failed, 0 skipped; XML at `Logs/MotionTennis-PlayMode-tests.xml` |
| Input System behavior | Actual queued gamepad events verified that held UI Submit causes no swing, release plus fresh press produces one intent, and holding does not repeat it |
| Provider boundary | Missing provider and mock-as-connected rejection verified; synthetic replacement provider feeds both consumers |
| Shared presentation | All five fixtures verified to pass the identical frame reference to both team consumers; repeated finished fixture does not duplicate retained events |
| Local asset checks | Assembly-definition/input JSON parsed; C# UTF-8, final newlines and trailing whitespace checked; four prefabs and scene exist |

The EditMode suite covers all five full-match fixture phases, immutable collections, stable identities through an end change, rejected reordered/uncorrelated rule events and repeated-publication identity. The PlayMode suite covers real scene initialization and screen flow, provider failure/replacement and actual Input System action ownership. These checks establish isolated presentation behavior, not protocol/hardware interoperability or gameplay correctness.

The project was already open in Unity. A separate batch startup was rejected by Unity's existing-project lock, so actual generation, compilation and tests used the original editor. No existing Unity process was stopped. A redundant test-assembly reference found during import was removed before the successful checks.

## Visual and implementation limits

The two Match panels currently inspect provider state rather than render a 3D court. Both camera GameObjects have active snapshot consumers, but only the first Camera component renders the shell; the second Camera component is disabled. This avoids drawing or clearing the overlay multiple times during the foundation stage. Actual split-camera/URP composition, camera transforms and verified right-handed-world conversion are step 04 work.

The scene uses the bundled Liberation Sans SDF preview font. The design's proposed display font is not supplied as a Unity font asset. The lobby has four fixed mock-ready keyboard slots; real discovery, person/controller/hand confirmation, calibration, ACK/resume readiness and detailed connection UX are deferred to step 06. Actual 720p visual acceptance remains a later UI-layout check; no frame-rate, latency, clock-accuracy or optical display measurement was made.

The theme and generated UI are a reusable foundation; the detailed Start screen, lobby and HUD remain their own prompts. Per-sample decisions and electrical feedback are not encoded into a new Unity protocol. The future connected adapter must verify canonical setup/state references, preserve source identities/times, marshal frames to Unity's main thread, handle lifecycle gaps, and retain the required Pi query/response/atomic commit path.

## Scope and stage

Allowed scope: new assets under `Assets/MotionTennis`, the new bootstrap Build Settings entry, and this local handoff. The copied documentation and game-engine repositories, canonical contracts and package versions remain unchanged.

Baseline revisions: documentation `45d22bda3720dfe7cc4aacbdc04d95da87be024e`; copied game state `af232d580bbef197a7edf1a85c677c94b2212a04`. The central ledger still states S1, incomplete. The user's explicit prompt authorizes only this bounded local presentation slice; no global stage or integration gate is advanced.

Next bounded tasks: step 03 court blockout, then step 04 team-camera rendering. The later keyboard simulator must remain isolated in Prototype and cannot turn this presentation layer into a competing production physics writer.
