using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// Pulse > Run All Tests runs edit-mode then play-mode tests.
// Every test run (including ones started from the Test Runner window) writes a
// summary to Logs/PulseTestResults.txt, so results can be shared without copying
// them out of the editor.
[InitializeOnLoad]
public static class PulseTestRunner
{
    const string PendingPlayModeKey = "Pulse.RunPlayModeNext";
    static readonly string ResultsPath = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "PulseTestResults.txt");

    static PulseTestRunner()
    {
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.RegisterCallbacks(new ResultWriter());
    }

    [MenuItem("Pulse/Run All Tests", priority = 20)]
    public static void RunAll()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ResultsPath));
        File.WriteAllText(ResultsPath, $"Pulse test results, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
        SessionState.SetBool(PendingPlayModeKey, true);
        Execute(TestMode.EditMode);
    }

    [MenuItem("Pulse/Run Play Mode Tests", priority = 21)]
    public static void RunPlayMode()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ResultsPath));
        File.WriteAllText(ResultsPath, $"Pulse test results, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
        Execute(TestMode.PlayMode);
    }

    static void Execute(TestMode mode)
    {
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.Execute(new ExecutionSettings(new Filter { testMode = mode }));
    }

    class ResultWriter : ICallbacks
    {
        public void RunStarted(ITestAdaptor testsToRun) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }

        public void RunFinished(ITestResultAdaptor result)
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine($"=== {result.Test.TestMode} run finished {DateTime.Now:HH:mm:ss}: " +
                          $"{result.PassCount} passed, {result.FailCount} failed, {result.SkipCount} skipped, {result.InconclusiveCount} inconclusive ===");
            Append(result, sb);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ResultsPath));
                File.AppendAllText(ResultsPath, sb.ToString());
                Debug.Log($"Pulse: test results written to {ResultsPath}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Pulse: could not write test results: {e.Message}");
            }

            if (result.Test.TestMode == TestMode.EditMode && SessionState.GetBool(PendingPlayModeKey, false))
            {
                SessionState.SetBool(PendingPlayModeKey, false);
                EditorApplication.delayCall += () => Execute(TestMode.PlayMode);
            }
        }

        static void Append(ITestResultAdaptor r, StringBuilder sb)
        {
            if (r.HasChildren)
            {
                foreach (var c in r.Children) Append(c, sb);
                return;
            }
            sb.AppendLine($"{r.TestStatus,-12} {r.FullName} ({r.Duration:F1}s)");
            if (!string.IsNullOrEmpty(r.Message) && r.TestStatus != TestStatus.Passed)
                sb.AppendLine("    " + r.Message.Trim().Replace("\n", "\n    "));
            if (!string.IsNullOrEmpty(r.Output))
            {
                foreach (var line in r.Output.Split('\n'))
                    if (line.Contains("[Realism]") || line.Contains("[Lap]") || line.Contains("[Impact]") || r.TestStatus == TestStatus.Failed)
                        sb.AppendLine("    " + line.TrimEnd());
            }
        }
    }
}
