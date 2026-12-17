# Physics UDP local integration handoff

Date: 2026-12-17. Scope authorized by the user: adapt the Unity project and its
existing Pi Mock entry points to the added physics repository and its simulators.
This is a bounded local integration slice. It does not advance central stages
or declare shared runtime/hardware acceptance.

Target: `motion-tennis-physics-engine/proto/motion_v04.proto`, local physics
checkout `b3696a6`, LF SHA-256
`66b54f4cc7755f1e39bb2f514c3cce7af0fce0b664e036d18bfb851e1cf264de`.
The central `documentation/spec/pi_unity_v04.proto` is a DIFFERENT 0.4 candidate;
its files/hashes and historical fixtures were not silently redefined. Team-wide
contract reconciliation and publication remain separate work.

## Changed runtime path

`fake_controller.py / fake_camera.py -> pi_node -> UDP 41050 Unity -> UDP 41051 Pi`

Alternatively `Tools/PiMock/pi_mock.py -> Unity -> Python` without a Pi. The
Python mock uses the physics repository's existing Protobuf generator/schema.
Unity replaces `fake_unity.py`; do not bind both to UDP 41050.

The existing PiMockExchange/PiMockRacketPresentation/PiMockLobbyAdapter script
GUIDs and scene entry points now route to PhysicsUdpEndpoint. No TCP listener
or old ClockMap handshake is started there. The low-level historical TCP code
remains available to historical regression tests only.

## Separation of responsibilities

- PhysicsUdp assembly: bounded packet decoding, peer/session/input identity,
  asynchronous socket receive/send, immutable frame copies, queue expiry and
  complete diagnostic counters. No Unity API is used on its worker.
- PiMockExchange: one endpoint owner, one frame pump, disposal across Editor
  reload/PlayMode exit, throttled warnings and optional detailed status.
- PiMockLobbyAdapter: explicit local binding review and application. It honors
  the Pi's slots, blocks duplicates and replacement identities, and does not
  manufacture installation/resume/clock/calibration proofs.
- PiMockRacketPresentation: one shared-world pose update with visual smoothing.
  Both cameras render it. The sole bone owner remains PlayerMotionPresentation.
- RallyPracticeProvider: existing fixed-step auto-running and timed F/G/K/L
  contacts. No pose, serve observation or wire no-contact result changes a ball
  trajectory or awards a point. No keyboard contact is sent as a physical hit.

## Coordinates and timing

Wire grip is relative to neutral shoulders. The visual pose owner caches the
rig's neutral shoulder midpoint independently of its hip reference and applies
the true imported GripOrigin/mount transform. RH/LH reflection happens once.
The configurable sensor mounting defaults to +X shaft/+Z face; only the +X shaft
is stated by the current Pi integration-test fusion. Calibrate actual hardware.
Neither world mirroring, negative mesh scale nor camera-dependent input changes
are used. Invalid position retains the previous grip or a neutral visual grip;
it is never described as measured tracking.

Pi and Unity clocks are not compared. Local reception age controls the display
and 1 s pause threshold; original remote timestamps remain unchanged. The local
25 ms reply-queue budget is a scheduling limit, not a sensor freshness proof or
an end-to-end deadline guarantee. Accepted diagnostic frames report the actual
Unity frame counter. Expired work gets technical failure and no cue while its
last valid pose remains available for visualization.

## Evidence and remaining work

Live diagnostics restoration (2026-12-17): RX/ACK counts and decoded/hex message
snapshots now work in typed mode, independently of bounded file capture. The
last Protobuf ACK is retained separately from a later bootstrap Hallo. The
scrollable panel supports copying/freezing message snapshots without affecting
networking. The startup Hallo and manual Send Hallo control are restored as
explicit diagnostic/bootstrap traffic; input ACKs remain schema-compliant
InputResult. Reply fields were compared read-only with tools/fake_unity.py.
The fake tool's unconditional serve acceptance is intentionally not claimed
by the keyboard practice. New loopback checks are authored, not executed.

Raw diagnostic extension (2026-12-17): at the user's request a separate raw UDP
mode was added. It matches the working Python socket
example: bind 41050, send UTF-8 Hallo to the Pi at 41051, receive all sources and
formats, send raw ACK to the configured Pi receiver, and avoid ACK-of-ACK loops. Protocol
decoding and gameplay identity/readiness are not inferred in historical raw mode.
The current scene entry points enforce the typed Physics path and ignore legacy
serialized raw-mode values, as explicitly requested by the user.
The bounded capture records the selected mode and raw RX/TX evidence. Saved
evidence subsequently showed 6033 real motion.v04 packets and 6033 outgoing
ASCII ACKs already addressed to 192.168.50.127:41051. Because pi_node expects a
Protobuf InputResult, the saved scenes now select typed mode again. Eight RX
packets were decoded offline with valid numeric identity/quaternion/IMU-only
fields; the captured controller-2 packet is an authored C# regression fixture.
This does not prove Pi-side receipt of Unity's responses. No live
capture, compiler or test execution was performed by the agent.

Source and metadata were reviewed without running the editor, compiler, Python,
Protobuf generator, sockets or tests. PhysicsUdpTests and test_physics_udp.py
are authored checks, not passing results. The [startup and user test guide](../../../Tools/PiMock/README.md)
contains the exact two connection variants and the manual acceptance checks.

Real motion collision, Pi sensor/body calibration and drift handling, temporal
alignment/freshness across sources, distinct toss/overhead semantics, remote
association/readiness commands, real haptics, and measured four-player WLAN
timing remain outside this slice. No absent metadata is turned into a healthy
zero or a production-ready Connected Session.
