# Step 08: isolated local Rally Practice

Implementation is installed in the project. Compilation, EditMode tests, PlayMode checks, visual checks and real render-rate comparisons have **not** been run by the agent. The user explicitly owns test execution. No Unity instance, screenshots, hardware service or production repository was opened or controlled for this task.

## Start and controls

Open `Assets/MotionTennis/Prototype/MotionTennisRallyPractice.unity` and enter Play mode. This scene copies the step 07 interface/court/camera assembly and adds an explicitly selected `RallyPracticeProvider`. The original `Scenes/MotionTennisHUD.unity` remains a fixture preview. Build Settings put Rally Practice first; the earlier scenes are retained.

1. Choose Play / Local Preview. Add a keyboard player to each stable slot A1, A2, B1 and B2. Normal play requires all four ready; one physical keyboard may drive every slot. No players or opponents are added automatically.
2. Start Match. The provider starts Rally Practice, freezes a runtime copy of its settings and court-art dimensions, and pauses the old scripted HUD timeline. UI Submit cannot simultaneously become a swing.
3. Default server A1 presses **F** to toss, releases it, then presses F again near the descending overhead contact. The HUD says **Time Your Serve**. A held key cannot perform the second press. A toss without an accepted overhead attempt is cancelled; a fresh accepted attempt that misses is an attempted miss.
4. **F / G / K / L** belong to **A1 / A2 / B1 / B2**. The assigned hitter is labeled HIT in its slot card and receives a Prepare [key] hint. The other teammate covers space. No WASD, computer returns or racket-collider hits exist.
5. **F1** performs a diagnostic reset, including avatar homes, a new preview session/event identity and the input clock. Any held swing key must be released. Ordinary rally resets run avatars home with bounded locomotion; they do not teleport them.
6. **F2** leaves Rally Practice for the separate HUD fixtures, or re-enters it. Previous/Next/Timing Practice buttons are disabled while the live sandbox owns the provider, so they cannot invisibly advance the dormant fixture provider. F2 makes them available again. Score fixtures and the playable sandbox never share point calculation.
7. **F3** requests caps of **30, 60 and 144** with vSync disabled temporarily. These are requested caps, not measured frame rates. Resetting, leaving practice, losing focus or disabling the provider restores the previous cap/vSync settings. Escape returns to the lobby.
8. **Practice Cues** toggles the optional approaching contact cue and first landing cross. These are sampled from simulator time and its ballistic path, never UI animation time. They never run for Connected Session.

The provider requires Input System **Process Events In Dynamic Update**. A different mode fails visibly instead of approximating keyboard timestamps. Switching away from Local Preview stops the simulator; assigning it as a connected provider is rejected through `IsMock`. A missing real connected provider still fails visibly. Loss of focus stops and resets this local exercise on return; it does not fast-forward an unattended rally.

## Files and ownership

| File | Responsibility |
| --- | --- |
| `RallyPracticeSettings.cs` / `.asset` | One proposed tuning asset; references existing CourtArtSettings |
| `RallyPracticeSimulation.cs` | One fixed-step engine; timestamped intent queue, locomotion, opportunities, trajectories, gravity, bounce and net checks |
| `RallyPracticeProvider.cs` | Sole clock owner, keyboard-only event subscription, immutable publication, explicit local override and lifecycle isolation |
| `RallyPracticeVisuals.cs` | Four capsule/racket visuals under existing avatar roots; cosmetic swing with no active colliders |
| `MotionTennisRallyPractice.unity` | Playable scene with existing one-ball shared world, two team cameras and four-player lobby |
| `Tests/RallyPracticeTests.cs` | Deterministic examples for the user to run in EditMode |

Small changes to the presentation shell/router/HUD expose a local-only provider replacement, timestamped keyboard press/release edges, an unscored practice label and the active hitter. They contain no simulator physics. Existing HUD fixtures keep their original provider. The provider advances in Update; the shell reads it once in LateUpdate; both existing camera consumers receive the same immutable frame. `TryGetFrame` never advances time. There is no second ball, world, audio listener, gameplay action asset or per-camera simulator.

Internal simulation vectors use the shared canonical **right-handed** metre world, with Team A at positive Z. Rendering still passes through `CourtSpace.ToUnity(x,y,z) = (x,y,-z)` and the existing quaternion reflection. Capsule visuals compensate the authored forward axis with a local 180-degree yaw. Camera/input handedness is not changed. The copied scene uses the existing court geometry/art dimension asset: 24 m long, 11 m doubles width, 12.8 m net span and 0.92 m net centre height. These remain preview/art dimensions, not a new Pi collision definition.

## Contact opportunity and deliberate assistance

Each outgoing ballistic path defines exactly one descending contact opportunity at the configured contact height on the receiving half. The simulator predicts that point/time and first landing position analytically. It chooses the teammate with the lower travel/reachability cost once per path, then reserves that opportunity until contact or reset. A 0.05 s arbitration preference stabilizes a tie. The first return is explicitly reserved for FirstReceiver; the configured server alone may toss. Other players cannot steal or consume the eligible player's opportunity.

Targets stay in the player's own preview half: X inside doubles width minus margin; distance from the net between MinimumNetDistance and half court length minus margin. The interceptor moves toward its clamped target, the partner covers the other lateral lane at CoverDepth and the other team recovers its homes. Velocity changes are bounded by Acceleration and RunSpeed. An out-of-bounds/unreachable contact is not converted into a hit by target clamping.

A fresh press in the early window buffers **one** attempt until the opportunity time. A press after that time but inside the late window is evaluated at its own timestamp against the actual ball and interpolated fixed-step avatar position. Correct eligible slot, unused opportunity, timing and horizontal/vertical reach are all required. A failed reach does not become Good Timing. Early buffering is intentional assistance; animation never declares a hit. ReturnAssistance blends aim toward the intended receiver's lateral position, an arc minimum keeps the path readable, and alternating aim lanes involve both partners. There is no automatic racket contact or return without a fresh deliberate press.

Every edge carries Input System callback time relative to the session origin. Simulation only advances through the start of an already processed Dynamic input update, so a later MonoBehaviour wall-time sample cannot overtake the keyboard event queue. A fixed tick splits its ball integration at exact input, contact, deadline, floor and net timestamps. Avatar start/end locomotion is integrated once per fixed tick; reach samples that trajectory at the event time. Equal-time keyboard edges retain their event order and are evaluated before contact/deadline. Old delivery is rejected and warned about, not shifted into a successful window. Excess catch-up time is retained with a visible warning.

Presses must alternate with releases. Holding produces no fresh attempt; accepted presses consume Cooldown, and release adds ReleaseRearmDelay. Repeated down edges do not rearm. A noneligible slot has its own cooldown but cannot claim the ball. A pending attempt can produce only one return from that opportunity. Repeated fresh presses are rate-limited; they do not create continuous contact.

## Proposed tuning

Edit `RallyPracticeSettings.asset` outside play, then restart/reset the exercise to take a fresh runtime copy. These values are preview proposals, not measured balance or production constants.

| Parameter | Default |
| --- | --- |
| Fixed tick | 8,333 microseconds (approximately 120 Hz) |
| Run speed / acceleration | 7 m/s / 22 m/s² |
| Horizontal reach / ball radius | 1.9 m / 0.08 m |
| Early / late window | 0.18 s / 0.18 s |
| Cooldown / release rearm delay | 0.45 s / 0.06 s |
| Gravity / bounce restitution | 9.81 m/s² / 0.72 |
| Contact / overhead contact height | 1.1 m / 2.1 m |
| Reach height interval | 0.3–2.8 m |
| Toss speed | 5.8 m/s |
| Return horizontal speed / minimum flight | 14 m/s / 0.9 s |
| Return assistance / minimum arc rise | 0.9 / 2.4 m |
| Aim depth / cover depth / spread | 8.8 m / 5.2 m / 2.8 m |
| Movement margin / minimum net distance | 0.4 m / 0.9 m |
| Rally reset wait | 1.4 s |
| Maximum catch-up steps per render frame | 1,024; excess retained |

## Rule and physics simplifications

This is unscored **Rally Practice**, not a normal doubles match. No point/game/set/winner, legal service box, serving rotation, first/second-fault rule, let adjudication, tiebreak, court-end change, foot fault or authoritative association/clock acceptance is simulated. The same configured server starts subsequent rallies from an interior practice home, not a regulation service position. Ready/reset is a practice lifecycle, not production resume readiness. HUD score exercises remain separate fixtures.

Ball motion is point-centre ballistic integration with a configurable spherical radius, a flat floor at canonical Y=0, a restitution-only vertical bounce, a centre-height net plane and coarse court out bounds. Net sag/posts, mesh colliders, spin, drag, racket/body collisions and impact-angle physics are absent. An ordinary opportunity is the descending pre-bounce contact at ContactHeight; a late attempt can still succeed on the actual ball within its window/reach after a floor bounce. The second bounce, missed window, net or out ends the exercise without points. There is no full tennis bounce legality. Partner collision/avoidance and navigation obstacles are absent. A racket is a visible capsule-player prop; its animation has no authority. The existing renderer can enlarge the shared ball for readability without changing its simulated radius.

Returning balls follows configured assisted aim/flight, not swing direction or player analog input. Eligible ownership remains locked for one trajectory, even if a different player later becomes closer. The avatars recover/cover automatically. Diagnostic F1 alone may reset roots directly; ordinary locomotion does not teleport. The optional SeedIncoming API is a named deterministic test fixture, never automatically enabled as an opponent or a one-person normal match.

Local snapshots have a fresh preview GUID, no Pi clock reference and a conspicuous unscored HUD label. Their configuration is copied only to preserve the prepared roster projection; its digest is fixture metadata, not a claim that preview tuning is accepted production setup. Keyboard readiness is local readiness. Battery and latency remain Unavailable.

## User-owned verification

No checks in this section were executed by the agent. Reading/editing source and writing the scene/assets are the only completed implementation actions; Unity import/compilation is unverified.

Use **Motion Tennis > Checks > Run Rally Practice EditMode Checks**, or in **Window > General > Test Runner > EditMode**, select **MotionTennis.Prototype.EditTests** and run it. The new menu writes `Logs/MotionTennis-RallyPractice-tests.xml`. The pre-existing Motion Tennis EditMode menu still targets the earlier presentation test assembly. The new suite covers early/successful/late inputs, missing press, out of reach, simultaneous teammate presses, no-repeat holds, spam/cooldown, two-press serve, cancelled versus attempted miss, reset release barrier, stable ownership, speed/acceleration/area bounds, all four hitters, floor/net behavior, stale input rejection and unscored projection. Timestamped delivery is compared at synthetic 30/60/144 render cadences against 120; this is a deterministic engine test, not a measurement of real rendered frames.

Manual PlayMode checks to report:

- Enter via the four-keyboard lobby; A1 tosses with F and hits with a released second press. Try no second press and an early second attempt; check distinct cancellation/miss messages.
- Time F/G/K/L deliberately, too early and too late. Wrong teammate presses and held/spammed keys must not take over a contact. Without a fresh eligible press there must be no return.
- Keep a rally alive through A1/B1/A2/B2; watch auto-running/covering, legal side bounds and stable hitter ownership. Both split views must show the same ball/contact/reset and no fabricated score.
- Toggle practice cues and Details independently. No diagnostic toggle may hide an essential unavailable-input warning. Battery/latency stay Unavailable.
- F1 during a held swing requires release before rearming. Escape/back to setup preserves reserved roster slots; re-entering starts a fresh local practice. F2 restores fixture browsing including Deuce/Tie-break without mixing those scores into Rally Practice.
- Exercise actual 30/60/144 render rates with F3, using measured rates where possible. Different physical human timing is not a deterministic replay; compare scripted test timestamps separately. Check the same behavior and visibility at 1920×1080 and 1280×720. Frame caps are not performance guarantees.
- Switch to Connected Session with no real provider and confirm a visible failure. The sandbox must not advance, emit hits, show predictions or silently substitute a mock.
- Run the existing presentation EditMode and PlayMode regression suites if desired; they have not been rerun after these changes.

## Future production path

ESP32 motion samples and the continuous webcam observations go to the Raspberry Pi. The Pi requests the required current state through `ball_state_request` / `ball_state_response`, evaluates motion/reach/physics/rules against that state and submits the proposal through the accepted atomic commit path. Unity then presents the **accepted committed** snapshot and ordered events from the real read-only provider. Sequence, identity, state version, clock, association and resume barriers belong to that production path. This task adds no Unity motion adapter that declares authoritative hits, no transport, and no claim that a local preview return was accepted by the Pi/service.
