# Local arm-down visual calibration

User-authorized slice, 2026-12-17: add a calibration control in Pi UDP details
and map the Pi's orientation/grip data to the existing separate racket and arm.
No protocol, Pi implementation, physics, match readiness, hit or score authority
is changed. The calibration is in memory for the current Play session only.

## What the wire actually supplies

`motion-tennis-physics-engine/proto/motion_v04.proto` supplies an active
sensor/racket orientation quaternion in the player's body frame, and
`grip_position_m` relative to the shoulder midpoint when `position_valid` is
true. The current Pi derives x/y from a camera wrist point with a shoulder-width
scale. Depth is a configured constant (`depth_measured=false`). No shoulder,
elbow or full-arm skeleton is transmitted. Unity builds the visual arm with IK.
IMU-only quality=2 has no measured hand translation. Angular velocity is used
only for calibration stability here, not to integrate a fabricated position.

## User procedure

1. Stop PlayMode, let the user compile, reload MotionTennisPiMockCourt and start
   PlayMode. Keep the real Pi stream running. No agent runs the Editor or tests.
2. Open **Pi UDP details** at the top right. In **LOCAL VISUAL CALIBRATION** choose
   A1/A2/B1/B2. The line shows the reported controller ID and locally selected
   playing hand. Match that hand to the Pi's configuration first.
3. Stand facing the neutral play direction. Let the playing arm point straight
   down with a relaxed/straight wrist; hold the racket face toward the normal
   forward direction. Select **Calibrate: arm down** and hold still for 0.8 s.
   A downward shaft alone cannot identify twist/yaw; the face direction is part
   of this manually defined neutral reference.
4. Wait for **Arm-down reference saved locally** or the rotation-only message.
   Do each controller separately. Calibration can be captured in the lobby
   before player rigs are spawned; the model reference applies when the rig is
   present in Rally Practice. Normal doubles still needs four ready inputs.
5. Start/continue practice and compare the neutral hold with raised, lateral
   and turning poses. **Reset selected reference** clears that player's local
   correction. Cancel stops an unfinished capture. Message/ACK display and
   Send Hallo remain available in the same scrollable panel.

## State and transform rules

The capture needs at least twelve distinct fresh samples within one stable
0.8-second window. Capture times use Unity-local receipt time, not an unsynced
Pi-to-Unity comparison. Angular speed above 0.45 rad/s or orientation excursion
above 5 degrees restarts the window; stale input above 150 ms waits/restarts.
The attempt expires after 10 s. Quaternions are hemisphere-aligned and averaged.
A camera baseline needs at least twelve position-valid samples and an 80%
valid-position fraction. Rotation-only success is explicitly labeled.

Each reference is fenced to run, Pi session, controller/boot, slot, association,
Pi calibration ID and selected hand. A changed identity or hand requires a new
local reference. No wire calibration_id is overwritten and no remote readiness
or hardware calibration ACK is manufactured. Short warnings do not stop the
stream, clear a pose, change the simulator or award a point.

For the chosen hand, PlayerMotionPresentation derives a neutral downward grip
pose from cached reference arm lengths/shoulder position, hand-to-socket
transform, actual imported GripOrigin and racket mount. The shaft points down
with an elbow reach margin; orientation is chosen near the rig's natural wrist.
The same pose owner solves the arm. It never writes the simulated avatar root.

The corrected rotation is `current * inverse(captured) * modelArmDown`. It is a
fixed sensor/mount correction that preserves rotation deltas in body axes. The
RH-to-Unity reflection happens once before this correction. A valid camera
baseline uses `modelArmDownGrip + currentGrip - capturedGrip` in metres. If no
camera baseline existed during capture, later valid camera positions are used
as reported until the user repeats calibration with the camera available.

## Explicit IMU-only visual assistance

**IMU-only visual arm assist / estimated position** defaults on, applies only
after local calibration and only while camera grip position is unavailable.
It rotates the model's downward arm/grip vector around the selected shoulder
with 0.65 of the calibrated racket delta. This preserves that visual arm-vector
length and uses the existing reach/wrist clamps and pose smoothing. It is an
estimate: wrist rotation is not a measurement of shoulder/elbow translation.
The UI/slot status explicitly says IMU-only / visual estimate. Turning it off
retains the last grip or neutral downward grip while orientation still follows
the sensor. Real camera positions take priority when valid. No assistance
changes collision reach, hit timing, ball flight or contact effects.

This reference does not solve IMU yaw drift, infer measured depth, provide a
full body calibration or persist across Play sessions. It does not declare a
real physical hit; F/G/K/L remain the keyboard practice's contact inputs.

## User-owned verification

Not executed by the agent: Unity compilation, EditMode/PlayMode tests, socket
exchange, visual inspection or deformation tests. PlayerPoseCalibrationTests
is authored for quaternion sign handling, fixed mount correction, distinct
sample requirements, source/hand invalidation, camera deltas and assisted arm
length. No passing result is claimed.

Manual acceptance: calibrate both playing hands; inspect arm-down, forehand,
backhand and overhead poses from both team cameras. Check socket attachment,
wrist/shoulder limits, camera-on/off transitions and that the UI reports
estimated/unavailable position honestly. Check repeated snapshots/movement do
not complete capture; test reset, source restart and hand changes. Confirm
ACK/message counters continue during capture and both views share one pose,
ball and unchanged keyboard result.
