using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    [InitializeOnLoad]
    public static class FoundationVerification
    {
        private static readonly TestRunnerApi Api;
        private const string RunKey = "MotionTennis.FoundationChecks";
        static FoundationVerification()
        {
            Api = ScriptableObject.CreateInstance<TestRunnerApi>();
            Api.RegisterCallbacks(new ResultsWriter());
        }

        [MenuItem("Motion Tennis/Checks/Run EditMode Checks")]
        public static void RunEditMode() => Run(TestMode.EditMode, "EditTests", "EditMode");

        [MenuItem("Motion Tennis/Checks/Run PlayMode Checks")]
        public static void RunPlayMode() => Run(TestMode.PlayMode, "PlayTests", "PlayMode");

        [MenuItem("Motion Tennis/Checks/Run Rally Practice EditMode Checks")]
        public static void RunRallyPractice() => Run(TestMode.EditMode, "EditTests", "RallyPractice", "MotionTennis.Prototype.EditTests");

        private static void Run(TestMode mode, string assemblySuffix, string label, string assemblyName = null)
        {
            SessionState.SetString(RunKey, label);
            Api.Execute(new ExecutionSettings(new Filter
            {
                testMode = mode,
                assemblyNames = new[] { assemblyName ?? "MotionTennis.Presentation." + assemblySuffix }
            }));
        }

        private sealed class ResultsWriter : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                string label = SessionState.GetString(RunKey, "");
                if (string.IsNullOrEmpty(label)) return;
                Directory.CreateDirectory("Logs");
                string path = Path.GetFullPath("Logs/MotionTennis-" + label + "-tests.xml");
                TestRunnerApi.SaveResultToFile(result, path);
                Debug.Log($"Motion Tennis {label}: {result.PassCount} passed, {result.FailCount} failed, {result.SkipCount} skipped. Results: {path}");
                SessionState.EraseString(RunKey);
            }
        }
    }
}
