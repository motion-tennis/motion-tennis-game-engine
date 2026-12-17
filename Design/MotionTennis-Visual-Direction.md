# Motion Tennis — Courtside visual direction

Design reference · Step 01 · 2026-11-05 · Proposed for the local Unity preview

## Outcome and scope

An original, approachable tennis presentation: a small community court in soft daylight, rounded athletic characters, a compact navy interface and distinct team accents. The ball, racket face, player identity and service boxes receive the strongest visual priority. Wii Tennis informs automatic positioning and swing timing; all artwork and interface treatments are original.

This task delivers design specifications, five screen wireframes, an interactive visual reference and reusable design tokens. It does not create Unity scenes, game logic, models, hardware connections or measurements.

Saved screen references: [Start](References/start.png), [Controller lobby](References/lobby.png), [In-game HUD](References/match.png), [Technical recovery](References/reconnect.png) and [Results](References/results.png). All are screenshots of the design mockup, not Unity output.

The user selected prompt 01 explicitly. The central project remains S1, incomplete. This is a bounded presentation-design contribution; no shared stage is advanced. Inspected documentation revision: `45d22bda3720dfe7cc4aacbdc04d95da87be024e`; game-engine revision: `af232d580bbef197a7edf1a85c677c94b2212a04`. The configured preview stack remains Unity `6000.2.0f1`, URP `17.2.0`, Input System `1.14.1` and uGUI `2.0.0`.

## Palette and roles

| Token | Value | Application |
| --- | --- | --- |
| Ink / navy | `#142F3A` | Main text, menu backgrounds, shared scoreboard |
| Paper | `#F6F3EB` | Menu and lobby backgrounds |
| Surface | `#FFFEFA` | Player cards, dialogs and raised panels |
| Muted ink | `#52636B` | Supporting text on paper/surface |
| Subtle border | `#D5DBD6` | Input edges and quiet separators |
| Team A | `#37AAA5` | Teal jersey accents, A labels and team strip |
| Team A dark | `#126B69` | Team A text on light surfaces |
| Team B | `#EE9C82` | Coral jersey accents, B labels and team strip |
| Team B dark | `#98452F` | Team B text on light surfaces |
| Ball / primary action | `#E0EF58` | Ball, Play/Start actions, focus on navy |
| Court | `#388F91` | Playable surface |
| Runoff | `#286E73` | Outside the painted court |
| Ready | `#1D7254` | Check icon plus Ready label |
| Warning | `#F4C56A` | Caution panels with navy text |
| Error | `#AB393D` | Error icon/text on light surfaces; solid error label with surface text |

Team accents always accompany A/B and A1/A2/B1/B2 labels. Bright team fills carry navy text; dark team variants carry text on light backgrounds. A semantic status never depends on jersey color. Red is reserved for actionable failures. Large green/red overlays do not flash across a live rally.

The ball color also marks primary actions in menus. Gameplay contains no decorative yellow-green objects that could be confused with the ball. Court markings use the surface color and remain flat, continuous and clearly separate from the runoff.

## Type and spacing

The reference uses **Bahnschrift / condensed sans serif** for the wordmark and large display type, and **Segoe UI / sans serif** for interface text. These are system-font previews; Unity font assets are a later implementation deliverable. Keep a single UI family with regular, semibold and bold roles. Use tabular lining figures for changing scores and avoid italic interface copy.

| Role | At 1920 × 1080 | At 1280 × 720 |
| --- | --- | --- |
| Start title / wordmark | 96 px, bold | 64 px, bold |
| Screen title | 48 px, semibold | 34 px, semibold |
| Primary button / essential body | 30 px, semibold / regular | 22 px, semibold / regular |
| Player identity / status | 30 px, semibold | 22 px, semibold |
| Shared points | 48 px, bold, tabular | 36 px, bold, tabular |
| Supporting labels | 24 px, regular | 20 px, regular |
| Optional details | 22 px, regular | 18 px, regular; hidden during normal play |

Use an 8 px base grid at 1080p: 8/16/24/32/48/64. At 720p, reduce outer spacing first; preserve essential text and controls. Buttons are at least 72 px high at 1080p and 56 px at 720p. Cards use a 24 px radius, buttons 16 px, compact badges 10 px. Avoid rounding every court or scoreboard edge into a pill.

### Control states and icons

| State | Visual treatment |
| --- | --- |
| Default primary | Ball-colored fill, navy text, clear verb |
| Hover | Slightly darker fill; no layout shift |
| Focus on light | 3 px navy ring, 4 px offset |
| Focus on dark | 3 px ball-colored ring, 4 px offset |
| Pressed | Darker fill and at most 1 px visual inset |
| Disabled | Neutral subdued fill, readable label and adjacent reason |
| Selected / ready | Check icon and explicit label; stable card geometry |
| Error | Alert icon, named cause and a labeled recovery action |

Use a consistent rounded outline icon family. Pair icons with labels for Play, Back, Ready, Keyboard, Controller Setup, Pause, Reconnect and Settings. No icon-only control is required to understand the first-use flow. Persistent player labels sit outside the racket/ball contact region.

Menu fades and position adjustments take 120–180 ms. Screen transitions take at most 220 ms and do not block navigation. Avoid camera shake for ordinary hits and looping ready-card bounces. Reduced motion replaces movement with immediate changes or brief opacity transitions. Ball movement and training contact cues follow provider/simulation state, never decorative UI easing.

## Layout and responsive targets

| Region | 1920 × 1080 | 1280 × 720 |
| --- | --- | --- |
| Outer safe area | 48 px horizontal, 36 px vertical | 32 px horizontal, 24 px vertical |
| Start content | Left menu about 38%; court artwork about 62% | Left menu about 40%; reduced background detail |
| Lobby | Two team columns, two stacked cards per team | Preserve two columns; reduce card padding and hide device details |
| Shared score strip | About 96 px high, centered | About 72 px high; hide descriptive sublabels first |
| Team views | Two equal horizontal viewports | Same split and stable team ownership |
| Per-view identity/hints | Near the viewport edge, away from contact | Keep slot/key/status; remove descriptive helper copy |
| Dialog | About 640 px wide, centered over both views | About 480 px wide; preserve primary recovery action |

These are design targets. The interactive sheet adapts to its conversation container; it is not a pixel-accurate rendered Unity frame at either target resolution. The production HUD must be checked in Unity at actual output dimensions.

## Screen wireframes

### Start

```text
+-------------------------------------------------------------------+
| MOTION TENNIS                                     LOCAL PREVIEW     |
|                                                                   |
| PLAY THE NEXT RALLY.        Stylized community court                |
|                                                                   |
| [ Play                 ]   Original players, one visible ball       |
| [ Controller Setup     ]                                          |
| [ How to Play          ]   Minimal venue detail and soft shadows    |
| [ Settings             ]                                          |
|                                                                   |
| 4 players · Automatic movement · Timed swings               [Quit] |
+-------------------------------------------------------------------+
```

Play opens the local-preview lobby. Controller Setup opens the assignment reference. How to Play explains automatic running, F/G/K/L swing timing and the server's toss-then-swing sequence. Future motion gestures receive a separate Coming Later label. Connected Session is unavailable until its provider exists; it never silently starts a mock session.

### Four-player lobby

```text
+-------------------------------------------------------------------+
| [Back]  CONTROLLER SETUP                          LOCAL PREVIEW     |
| Choose a team. Confirm your hand. Get ready.                        |
|                                                                   |
| TEAM A                         TEAM B                              |
| A1  [avatar]  F  Right hand     B1  [avatar]  K  Right hand         |
|               [check] Ready                   [check] Ready        |
| A2  [avatar]  G  Left hand      B2  [avatar]  L  Right hand         |
|               [check] Ready                   Waiting for player   |
|                                               [Add keyboard player]|
|                                                                   |
| Keyboard preview · 3 of 4 ready    [Start Match — disabled]          |
+-------------------------------------------------------------------+
```

The fourth slot demonstrates the unmet start condition. After adding the local keyboard player, all four cards show Ready and Start Match becomes available. Mock readiness is explicitly labeled. Full doubles requires four ready slots; empty slots never become unannounced computer players.

The future connected workflow is: Discover -> choose team/slot/hand -> identify person -> explicit confirmation -> association installation acknowledgement -> valid resume/readiness barrier. Detection order and camera position never select the team. The design sheet represents this sequence without implementing Wi-Fi discovery, camera identification or backend readiness.

### In-game horizontal split-screen

```text
+-------------------------------------------------------------------+
| LOCAL PREVIEW       TEAM A   40 : 30   TEAM B       SCORE FIXTURE     |
|                     Sets 0:0 · Games 2:1                           |
| TEAM A · A1 F · A2 G                                  [Pause]      |
|          Elevated camera behind Team A                             |
|          Own team near · Opponents far · One shared ball            |
| Optional training cue beside the eligible avatar                   |
|------------------------ viewport divider --------------------------|
| TEAM B · B1 K · B2 L                                               |
|          Elevated camera behind Team B                             |
|          Own team near · Opponents far · Same ball/result           |
+-------------------------------------------------------------------+
```

Court-end changes move cameras to their teams' ends while A remains above and B below. Both views show one committed world. The score shown here is a visual fixture, not the output of implemented match rules. At deuce display Deuce, at advantage mark AD, and at a tie-break use numeric points from the provider. Keep sport outcomes, swing timing and technical errors distinct.

Essential in-play messages: server and first/second attempt, Press F to Toss then Time Your Serve, brief Good Timing / Too Early / Too Late results, and persistent named technical faults. Optional practice contact/landing cues are unavailable unless an appropriate preview provider supplies them. The design reference does not predict real contacts.

### Pause / reconnect

```text
+-------------------------------------------------------------------+
| B2 DISCONNECTED · MATCH PAUSED                                     |
|         The two team views remain recognizable behind a scrim      |
|                 +--------------------------------+                |
|                 | CONNECTION INTERRUPTED         |                |
|                 | B2 keeps their Team B slot.    |                |
|                 | [Reconnect keyboard player]    |                |
|                 | [Resume — waiting for readiness]|               |
|                 | [Return to Lobby]              |                |
|                 +--------------------------------+                |
+-------------------------------------------------------------------+
```

A manual pause uses Resume, Controls, Settings and Return to Lobby. A technical interruption names the cause and preserves score/identity. The warning stays visible with diagnostics hidden. Resume requests go through the provider and await accepted readiness; hiding a dialog does not resume a real match.

### Results

```text
+-------------------------------------------------------------------+
| MOTION TENNIS                                      DESIGN FIXTURE  |
|                                                                   |
|                         TEAM A WINS                               |
|                        A1 + A2                                    |
|                                                                   |
|                       SET 1   SET 2   SET 3                        |
|                 Team A   6       4       6                         |
|                 Team B   4       6       3                         |
|                                                                   |
|                    [Rematch]  [Return to Lobby]                    |
+-------------------------------------------------------------------+
```

This is an illustrative completed-match fixture, not an accepted default match length. Actual results and set columns come from the provider. Rally Practice gets a practice summary rather than an invented winner. Do not display hit percentages, latency, battery or other measurements when their data is unavailable.

## 3D art guide

| Asset | Shape and materials | Integration requirements |
| --- | --- | --- |
| Court | Matte teal surface, darker runoff, warm pale lines; restrained doubles geometry | Court-center origin; proposed visual dimensions must be explicit; visual mesh never defines authoritative rules |
| Net | Dark readable mesh, pale top tape, two simple posts, slight center sag | Simplified mesh/texture; avoid fine geometry that aliases in half-height viewports |
| Characters | Rounded athletic silhouette, simple head/hair shapes, short-sleeved jerseys, clear shoes | Reusable humanoid rig later; stable A1/A2/B1/B2 labels; no baked racket; no animation root motion for court translation |
| Teams | Teal A accents and coral B accents, with modest individual hair/sleeve variation | Both teammates identifiable through labels; front/back is a changing role |
| Racket | Broad readable face, slim frame, dark grip, minimal strings | Separate model; grip pivot; contact-center marker; explicit left/right hand sockets |
| Ball | Yellow-green with a restrained pale seam and soft grounding shadow | True simulator radius remains independent of any visual visibility aid |
| Venue | Low fence, simple benches, soft blocky trees and a small pavilion | Props outside play sightlines; similar visibility for both team cameras |
| Lighting | Soft daylight, broad warm highlights and readable contact shadows | Avoid glossy floors, heavy bloom, high-contrast fence shadows and cinematic depth of field during play |

AvatarRoot receives court position and heading from the state provider. VisualRoot holds the character rig; local arm/racket pose can later blend with calibrated motion presentation. Physical station translation does not command running. A 3D rendered character does not change the webcam-first 2.5D input limitation.

## Reusable Unity components for the next task

| Component / asset | Responsibility |
| --- | --- |
| `MotionTennisTheme` ScriptableObject | Palette, fonts, spacing, radii and transition timings |
| `PrimaryButton`, `SecondaryButton`, `FocusIndicator` | Shared interaction states and keyboard focus |
| `ScreenHeader`, `LocalPreviewBadge`, `BackButton` | Consistent screen identity and mode label |
| `PlayerSlotCard`, `TeamPanel`, `InputBindingChip`, `ReadinessBadge` | Four-slot lobby and hand/input/status presentation |
| `SharedScoreboard`, `TeamViewportLabel`, `ServeHint`, `SwingFeedback` | State-driven score and essential in-game information |
| `TechnicalFaultBanner`, `PauseDialog`, `ReconnectDialog` | Persistent named technical problems and recovery requests |
| `MatchResultsPanel`, `PracticeSummaryPanel` | Provider-driven completed-match or practice summary |
| `StartScreen`, `LobbyScreen`, `MatchScreen`, `ResultsScreen` | Screen roots with explicit focus ownership |
| `TeamCameraRig`, `AvatarView`, `RacketAttachment` | Two views of one world and independent avatar/racket presentation |
| `IMatchPresentationProvider` adapter seam | Read-only snapshots/events; production transport remains separate |

These names describe proposed future assets, not existing source. The Unity step should reuse uGUI/TextMeshPro where available, keep gameplay input disabled while menus own focus, and consume menu-closing input before resuming swings.

## Review and handoff

Design acceptance: five matching screen states, visible A1/A2/B1/B2 identities, explicit local-preview labels, a four-player readiness condition, separate sport/technical feedback, two stable team viewports, proposed 1080p/720p layout rules, and a motion-ready separation of avatar translation from arm/racket pose.

The interactive reference uses hand-authored vector artwork and local UI fixtures. Its controls only explore the design. No device association, Unity editor verification, gameplay, performance or real motion processing is established. Next bounded task: prompt 02, the Unity presentation foundation, using this sheet and the companion token file. Defer actual 3D asset creation and gameplay to their respective prompts.

### Validation performed

- Headless Microsoft Edge rendered the protected preview and completed 40 checks without JavaScript runtime exceptions.
- Reviewed screenshots of start, lobby, in-game HUD, reconnect and the narrow lobby. The rear-team art framing was tightened after visual review.
- Checked all five screen states for horizontal overflow at container widths 1920, 1280, 1024, 736, 360 and 320 CSS pixels. This verifies the reference's reflow; actual Unity target-resolution checks remain deferred.
- Exercised three-player start rejection, adding B2, four-player start, two team views, a persistent technical warning, mock recovery and completed-match fixture rendering.
- Calculated text contrast for ink/paper, muted ink/paper, ink/team accents, dark team labels/surface, ink/primary action, ready/surface and error/surface. The lowest of these prescribed pairs is 4.98:1; supporting ink/paper is 5.64:1. Court line contrast and real Unity rendering require their own checks.
