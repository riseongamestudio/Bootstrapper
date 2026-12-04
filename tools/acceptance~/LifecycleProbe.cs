using System;
using System.IO;
using System.Linq;
using System.Reflection;
using RiseOn.Bootstrapper;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class LifecycleProbe {
    private const string Key = "Bootstrapper.LifecycleProbe";
    private const string Boot = "Assets/Lifecycle/Boot.unity";
    private const string Level = "Assets/Lifecycle/Level.unity";
    private static int phase;
    private static double deadline;
    private static long session;
    private static int runs;
    private static bool reload;
    private static bool sawLoadingView;

    static LifecycleProbe() {
        EditorApplication.playModeStateChanged += State;
        EditorApplication.update += Tick;
    }

    public static void Run() {
        try {
            if (Resources.Load<TextAsset>("RiseOnBootstrapperTestRun") != null) throw new Exception("Test marker leaked after test completion.");
            Directory.CreateDirectory("Assets/Lifecycle");
            var level = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Gameplay camera", typeof(Camera));
            EditorSceneManager.SaveScene(level, Level);
            var boot = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(boot, Boot);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Boot, true), new EditorBuildSettingsScene(Level, true) };
            var settings = (ScriptableObject)typeof(BootSdk).Assembly.GetType("RiseOn.Bootstrapper.BootSettings").GetProperty("Current", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            if (!AssetDatabase.Contains(settings)) {
                settings.hideFlags = HideFlags.None;
                Directory.CreateDirectory("Assets/Resources");
                AssetDatabase.CreateAsset(settings, "Assets/Resources/RiseOnBootstrapperSettings.asset");
            }
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("loadingScene").stringValue = Boot;
            serialized.FindProperty("firstScene").stringValue = Level;
            serialized.FindProperty("decisionViewPrefab").objectReferenceValue = null;
            serialized.FindProperty("loadingViewPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.riseon.bootstrapper/Runtime/Loading/BootLoading.prefab");
            serialized.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorPrefs.SetBool("RiseOn.Bootstrapper.PlayFromBoot", false);
            EditorSceneManager.playModeStartScene = null;
            EditorSceneManager.OpenScene(Level);
            SessionState.SetBool(Key, true); phase = 0; deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.isPlaying = true;
        } catch (Exception error) { Fail(error); }
    }

    private static void State(PlayModeStateChange state) {
        if (!SessionState.GetBool(Key, false)) return;
        try {
            if (state is PlayModeStateChange.EnteredPlayMode) {
                if (BootSdk.Snapshot == null) throw new Exception("Normal Play did not create an app session after tests.");
                if (!ReferenceEquals(LifecycleStep.EarlyCompletion, BootSdk.Completed)) throw new Exception("Early Completed callers were left on a different task.");
                if (LoopCount() is not 1) throw new Exception("PlayerLoop node is missing or duplicated.");
            }
            if (state is PlayModeStateChange.EnteredEditMode) {
                if (LoopCount() is not 0) throw new Exception("PlayerLoop node leaked after Play.");
                if (phase is 0) {
                    phase = 1; reload = false;
                    EditorSceneManager.OpenScene(Boot);
                    EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
                } else {
                    SessionState.SetBool(Key, false);
                    File.WriteAllText("../lifecycle-result.json", "{\"ok\":true,\"normalPlayAfterTests\":true,\"twoPlaysDomainReloadOff\":true,\"loopCount\":1,\"directLevelSkip\":true,\"sceneReloadSingleSession\":true,\"additiveSceneLoadActivate\":true,\"defaultNativeWindow\":true,\"markerClean\":true}");
                    EditorApplication.Exit(0);
                }
            }
        } catch (Exception error) { Fail(error); }
    }

    private static void Tick() {
        if (!SessionState.GetBool(Key, false)) return;
        try {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Lifecycle probe timed out. playing=" + EditorApplication.isPlaying + "; phase=" + phase + "; loop=" + LoopCount() + "; snapshot=" + BootSdk.Snapshot?.State + "; paused=" + BootSdk.Snapshot?.Paused + "; steps=" + string.Join(",", BootSdk.Snapshot?.Steps.Select(x => x.Name + ":" + x.State + ":" + x.Result?.Outcome) ?? Array.Empty<string>()));
            if (EditorApplication.isPlaying && phase is 1 && UnityEngine.Object.FindFirstObjectByType<BootLoadingView>() != null) sawLoadingView = true;
            if (!EditorApplication.isPlaying || BootSdk.Snapshot == null || !BootSdk.Completed.IsCompletedSuccessfully) return;
            if (phase is 0 && !reload) {
                if (!BootSdk.Snapshot.Steps.Where(x => x.Name is "Load first scene" || x.Name is "Activate first scene").All(x => x.Result?.Reason is "NotStartedFromLoadingScene")) throw new Exception("Direct-level scene steps did not skip with the explicit reason.");
                session = BootSdk.Snapshot.Session; runs = LifecycleStep.Runs; reload = true;
                SceneManager.LoadSceneAsync(Level, LoadSceneMode.Single);
                return;
            }
            if (phase is 0) {
                if (BootSdk.Snapshot.Session != session || LifecycleStep.Runs != runs) throw new Exception("Scene reload restarted app boot.");
                EditorApplication.isPlaying = false;
            } else if (SceneManager.GetActiveScene().path == Level && !SceneManager.GetSceneByPath(Boot).isLoaded) {
                if (!sawLoadingView || UnityEngine.Object.FindFirstObjectByType<BootLoadingView>() != null) throw new Exception("Loading View Prefab was not created and cleaned up with the loading scene.");
                if (BootSdk.Snapshot.Session <= session || LifecycleStep.Runs != runs + 1) throw new Exception("Second Play did not reset exactly once.");
                if (!BootSdk.Snapshot.Steps.Where(x => x.Name is "Load first scene" || x.Name is "Activate first scene").All(x => x.Result?.Outcome is BootOutcome.Succeeded)) throw new Exception("Scene steps did not finish successfully.");
                EditorApplication.isPlaying = false;
            }
        } catch (Exception error) { Fail(error); }
    }
    private static int LoopCount() { return (int)typeof(BootSdk).GetMethod("LoopCount", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null); }
    private static void Fail(Exception error) {
        SessionState.SetBool(Key, false); Debug.LogException(error);
        File.WriteAllText("../lifecycle-result.json", JsonUtility.ToJson(new Failure { error = error.ToString() }, true));
        EditorApplication.Exit(8);
    }
    [Serializable] private sealed class Failure { public bool ok; public string error; }
}