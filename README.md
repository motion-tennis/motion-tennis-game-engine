# Motion Tennis — Unity Game

This repository contains the Motion Tennis Unity game: a stylized tennis court,
four athletes with separate rackets, a four-slot lobby, two team cameras in
horizontal split-screen, HUD, contact effects, ball trail, and an isolated
automatic-running keyboard Rally Practice.

The Unity project is at the **repository root**. Open the folder containing
Assets, Packages and ProjectSettings in Unity Hub.

## Open the game

1. Stop PlayMode in any other copy of Motion Tennis before starting this one.
   Two running copies must not bind the same UDP endpoint.
2. Add **this repository folder** to Unity Hub.
3. Use **Unity 6000.2.0f1**, as recorded in
   [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt).
4. Open **Motion Tennis > Network > Open Physics UDP Court Preview**, or
   [MotionTennisPiMockCourt.unity](Assets/MotionTennis/Scenes/MotionTennisPiMockCourt.unity).
5. Before PlayMode, select **Local Rally Practice / Physics UDP Rackets** and
   configure Unity Bind Address and Pi Address for your network.
   The imported values are PC **192.168.50.196:41050**, Pi **192.168.50.127:41051**.
6. Enter PlayMode. Open **Pi UDP details** for live messages, ACKs, capture,
   Send Hallo and per-player arm-down calibration.

For a keyboard-only game with no Pi, open
[MotionTennisRallyPractice.unity](Assets/MotionTennis/Prototype/MotionTennisRallyPractice.unity).
Use Play, add four keyboard players and start the match. A1/A2/B1/B2 use
**F/G/K/L**. Avatars run automatically; the eligible player presses at the right
time. The server first tosses, then swings after releasing and pressing again.

Detailed instructions: [Unity startup](docs/unity-game.md),
[Pi/mock setup](Tools/PiMock/README.md),
[arm-down calibration](Assets/MotionTennis/Design/Arm-Down-Calibration.md).

## Current scope

This is **Local Preview / Rally Practice**, not a completed production match.
Unity owns the single preview simulation and both cameras render the same world.
Racket poses can arrive from the real Pi or Python mock; **F/G/K/L still decide
the sandbox's ball contacts**. Rally Practice resets rallies without inventing
a scored match; separate fixtures exercise the scoreboard.

The Pi input path uses the physics repository's proposed **motion.v04 UDP**
schema, pinned in
[Tools/PiMock/contract/physics](Tools/PiMock/contract/physics/README.md).
Unity replies with a correlated Envelope.input_result to Pi UDP 41051. Live
message/ACK diagnostics and bounded captures are part of the project. Local
visual calibration never changes the Pi's calibration ID or readiness proof.
IMU-only hand/arm translation is explicitly a visual estimate.

The different historical motion.unity.v04 TCP implementation is retained for
historical regression fixtures; it is not the selected scene transport.
The central documentation candidate and physics proposal are not silently
redefined by this import. See [the import record](docs/unity-game-import.md).

## Local Python Pi mock

From this repository root, run these commands yourself:

```powershell
python -m pip install -r .\Tools\PiMock\requirements.txt
python .\Tools\PiMock\pi_mock.py --motion cycle
```

For this localhost variant, set **both Unity Bind Address and Pi Address to
127.0.0.1 before PlayMode**, ports 41050/41051. In the lobby assign/confirm the
reported IDs for A1/A2/B1/B2, then Apply Preview Setup and Start Match.

The mock includes the pinned schema and generates its Python module using
grpcio-tools; no separate physics checkout is needed for this mock. The actual
pi_node and its fake_controller/fake_camera tools remain in the separate
[physics repository](https://github.com/motion-tennis/motion-tennis-physics-engine).
Unity replaces fake_unity.py; do not run both on UDP 41050.

## Repository layout

| Path | Content |
| --- | --- |
| Assets/ | Unity scenes, scripts, rigs, FBX meshes, textures, materials, prefabs and tests, with original meta GUIDs |
| Packages/ | Unity package manifest and lockfile, including URP 17.2.0 and Input System 1.14.1 |
| ProjectSettings/ | Editor version, input/rendering settings and build scenes |
| SourceAssets/ | Editable Blender scenes, asset-build scripts and exports |
| Tools/PiMock/ | Self-contained Python Pi mock, pinned schemas and user-run checks |
| Design/ and Assets/MotionTennis/Design/ | Art references, implementation notes and calibration/network guides |
| src/ and tests/ | Preserved historical v0.3 C# state-store slice, outside Unity's Assets compilation |
| docs/ | Orientation, import evidence, startup and historical service records |

Library, Temp, Logs, UserSettings, generated IDE projects, Python caches,
Blender backup files and local packet captures are not versioned.

## Verification and contribution

The 2026-12-17 import retained **816 files / about 31 MiB** and compared source and
destination SHA-256 values before making the documented portability changes.
[The manifest](docs/unity-import-manifest.json) records that snapshot.
**The agent did not launch Unity/Blender, compile, run Python or execute tests.**
Opening/importing this repository and all functional, visual, deformation and
network checks remain with the user.

The user previously confirmed network transfer in the source working copy;
that is not a fresh-clone verification or a measured performance result.
See [import scope and remaining checks](docs/unity-game-import.md).

The historical [S1 state store](docs/s1-state-store.md) is preserved. Its former
Pi-owned-ball rules apply to that historical slice, not this explicitly
authorized Unity preview. The shared stage is not advanced by importing files.

Follow [AGENTS.md](AGENTS.md), [orientation](docs/orientation.md) and
[workflow](docs/workflow.md). Work on a dedicated branch and preserve unrelated
changes. Committing or pushing requires user authorization.

Existing [MIT license](LICENSE) and copyright 2026 Viktor Hofer are preserved.
The pinned physics schema includes its original license; bundled asset/font
notices remain in their asset folders.
