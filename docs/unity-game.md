# Open and check the imported Unity game

## Project and versions

Add the repository root to Unity Hub; do not select src/, Assets/ or the parent
workspace that contained the previous development copy. The project version is
6000.2.0f1 (`ProjectSettings/ProjectVersion.txt`). Packages/manifest.json and
packages-lock.json retain the source project's exact package selection.
No Editor/package upgrade is part of this import.

Stop PlayMode in the previous copy first. Opening/importing may take time on a
fresh checkout because Library is intentionally not copied or versioned. The
agent has not opened the imported project or run its compilation/tests.

## Keyboard-only preview

Open Assets/MotionTennis/Prototype/MotionTennisRallyPractice.unity, enter PlayMode,
choose Play and add four keyboard players in the lobby. Start Match. F/G/K/L
belong to A1/A2/B1/B2; players auto-run, and the press timing controls a swing.
The serving player's first press tosses and a fresh second press attempts the
serve. F1 resets, F2 switches the local practice/fixture harness and F3 requests
different render caps, as documented in the prototype guide.

This mode is unscored Rally Practice. Separate fixtures exercise Deuce,
Advantage, tie-breaks and results. Root movement, ball simulation and eligibility
belong to the isolated local simulator, not an animation or camera callback.

## Pi-connected racket preview

Open Motion Tennis > Network > Open Physics UDP Court Preview. This opens
Assets/MotionTennis/Scenes/MotionTennisPiMockCourt.unity. Select
Local Rally Practice / Physics UDP Rackets in the Hierarchy before PlayMode.

| Field | Imported real-Pi value | Local Python mock value |
| --- | --- | --- |
| Unity Bind Address | 192.168.50.196 | 127.0.0.1 |
| Unity Input Port | 41050 | 41050 |
| Pi Address | 192.168.50.127 | 127.0.0.1 |
| Pi Result Port | 41051 | 41051 |

Use the addresses actually assigned to your PC and Pi. These imported private
LAN values are configuration, not network discovery. The game emits a separate
optional Hallo bootstrap like the source working copy; input acknowledgements
remain physics motion.v04 Protobuf Envelope.input_result. Send Hello On Start
can be disabled for a strict producer that needs no diagnostic bootstrap.

Alternatively, in PlayMode open **Pi UDP details** on Start or Lobby and choose
**Use Python Mock**. This switches both addresses to loopback and provides
**Copy Python Start Command** and **Copy Dependency Install Command**. Run the
copied commands yourself in PowerShell. **Restore Pi Connection** restores the
previous Pi addresses in the same Play session. A switch clears local slot
assignments/confirmations and visual calibration; reassign all four players.
During a match choose **Return to Lobby to Switch** first.

For the local mock, install Tools/PiMock/requirements.txt and start
Tools/PiMock/pi_mock.py from a terminal. It loads the included pinned schema,
so this variant needs no sibling physics repo. For a real Pi, configure/run
pi_node in the physics repo and send real or explicitly simulated controller
and camera input to it. Its fake_controller/fake_camera are inputs to the Pi;
fake_unity.py replaces Unity and must not run alongside this game.

In Play choose each reported Pi slot, Connect Racket, Assign This Racket and
Confirm. After four local confirmations choose Apply Preview Setup, then Start
Match. Team/slot comes from Pi configuration, not arrival order. Only four ready
slots permit normal doubles. Received pose does not create hardware identity,
calibration installation/resume proof or a physical hit. F/G/K/L still own the
preview contacts. Connected Session does not silently substitute this preview.

## Live diagnostics and calibration

Pi UDP details is available on Start/Lobby/Match. It shows all received packet
counts, last decoded message, source address/port, last outgoing Protobuf ACK,
raw text/hex, source validity, and the Pi's accepted-result/time-out counters.
Freeze message display affects only the view. Packet capture automatically
samples 15 s and saves outside Assets under Tools/PiMock/Captures; local capture
files are ignored by Git. The display continues after capture stops.

Select A1/A2/B1/B2 in Local Visual Calibration. With the chosen arm down, wrist
relaxed and racket face forward, select Calibrate: arm down and hold still for
0.8 s. The local visual reference needs fresh stable samples. The wire supplies
racket orientation and an optional shoulder-relative grip, not a full arm
skeleton. The arm is solved with IK. Missing camera position can use the
explicitly labeled IMU-only visual arm assist. No measured depth or position is
invented. References reset with PlayMode and must be repeated after source/hand
changes. See Assets/MotionTennis/Design/Arm-Down-Calibration.md.

## User-owned verification

No imported-project runtime checks have been executed by the agent. The user should
open/compile, inspect the Console, try both entry scenes, confirm both cameras
share one ball/pose, test the lobby and F/G/K/L flow, and check materials, trail,
contact effects, calibration, left/right grips and IK limits. Then run the
relevant EditMode/PlayMode tests under Assets/MotionTennis/Tests and the optional
Python checks described in Tools/PiMock/README.md. Historical .NET state-store
checks remain under tests/ and are separate from Unity.
