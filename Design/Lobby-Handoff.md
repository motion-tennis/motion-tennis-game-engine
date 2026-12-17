# Four-player assignment lobby — prompt 06

## Bounded scope

The user explicitly authorized this UI/setup slice in the development copy. Central status remains **S1, incomplete**, at documentation revision `45d22bda3720dfe7cc4aacbdc04d95da87be024e`; game-engine revision `af232d580bbef197a7edf1a85c677c94b2212a04`. The existing Unity 6000.2.0f1 / URP 17.2.0 / Input System 1.14.1 / uGUI 2.0.0 stack is retained. Allowed changes are local presentation scripts, preview data, UI prefabs, scene assembly, checks and this handoff. No shared stage is advanced.

The lobby implements a keyboard preview and an explicitly Mock model of the future association flow. It does not implement Wi-Fi discovery, firmware pairing, camera/IMU matching, the Pi association registry, network transport, real readiness or gameplay. The narrow UI projection and commands are not a wire protocol. The actual Association installation/ACK/resume protocol remains owned by the shared specification and future adapters.

## Run

Open `Assets/MotionTennis/Scenes/MotionTennisLobby.unity`, the first enabled build scene, and press Play. **Play** enters the empty lobby. Earlier start, split-screen, foundation and sample scenes remain available. The normal flow still uses one bootstrap scene with screen roots.

1. Select A1, A2, B1 or B2 explicitly, then choose **Add Keyboard Player**. One keyboard supports all four logical channels: A1/F, A2/G, B1/K, B2/L.
2. Inspect two Team panels with two named player cards each. Cards show an editable UI avatar preview, name, selected hand, input source, connection, calibration and readiness. The hand marker follows the selection. The character/racket meshes and handed animation remain a later art task.
3. **Change Hand** applies only in safe setup. **Reassign** explicitly selects and confirms a destination; occupied slots and full teams are rejected. Names are supplied by status data and have generated preview defaults.
4. Four eligible slots enable **Start Match**. Its adjacent text reports the first unmet condition while disabled. One to three players remain setup only; this slice has no practice harness or automatically added opponents.
5. A fresh local roster is copied into the MockMatchProvider, its fixture returns to Ready with a new preview session/roster revision, and the screen waits for the shell's normal single match-snapshot poll. Both cameras subsequently receive that same frame. No previous score is transferred to a changed roster.

The lobby is locked for assignment edits when the current preview is Playing. Return to the lobby and choose **Pause Preview** before changing assignments. In a connected session the UI must await an authoritative pause; it cannot manufacture one. A provider's paused or finished match cannot pass the connected start gate merely because slot labels still say Ready.

## Mock connection lab and barriers

**Setup / Mock Lab** exposes clearly labeled synthetic discovery and fixtures. Discovery deliberately returns controllers out of numerical order and never chooses a team or destination. Select the destination and playing hand on the cards; discover, cycle the candidate, then reserve it explicitly.

The Mock workflow is:

`Connecting → Candidate → Awaiting confirmation → Awaiting installation ACK → Calibrating → Awaiting resume → Ready`.

**Mock Next Step** simulates one external step. At Awaiting confirmation, open **Details**, inspect controller boot/session, tracking/person, hand, slot, association version and current binding token, then explicitly Confirm or Reject. Confirm only moves to Awaiting installation ACK. It cannot skip ACK, calibration/clock validity or the matching resume barrier. Mock readiness is labeled separately from local keyboard readiness and real connected evidence.

The lab includes Four Ready, Three Ready, Duplicate, Rejected Confirmation, Disconnect, Reconnect and Workflow fixtures. Duplicate assignment fails without replacing the existing binding. Reject keeps the candidate unready. Disconnect retains its slot/team/identity, invalidates readiness and changes the binding generation. Retry/reconnect requests revalidation in that reserved slot. Old ACK/resume tokens are rejected. Hand changes and controller reassignments also require new mock identification and confirmation.

Details and reassignment capture the reviewed revision/token; a changed status invalidates that confirmation. A full-screen modal blocks the underlying controls. Escape closes the modal first; another Escape returns to the start menu. Command failures appear inside the active modal as well as the main setup notice.

## Adapter replacement and readiness

`ILobbyStatusControlAdapter` exposes cached immutable `LobbySnapshot` status and `Submit(LobbyCommand, out reason)`. A successful Submit means the request was accepted, not that a real slot became Ready. A future connected adapter must translate these internal UI requests into the existing service/protocol and publish only validated status, including installation and resume evidence. The Mock model is confined to `Prototype/MockLobbyAdapter.cs`.

`LobbyCoordinator.SetConnectedAdapter` accepts a future MonoBehaviour adapter. A mock adapter is rejected in Connected Session. Connected lobby status and the real match provider are both required; neither silently falls back to mock state. Connected editing additionally requires the adapter's explicit `CanEditAssignments` setup/paused permission and is always blocked by a Playing match frame. Missing match data alone never authorizes edits. The start gate checks four unique stable slots, controller/person uniqueness, real input, explicit confirmation, correlated ACK/resume tokens, calibration/clock validity, accepted match setup and exact session/roster/binding agreement with the committed match projection. The adapter remains responsible for freshness, actual command/session/epoch validation and authoritative association installation; UI boolean fields are not proof of hardware behavior.

Teams derive solely from stable slots, independent of discovery order, physical/camera position or court ends. Keyboard identities are synthetic logical key channels, not four physical controllers. Advanced identifiers are in Details rather than the main cards. All status text uses labels alongside color.

## Assets and checks

- `Prefabs/UI/Lobby/FourPlayerLobby.prefab`: real reusable uGUI/TMP controls and modal navigation.
- `A1PlayerCard.prefab`, `A2PlayerCard.prefab`, `B1PlayerCard.prefab`, `B2PlayerCard.prefab`: editable player-card/avatar-preview objects.
- `Scripts/Lobby/`: immutable status/control projection, start gate, coordinator, cards and presenter.
- `Prototype/MockLobbyAdapter.cs`: mock-only state transitions, barriers and deterministic fixtures.
- **Motion Tennis > Lobby > Create Four-Player Lobby** assembles the scene and preserves an existing lobby scene.
- **Motion Tennis > Checks > Run EditMode Checks** tests uniqueness, four/three readiness, ordering, confirmation/barriers, stale commands, disconnect/reconnect, safe reassignment and invalid real readiness alongside earlier checks.
- **Run PlayMode Checks** verifies empty-lobby gating, explicit keyboard assignment, exact roster handoff, all failure fixtures, pause/edit safety, missing/mock connected adapters and modal Escape behavior alongside earlier presentation tests.
- **Motion Tennis > Lobby > Verify and Capture Lobby Fixtures** exports 24 real Unity UI renders at 1920×1080 and 1280×720, including required fixtures, details, Mock lab, reassignment and missing connected status. Active text/control bounds, TMP overflow and start eligibility are checked before writing `Design/Lobby-Previews`.

The earlier Editor run passed 29 EditMode and 17 PlayMode tests. On 2026-12-01 the user explicitly skipped the remaining visual review and requested prompt 07. That image review is unperformed, not passed. No hardware, live match, network or timing result is claimed.
