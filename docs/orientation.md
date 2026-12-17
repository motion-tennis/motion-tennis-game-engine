# Game engine orientation

**Current entry point, 2026-12-17:** the existing Unity game is now at this
repository root. Open this folder in Unity Hub with the version in
ProjectSettings/ProjectVersion.txt, then open MotionTennisPiMockCourt. See
[Unity game startup](unity-game.md) and [the bounded import record](unity-game-import.md).
The v0.3 storage/service design below is preserved as historical context for
src/ and tests/. It does not override the user's imported Unity preview or the
later Unity-authority decision. This import does not advance shared stages.

[Repository home](../README.md) · [Local workflow](workflow.md) · [Current project status](https://github.com/motion-tennis/documentation/blob/main/docs/project-status.md) · [Shared stages](https://github.com/motion-tennis/documentation/blob/main/docs/project-stages.md)

## Historical state-store purpose and boundary

This repository is the Windows committed-state service and separate Unity game client with C# for Motion Tennis. The intended game is four-human doubles with Pi-controlled automatic movement, human pose/IMU racket gestures and two elevated team views. The state service stores one versioned match; it does not calculate a competing result on the PC.

| Interface | Responsibility |
| --- | --- |
| Pi query | Answer each `ball_state_request` with a matching `ball_state_response` and atomic snapshot; a push never replaces that exchange |
| Pi candidate update | Validate session, writer epoch, base version and bounded complete state; accept atomically or reject without partial effects |
| Commit result | Return the original outcome for duplicate updates; support explicit recovery of uncertain commits |
| Renderer/subscribers | Publish committed state and ordered event identities through bounded subscriptions; both cameras show the same world |
| Control/diagnostics | Participate in setup and Pi-coordinated clock exchange; preserve native times and export bounded asynchronous trace evidence |

Pi owns ball motion, avatar roots/headings, contact/rule decisions, serving and score changes. This service owns storage/versioning of accepted state. Unity owns presentation, including camera transforms and nonauthoritative interpolation; its physics must not advance authoritative state. GPU tracking is a separate repository/process on the same laptop.

## Historical implementation baseline before the Unity import

The repository contains documentation, a local Unity RTT diagnostic project and the S1 in-memory C# state-store library with host checks. It has no network state service, generated full-match codec, game renderer or measured game performance. Unity/C# is selected for the client and C# for the separate headless committed-state service under [ADR 0012](https://github.com/motion-tennis/documentation/blob/main/docs/adr/0012-unity-game-engine.md). The RTT diagnostic is not the game runtime. See the [S1 store handoff](s1-state-store.md) for exact evidence and limitations. The verified Unity Editor/LTS release, .NET/runtime target and game packages remain open until pinned.

The proposed v0.3 `motion.proto` defines complete match setup/state and atomic update/publication over the bounded state stream. The [S0 baseline](https://github.com/motion-tennis/documentation/blob/main/docs/s0-baseline.md) records compatible hashes and codec/resource evidence; the [component review](s0-contract-review.md) defines local invariants and the first S1 handoff. Runtime integration still needs the released stage and a bounded task.

## Reading order

1. Read [project status](https://github.com/motion-tennis/documentation/blob/main/docs/project-status.md), [shared stages](https://github.com/motion-tennis/documentation/blob/main/docs/project-stages.md) and the [task/handoff workflow](https://github.com/motion-tennis/documentation/blob/main/docs/contribution-workflow.md); identify the authorized stage and slice.
2. Read this page, [local workflow](workflow.md) and the [component README](../README.md).
3. Read [gameplay](https://github.com/motion-tennis/documentation/blob/main/docs/gameplay.md), [player assignment](https://github.com/motion-tennis/documentation/blob/main/docs/player-assignment.md) and the [state-service design](https://github.com/motion-tennis/documentation/blob/main/docs/game-engine.md).
4. For the assigned interface, read the [protocol](https://github.com/motion-tennis/documentation/blob/main/docs/protocol.md), [schema](https://github.com/motion-tennis/documentation/blob/main/spec/motion.proto), [profile](https://github.com/motion-tennis/documentation/blob/main/spec/reference-profile.json), [timing](https://github.com/motion-tennis/documentation/blob/main/docs/timing.md) and [debug contract](https://github.com/motion-tennis/documentation/blob/main/docs/debugging.md).

## Bounded S0 task options

When central status authorizes S0, choose one named deliverable: review full-match snapshot/update/publication fields and invariants; specify fixtures for atomic acceptance, duplicate commits, stale versions and restarted writers; document a maximum-size contract case; or define the headless service/renderer boundary and later acceptance evidence. These are contract/coordination tasks, not permission to implement a renderer or complete state service. Coordinate shared-schema edits in the documentation repository through the task's explicit scope.

## Checks available now

From this repository, `git diff --check` checks tracked-change whitespace. Check new files for final newlines and trailing whitespace separately. When the documentation checkout is available, run its real checker from that checkout: `python3 scripts/check_docs.py`. Its supported local link/format checks do not prove runtime interoperability, Windows performance or display timing. Add build/run/test commands only when their actual implementation exists and has been exercised.
