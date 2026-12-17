using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MotionTennis.Presentation.Editor
{
    [InitializeOnLoad]
    public static class PiMockSceneBuilder
    {
        static PiMockSceneBuilder()
        {
            AssemblyReloadEvents.beforeAssemblyReload+=PiMockExchange.ShutdownAllEndpoints;
            EditorApplication.quitting+=PiMockExchange.ShutdownAllEndpoints;
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.ExitingPlayMode||state==PlayModeStateChange.ExitingEditMode)
                    PiMockExchange.ShutdownAllEndpoints();
            };
        }
        public const string ScenePath="Assets/MotionTennis/Scenes/MotionTennisPiMock.unity";
        public const string CourtScenePath="Assets/MotionTennis/Scenes/MotionTennisPiMockCourt.unity";
        [MenuItem("Motion Tennis/Network/Open Pi Mock Court Preview")]
        [MenuItem("Motion Tennis/Network/Open Physics UDP Court Preview")]
        public static void OpenCourt()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(CourtScenePath)) { EditorSceneManager.OpenScene(CourtScenePath);return; }
            // Explicit user-operated fallback for a checkout that omitted the authored scene.
            var scene=EditorSceneManager.OpenScene("Assets/MotionTennis/Prototype/MotionTennisRallyPractice.unity");
            var provider=Object.FindFirstObjectByType<RallyPracticeProvider>();
            var shell=Object.FindFirstObjectByType<PresentationShell>();
            var bridge=provider.gameObject.AddComponent<PiMockRacketPresentation>();bridge.Configure(shell,provider);
            EditorSceneManager.SaveScene(scene,CourtScenePath);
        }
        [MenuItem("Motion Tennis/Network/Open Pi Mock Exchange Scene")]
        [MenuItem("Motion Tennis/Network/Open Physics UDP Exchange Scene")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Pi Mock Exchange / isolated diagnostic",typeof(PiMockExchange));
            EditorSceneManager.SaveScene(scene,ScenePath);
        }
    }
}
