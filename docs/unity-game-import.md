# Unity game import — bounded task and handoff

Date: 2026-12-17. User request: add the existing Motion Tennis game to the
motion-tennis-game-engine repository. Owner: game client/presentation.

## Branch, baseline and authority

- Task branch: codex/import-unity-game.
- Original clean branch: game-engine at
  af232d580bbef197a7edf1a85c677c94b2212a04.
- Cached origin/main: 16ec1a78995f53caaefd4e75d0be16567f2b4425.
- Fetch attempted before edits: git fetch --prune origin failed with
  `Could not resolve host: github.com`. Remote freshness is unverified.
- The task branch was created without tracking from cached origin/main, then
  fast-forwarded to the existing game-engine branch. Its state-store commit,
  files and history are retained. No reset, stash, commit, push or remote edit
  was performed by the agent.
- Documentation status read locally at
  5ec0a8c0b21951a4957edb63361a23da41727c8a, with S1 active. The user's explicit
  import request authorizes this bounded source integration, not stage release.
- The imported preview follows the user's later Unity-authority direction and
  ADR 0014. Historical v0.3 src/tests remain historical and unchanged. The two
  different 0.4 schema proposals are not treated as interoperable.

## Imported contents and preserved data

The source was the already implemented Unity working copy in the parent
workspace. The import copied Assets, Packages, ProjectSettings, Tools,
SourceAssets, Design and the existing prompt reference. The Unity project is
at repository root so Unity Hub can open this folder directly.

816 project files / 32,832,398 bytes were retained before repository portability edits.
Every copied source/destination pair was compared using SHA-256 during the copy.
The exact per-file snapshot is docs/unity-import-manifest.json. .meta files, GUIDs,
scenes, FBX/Blender assets, atlases, materials, rigs, scripts, tests and package
lockfiles were preserved. No scene was rebuilt and no importer/tool was run.
The original working copy was not moved, deleted or modified by this task.

Excluded: Library, Temp, Logs, UserSettings, generated IDE projects, Python byte
caches, Blender user/cache data, backup/diagnosis output and actual packet-capture data. Capture
instructions and ignore rules remain. The existing src/, tests/ and MIT license
were retained without source changes.

## Portability and documentation changes

- Root .gitignore/.gitattributes describe the new Unity root while retaining
  historical .NET/RTT ignore rules. Required binary assets remain ordinary Git
  files; no LFS dependency was introduced.
- The Python mock now generates motion_v04_pb2 from the included physics schema
  using Tools/PiMock/protobuf_runtime.py and requirements.txt. It no longer needs
  a physics checkout nested inside this project.
- Tools/PiMock/contract/physics contains the exact schema and original MIT
  license from physics revision b3696a68868453e1429a951b47069a8bd2a04947.
  Canonical LF SHA-256 is
  66b54f4cc7755f1e39bb2f514c3cce7af0fce0b664e036d18bfb851e1cf264de.
  This is a pinned consumer snapshot, not an independent schema authority.
- The historical TCP generator can find a documentation checkout as a sibling;
  it does not regenerate the different active UDP schema.
- Tool documentation uses repository-relative commands. Real pi_node and its
  controller/camera simulators remain a separate component/repository.
- The old Pi-Mock-Rackets guide is explicitly labeled historical TCP and links
  to the current UDP instructions instead of presenting obsolete ports as current.
- README, orientation, workflow and contributor guidance now distinguish the
  imported Unity preview from historical Pi-owned v0.3 service planning.

## Verification actually performed and remaining work

Performed: repository/branch/history inspection; source inventory; guarded
non-overwriting file copies; source/destination content-hash comparison; scoped
source/configuration/path review. The manifest records the byte-identical copy
snapshot before the documented tool/doc edits.

Final static review: all 816 retained source files still match that snapshot in
the original working copy. Destination differences are limited to the four
documented portability files: Tools/PiMock/pi_mock.py, generate_contract.py,
README.md and Assets/MotionTennis/Design/Pi-Mock-Rackets.md. The pinned schema
hash and copied license match their physics source. Required source/assets are
visible to Git; caches/captures are ignored. Historical src/tests/license have
no diff. These are file/configuration checks, not runtime acceptance.

Not performed: Unity/Blender launch, compilation, package resolution/import,
Python/protoc execution, EditMode/PlayMode/.NET tests, network/port/process
diagnostics, GUI or deformation inspection, build, commit or publication. The
user owns execution and acceptance. A reported working source connection is
not a fresh-checkout acceptance result or a measured timing guarantee.

Next user step: stop the old project's PlayMode, add this repository root in
Unity Hub, open the pinned Editor, configure local IPs and follow unity-game.md.
Run the relevant checks yourself and report failures. No global stage is
advanced, and real motion collision, full rules/scoring, production readiness,
measured WLAN capacity and temporal/sensor calibration remain separate work.
