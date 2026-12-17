# Physics UDP integration preview

The existing Unity Pi Mock entry points and this folder's normal Python command
now use **motion.v04 from motion-tennis-physics-engine/proto/motion_v04.proto**.
They no longer start the old motion.unity.v04 TCP listeners on 41041/41010.

Run the commands below from the **game-engine repository root**. The direct
mock includes a pinned schema in [contract/physics](contract/physics/README.md)
and needs no separate physics checkout. The real Pi and its controller/camera
simulators remain in the separate physics repository.

Current saved court/diagnostic scene configuration: Pi 192.168.50.127, Unity PC
192.168.50.196 (explicit local bind), UDP ports 41050/41051. For the local Python
mock, explicitly set BOTH Unity Bind Address and Pi Address to 127.0.0.1 before
entering PlayMode.

## Switch source from Pi UDP details

In PlayMode, open **Pi UDP details** on Start or Lobby and select **Use Python
Mock**. Both Unity Bind Address and Pi Address switch to 127.0.0.1; the current
ports remain in use. The previous Pi addresses and Hallo setting are remembered
for **Restore Pi Connection**. Selection applies to the current Play session.
The mock path points into this game-engine checkout, not the old parent project.

Select **Copy Dependency Install Command** and run it once in PowerShell if the
dependencies are missing. Then select **Copy Python Start Command**, paste it
into PowerShell and run it yourself. The command includes this checkout's script,
loopback addresses, current ports and selected hands. Python is never started
automatically by this control. The existing Python mock and Protobuf are unchanged.

A source switch stops the old Unity socket, clears old message/ACK snapshots,
local slot assignments, confirmations and visual calibration, then opens the
selected endpoint. Reassign/confirm A1/A2/B1/B2, Apply Preview Setup and Start
Match. It does not import readiness from the previous source. During a match,
use **Return to Lobby to Switch** first. Stop the Python mock yourself before
restoring the Pi connection. Normal timing warnings do not switch sources.

Implementation scope: user-authorized source selector for the existing local
Unity preview, within the S1 bounded exception; no shared stage advancement or
new hardware-readiness claim. The agent has reviewed source only and has not
launched Unity/Python, compiled or executed tests. The authored EditMode case
SourceSwitchClearsConfirmationEvenIfTheSameControllerKeepsSending checks that an
old confirmation cannot authorize a source after reset; execution is user-owned.
Manually check both source choices, a failed bind/retry, live messages/ACKs,
reassignment, calibration reset and both team views.

## Live message and ACK display

For the per-player **Calibrate: arm down** button, wire data interpretation,
IMU-only visual arm assistance and user verification, see
[arm-down calibration](../../Assets/MotionTennis/Design/Arm-Down-Calibration.md).

**Pi UDP details** is available on Start, Lobby and Match. Its compact header
always shows UDP RX, ACK sent and Hallo sent. The expanded scrollable panel
shows the last received message (decoded fields, sender, size, acceptance or
rejection), the last outgoing Protobuf ACK (identity/disposition/frame), optional
raw UTF-8/hex, and the Pi's reported accepted-result count. It works continuously
after the 15-second file capture has stopped. **Freeze message display** freezes
only the displayed message snapshots; reception, ACK sending and live counters
continue. **Copy received message** and **Copy last ACK** copy those snapshots.

**Send Hallo to Pi** and the startup Hallo bootstrap are restored independently
of ACK serialization, matching the user's working registration step. Hallo is
an explicitly separate UTF-8 startup/diagnostic message, not an input ACK or a
message defined by motion_v04.proto. Disable **Send Hello On Start** before
PlayMode if a strict Pi deployment needs no bootstrap. Input replies remain
Protobuf InputResult only; there is no ASCII ACK in the current scene path.

## Current Pi reply diagnosis and selected mode

Capture `pi-udp-20261217-133242-368.json` contains 6033 received datagrams from
192.168.50.127:41051, 6033 outgoing ASCII ACKs to that SAME endpoint, and nine
outgoing Hallo messages. This establishes that Unity used the requested reply
address/port; successful UDP send calls do not prove delivery to the Pi process.
Eight inspected RX packets decode as physics motion.v04 racket_input, with
complete numeric identities, normalized quaternions and IMU-only quality=2.

The Pi's `on_unity_datagram` expects a Protobuf Envelope containing InputResult.
It counts/returns on a decoding failure for ASCII ACK/Hallo, before accepting a
result. Therefore the saved scenes now select **Raw Udp Diagnostics = off** and
send correlated Protobuf InputResult to 192.168.50.127:41051. Packet capture stays
enabled. Input ACKs use Protobuf; the separate optional Hallo bootstrap is
preserved to restore the previously working network-start procedure. Sensor/world/hit
authority and the existing keyboard contact sandbox are unchanged.

User check after reloading the scene and restarting PlayMode: Unity's `replies`
counter should grow; on the Pi inspect `rx ... unity=...`, `results ok=...`,
`results rejected=...`, and the third `errors decode=controller/camera/unity`
counter. If Unity send calls succeed but Pi `unity` remains zero, delivery to
the Pi socket is still unproven and needs Pi-side receive/firewall inspection by
the user. The agent has decoded saved evidence only, not run Unity/Pi tests.

## Reply format selected by the user

Unity scene endpoints now enforce `motion-tennis-physics-engine/proto/motion_v04.proto`
even if an already opened scene retained a legacy raw-diagnostics checkbox value.
The legacy checkbox is hidden. Startup logs `PI ACK format / motion.v04
Envelope.input_result`. Captured TX `sent_result` entries include the echoed
identity, disposition, frame and sequence, alongside the exact raw wire bytes.

The acknowledgement is one UDP Protobuf Envelope (major 0 / minor 4), body tag
11 `input_result`. It echoes all nine InputIdentity fields and gesture_id,
sets the same nonzero Unity session in Envelope and InputResult, and reports
the Unity frame counter. This no-ball diagnostic reports APPLIED_NO_CONTACT for
a usable pose or INVALID_INPUT/TECHNICAL_FAILURE for unusable/expired work.
No contact_id/contact_tick/feedback_eligible is asserted. Proto3 omits their
zero defaults. PiStatus needs no reply. Malformed bytes without a valid input
identity cannot be acknowledged as a fabricated InputResult; they remain in
the packet capture with their rejection reason.

The real captured controller-2 packet now has an authored exact response-byte
regression in PhysicsUdpTests. Compilation and execution remain for the user.

Reference comparison: `motion-tennis-physics-engine/tools/fake_unity.py` builds
the same Envelope/InputResult shape, copies the full identity and gesture_id,
uses one Unity session in both places, increments message_seq, and defaults to
APPLIED_NO_CONTACT with no contact fields or feedback eligibility. Unity uses
the actual Unity frame counter for unity_tick. Unlike the fake tool's unconditional
SERVE_USED, the keyboard-only practice reports SERVE_IRRELEVANT_PHASE for motion
serve observations that it does not actually apply. Both are defined enum values;
no fictitious serve/hit is declared to make a diagnostic ACK look successful.

`RawUdpDiagnosticsTests` also contains a user-run Protobuf-mode loopback check
for live RX/ACK display after file capture has stopped and for retaining the
last Protobuf ACK when a later Hallo is sent. The agent has not executed it.

## Historical raw UDP receive/ACK diagnostics

The following describes the earlier raw diagnostic investigation. It is not
selected by the current Unity scene entry points; its low-level implementation
remains available to historical RawUdpDiagnosticsTests. Stop the
Python PC receiver first: it binds the SAME UDP 41050
that Unity needs. Stop PlayMode, reload the scene and enter PlayMode yourself.

Unity binds 192.168.50.196:41050 and queues raw UTF-8 `Hallo` to 192.168.50.127:41051
from that bound socket, matching the user's working Python registration step.
It receives datagrams from ANY sender IP/source port without Protobuf decoding,
and immediately sends the three UTF-8 bytes `ACK` to the CONFIGURED Pi receive
endpoint 192.168.50.127:41051, regardless of the incoming source port.
Incoming `ACK` is counted but not acknowledged again (echo-loop
prevention). Empty, JSON, text, binary and >1200-byte payloads are all diagnostic
traffic; no invalid-pose filter discards them in this mode.

Open **Pi UDP details** at the top right of Start/Lobby. **Raw RX**, **ACK sent**,
**Hallo sent**, the last sender and payload preview are visible. **Send Hallo to
Pi** repeats registration if the Pi started later. The bounded 15 s JSON capture
records actual peer endpoints and raw bytes, including outgoing Hallo/ACK.
Start another capture there if needed; stop/save or wait for auto-save.

Raw ACK proves application-level receipt only. It is not a Protobuf InputResult,
physical hit, player identity or readiness barrier. Raw data cannot connect a
controller in the gameplay lobby until its actual fields are understood and
adapted. The current court/standalone entry points always use the typed Physics
path below and ignore an older scene's raw flag. The
local Python Pi mock and strict pi_node expect that typed mode, not ASCII ACK.

Compilation, loopback tests and the real Pi exchange have NOT been run by the
agent. `RawUdpDiagnosticsTests` is a user-run loopback test covering Hallo from
the bound port, ACK to the configured Pi receiver despite a different incoming source port, text/JSON/binary/empty/oversized
datagrams, no ACK echo loop, and no fabricated player pose or readiness.

Scope: a local racket-presentation integration with the existing automatic-running,
keyboard-contact Rally Practice. Unity receives poses and returns correlated
diagnostic input results. F/G/K/L still decide ball contacts. No physical
racket collision, automatic serve, hardware association/calibration proof or
electrical feedback is claimed.

**Verification: source implementation and authored checks only. The agent has
not compiled Unity, run Python/protoc, opened network sockets, executed tests,
or inspected the game visually. The user performs those checks.**

## First check: Python Pi simulator and Unity on this PC

1. Stop the previous Python process and stop Unity PlayMode yourself.
2. Install the direct mock's Protobuf dependencies:

   ```powershell
   python -m pip install -r ".\Tools\PiMock\requirements.txt"
   ```

3. Let Unity compile. Select **Motion Tennis > Network > Open Physics UDP Court
   Preview**. The previous **Open Pi Mock Court Preview** menu is an alias for the
   SAME scene, **MotionTennisPiMockCourt**.
4. Select **Local Rally Practice / Physics UDP Rackets** in the Hierarchy.
   In **Pi Mock Racket Presentation**, set **Unity Bind Address = 127.0.0.1** and
   **Pi Address = 127.0.0.1** for this local mock check,
   **Unity Input Port = 41050**, **Pi Result Port = 41051**.
   The Unity scene entry point enforces Protobuf replies automatically.
5. Enter PlayMode. Console should show **PI PHYSICS UDP listening**.
6. Start the familiar command:

   ```powershell
   python ".\Tools\PiMock\pi_mock.py" --motion cycle
   ```

7. In the game's Start screen select **Play**. For **A1** select **Connect
   Racket**, select its reported controller (default ID 1), then **Assign This
   Racket** and **Confirm** in Details. Repeat for **A2 / ID 2**, **B1 / ID 3**,
   **B2 / ID 4**. Discovery order cannot choose a team; the Pi's player_slot does.
8. Close the dialog, select **Apply Preview Setup**, then **Start Match**.
9. Check both split views: four auto-running athletes, received racket motion,
   one ball. First server press tosses; a released second press swings.
   Ball contacts remain F/G/K/L, not the incoming pose or serve_candidate.

Other direct Pi mock examples:

```powershell
python ".\Tools\PiMock\pi_mock.py" --motion overhead --motion-speed 0.7
python ".\Tools\PiMock\pi_mock.py" --motion cycle --hands R,L,R,L
python ".\Tools\PiMock\pi_mock.py" --imu-only
```

Match Unity's visual hand selection to --hands. Changing hands invalidates local
confirmation and requires Confirm + Apply Preview Setup again. --ids accepts
four distinct 1..255 IDs in A1/A2/B1/B2 order. --reconnect is accepted for command
compatibility; UDP already keeps sending while Unity starts. Old TCP scenario,
clock, run-UUID and control-port arguments do not apply.

Do not run fake_unity.py or another dashboard-started Unity simulator alongside
Unity: both would bind UDP 41050. The Python Pi mock and pi_node are alternatives,
not concurrent producers for the same endpoint/result port.

## Actual pi_node with the physics repository's simulators

On the Pi, use the repository's existing build/deployment instructions. An example
four-slot setup with one camera-backed player and three explicit IMU-only players:

```sh
./build/pi_node --unity-host <PC-IP> --controller 1:1:1:R --controller 2:2:0:R --controller 3:3:0:R --controller 4:4:0:R
```

Before PlayMode, set **Pi Address** on the Unity court bridge to the Pi IPv4
address, and set **Unity Bind Address** to the PC's current IPv4 address. The
saved scene explicitly binds 192.168.50.196:41050. Typed Physics mode accepts only the configured peer address
and result/source port (41051 by default). For a real Pi, configure any Windows
firewall permission yourself if prompted. Do not start Tools/PiMock/pi_mock.py
in this variant.

On the laptop, the EXISTING physics simulators can supply the Pi. The following
commands assume a separate `motion-tennis-physics-engine` checkout beside this
repository; install its own `tools/requirements.txt` before using its tools:

```powershell
python "..\motion-tennis-physics-engine\tools\fake_controller.py" --pi-host <PI-IP> --ids 1,2,3,4 --serve-every 4
python "..\motion-tennis-physics-engine\tools\fake_camera.py" --pi-host <PI-IP> --person 1 --rate 30
```

Run these commands in separate terminals. fake_controller sends v0.3 controller
samples to Pi UDP 41000; fake_camera sends to Pi UDP 41020. Neither sends v0.4
racket inputs directly to Unity. pi_node fuses those inputs and sends v0.4
racket_input/pi_status to Unity. Unity REPLACES fake_unity.py and answers the Pi.
If using the dashboard/sim_agent, stop/disable its Unity simulator while keeping
its controller/camera simulators as needed.

The example deliberately gives only A1 camera-derived 2D grip coordinates. Other slots
show orientation with a retained/neutral VISUAL grip. This does not claim
four-person tracking or measured depth.

## Contract and behavior

- One Protobuf Envelope per UDP datagram, maximum 1200 bytes, no TCP length prefix.
  Pi -> Unity: racket_input (tag 10), pi_status (tag 12). Unity -> Pi:
  input_result (tag 11). The numeric 56-bit sessions are NOT the old UUID format.
- Pinned schema LF SHA-256:
  66b54f4cc7755f1e39bb2f514c3cce7af0fce0b664e036d18bfb851e1cf264de.
  Python uses the included pinned schema and official grpcio-tools Protobuf
  generator through protobuf_runtime.py. It refuses an unreviewed schema hash. The current snapshot is not
  negotiated on wire; the proposed protocol contains no hash handshake.
- Grip is shoulder-relative, right-handed metres (+X right, +Y up, +Z backward).
  Unity reflects Z and quaternion X/Y, applies an exposed sensor mounting basis,
  then solves the actual racket GripOrigin/mount offset in the chosen hand.
  The sensor-shaft default is +X as in pi_node; +Z face normal is an explicit
  preview mounting assumption, not calibrated hardware truth.
- Synthetic motion still uses the editable motion_profiles.py trajectories.
  The direct mock converts hip-relative grip to shoulders with a proposed 0.50 m
  offset and converts the old +Y-shaft rotation to the Pi's +X-sensor frame.
  Unity uses the rig's neutral shoulder midpoint, not that synthetic constant.
- InputIdentity is echoed completely, including calibration_id. unity_tick is
  the Unity frame counter at the diagnostic frame pump. Each new usable input
  gets APPLIED_NO_CONTACT, with no contact fields or feedback eligibility.
  Invalid/overloaded/expired inputs get technical outcomes. Serve observations
  return IRRELEVANT_PHASE; they do not start a keyboard practice serve.
- The socket worker uses bounded queues (256 pending, 512 outgoing). A pending
  input waits at most a local 25 ms queue budget before a technical result is
  queued. This leaves only a proposed margin within the Pi's 40 ms timeout;
  no measured end-to-end guarantee is claimed. Overflow/send loss is counted.
  Duplicate/older same-binding samples are not applied/replied a second time.
- Rendering smooths current targets over 45 ms. A pose older than 150 ms is labeled
  stale but retained. Missing fresh samples for 1 s pauses practice. Warnings,
  result expiry, a stale/missing PiStatus and IMU-only input alone do not release
  the arm to idle or close the socket. Old poses cannot authorize new contacts.
- An unchanged binding resumes when samples return. A Pi/controller restart,
  association or calibration change preserves the reserved slot but requires
  local Retry + confirmation + Apply Preview Setup. Return to the lobby and
  pause setup if needed. No automatic transfer to another controller occurs.
  To intentionally replace a controller, choose Release Local Slot, then connect
  and confirm the new Pi-reported identity. This changes only the local preview.
- The lobby's Ready means LOCAL UDP PREVIEW: operator-confirmed reported IDs and
  fresh input. Remote installation ACK, resume ACK, source-clock mapping,
  calibration validity, person verification and measured latency are unavailable.
  Internal Guid/person tags bridge the local snapshot model only; they are not
  tracking-session data from the Pi. Connected Session cannot use this evidence.

## User-run checks and limits

For a real Pi that sends packets but does not appear in the lobby, see
[packet capture instructions](Captures/README.md). A bounded 15-second capture
starts automatically with the Unity listener. Capture controls are available
before Start Match, on the Start/Lobby screens. JSON evidence includes rejected
peers and raw malformed payloads; packet acceptance rules are unchanged.

In Unity Test Runner / EditMode run PhysicsUdpTests. It covers the wire vectors,
no-contact replies without cues, malformed/old-protocol input rejection,
duplicate retention, local-readiness versus real barriers and sensor-axis mapping.

From Tools/PiMock, run:

```powershell
python -m unittest test_physics_udp test_motion_profiles
```

The new Python tests use the OFFICIAL generated physics messages to check the
same hex fixtures expected by C#. They also check grip/mount conversion for both
hands. They have not been executed by the agent.

Manual checks: both camera views agree; 30/60/144 requested render caps and both
preview resolutions remain usable; warning-only glitches retain racket poses;
a >1 s source loss pauses without resetting the ball; same-binding recovery
continues; a new Pi session requires review; left/right grips remain plausible;
F/G/K/L still own hits; no UDP result requests a hit cue from a keyboard effect.

## Historical TCP code

legacy_tcp_mock.py, contract/, wire.py, generate_contract.py and ProtocolV04
retain the previous motion.unity.v04 contract/fixtures for historical regression
checks. test_wire.py explicitly imports legacy_tcp_mock. The normal pi_mock.py,
Unity scene components and lobby no longer select or auto-start that transport.
Do not regenerate the old contract expecting to update the new UDP codec.
