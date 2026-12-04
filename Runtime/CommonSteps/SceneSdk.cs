using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RiseOn.Bootstrapper {
    public static class SceneSdk {
        public static class Boot {
            public static LoadStep Load { get; } = new();
            public static ActivateStep Activate { get; } = new();
        }
        internal static AsyncOperation operation;
        internal static string loading, destination;
        internal static long session;
        private static bool startedFromLoading;
        private static CancellationTokenRegistration cleanup;
        internal static bool FromLoading => !string.IsNullOrEmpty(BootSettings.Session.loadingScene) && SceneManager.GetActiveScene().path == BootSettings.Session.loadingScene;

        public enum LoadStage { Load }
        public enum ActivateStage { Activate }

        public class LoadStep : BootStep {
            public override BootStepSettings Settings => BootSettings.Current.load;
            public override UnityEngine.Object SettingsOwner => BootSettings.Current;
            public override string Name => "Load first scene";
            public override string Lane => "SceneQueue";
            public override void Declare(BootDeclaration declaration) { declaration.Stages<LoadStage>(); }
            public override IEnumerable<string> Validate() {
                if (string.IsNullOrEmpty(BootSettings.Current.loadingScene)) yield break;
                if (string.IsNullOrEmpty(BootSettings.Current.firstScene)) yield return "Choose the first gameplay scene.";
                else if (BootSettings.Current.firstScene == BootSettings.Current.loadingScene) yield return "Loading and gameplay must use different scenes.";
            }
            private GameObject loadingView;
            public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
                context.Begin(LoadStage.Load);
                startedFromLoading = FromLoading; session = context.Session;
                if (!startedFromLoading) return BootResult.Skipped("NotStartedFromLoadingScene", true);
                if (operation != null && !operation.isDone) throw new InvalidOperationException("A previous native scene load has not drained.");
                loading = BootSettings.Session.loadingScene; destination = BootSettings.Session.firstScene;
                if (BootSettings.Session.loadingViewPrefab != null && loadingView == null) {
                    loadingView = UnityEngine.Object.Instantiate(BootSettings.Session.loadingViewPrefab);
                    SceneManager.MoveGameObjectToScene(loadingView, SceneManager.GetSceneByPath(loading));
                }
                operation = SceneManager.LoadSceneAsync(destination, LoadSceneMode.Additive) ?? throw new InvalidOperationException("Unity did not create the scene load operation.");
                operation.allowSceneActivation = false;
                cleanup.Dispose();
                var ownedOperation = operation;
                var ownedDestination = destination;
                var draining = false;
                var unityThread = SynchronizationContext.Current;
                cleanup = token.Register(() => unityThread.Post(_ => {
                    if (operation != ownedOperation) return;
                    Drain(ownedOperation, ownedDestination, ref draining);
                }, null));
                try {
                    while (operation.progress < .9f) {
                        token.ThrowIfCancellationRequested(); context.Progress(Mathf.Clamp01(operation.progress / .9f)); await context.NextFrame(token);
                    }
                    context.Progress(1);
                    return BootResult.Succeeded();
                } catch {
                    Drain(ownedOperation, ownedDestination, ref draining);
                    throw;
                }

                static void Drain(AsyncOperation operation, string path, ref bool draining) {
                    if (draining) return;
                    draining = true;
                    operation.allowSceneActivation = true;
                    if (operation.isDone) Unload(path);
                    else operation.completed += _ => Unload(path);

                    static void Unload(string path) {
                        var scene = SceneManager.GetSceneByPath(path);
                        if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                    }
                }
            }
        }

        public class ActivateStep : BootStep {
            public override BootStepSettings Settings => BootSettings.Current.activate;
            public override UnityEngine.Object SettingsOwner => BootSettings.Current;
            public override string Name => "Activate first scene";
            public override void Declare(BootDeclaration declaration) { declaration.Requires(Boot.Load); declaration.Stages<ActivateStage>(); }
            public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
                context.Begin(ActivateStage.Activate);
                if (session != context.Session) throw new InvalidOperationException("The scene preparation step did not run in this session.");
                if (!startedFromLoading) return BootResult.Skipped("NotStartedFromLoadingScene", true);
                if (operation == null) throw new InvalidOperationException("The first scene has no prepared operation in this session.");
                operation.allowSceneActivation = true;
                while (!operation.isDone) await context.NextFrame(token);
                var scene = SceneManager.GetSceneByPath(destination);
                if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("The gameplay scene did not activate.");
                SceneManager.SetActiveScene(scene);
                // The loading canvas keeps its raycast barrier through the first rendered gameplay frame.
                await context.NextFrame(token); await context.NextFrame(token);
                await BootLoadingView.ExitAllAsync(context, token);
                var previous = SceneManager.GetSceneByPath(loading);
                if (previous.IsValid() && previous.isLoaded) {
                    var unload = SceneManager.UnloadSceneAsync(previous);
                    while (unload != null && !unload.isDone) await context.NextFrame(token);
                }
                cleanup.Dispose(); operation = null;
                return BootResult.Succeeded();
            }
        }
    }
}