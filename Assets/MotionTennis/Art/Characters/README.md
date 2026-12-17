# Step 09: original Motion Tennis athletes

Real editable meshes, skin weights, a shared humanoid skeleton and FBX exports were generated with Blender **5.3.0**. This is a stylized preview art family, with rounded athletic proportions, neutral friendly faces, simple sports clothing and readable footwear. It uses no downloaded character, Nintendo/Mii mesh, branded clothing or baked player-slot text.

**Acceptance status:** Blender source/FBX/atlas creation completed. Unity compilation, native FBX import, Humanoid validity, both team camera views, overhead deformation, both grips and performance have **not** been tested by the agent. The rig is present and weighted; animation readiness is not yet verified. The user's previous testing restriction remains in force. See `character-manifest.json` for generated geometry counts and explicit verification flags.

## Deliverables

| File | Purpose |
| --- | --- |
| `SourceAssets/MotionTennis/Characters/MotionTennisPlayers.blend` | Editable family source, shared armature data, four variants, reusable base, separate racket, packed atlas and pose proposals |
| `SourceAssets/MotionTennis/Characters/build_players.py` | Reproducible Blender asset generator, dimensions, topology, weights, palette and variant definitions |
| `Resources/MotionTennis/Players/Base.fbx` | Neutral reusable reference mesh/rig |
| `Resources/MotionTennis/Players/A1.fbx` … `B2.fbx` | Four rigged variants, each with LOD0/1/2 |
| `Resources/MotionTennis/Players/SeparateRacket.fbx` | Independent mesh; no skin or hit collider |
| `Textures/AthleteAtlas.png` | Shared 2048×2048 sRGB albedo atlas, also packed into the blend source and embedded in the final FBX exports |
| `MT_AthleteAtlas.mat` | Shared URP/Lit material using that atlas; nonmetallic, restrained specular appearance |
| `character-manifest.json` | Units, export settings, skeleton, generated counts, heights, atlas layout and unverified acceptance |

The source is outside `Assets`, so Unity does not have to invoke Blender's `.blend` importer or import the entire family source. Use FBX in Unity. The FBX model assets are prefab-like reusable imported objects. The optional Unity menu creates editable outer prefabs under `Assets/MotionTennis/Prefabs/Players/` and `Scenes/MotionTennisCharacters.unity`; these files are created when **the user** invokes that menu, not during the agent's asset generation. Existing review scenes/prefabs are preserved.

## Four variants and customization

| Slot | Original variant | Shape and clothing identifiers | Team |
| --- | --- | --- | --- |
| A1 | Side Sweep | Asymmetric three-part swept quiff, single front stripe, one wristband | Teal `#37AAA5` |
| A2 | Visor Tail | Forward visor, low ponytail, longer socks | Teal `#37AAA5` |
| B1 | High Puff | Raised clustered curl silhouette, headband, two wristbands | Coral `#EE9C82` |
| B2 | Sport Bob | Compact side bob, small hair clip, two-piece polo collar, one wristband | Coral `#EE9C82` |

Skin tones and hair colors also differ, but the intended identification depends on silhouette/accessory/clothing shapes alongside team color and optional slot labels. Couch-distance readability still needs inspection. These are individual visual presets, not assumptions about a player's identity or selected hand.

Edit `VARIANTS`, `PALETTE` and `character_geometry` in the generator for reproducible changes, or edit the actual mesh/weights in Blender. All instances use the same named 22-joint armature data and common base construction; variant hair, accessories and garment details alter geometry/UV islands. There is one skinned material slot per LOD. Feet, hands, torso proportions and the bone naming contract remain shared. There are no finger articulation bones: hands are simplified gripping forms with a thumb volume.

The generator recreates its generated source/exports. Save manually edited `.blend` copies under another filename before regenerating. Blender's normal save may leave `.blend1` backups. Intermediate `GeneratedExports` copies and generation logs are retained outside Unity. No appearance selection screen was added in this art step.

## Unit, frame, scale and hierarchy contract

- Proposed body height: **1.794 m** from shoe sole to bare head. Accessory heights are A1 **1.871 m**, A2 **1.801 m**, B1 **1.971 m**, B2 **1.801 m**. The ground root is at the feet; mesh/rigger object scales are one.
- Source Blender coordinates are right-handed: +X right, +Z up, **+Y forward**. Source modelling values map from the generator's `(x right, y up, z forward)` via Blender `(x, z, y)`. The named basis probes, not the axis names alone, establish Unity-facing orientation.
- FBX uses `axis_forward=-Z`, `axis_up=Y`, metre scene units, global scale 1, unit scale enabled, unit scaling in the file, no leaf bones and no baked animations. The source line-up offsets are temporarily reset for export so every FBX foot root is at its own origin.
- Unity's importer uses file units, global scale 1 and baked asset-axis conversion. **Do not assume the axes are verified merely because those settings are named correctly.** The model contains asymmetric metre probes `BasisRight_1m`, `BasisUp_1m` and `BasisForward_1m`. Check all three lengths/directions and the foot origin after import. A proper rotation derived from the probes corrects facing; it never uses negative root scale. A bad handedness basis prevents use in Rally Practice and is reported.
- The match world's canonical right-handed frame remains unchanged. Presentation continues to use `CourtSpace`'s existing `(x,y,z) -> (x,y,-z)` conversion and quaternion reflection. Imported art axes do not redefine simulation/input axes. The existing visual forward compensation is maintained under each avatar root.
- Conceptual hierarchy: **AvatarRoot** (automatic movement) → **Visual** (asset-facing compensation) → imported model → **Rig** / skinned **Body_LOD0/1/2**. The two grip sockets, NeutralTorso, replaceable identity patch and optional nameplate anchor are separate from the gameplay root. Blender may append `.001` suffixes to helper object names across the family source; the postprocessor resolves those suffixes. Joint names remain shared.
- Hips/Spine/Chest/UpperChest/Neck/Head, both Shoulder/UpperArm/LowerArm/Hand chains and UpperLeg/LowerLeg/Foot/Toes chains provide the 22 named humanoid joints. The reference pose is a T-pose with small forward knee offset and neutral feet. Shoulder, elbow, knee and wrist regions contain multiple loops with normalized graded influences. Linear skinning is used in the Blender source to match the proposed Unity path.

The imported Animator has no controller or root motion for this slice. `PlayerMotionPresentation` is now the sole live bone-pose writer in Rally Practice and the character review scene. It implements phased idle breathing, snapshot-driven in-place locomotion, world-space foot plants with two-bone IK and bounded tennis stroke overlays. The existing Animator is deliberately disabled once; no competing Animator clips run. See [PLAYER-MOTION.md](PLAYER-MOTION.md) for the actual animation sources, settings, material repair, limitations and user-operated checks. Finger articulation, corrective shapes and character collision avoidance remain later art work. Unity deformation and camera acceptance for the new procedural movement are pending.

## Racket grips and replaceable identity

The source contains both **LeftHandGrip** and **RightHandGrip** near the palm (reference modelling positions X ±0.86 m, Y 1.34 m, Z 0.025 m). Unity explicitly authors each imported socket with **local +Z along the racket shaft**, **local +Y as the racket face normal**, local +X as its perpendicular lateral direction, and positive unit scale. Both sockets follow their own hand bones. Inspect their placement and rotation using the separate racket after import.

`TennisPlayerVisual.SetPlayingHand` reparents the independent racket to the selected socket, with local position zero, local rotation identity and local scale one. It changes neither world handedness nor the entire body by negative scale. `NeutralTorso` is a stable body reference; `ReplaceableIdentityPatch` is a chest-front attachment reference. `NameplateAnchor` is a visual anchor at approximately 2.1 m. Slot text is not in the shared atlas.

The review scene offers optional **A1/A2/B1/B2** UI nameplates projected into each team's viewport, with text plus team color. Press **N** to hide/show them. The chest patch anchor is also available for a replaceable patch mesh. Existing in-game HUD slot labels remain intact.

## Atlas, materials and art budgets

Each procedural surface and each end cap has its own rectangular atlas cell, with parametric UVs inside that cell. The family/LODs/racket allocate **1,993 nonoverlapping islands** across a 64×64 grid in the shared 2K texture. Used cells have three pixels of padding. There is no text in the texture. UV seams and padding are generated; visual seam/bleed inspection at distant mip levels is pending.

The atlas is a deliberately flat sRGB color palette. URP/Lit uses it as Base Map, with a white Base Color multiplier, zero metallic input and low smoothness. Geometry normals provide shading; no normal/metal/roughness texture packs are required. The FBX carries a standard material/embedded atlas for exchange; Unity intentionally skips embedded material import and the postprocessor assigns the actual shared URP material as an imported artifact dependency. This avoids extracting competing copies during character imports. Edit the shared material rather than accepting a pink/unsupported imported shader. See [PLAYER-MOTION.md](PLAYER-MOTION.md#import-loop-repair) for the guarded synchronous reimport command and recovery steps.

Generated Blender triangle counts (Unity import counts still to be checked):

| Mesh | LOD0 | LOD1 | LOD2 | Skinned material slots |
| --- | ---: | ---: | ---: | ---: |
| Base | 12,800 | 5,908 | 3,404 | 1 |
| A1 | 14,000 | 6,508 | 3,792 | 1 |
| A2 | 14,240 | 6,608 | 3,860 | 1 |
| B1 | 14,672 | 6,940 | 4,072 | 1 |
| B2 | 14,192 | 6,608 | 3,856 | 1 |

Proposed LOD screen-height transitions are 0.08 / 0.035 / 0.012, without crossfade; distant silhouette retention needs review. Conservative skinned bounds cover overhead reach. These counts meet the proposed main-character art target; they do not demonstrate frame rate, skinning cost or memory performance. The separate racket is not counted as a skinned character material slot.

## User-owned Unity setup and acceptance

The agent generated assets with background Blender; it did **not** open/control Unity, enter Play mode, compile Unity scripts, run tests, inspect rendered screenshots, exercise poses or run the following menu commands. Acceptance is pending your feedback.

1. Let Unity finish compiling/importing. Use **Motion Tennis > Players > Reimport Character Family** if necessary, then **Report Imported Models**. Base/A1/A2/B1/B2 should report present, Humanoid and positive basis. Also verify the actual one-metre probes and ground origin, not only the boolean report. If Humanoid creation fails, use the importer Rig tab/Configure to inspect the named mapping; do not treat a visible weighted mesh alone as animation-ready.
2. The current **MotionTennisRallyPractice** scene loads A1/A2/B1/B2 from Resources after valid Humanoid/basis import, preserving the lobby's selected hand. If assets/rig/basis are invalid, a clear console warning explains why the previous capsule remains. It never silently claims a working new rig.
3. Use **Motion Tennis > Players > Create Character Review Scene and Prefabs** outside Play mode. This creates the optional scene and outer prefabs without altering the match scene. It uses one court, four avatar roots, two elevated rear-team cameras and one AudioListener. If a review scene already exists it is opened rather than overwritten.
4. Enter Play mode in the review scene. Keys **1/2/3/4/5/6** choose Reference T / Ready / Forehand / Backhand / Left overhead / Right overhead. Both views show the same four characters and pose. **N** toggles the optional slot nameplates. The scene uses a fixed local presentation fixture with no playable simulator and no score result.
5. Inspect shoulders, armpits, elbow creases and wrists in forehand/backhand/overhead poses. Check both palms/racket grips, shoulder volume and sleeve seams. The source has disconnected garment/hair/accessory surfaces as normal modular art; these need inspection for intersections during reach. Check feet/root at ground and that there is no whole-world mirroring or negative-scale hand switch.
6. At **1920×1080** and **1280×720**, inspect from both rear-team camera distances and at each LOD. Hide labels and compare silhouette, socks/collar/visor/hair shapes in a grayscale view if available. Confirm that team color and optional text supplement individual shapes. Check high hair and overhead racket remain framed.
7. Record import errors, deformation issues and any needed artistic changes. No acceptance or performance claim should be marked passed before those checks. Retargeted animation and broader gameplay tests remain separate.

## Regeneration command

From the project directory, with Unity not being controlled by the agent:

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --python-exit-code 1 --python SourceAssets/MotionTennis/Characters/build_players.py
```

The completed generation log is `SourceAssets/MotionTennis/Characters/generation.log`. Blender's attempt to write an optional OS thumbnail may be denied by the workspace sandbox; the completed `.blend` and FBX export are separate from that thumbnail. The current generation completed successfully. No real session, physics geometry, Pi engine, networking or motion-hit adapter was changed.
