# Start interface and first-use flow — prompt 05

## Scope and baseline

The user explicitly authorized this presentation slice in the development copy. Central status remains **S1, incomplete**; prompt 05 is not a shared stage release. Documentation revision: `45d22bda3720dfe7cc4aacbdc04d95da87be024e`; game-engine revision: `af232d580bbef197a7edf1a85c677c94b2212a04`. Changes are confined to the Unity project's presentation scripts, assets, scenes, checks and local design handoff. Pi simulation, committed state, transport, pairing, tracking, gameplay and the shared contracts remain deferred.

The installed stack remains Unity 6000.2.0f1, URP 17.2.0, Input System 1.14.1, uGUI 2.0.0 and Test Framework 1.5.1. The earlier Courtside theme and split-screen preview are reused without a package upgrade.

## Open and navigate

Open `Assets/MotionTennis/Scenes/MotionTennisStart.unity`, the first enabled build scene, and press Play. The earlier foundation, split-screen and sample scenes are retained. **Motion Tennis > Start Interface > Create First-Use Scene** generates the new assets from the existing split-screen scene and preserves an already existing first-use scene.

- **Play** enters the four-slot **Local Preview** lobby. Its fixed states and keyboard-only nature are visible before and after entry.
- **Controller Setup** explains the fixed A1/F, A2/G, B1/K and B2/L keyboard slots. Continue opens Local Preview. It does not pair or calibrate hardware.
- **How to Play** explains four players, two teams, automatic avatar movement, swing timing and the server-only toss rule. The current fixture preview records swing intents only; toss, moving rallies and hit detection are explicitly unavailable. Controller-lift toss, overhead motion serve and motion-controlled rackets appear in a separate Coming Later card.
- **Settings** applies supported preferences immediately.
- **Quit** opens a short confirmation with Back. Confirm stops Play mode in the Editor and calls `Application.Quit` in a desktop player.

Arrow keys and Enter operate menus. A pointer can click controls; Left/Right adjust the volume slider. Escape returns from a subpanel to Home, from Lobby to Home, and from Home to the Quit panel. Play is the initial focus; subpanels focus Back or the volume slider. Focus rings and pressed colors are present on buttons, slider and toggles. Panels fade over at most 120 ms while remaining immediately interactive. Reduced motion removes the fade.

## Settings and honest availability

`MenuPreferences` persists namespaced presentation keys through Unity PlayerPrefs. Master volume drives `AudioListener.volume`, including the generated short UI tone available through **Test sound**. There is no music asset or music-volume control. Fullscreen selects borderless fullscreen at the current display resolution; windowed selects up to 1280×720. In the Editor this toggle is disabled with a desktop-player explanation, rather than pretending to resize the Game view. The desktop window transition requires standalone verification on the target machine.

Reduced motion changes actual panel transitions. Training tips toggle optional lobby and match tips. Essential key bindings, score, provider failures and technical-pause banners remain visible independently. Tips explain timing without inventing a valid contact window or judging a swing against frozen state.

**Connected Session** is separate from Play and displays the configured provider's availability. With no real adapter it opens an explicit unavailable panel, disables the provider check, retains a visible failure banner and offers Back or Use Local Preview. Connected mode does not receive mock state. A configured adapter is described as a state provider; it does not establish hardware pairing or tracking support. The availability label reads provider metadata and the shell's current result, never polling a second snapshot stream.

## Editable assets

`Prefabs/UI/FirstUse/StartInterface.prefab` contains real uGUI/TMP controls and six panel roots. Wordmark, MenuButton, ControllersPanel, HelpPanel, SettingsPanel, ConnectedPanel and QuitPanel are separately saved for reuse. `StartInterface` connects panel navigation; its scene overrides inject the shell and preferences. The generated scene rewires the shell's existing Play and Connected actions and retains the original lobby/match/results flow.

The original wordmark is editable text plus a small court-line symbol built from UI objects. The calm static court image is copied from the real delivered Court review render into `UI/Art/StartCourtBackground.png`; it is background art, not a flattened menu. A navy contrast overlay and solid menu cards keep text readable. The shared Canvas Scaler remains 1920×1080 with proportional 1280×720 adaptation. Primary menu and subpanel cards use normalized anchors. No additional live court render or AudioListener is created for the menu.

## Verification

**Motion Tennis > Checks > Run PlayMode Checks** includes first-use keyboard navigation, actual pointer raycast/click routing, all Back paths, absent-provider recovery, preference persistence, volume application, reduced-motion behavior and training-tip independence from essential warnings. It also rechecks the earlier foundation and split-screen slices, including the last ball-readability change from the paused prompt 04 work. **Run EditMode Checks** retains the data, coordinate/rotation and court asset checks.

**Motion Tennis > Start Interface > Verify and Capture First-Use Flow** runs the real scene and exports Home, keyboard setup, How to Play, Settings, unavailable Connected Session and Local Preview lobby at 1920×1080 and 1280×720. It checks active menu text/control bounds and TMP overflow before saving PNGs and a verification note under `Design/Start-Previews`. These are Unity renders of implemented UI. This offline capture uses explicit URP render requests; normal menus use only the existing UI output camera.

Actual Editor results and any remaining limitations are recorded after verification. No hardware, standalone display transition or measured performance claim is implied by an Editor check.
