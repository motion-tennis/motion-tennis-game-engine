# Player appearance and procedural motion

Implemented in the current Rally Practice and character-review paths. **Unity compilation, native reimport, automated Unity tests, PlayMode, camera inspection and deformation checks were not run by the agent.** The user performs these checks. No Unity UI was controlled.

## White-player diagnosis and repair

The source-data inspection of `A1.fbx` and the shared 2048px PNG found a populated UV0 channel on every LOD, nonzero UV coverage and seven sampled color families: team teal, skin, hair, dark clothing, light clothing and shoe/sole colors. See `SourceAssets/MotionTennis/Characters/atlas-data-diagnosis.json` and the repeatable read-only `inspect_atlas_data.py`. Missing source UVs or an all-white atlas do not explain this inspected model.

The saved URP material already referenced the atlas in `_BaseMap` with a white multiplier, but `Textures/AthleteAtlas.png.meta` contained **`textureShape: 2` (TextureCube)**. The material and appearance library reference a Texture2D (`fileID: 2800000`), and the code loads it as `Texture2D`. The same incorrect shape was present on `Art/Equipment/Textures/EquipmentAtlas.png.meta`; the extracted `.fbm` PNG metadata instead used the correct shape 1. This is a concrete texture-type mismatch, consistent with the user's `material=True, atlas=False` result. Setting `textureType=Default` had not corrected `textureShape`; these are separate settings. The legacy `_MainTex` slot being empty was not the underlying type error.

Both canonical atlas metadata files now use **`textureShape: 1` (Texture2D)** with their original GUIDs. Player/equipment texture callbacks explicitly enforce 2D and the generators author shape 1 for new texture metadata. No meshes, UVs or palette pixels were replaced. Import/render success after the fix still requires the user's Unity confirmation.

The repair makes that mapping explicit and inspectable:

- `PlayerModelImporter` version 6 assigns `MT_AthleteAtlas.mat` directly to model renderers, including every skinned LOD, and stores the shared material on `TennisPlayerVisual`. Embedded FBX material import is disabled; the external shared palette is the Unity appearance source.
- `PlayerAppearanceLibrary.asset` references the canonical material and atlas. `TennisPlayerVisual.Awake` reapplies that shared material to saved scene/prefab instances. It uses `sharedMaterials`, with no per-player material copies or uniform team tint.
- `PlayerAppearanceSetup.BindAtlas`, called by **Reimport Character Family**, restores URP/Lit, `_BaseMap`, compatibility `_MainTex`, unit texture scale, zero offset and white multipliers. It changes/dirties the material only when a value differs. The saved material also contains both texture references now.
- **Report Imported Models** first reports the atlas import shape and actual loaded type (both must say `Texture2D`), then `shared atlas bound` and the number of skinned LODs. Texture import remains sRGB, uncompressed preview data with mipmaps and clamp wrapping.

Existing UV islands preserve separate skin/hair/clothing/shoe colors and teal/coral accents. Variant geometry, single shared skinned material, three LODs, slot/nameplate identities, skin weights and FBX mesh exports are retained. The canonical atlas is used rather than the duplicate embedded `.fbm` image copies.

## Import-loop repair

The user's Editor log records repeated imports of the atlas with the same artifact ID and `material=True, atlas=False`. Import-order changes alone did not resolve that report. Inspection then found the Cubemap/Texture2D mismatch above. The repair now changes the stored shape and explicitly prepares/persists `Texture2D` import settings **before** the manual PNG import. `RequireAtlas2D` validates its loaded type immediately after PNG import; a failure stops before repeating the broken dependency through material/model imports. Diagnostics distinguish a Cubemap from an unavailable asset instead of reporting only a null typed load.

The player importer also skips embedded FBX material import (`ModelImporterMaterialImportMode.None`) and declares the shared material as an **artifact** dependency in `OnPreprocessAsset`. Material references are assigned only to the current import's output objects; callbacks do not modify/save/reimport an external asset.

The menu is disabled during an existing import, compilation or PlayMode and has a reentrancy guard. A manual run checks source paths, imports PNG/material synchronously, repairs the material idempotently and saves only that material if dirty, then imports the FBX sources synchronously. It no longer calls project-wide `SaveAssets`, uses no `StartAssetEditing`, schedules no recursive retry and does not manually reimport outer player prefabs. Failures stop the command with the missing prerequisite/path instead of continuing to FBX imports.

Unity's pipeline after the correction has not been executed by the agent. Evidence consists of existing log inspection and the stored importer settings, not a successful Unity reimport/render. The value 2 means Cubemap: [Unity TextureCube enum](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityeditor/textureimportershape/texturecube). Artifact dependencies reimport dependents after their dependency: [Unity artifact dependencies](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityeditor/assetimporters/assetimportcontext/dependsonartifact).

Recovery: stop Play, save your scene changes and close/reopen the same Unity project once to discard stale loaded Cubemap objects. Wait for compilation/import to finish. Clear the Console, run **Motion Tennis > Players > Reimport Character Family** once, then **Report Imported Models**. Expected first line: `Athlete atlas: shape=Texture2D, imported type=Texture2D`; player lines should have `shared atlas bound=True`. Then open the character review scene as described below. Keep the first fresh error if import still fails. No Library/assets/meta deletion is part of this repair.

User-run regression coverage in `PlayerMotionTests`: both canonical atlases must import as Texture2D at their intended size and keep that type/dependency hash on repeat; repeating material repair must report no additional change; two forced imports of A1 and SeparateRacket must keep the dependency hash stable, create no embedded material subassets and retain the external atlas binding. These tests are authored but **not executed**.

## Animation sources actually used

This slice deliberately uses a procedural pose system, not an Animator Controller. The reusable Humanoid Avatar remains available, but its Animator is disabled once and `applyRootMotion=false`. There are no newly claimed baked clips.

| Source | Role |
| --- | --- |
| `Scripts/Art/PlayerMotionPresentation.cs` | Single live bone-pose owner; explicit states and smooth transitions |
| `Scripts/Art/PlayerMotionMath.cs` | Exponential response, stroke envelopes, foot arc and two-bone knee solver |
| `Art/Characters/Resources/MotionTennis/Players/PlayerMotionSettings.asset` | Shared editable animation parameters |
| `SourceAssets/MotionTennis/Characters/player-motion-spec.json` | Editable procedural animation specification and source links |
| `SourceAssets/MotionTennis/Characters/MotionTennisPlayers.blend` | Existing editable meshes, skinning, armature and reference pose proposals |
| `Art/Characters/Resources/MotionTennis/Players/*.fbx` | Existing Unity geometry/rig exports; no geometry change or new export needed for this material/animation repair |

Changing Blender reference-pose proposals does not change live movement. Edit the C# source and shared settings asset for the actual procedural animation. No background source regeneration is required. The source generator and manifest axis note now agree on Blender `+Y` forward and modelling `(x,y,z) -> (x,z,y)`; no geometry, imported basis or shared world conversion was changed.

## Ownership and behavior

`RallyPracticeVisuals` and `CharacterRigReview` attach/configure the same pose driver. The previous per-frame ready/swing-pose writers no longer drive these models. Live legacy pose commands select a review state in the owner; they do not overwrite its bones. Inside one evaluation the owner rebuilds a desired pose from the reference, blends it, solves the legs and records the result. That internal reference calculation is intentional, without a second writer.

`SharedMatchWorld` still applies the simulator/provider's root position and heading. It now changes avatar/ball activation only when visibility actually changes, avoiding a disable/enable cycle every frame. World update runs at LateUpdate order 0, pose update at 10 and equipment presentation at 20. Both team cameras render those same world objects and bones; there are no per-camera animation evaluations. Driver `LastFrame` and `AppliedRenderFrame` expose its input frame for diagnostics.

Idle uses small chest/shoulder breathing, a 7mm hip weight shift, relaxed arms and slow low-amplitude head changes. Slot-specific phases avoid synchronized movement. Feet remain on fixed world-space targets while leg IK compensates for hip movement. Reduced Motion scales idle amplitudes.

Locomotion uses snapshot velocity, exponential start/stop blending, velocity/acceleration-based bounded lean, alternating foot phases and predicted visual step landings. During stance the target stays fixed; a moving leg lifts early if it would overextend or cross the body centre. Forward, backward and lateral travel use the same anatomical knee direction. On stopping, short settling steps return feet to their home positions. A session change, teleport or large end-change rotation resets foot plants.

Local attempts are deduplicated by their simulation timestamp. Toss/overhead type is captured before a phase transition so a successful serve can still animate overhead after the simulator enters Rally. Forehand/backhand is chosen visually from the ball side and selected hand. Anticipation, stroke and recovery overlay bounded shoulder, chest, arm and wrist rotations. Both hands use their own existing grip sockets with positive unit scale. A toss uses the free arm.

**No animation decides eligibility, reach, contact time, ball trajectory, points or successful effects.** Animation can show a missed attempt. Only the existing simulator's confirmed local contacts or accepted production contact events drive the existing effect gate. No production transport, motion input or authoritative hit adapter was added. A future connected stroke adapter must submit accepted/provider presentation events, without turning a visual racket intersection into a hit.

## Parameters and limits

| Setting | Initial value / purpose |
| --- | --- |
| VelocityResponseSeconds / StartStopSeconds / PoseResponseSeconds | 0.12 / 0.15 / 0.075 seconds; visual smoothing |
| RunSpeedReference / IdleSpeedThreshold | 7 / 0.10 m/s; animation reference only, does not change simulator speed |
| BreathingPeriodSeconds / BreathingDegrees | 4.2s / 0.65 degrees |
| WeightShiftM / IdleHeadDegrees | 0.007m / 1.8 degrees |
| ReadyHipDropM / RunHipDropM | 0.024 / 0.11m |
| WalkCyclesPerSecond / RunCyclesPerSecond | 1.25 / 3 gait cycles per second |
| WalkStanceFraction / RunStanceFraction | 0.60 / 0.28; shorter lateral stance |
| StepLiftM / MaximumHalfStrideM | 0.10 / 0.34m |
| SwingSeconds / SwingTorsoDegrees | 0.58s / 21 degrees |

These are initial visual settings pending user review. The IK assumes a flat court and the source's metre-scale legs. There are no ground raycasts, foot-roll/toe-off solver, finger articulation, joint corrective shapes, full-body racket-target IK or player collision avoidance. Extreme speed, sudden authoritative turns, severe frame stalls or anatomy changes can still need tuning. A very distant/ineligible missed attempt is not forced into a physically reachable racket/ball pose. No animation-quality or frame-rate acceptance is claimed without inspection. Imported model facing and source skin weights still require the user's deformation check.

## Einfache Prüfung in Unity — vom Nutzer auszuführen

1. **Play stoppen**, Unity kompilieren/importieren lassen. **Motion Tennis > Players > Reimport Character Family**, danach **Report Imported Models** ausführen. Für A1/A2/B1/B2 werden `shared atlas bound=True` und `skinned LODs=3` erwartet. Rote Console-Fehler zuerst melden.
2. **MotionTennisRallyPractice** öffnen, vier Keyboard-Spieler hinzufügen/bereit machen und **Start Match** drücken. Haut, Haare, Kleidung und Schuhe sollen getrennte Farben haben; Team A Teal, Team B Coral. Die Console darf keinen `Character fallback` melden. Falls eine Figur weiß bleibt: im sichtbaren `Body_LOD` den Materialslot prüfen; er muss `MT_AthleteAtlas` mit `AthleteAtlas.png` als Base Map verwenden.
3. Vor dem Aufschlag einige Sekunden warten. Figuren sollen leicht atmen und sich unterschiedlich bewegen, während die Schuhe am Boden bleiben. F/G/K/L bleiben die Schlagtasten. Den Aufschlag wie bisher mit zwei getrennten Tastendrücken starten; anschließend Anlaufen, Seitwärts-/Rückwärtslaufen, Abbremsen und bewusst zu frühe/späte Versuche prüfen. F1 setzt die Übung zurück.
4. Über **Motion Tennis > Players > Create Character Review Scene and Prefabs** die Figuren-Prüfszene öffnen. Im PlayMode: **2** Idle/Ready, **3** Vorhand, **4** Rückhand, **5** Überkopf links, **6** Überkopf rechts. Beide Grip-Sockets, Handgelenke, Schultern und Ärmel prüfen. Mit **1** die Referenzpose prüfen. Für die linke/rechte Variante von Vorhand/Rückhand zuerst **5** oder **6**, danach **3**/**4** wählen. In dieser Prüfszene gibt es keinen spielbaren Ballwechsel.
5. In beiden Kameraansichten bei **1920×1080** und **1280×720** prüfen: gleiche Pose/gleicher Ball, lesbare vier Varianten, keine schwebenden Schuhe, auffälligen Gelenkknicke oder störenden Schlägersprünge. Im Rally Practice kann **F3** die angeforderte Renderbegrenzung zwischen 30/60/144 wechseln; tatsächliche Bildrate selbst beobachten. Ergebnisse dürfen sich nicht durch Animationen ändern.
6. Optional im **Test Runner** die neuen EditMode-Tests `PlayerMotionTests`, den ergänzten Aufschlagtest in `RallyPracticeTests` und den PlayMode-Test `PlayerMotionLifecycleTests` ausführen. Sie prüfen Atlas/UV-Farben je LOD, Kurven/IK-Längen, Root-Aktivierung, Idle-Füße und Pause. **Alle sind bereitgestellt, aber vom Agenten nicht ausgeführt.** Sie ersetzen keine Sicht- und Verformungsprüfung.

## Verification record

- Performed: file inspection of material/import/runtime ownership, existing Unity Editor log inspection, detection of Cube shape 2 in both canonical atlas metadata files, and Blender read-only sampling of the A1 FBX LOD UV data against the shared PNG. This was data/log inspection, not a Unity or visual/deformation test.
- Not performed: Unity compile/import verification, menu execution, EditMode/PlayMode tests, screenshots/renders, camera/resolution checks, grip/deformation inspection, timing comparison at render rates, performance profiling.
- Blender geometry and FBX exports retained; no new animation export is required because the running animations are C# procedural sources plus the settings asset.
