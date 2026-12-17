# Game engine contributor instructions

These instructions apply to this repository. Read [orientation](docs/orientation.md), [workflow](docs/workflow.md) and the canonical [project status](https://github.com/motion-tennis/documentation/blob/main/docs/project-status.md) before work. The central status is the authority for the active stage; this repository does not maintain an independent stage schedule.

## Current Unity game and historical service boundary

The user explicitly authorized importing the existing Unity game on 2026-12-17.
Assets, Packages and ProjectSettings at this repository root are that game;
SourceAssets and Tools contain editable art and local tooling. See
[the import scope](docs/unity-game-import.md) before changing architecture.
This local prototype/import does not release a central stage.

The Pi-owned v0.3 state-store rules below apply to the historical src/ and tests/
slice. Preserve that implementation and its evidence. For the imported game,
the user's later authority decision and ADR 0014 take precedence: Unity owns
the single local preview simulation, the Pi supplies racket pose, and the game
returns motion.v04 InputResult. This is the physics repository's UDP proposal,
not the different motion.unity.v04 TCP candidate. Do not mix their bytes or
replace the keyboard-contact sandbox with invented motion-authoritative hits.
Calibration is local visual calibration; it does not change Pi calibration IDs,
readiness or hit authority. Both cameras render one shared world/pose.

Use a dedicated task branch, normally codex/<task>, and the shared Git workflow.
Preserve all Unity .meta GUIDs. Never add Library, Temp, Logs, UserSettings,
generated IDE files, Python caches or private packet captures. Do not launch
Unity, Blender, Python tooling, compilers or tests when the user has reserved
execution for themselves, as in the import session. Do not commit or push
without the user's authorization.

## Historical state-store contribution rules

- Inspect Git status and current source before claiming implementation or editing. Preserve other contributors' work. All project documentation, code, comments and identifiers must be English; use `//` for new C/C++ comments and preserve license attribution.
- Name the task's stage, bounded scope, acceptance evidence and deferred work using the [shared contribution workflow](https://github.com/motion-tennis/documentation/blob/main/docs/contribution-workflow.md). Complete the authorized task without repeatedly requesting approval for routine choices inside it.
- Do not advance to another stage because one task passed. An explicit human request can authorize a bounded future-stage slice; record that scope, dependency gaps and handoff without advancing the global stage. If central status is unavailable, runtime work requires verified pinned status/task evidence; do not guess that a stage is open.
- Preserve the required Pi `ball_state_request`/`ball_state_response`, session/epoch fencing and atomic versioned commits. Pi calculates authoritative ball, avatars, serve/rules and score; this service stores committed state, and the renderer only presents it.
- Implement the Windows game client, renderer, UI and committed-state service in C#, using Unity for the client and presentation, as recorded in [ADR 0012](https://github.com/motion-tennis/documentation/blob/main/docs/adr/0012-unity-game-engine.md). Keep the headless service in a separate process from Unity rendering. Unity physics and frame updates must not advance authoritative match state. Pin the verified Unity Editor/LTS release, .NET/runtime target and packages with implementation; the selection does not establish a working game service or release a later stage.
- Use the proposed central v0.3 full-match contract and dedicated bounded state stream; do not implement a private incompatible extension or reuse the historical ball-only schema as a complete match. Follow the central version/hash and size/fixture gates before corresponding runtime work.
- Keep native timestamps, trace identities and Pi-issued mapping versions/uncertainty. Rendering and debug export must not become synchronous gameplay dependencies. A marker is diagnostic, never a new gameplay trigger.
- Run the real checks appropriate to the scoped change, document what they establish, and leave a handoff with remaining limits. No runtime build/test command exists until actual build files and tests are added. Stage acceptance follows the central process, not a local success claim.
