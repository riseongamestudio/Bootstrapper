using System;
using System.IO;
using System.Reflection;
using RiseOn.Bootstrapper;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class SceneCancellationProbe {
    private static bool active, stopped;
    private static double deadline;
    private static AsyncOperation operation;
    static SceneCancellationProbe() { EditorApplication.update += Tick; }
    public static void Run() {
        try {
            var settings = (ScriptableObject)typeof(BootSdk).Assembly.GetType("RiseOn.Bootstrapper.BootSettings").GetProperty("Current", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var serialized = new SerializedObject(settings);
            var after = serialized.FindProperty("activate").FindPropertyRelative("after");
            after.arraySize = 1; after.GetArrayElementAtIndex(0).stringValue = "Assembly-CSharp:LifecycleStep";
            serialized.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
            LifecycleStep.HoldForCancellation = true;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorPrefs.SetBool("RiseOn.Bootstrapper.PlayFromBoot", false);
            EditorSceneManager.OpenScene("Assets/Lifecycle/Boot.unity");
            active = true; stopped = false; deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.isPlaying = true;
        } catch (Exception error) { Fail(error); }
    }
    private static void Tick() {
        if (!active) return;
        try {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Scene cancellation did not drain the native operation.");
            if (!EditorApplication.isPlaying || BootSdk.Snapshot == null) return;
            if (!stopped) {
                var ready = SceneSdk.Boot.Load.WhenReady();
                if (!ready.IsCompletedSuccessfully) return;
                if (ready.Result.Outcome is not BootOutcome.Succeeded) throw new Exception("Scene preparation failed.");
                operation = (AsyncOperation)typeof(SceneSdk).GetField("operation", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                if (operation == null || operation.allowSceneActivation || operation.progress < .9f) throw new Exception("The scene was not held at the activation gate.");
                typeof(BootSdk).GetMethod("Stop", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                stopped = true;
            }
            if (!operation.isDone || SceneManager.GetSceneByPath("Assets/Lifecycle/Level.unity").isLoaded) return;
            if (!BootSdk.Completed.IsCanceled) throw new Exception("App teardown did not cancel the incomplete boot.");
            var view = UnityEngine.Object.FindFirstObjectByType<BootLoadingView>();
            if (view == null || !view.GetComponent<CanvasGroup>().blocksRaycasts) throw new Exception("The loading input barrier was released during cancellation cleanup.");
            active = false; LifecycleStep.HoldForCancellation = false;
            File.WriteAllText("../scene-cancellation-result.json", "{\"ok\":true,\"gateWasHeld\":true,\"nativeOperationDrained\":true,\"destinationUnloaded\":true,\"inputBarrierRetained\":true,\"completionCanceled\":true}");
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(0);
        } catch (Exception error) { Fail(error); }
    }
    private static void Fail(Exception error) {
        active = false; LifecycleStep.HoldForCancellation = false; Debug.LogException(error);
        File.WriteAllText("../scene-cancellation-result.json", JsonUtility.ToJson(new Failure { error = error.ToString() }, true)); EditorApplication.Exit(12);
    }
    [Serializable] private sealed class Failure { public bool ok; public string error; }
}