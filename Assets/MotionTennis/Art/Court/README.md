# Motion Tennis modular court art

Step 03 creates real Unity Mesh assets, a modular `Court.prefab`, shared URP materials, editable OBJ/MTL exports and an isolated art-review scene. The venue is an original stylized community court. No Blender installation, downloaded asset pack or extra package is required.

## Entry points

- Court prefab: `Assets/MotionTennis/Prefabs/Court/Court.prefab`.
- Review scene: `Assets/MotionTennis/Scenes/CourtArtPreview.unity`.
- Art settings: `Assets/MotionTennis/Art/Court/CourtArtSettings.asset`.
- Geometry/material/units manifest: `Assets/MotionTennis/Art/Court/venue-manifest.json`.
- Portable meshes: `Assets/MotionTennis/Art/Court/Exports/`.
- Rendered review images: `Design/Court-Previews/`.

Outside Play mode, **Motion Tennis > Court > Create Modular Venue** creates the initial assets and opens the review scene. It preserves a court prefab that already exists. In the art-review scene, Play and keys **1 / 2 / 3** select Team A rear, Team B rear and overhead views. These controls inspect art only. **Motion Tennis > Court > Render Review Images** renders both 1920x540 half-height views, both 1280x360 views, a combined two-team review and a square overhead plan from the actual meshes. It does not integrate the production split-screen client.

The step 02 UI scene and its Build Settings entry are retained. The new review scene is separate so art review does not change the presentation-provider or gameplay implementation.

## Proposed visual dimensions

No authoritative court geometry was present in the shared reference profile at inspection. All values below are **proposed art dimensions in metres**, not accepted physics/collision configuration or a claim of official court certification. The editable ScriptableObject and `Design/Court-Art-Configuration.json` keep these choices separate from the shared match contracts.

| Visual feature | Proposed value |
| --- | --- |
| Court length | 24.0 |
| Doubles width | 11.0 |
| Singles width | 8.2 |
| Service-line distance from net | 6.4 |
| General line width | 0.05 |
| Baseline width | 0.08 |
| Center-mark length | 0.15 |
| Net span | 12.8 |
| Net height at supports | 1.07 |
| Net height at center | 0.92 |
| Top-tape height | 0.055 |
| Runoff footprint | 22.0 wide × 40.0 long |

The court surface is centered at local `(0,0,0)`, with its top at Y=0. Boundary paint occupies actual cutouts in the surface grid. Court surface and markings are separate named meshes with equal Y coordinates and no overlapping coplanar areas; there is no stacked decal offset or z-fighting workaround. Runoff occupies the surrounding opening, while the grass surround sits slightly lower. Net cloth follows a quadratic center sag; tape, center strap and two posts remain separate objects.

## Modules and editable source

`Court.prefab` groups Playing Surface, Net Assembly, Placement Anchors and Modular Venue. Modules are nested prefabs for fence segments, benches, light poles and trees. Every repeated prop has two independently saved mesh LODs and a real LODGroup. Distant fence LODs omit the grid rather than retaining expensive fine detail. Trees and poles remain outside the playable sightlines. Rear fences leave an open central camera corridor. No crowd or large world is included.

Mesh assets under `Meshes/` contain positions, normals, UVs, tangents and submesh assignments. They are editable through Unity mesh tools/APIs; their OBJ exports can also be edited in Blender or another DCC tool. The construction sources are `Editor/Court/MeshComposer.cs` and `Editor/Court/CourtVenueBuilder.cs`. The shared material palette uses URP Lit, low smoothness and one generated 1024×1024 RGBA cutout texture for net/fence grids. All other venue surfaces use flat material colors. No 2K texture is required for this art slice.

The proposed venue limit is 60,000 LOD0 triangles excluding review characters/ball. Actual LOD0/LOD1 totals, unique mesh counts, module counts and material paths are written to `venue-manifest.json` during generation. These are asset statistics, not a frame-rate or GPU-load measurement.

Settings are source parameters for initial generation. Existing saved meshes/prefabs do not rebuild automatically when settings change. To revise accepted art, modify the construction source or edit the meshes/exports in a separately scoped update while preserving references; the creation command intentionally does not overwrite customized art.

## Coordinates and import/export

Native Unity assets use metres, Y up and unit root transforms. Asset X is court-right from the initial near baseline; asset +Z points toward the far baseline. Named near/far baseline, net, corner and camera anchors describe court ends, not permanent team ownership. Court-end changes in a future renderer must move team cameras without changing player identities.

The shared match frame is right-handed with +Z toward the near baseline. `CourtSpace.ToUnity` reflects its Z coordinate: `(x,y,z) -> (x,y,-z)`. Quaternion conversion is `(-x,-y,z,w)` followed by normalization. No negative-scale parent redefines the world or silently mirrors handedness. Position round-trip and rotation-composition tests check this mapping.

OBJ exports use a **separate right-handed Y-up asset frame**, formed by reflecting native Unity X, transforming normals and reversing face winding. They are not canonical match coordinates. `AxisProbe.obj` includes asymmetric 1 m X, 2 m Y and 3 m Z references. Generation imports it through the installed Unity ModelImporter at global scale 1 and records the observed root-yaw correction, if any, in `venue-manifest.json`. Use that recorded correction when reimporting portable exports; the native Court prefab needs no correction. An asset test verifies all three axes after the recorded conversion.

OBJ/MTL preserves geometry, UVs and approximate diffuse/cutout materials. It does not transfer Unity LODGroups, URP shader configuration, placement-anchor GameObjects or a full scene. Use the native prefab as the Unity assembly reference and reapply the included URP materials after external edits. **Motion Tennis > Court > Export Saved Venue** refreshes portable exports and statistics from the saved native prefab without rebuilding customized geometry. No FBX export is claimed.

## Review proxies and physics boundary

The review scene contains four static, unrigged player proxies and one ball proxy under a separate root. Their placement uses the existing Rally fixture and the explicit coordinate conversion. They are not part of the Court prefab, venue triangle budget or venue OBJ exports. The ball's visual radius is enlarged to 0.08 m solely to inspect visibility in half-height views; the fixture's source ball radius is unchanged. Detailed characters, racket assets, animation, real motion and gameplay remain later steps.

There are no Collider, Rigidbody or NavMesh components in the court asset. Meshes describe appearance only. The Pi retains authoritative court/ball/contact/rule calculations; a future versioned geometry agreement must explicitly align the visual settings with the physics configuration. No shared schema, stage ledger, state service or controller path is modified by this art task.

## Checks and handoff

**Motion Tennis > Checks > Run EditMode Checks** includes seven new court checks alongside the eight prior presentation checks: unit-scale anchors/no physics, flush nonoverlapping paint, sag/winding, LOD triangle budgets, canonical position/rotation conversion, actual OBJ importer basis and unobstructed rear sightlines to player/ball/court reference points. Rear sightline checks use conservative transformed mesh bounds; visual review still checks the actual renders.

Actual generation results, reviewed images and any remaining limits are recorded in `Design/Court-Art-Handoff.md` after execution. The project stays at S1, incomplete; the user's explicit prompt 03 authorizes only this bounded visual asset slice.
