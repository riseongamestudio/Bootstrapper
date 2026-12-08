using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using RiseOn.Utils.Editor;

namespace RiseOn.Bootstrapper.Editor {
    internal enum BootIssueTarget { Settings, BuildProfile, Asset }
    internal sealed class BootValidationIssue {
        internal string Message, Step, Field, Asset, Profile, FixLabel;
        internal Action Fix;
        internal BootIssueTarget Target;
        internal string Button => Fix != null ? FixLabel ?? "Apply profile keys" : Target switch { BootIssueTarget.BuildProfile => "Open Build Profiles", BootIssueTarget.Asset => "Select asset", _ => "Edit " + ObjectNames.NicifyVariableName(Field ?? "Startup") };
    }
    internal sealed class BootValidator : IPreprocessBuildWithReport {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) {
            if (BootSdk.testMarker?.Invoke() is true) return;
            var errors = Errors().ToArray();
            if (errors.Length > 0) throw new BuildFailedException("Bootstrapper:\n" + string.Join("\n", errors));
        }
        internal static IEnumerable<string> Errors() {
            return BootSettings.Current.profiles.SelectMany(profile => BootPlan.Catalog(profile).errors.Select(error => profile.name + ": " + error)).Concat(ConfigurationErrors());
        }
        internal static IEnumerable<string> ConfigurationErrors() { return ConfigurationIssues().Select(x => x.Message); }
        internal static IEnumerable<BootValidationIssue> ConfigurationIssues() {
            var settings = BootSettings.Current;
            string profileProblem = null;
            try { BootProfilesFile.Current(); } catch (Exception error) { profileProblem = error.Message; }
            if (profileProblem != null) yield return new() { Message = profileProblem, Field = "Profiles" };
            else if (BootProfilesFile.Pending()) yield return new() { Message = "Profile keys differ from the applied API. Apply profile keys, or Preview renames and Refactor callers.", Field = "Profiles", Fix = BootProfilesFile.Renames(BootProfilesFile.Current()).Length is 0 ? () => BootProfilesFile.Apply() : null };
            if (!settings.profiles.Any(x => x.id == BootProfileId.DefaultGuid && x.name is "Default")) yield return new() { Message = "Keep the built-in Default profile.", Field = "Profiles" };
            if (!settings.profiles.Any(x => x.id == settings.defaultProfile)) yield return new() { Message = "Choose an existing profile for unassigned scenes.", Field = "Profiles" };
            foreach (var binding in settings.scenes) {
                if (!settings.profiles.Any(x => x.id == binding.profile)) yield return new() { Message = "A scene binding references a missing profile.", Field = "SceneProfiles" };
                var path = AssetDatabase.GUIDToAssetPath(binding.sceneGuid);
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) yield return new() { Message = "A bound scene is missing. Remove or replace the binding.", Field = "SceneProfiles" };
                if (settings.scenes.Count(x => x.sceneGuid == binding.sceneGuid) > 1) yield return new() { Message = "A scene is bound more than once. Remove the duplicate binding.", Field = "SceneProfiles" };
            }
            if (!SessionState.GetBool("RiseOn.Bootstrapper.TestRun", false)) {
                foreach (var marker in AssetFindUtils.Paths("RiseOnBootstrapperTestRun t:TextAsset"))
                    yield return new() { Message = "A stale test marker exists. Remove it before a normal build.", Target = BootIssueTarget.Asset, Asset = marker };
            }
            var owners = AssetFindUtils.Paths("t:BootSettings").Where(x => x.Replace('\\', '/').Contains("/Resources/") && System.IO.Path.GetFileNameWithoutExtension(x) is BootSettings.ResourcePath).ToArray();
            if (owners.Length > 1) foreach (var owner in owners) yield return new() { Message = "Keep exactly one RiseOnBootstrapperSettings asset in Resources: " + owner, Target = BootIssueTarget.Asset, Asset = owner };
            if (settings.decisionViewPrefab != null) {
                var view = settings.decisionViewPrefab;
                if (!PrefabUtility.IsPartOfPrefabAsset(view) || view.transform.parent != null || !view.gameObject.activeSelf || !view.enabled)
                    yield return new() { Message = "Decision View Prefab must be an active prefab root with an enabled BootDecisionView.", Field = nameof(BootSettings.decisionViewPrefab) };
                if (view.Document == null || view.Document.panelSettings == null || !view.Document.enabled || view.GetComponentsInChildren<UnityEngine.UIElements.UIDocument>(true).Length != 1)
                    yield return new() { Message = "Decision View Prefab requires one enabled UIDocument with PanelSettings.", Field = nameof(BootSettings.decisionViewPrefab) };
                if (view.GetComponentInChildren<Canvas>(true) != null || view.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true) != null)
                    yield return new() { Message = "Decision View Prefab must use UI Toolkit and must not contain a Canvas or EventSystem.", Field = nameof(BootSettings.decisionViewPrefab) };
            }
            if (settings.decisionSortingOrder < short.MinValue || settings.decisionSortingOrder > short.MaxValue)
                yield return new() { Message = "Decision sorting order must fit Unity's sorting order range.", Field = nameof(BootSettings.decisionSortingOrder) };
            if (settings.loadingSortingOrder < short.MinValue || settings.loadingSortingOrder > short.MaxValue)
                yield return new() { Message = "Loading sorting order must fit Unity's sorting order range.", Field = nameof(BootSettings.loadingSortingOrder) };
        }
    }
}