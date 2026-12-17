"""Author Unity metadata and the diagnostic bootstrap scene without invoking Unity."""
from pathlib import Path
import re
import uuid

ROOT = Path(__file__).resolve().parents[2]


def meta(path):
    target = Path(str(path)+".meta")
    if not target.exists():
        relative = path.relative_to(ROOT).as_posix()
        guid = uuid.uuid5(uuid.NAMESPACE_URL,"motion-tennis-pi-mock-v04/"+relative).hex
        if path.is_dir():
            data = f"fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
        elif path.suffix == ".cs":
            data = f"fileFormatVersion: 2\nguid: {guid}\nMonoImporter:\n  externalObjects: {{}}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {{instanceID: 0}}\n"
        else:
            importer = "AssemblyDefinitionImporter" if path.suffix == ".asmdef" else "DefaultImporter"
            data = f"fileFormatVersion: 2\nguid: {guid}\n{importer}:\n  externalObjects: {{}}\n"
        target.write_text(data+"  userData: \n  assetBundleName: \n  assetBundleVariant: \n",encoding="utf-8")
    return re.search(r"^guid: (\w+)$",target.read_text(encoding="utf-8"),re.MULTILINE).group(1)


def write():
    folder = ROOT/"Assets/MotionTennis/ProtocolV04"
    for path in [folder,*folder.rglob("*")]:
        if path.suffix != ".meta": meta(path)
    meta(ROOT/"Assets/MotionTennis/Scripts/Network")
    script = ROOT/"Assets/MotionTennis/Scripts/Network/PiMockExchange.cs"
    guid = meta(script)
    for relative in ("Editor/PiMockSceneBuilder.cs","Tests/EditMode/PiUnityProtocolTests.cs","Tests/EditMode/PiMockTransportTests.cs"):
        meta(ROOT/"Assets/MotionTennis"/relative)
    scene = ROOT/"Assets/MotionTennis/Scenes/MotionTennisPiMock.unity"
    if not scene.exists():
        scene.write_text("""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &1000
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  serializedVersion: 6
  m_Component:
  - component: {fileID: 1001}
  - component: {fileID: 1002}
  m_Layer: 0
  m_Name: Pi Mock Exchange - isolated diagnostic
  m_TagString: Untagged
  m_Icon: {fileID: 0}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &1001
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 1000}
  serializedVersion: 2
  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}
  m_LocalPosition: {x: 0, y: 0, z: 0}
  m_LocalScale: {x: 1, y: 1, z: 1}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {fileID: 0}
  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}
--- !u!114 &1002
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 1000}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: SCRIPT_GUID, type: 3}
  m_Name:
  m_EditorClassIdentifier: MotionTennis.Presentation::MotionTennis.Presentation.PiMockExchange
  udpBindAddress: 192.168.50.196
  piAddress: 127.0.0.1
  unityInputPort: 41050
  piResultPort: 41051
  rawUdpDiagnostics: 0
  sendHelloOnStart: 1
  startOnPlay: 1
--- !u!1660057539 &9223372036854775807
SceneRoots:
  m_ObjectHideFlags: 0
  m_Roots:
  - {fileID: 1001}
""".replace("SCRIPT_GUID",guid),encoding="utf-8")
    meta(scene)
    print("Authored Unity metadata and Pi mock scene; no Unity execution or tests.")


if __name__ == "__main__": write()
