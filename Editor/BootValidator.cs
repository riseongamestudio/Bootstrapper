using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using RiseOn.Utils.Editor;
using UnityEditor.Build.Profile;

namespace RiseOn.Bootstrapper.Editor {
    internal enum BootIssueTarget { Settings, BuildProfile, Asset }
    internal sealed class BootValidationIssue {
        internal string Message, Step, Field, Asset;
        internal BootIssueTarget Target;
        internal string Button => Target switch { BootIssueTarget.BuildProfile => "Open Build Profiles", BootIssueTarget.Asset => "Select asset", _ => "Edit " + ObjectNames.NicifyVariableName(Field ?? "Startup") };
    }
    internal sealed class BootValidator : IPreprocessBuildWithReport {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) {
            if (BootSdk.testMarker?.Invoke() is true) return;
            if (report != null && report.summary.platform is not (BuildTarget.Android or BuildTarget.iOS)) throw new BuildFailedException("Bootstrapper Player builds support Android and iOS. Editor preview is available for development.");
            var errors = Errors().ToArray();
            if (errors.Length > 0) throw new BuildFailedException("Bootstrapper:\n" + string.Join("\n", errors));
        }
        internal static IEnumerable<string> Errors() {
            var plan = BootPlan.Catalog();
            return plan.errors.Concat(ConfigurationErrors());
        }
        internal static IEnumerable<string> ConfigurationErrors() { return ConfigurationIssues().Select(x => x.Message); }
        internal static IEnumerable<BootValidationIssue> ConfigurationIssues() {
            var settings = BootSettings.Current;
            if (!SessionState.GetBool("RiseOn.Bootstrapper.TestRun", false)) {
                foreach (var marker in AssetFindUtils.Paths("RiseOnBootstrapperTestRun t:TextAsset"))
                    yield return new() { Message = "A stale test marker exists. Remove it before a normal build.", Target = BootIssueTarget.Asset, Asset = marker };
            }
            var owners = AssetFindUtils.Paths("t:BootSettings").Where(x => x.Replace('\\', '/').Contains("/Resources/") && System.IO.Path.GetFileNameWithoutExtension(x) is BootSettings.ResourcePath).ToArray();
            if (owners.Length > 1) foreach (var owner in owners) yield return new() { Message = "Keep exactly one RiseOnBootstrapperSettings asset in Resources: " + owner, Target = BootIssueTarget.Asset, Asset = owner };
            if (!string.IsNullOrEmpty(settings.window) && !BootCatalog.editorWindows.ContainsKey(settings.window)) yield return new() { Message = "The selected decision window is missing for this build target.", Field = nameof(BootSettings.window) };
            if (string.IsNullOrEmpty(settings.loadingScene)) yield break;
            var profile = BuildProfile.GetActiveBuildProfile();
            var scenes = profile != null && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.scenes;
            if (scenes.Length is 0 || scenes.FirstOrDefault(x => x.enabled)?.path != settings.loadingScene) yield return new() { Message = "The configured loading scene must be the first enabled scene in the effective Build Profile.", Target = BootIssueTarget.BuildProfile, Asset = AssetDatabase.GetAssetPath(profile) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(settings.loadingScene) == null) yield return new() { Message = "The loading scene is missing.", Field = nameof(BootSettings.loadingScene) };
            if (!scenes.Any(x => x.enabled && x.path == settings.firstScene)) yield return new() { Message = "The first gameplay scene must be enabled in the effective Build Profile.", Target = BootIssueTarget.BuildProfile, Asset = AssetDatabase.GetAssetPath(profile) };
        }
    }
}