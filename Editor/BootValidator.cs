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
        internal string Message, Step, Field, Asset;
        internal BootIssueTarget Target;
        internal string Button => Target switch { BootIssueTarget.BuildProfile => "Open Build Profiles", BootIssueTarget.Asset => "Select asset", _ => "Edit " + ObjectNames.NicifyVariableName(Field ?? "Startup") };
    }
    internal sealed class BootValidator : IPreprocessBuildWithReport {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) {
            if (BootSdk.testMarker?.Invoke() is true) return;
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