# Modular court and venue — step 03 handoff

Created on 2026-11-05 in the existing Unity 6000.2.0f1 / URP 17.2.0 project. This is an original stylized community-court asset, built from actual editable Unity meshes and exported geometry.

## Delivered assets

- [Court prefab](../Assets/MotionTennis/Prefabs/Court/Court.prefab): separate surface, inset paint, runoff, ground, sagging net, tape, center strap, posts, anchors and nested venue modules.
- [Art-review scene](../Assets/MotionTennis/Scenes/CourtArtPreview.unity): two rear-team cameras and overhead view, one daylight light, four player proxies and one ball proxy.
- [Asset manifest](../Assets/MotionTennis/Art/Court/venue-manifest.json): mesh/material paths, units, coordinate conversion, importer result, proposed dimensions and measured triangle counts.
- [Proposed visual configuration](Court-Art-Configuration.json): 24 × 11 m court, 8.2 m singles width and the other separately recorded art dimensions. These do not change or authorize shared collision geometry.
- Native Mesh assets and 19 OBJ files under `Assets/MotionTennis/Art/Court`, including individual mesh exports, complete near/distant venue exports and an asymmetric axis probe. The common MTL and one 1024×1024 grid texture accompany them.
- Four reusable module prefabs: FenceSegment, Bench, LightPole and Tree. Each has a genuine lower-detail mesh and LODGroup.

The complete [court README](../Assets/MotionTennis/Art/Court/README.md) explains generation, editing, material reassignment, source parameters, import/export and the production-physics boundary.

## Review images

These are real Unity renders of the delivered geometry, not image-generation concepts or screenshots of a running production match.

- [Both team views, 1920×1080](Court-Previews/two-team-review-1920x1080.png): Team A above, Team B below.
- [Team A, 1920×540](Court-Previews/team-a-1920x540.png) and [Team B, 1920×540](Court-Previews/team-b-1920x540.png).
- [Team A, 1280×360](Court-Previews/team-a-1280x360.png) and [Team B, 1280×360](Court-Previews/team-b-1280x360.png).
- [Overhead layout](Court-Previews/overhead-layout.png).

The four unrigged character/racket proxies and the enlarged 0.08 m visual-radius ball are scene-only readability aids. They are excluded from the Court prefab, venue exports and triangle budget. Fixture source ball dimensions and all authoritative state remain unchanged. Finished characters, motion animation and equipment are later tasks.

## Asset statistics

| Measure | Actual result |
| --- | --- |
| Complete venue, LOD0 | 5,804 triangles |
| Complete venue, distant LOD | 3,192 triangles |
| Proposed venue budget | At most 60,000 triangles, excluding characters |
| Unique native meshes | 16 |
| Repeated module instances | 38: 22 fence segments, 4 benches, 4 light poles, 8 trees |
| Shared venue materials | 9 URP Lit materials |
| Venue textures | One 1024×1024 RGBA alpha-cutout grid; other surfaces use material colors |
| Collider / Rigidbody components | 0 / 0 |
| Native root scale and origin | `(1,1,1)` at court center `(0,0,0)` |

A saved-prefab traversal was corrected to include inactive prefab parents when selecting LOD levels. The final exports and manifest select one level per module, rather than counting/exporting both levels together. Far fences switch to their grid-free LOD earlier to reduce fine-pattern interference in half-height views.

## Executed checks

Unity compiled the new runtime/editor/test source and executed the creation/export commands in the existing editor. The saved Court prefab, four module prefabs, native meshes, materials, texture, OBJ/MTL files and review scene were inspected on disk.

The EditMode suite passed **15 tests, 0 failures, 0 skips**, including all seven new CourtAssetTests alongside the eight previous presentation checks. Result XML: `Logs/MotionTennis-EditMode-tests.xml`.

The new checks verify:

1. Unit-scale anchors, center origin and absence of authoritative physics components.
2. Coplanar paint/surface geometry, no paint-over-surface area overlap and correct total playable area.
3. Net center sag and upward floor-triangle winding.
4. Complete-venue triangle budget and simpler geometry for every repeated prop's far LOD.
5. Canonical position round-trip and quaternion conversion under Z reflection.
6. Actual Unity OBJ reimport of asymmetric 1 m X, 2 m Y and 3 m Z references at scale 1. No extra yaw correction was needed.
7. Conservative mesh-bounds sightline checks from both rear cameras to player heads/bodies, the ball and court corners. The test explicitly requires nonempty prop data.

Both team images and the overhead image were rendered through the installed URP single-camera render-request API. Static images were visually reviewed at both half-height output sizes. Fine net/fence pattern stability during moving camera shots, dynamic ball tracking and gameplay load remain step 04/later validation; no FPS, latency or optical-display measurement was made.

## Usage and boundaries

Open CourtArtPreview and press Play; **1 / 2 / 3** select Team A rear / Team B rear / overhead. The two rear cameras currently serve isolated art review. Production camera synchronization, provider-driven world presentation and UI integration remain step 04. The step 02 bootstrap scene and Build Settings are preserved.

Native art is authored in Unity's left-handed asset frame; canonical right-handed match positions use `(x,y,z) -> (x,y,-z)`. OBJ uses its own explicitly documented right-handed Y-up asset frame by reflecting native X and reversing faces. The importer probe verifies that external export/reimport does not silently redefine the canonical match frame.

No geometry was present in the shared reference profile, so the art values are proposed and local. Aligning them with a future versioned Pi collision configuration requires an explicit shared agreement. No backend code, controller stream, required state-query/response path, atomic commit path, package version or stage ledger was modified.

The user explicitly invoked prompt 03. This authorizes only the court/venue visual asset slice while the shared stage remains **S1, incomplete**. Inspected revisions: documentation `45d22bda3720dfe7cc4aacbdc04d95da87be024e`; game-engine copy `af232d580bbef197a7edf1a85c677c94b2212a04`. Next bounded task: step 04, two synchronized team-camera views using this prefab and its near/far anchors.
