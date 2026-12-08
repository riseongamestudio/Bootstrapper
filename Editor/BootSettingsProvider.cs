using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Bootstrapper.Editor {
    public interface IBootStepEditor {
        bool Supports(BootStep step);
        void Draw(BootStep step);
    }

    internal sealed class BootSettingsProvider : SettingsProvider {
        private BootPlan plan;
        private string profileId = BootProfileId.DefaultGuid;
        private BootProfilesFile.Preview renamePreview;
        private BootProfileSettings Profile => BootSettings.Current.profiles.FirstOrDefault(x => x.id == profileId) ?? BootSettings.Current.profiles.FirstOrDefault();
        private Vector2 scroll;
        private UnityEngine.UIElements.VisualElement root;
        private string selected;
        private static BootSettingsProvider active;
        private static string pendingStep;
        private string focus;
        private bool navigate;
        private readonly List<BootValidationIssue> issues = new();
        internal const string Path = "Project/RiseOn/Bootstrapper";
        internal BootSettingsProvider() : base(Path, SettingsScope.Project) { label = "Bootstrapper"; }
        [SettingsProvider] private static SettingsProvider Create() { return new BootSettingsProvider(); }
        [MenuItem("RiseOn/Bootstrapper/Settings")]
        internal static void Open() { SettingsService.OpenProjectSettings(Path); }
        public override void OnActivate(string searchContext, UnityEngine.UIElements.VisualElement rootElement) {
            active = this;
            root = rootElement;
            Undo.undoRedoPerformed += Refresh;
            ObjectChangeEvents.changesPublished += OnChanged;
            EditorApplication.projectChanged += Refresh;
            Refresh();
            if (pendingStep != null) { Select(pendingStep); pendingStep = null; }
        }
        public override void OnDeactivate() {
            try { Leave(EditorUtility.DisplayDialog); }
            catch (Exception error) { Debug.LogError("Bootstrapper profile keys remain unapplied: " + error.Message); }
            if (ReferenceEquals(active, this)) active = null;
            Undo.undoRedoPerformed -= Refresh;
            ObjectChangeEvents.changesPublished -= OnChanged;
            EditorApplication.projectChanged -= Refresh;
            root = null;
        }
        internal static void Leave(Func<string, string, string, string, bool> confirm) {
            if (!BootProfilesFile.Pending()) return;
            BootProfilesFile.Preview preview;
            try { preview = BootProfilesFile.PreviewRenames(); }
            catch (Exception error) {
                if (confirm("Invalid unapplied profile keys", error.Message + "\nDiscard restores applied names and membership. Removed profiles return with default schedules; added profiles must be unbound. Existing schedules, scene bindings, and scripts stay unchanged.", "Discard key edits", "Keep key edits")) BootProfilesFile.DiscardKeys();
                return;
            }
            var message = "Apply profile additions, removals, names, and these caller edits?\n" + string.Join("\n", preview.Paths) + "\nDiscard restores applied names and membership. Removed profiles return with default schedules; added profiles must be unbound. Existing schedules, scene bindings, and scripts stay unchanged.";
            if (confirm("Unapplied profile keys", message, "Apply keys and callers", "Discard key edits")) BootProfilesFile.Apply(preview);
            else BootProfilesFile.DiscardKeys();
        }
        private void OnChanged(ref ObjectChangeEventStream changes) { Refresh(); }
        private void RequestRepaint() {
            if (Event.current != null) RepaintUtils.Request();
            else if (root != null) {
                root.MarkDirtyRepaint();
                UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.IMGUIContainer>(root).ForEach(container => container.MarkDirtyRepaint());
            }
        }
        internal void Refresh() {
            plan = BootPlan.Catalog(Profile);
            issues.Clear();
            foreach (var profile in BootSettings.Current.profiles) {
                var checkedPlan = profile == Profile ? plan : BootPlan.Catalog(profile);
                issues.AddRange(checkedPlan.issues.Select(x => new BootValidationIssue {
                    Message = profile.name + ": " + x.Message, Profile = profile.id, Step = x.Step, Field = x.Field,
                    FixLabel = "Remove missing step override",
                    Fix = x.Step != null && !BootCatalog.editor.ContainsKey(x.Step) && profile.steps.Any(entry => entry.id == x.Step)
                        ? () => Change(BootSettings.Current, () => profile.steps.RemoveAll(entry => entry.id == x.Step)) : null
                }));
            }
            issues.AddRange(BootValidator.ConfigurationIssues());
            RequestRepaint();
        }
        public override void OnGUI(string searchContext) {
            plan ??= new BootPlan(Array.Empty<(string, BootStep)>());
            var settings = BootSettings.Current;
            EditorGUIUtility.labelWidth = Mathf.Min(175, Mathf.Max(100, EditorGUIUtility.currentViewWidth * .42f));
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var issue in issues.ToArray()) {
                EditorGUILayout.HelpBox(issue.Message, MessageType.Error);
                if (GUILayout.Button(issue.Button)) ShowIssue(issue);
            }
            if (!AssetDatabase.Contains(settings)) {
                EditorGUILayout.HelpBox("Create project settings to save startup steps and the decision window.", MessageType.Info);
                if (GUILayout.Button("Create Bootstrapper settings")) CreateAsset();
            }
            DrawProfiles(settings);
            using (var section = Section.Foldout("Bootstrapper.Common", "Startup", "Scene owns scene loading. Configure its startup pair here when Scene is installed.")) {
                if (section.Open) {
                    Mark(null, nameof(BootSettings.decisionViewPrefab));
                    var decision = (BootDecisionView)EditorGUI.ObjectField(FieldRect(new GUIContent("Decision View Prefab", "Decision View Prefab: optional UIDocument view shown in Player builds. Empty uses native dialogs on devices and UI Toolkit simulation in Editor.")), settings.decisionViewPrefab, typeof(BootDecisionView), false);
                    if (decision != settings.decisionViewPrefab) Change(settings, () => settings.decisionViewPrefab = decision);
                    Mark(null, nameof(BootSettings.decisionSortingOrder));
                    var decisionOrder = EditorGUI.IntField(FieldRect(new GUIContent("Decision sorting order", "Decision sorting order: default 32760. Applies to Editor simulation and custom UIDocument panels; native dialogs use OS ordering.")), settings.decisionSortingOrder);
                    if (decisionOrder != settings.decisionSortingOrder) Change(settings, () => settings.decisionSortingOrder = decisionOrder);
                    Mark(null, nameof(BootSettings.loadingSortingOrder));
                    var loadingOrder = EditorGUI.IntField(FieldRect(new GUIContent("Loading sorting order", "Loading sorting order: default 10000, in the boot/cover band.")), settings.loadingSortingOrder);
                    if (loadingOrder != settings.loadingSortingOrder) Change(settings, () => settings.loadingSortingOrder = loadingOrder);
                    var serialized = new SerializedObject(settings);
                    serialized.Update(); EditorGUILayout.PropertyField(serialized.FindProperty(nameof(BootSettings.shaders)), new GUIContent("Shader collections"), true);
                    if (serialized.ApplyModifiedProperties()) { DeferredSave.Request(settings); Refresh(); }
                }
            }
            var total = plan.nodes.Where(x => x.settings.Enabled && !x.settings.Background).Sum(x => (double)x.settings.Weight);
            foreach (var node in plan.nodes) {
                using var section = Section.Foldout("Bootstrapper.Step." + profileId + "." + node.id, node.step.Name, node.step.Name + ": " + node.step.Owner, open: selected == node.id);
                GUI.Label(section.BarValue, node.settings.Enabled ? node.settings.Background ? "Background" : "Blocking" : "Disabled", Section.CutLabel);
                if (!section.Open) continue;
                EditorGUILayout.LabelField("Owner", node.step.Owner, Section.CutLabel);
                EditorGUILayout.LabelField("Ready order", (plan.nodes.IndexOf(node) + 1).ToString() + " · independent steps may overlap", Section.CutLabel);
                if (Profile == null) continue;
                var original = Profile.Resolve(node.id, node.step);
                var owner = settings;
                Mark(node.id, "Owner");
                EditorGUILayout.LabelField("Profile", Profile.name, Section.CutLabel);
                EditorGUI.BeginChangeCheck();
                Mark(node.id, "Enabled");
                var enabled = EditorGUILayout.Toggle("Enabled", original.Enabled);
                Mark(node.id, "Background");
                var background = EditorGUILayout.Toggle("Background", original.Background);
                var show = original.ShowBackgroundErrors;
                if (background) {
                    EditorGUI.indentLevel++;
                    show = EditorGUILayout.Toggle("Show errors in game", show);
                    EditorGUI.indentLevel--;
                }
                Mark(node.id, "Weight");
                var weight = EditorGUILayout.FloatField(new GUIContent("Weight", "Positive plan weight; this is not an estimated duration."), original.Weight);
                if (original.Enabled && !original.Background) EditorGUILayout.LabelField("Loading contribution", total > 0 ? (100d * original.Weight / total).ToString("0.#") + "%" : "Invalid weights");
                Mark(node.id, "SlowSeconds");
                var slow = EditorGUILayout.FloatField(new GUIContent("Slow warning (seconds)", "A warning flag only. It never retries, skips, or completes work."), original.SlowSeconds);
                if (EditorGUI.EndChangeCheck()) ChangeStep(node, original, () => { original.Enabled = enabled; original.Background = background; original.Weight = weight; original.SlowSeconds = slow; original.ShowBackgroundErrors = show; });
                if (node.declaration.blockingSteps) EditorGUILayout.HelpBox("Gameplay handoff waits for every enabled blocking step. Configure startup requirements with Enabled and Background; dependencies are automatic. A blocking step cannot run after this handoff.", MessageType.Info);
                foreach (var dependency in node.dependencies.Where(x => !original.After.Contains(x.id))) EditorGUILayout.LabelField("Required", dependency.step.Name, Section.CutLabel);
                foreach (var predecessor in original.After.ToArray()) {
                    using var row = new EditorGUILayout.HorizontalScope();
                    EditorGUILayout.LabelField("After", plan.nodes.FirstOrDefault(x => x.id == predecessor)?.step.Name ?? "Missing step", Section.CutLabel);
                    Mark(node.id, "After");
                    if (GUILayout.Button("Remove", GUILayout.Width(64))) ChangeStep(node, original, () => original.After.Remove(predecessor));
                }
                var candidates = plan.nodes.Where(x => x != node && !node.dependencies.Contains(x)).Select(x => (x.step.Name, x.id)).ToList();
                if (candidates.Count > 0) Mark(node.id, "After");
                if (candidates.Count > 0) ChoiceFieldUtils.Value(new GUIContent("Add predecessor"), candidates, "", value => ChangeStep(node, original, () => original.After.Add(value)));
                foreach (var missing in node.declaration.stages.Where(x => !original.Stages.Any(s => s.Key == x.Key))) {
                    Mark(node.id, "Stages");
                    if (GUILayout.Button("Add " + ObjectNames.NicifyVariableName(missing.Key) + " stage settings")) ChangeStep(node, original, () => original.Stages.Add(new(missing.Key, ObjectNames.NicifyVariableName(missing.Key))));
                }
                DrawStages(node, original);
                Mark(node.id, nameof(BootStepSettings.FailureTitle));
                var title = EditorGUILayout.TextField("Error title", original.FailureTitle);
                Mark(node.id, nameof(BootStepSettings.FailureMessage));
                var message = EditorGUILayout.TextField("Error message", original.FailureMessage);
                Mark(node.id, nameof(BootStepSettings.WaitingText));
                var waiting = EditorGUILayout.TextField("Player-wait text", original.WaitingText);
                if (title != original.FailureTitle || message != original.FailureMessage || waiting != original.WaitingText) ChangeStep(node, original, () => { original.FailureTitle = title; original.FailureMessage = message; original.WaitingText = waiting; });
                foreach (BootAction action in Enum.GetValues(typeof(BootAction))) {
                    Mark(node.id, "Actions");
                    var allowed = original.Actions.Contains(action);
                    var chosen = EditorGUILayout.Toggle("Allow " + action, allowed);
                    if (chosen != allowed) ChangeStep(node, original, () => { if (chosen) original.Actions.Add(action); else original.Actions.Remove(action); });
                    if (!chosen) continue;
                    EditorGUI.indentLevel++;
                    Mark(node.id, "Actions." + action + ".Label");
                    var text = EditorGUILayout.TextField("Button label", original.Label(action));
                    if (text != original.Label(action)) ChangeStep(node, original, () => { if (action is BootAction.Retry) original.RetryText = text; else if (action is BootAction.Continue) original.ContinueText = text; else original.SkipText = text; });
                    EditorGUI.indentLevel--;
                }
                foreach (var editor in BootEditorCatalog.editors.Where(x => x.Supports(node.step))) editor.Draw(node.step);
                ChoiceFieldUtils.Value(new GUIContent("Editor simulation"), new[] { ("Normal", 0), ("Failure", 1), ("Slow", 2) }, EditorPrefs.GetInt("RiseOn.Bootstrapper.Simulation." + node.id), value => EditorPrefs.SetInt("RiseOn.Bootstrapper.Simulation." + node.id, value));
            }
            using (var section = Section.Foldout("Bootstrapper.Report", "Latest run", "Includes unfinished attempts and background work.")) {
                if (section.Open) {
                    var report = BootSdk.Report;
                    if (report == null) EditorGUILayout.LabelField("No run recorded in this Editor session.");
                    else {
                        EditorGUILayout.LabelField("Run profile", BootSettings.Current.profiles.FirstOrDefault(x => x.id == report.Profile.Guid)?.name ?? report.Profile.ToString(), Section.CutLabel);
                        var duration = Math.Max(.001, report.ElapsedSeconds);
                        EditorGUILayout.LabelField($"Timeline · 0–{duration:0.00}s", EditorStyles.boldLabel);
                        foreach (var attempt in report.Attempts) {
                            var end = attempt.Result != null ? attempt.Ended : Math.Max(attempt.Started, duration);
                            EditorGUILayout.LabelField($"{attempt.Name ?? attempt.Step} #{attempt.Attempt} · {(attempt.Background ? "Background" : "Blocking")}", EditorStyles.boldLabel);
                            var track = GUILayoutUtility.GetRect(0, 12, GUILayout.ExpandWidth(true));
                            if (Event.current.type is EventType.Repaint) {
                                EditorGUI.DrawRect(track, new Color(.5f, .5f, .5f, .15f));
                                var bar = new Rect(track.x + (float)(attempt.Started / duration) * track.width, track.y, Mathf.Max(1, (float)((end - attempt.Started) / duration) * track.width), track.height);
                                if (attempt.HasStarted) EditorGUI.DrawRect(bar, attempt.Result?.Outcome is BootOutcome.Failed ? new Color(.8f, .3f, .25f) : new Color(.25f, .6f, .85f));
                            }
                            EditorGUILayout.LabelField($"Start {(attempt.HasStarted ? attempt.Started.ToString("0.00") + "s" : "queued")} · end {(attempt.Result == null ? "pending" : attempt.Ended.ToString("0.00") + "s")} · {attempt.Result?.Outcome.ToString() ?? "Unfinished"}", Section.CutLabel);
                            EditorGUILayout.LabelField($"Wall {attempt.WallSeconds:0.00}s · active {attempt.ActiveSeconds:0.00}s", Section.CutLabel);
                            EditorGUILayout.LabelField($"Queue {attempt.QueueSeconds:0.00}s · player {attempt.UserSeconds:0.00}s · {attempt.ExecutionSource}", Section.CutLabel);
                            if (attempt.RootError != null) EditorGUILayout.LabelField("Root group", attempt.RootError, Section.CutLabel);
                            if (attempt.Result?.Failure is BootFailure failure) {
                                EditorGUILayout.LabelField($"{failure.Domain}/{failure.Code} · {failure.Phase}", Section.CutLabel);
                                EditorGUILayout.LabelField(failure.Title + ": " + failure.Message, EditorStyles.wordWrappedLabel);
                                if (failure.Exception != null) EditorGUILayout.LabelField(failure.Exception.ToString(), EditorStyles.wordWrappedLabel);
                            } else if (!string.IsNullOrEmpty(attempt.Result?.Reason)) EditorGUILayout.LabelField(attempt.Result.Reason, EditorStyles.wordWrappedLabel);
                            if (!string.IsNullOrEmpty(attempt.Result?.Source)) EditorGUILayout.LabelField("Result source", attempt.Result.Source, Section.CutLabel);
                        }
                        foreach (var error in report.Errors) EditorGUILayout.LabelField(error, EditorStyles.wordWrappedLabel);
                        if (GUILayout.Button("Apply measured weights to selected profile")) ApplyWeights(report);
                    }
                }
            }
            EditorGUILayout.EndScrollView();
            if (EditorApplication.isPlaying) RequestRepaint();
        }
        internal void ShowIssue(BootValidationIssue issue) {
            if (issue.Fix != null) { Run(issue.Fix); Refresh(); return; }
            if (issue.Profile != null && issue.Profile != profileId) { profileId = issue.Profile; Refresh(); }
            if (issue.Target is BootIssueTarget.BuildProfile) {
                if (!string.IsNullOrEmpty(issue.Asset)) Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(issue.Asset);
                EditorApplication.ExecuteMenuItem("File/Build Profiles");
            } else if (issue.Target is BootIssueTarget.Asset) {
                Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(issue.Asset);
                EditorGUIUtility.PingObject(Selection.activeObject);
            } else Select(issue.Step, issue.Field);
        }
        internal static void OpenStep(BootStep step) {
            var node = BootPlan.Catalog().nodes.FirstOrDefault(x => ReferenceEquals(x.step, step));
            if (node == null) throw new InvalidOperationException("The boot step is missing from the generated catalog.");
            pendingStep = node.id;
            SettingsService.OpenProjectSettings(Path);
            if (active != null) { active.Refresh(); active.Select(pendingStep ?? node.id); pendingStep = null; }
        }
        internal void Select(string step, string field = "Owner") {
            selected = step; focus = (step ?? "Startup") + "." + field; navigate = true;
            GUIUtility.keyboardControl = 0;
            SessionState.SetBool(step == null ? (field is "Profiles" ? "Bootstrapper.Profiles" : field is "SceneProfiles" ? "Bootstrapper.SceneProfiles" : "Bootstrapper.Common") : "Bootstrapper.Step." + profileId + "." + step, true);
            RequestRepaint();
        }
        private void Mark(string step, string field) {
            var name = (step ?? "Startup") + "." + field;
            if (focus == (step ?? "Startup") + ".Stages" && field.StartsWith("Stages.", StringComparison.Ordinal)) focus = name;
            GUI.SetNextControlName(name);
            if (focus != name || Event.current.type is not EventType.Repaint) return;
            if (navigate) {
                scroll.y = Mathf.Max(0, GUILayoutUtility.GetLastRect().yMax - 20);
                navigate = false; RequestRepaint();
            } else { GUI.FocusControl(name); focus = null; }
        }
        private void ApplyWeights(BootReport report) {
            var missing = new List<string>();
            foreach (var node in plan.nodes) {
                var sample = report.Attempts.LastOrDefault(x => x.Step == node.id && x.ExecutionSource is not "EditorSimulation" && x.Result?.Outcome is BootOutcome.Succeeded && x.ActiveSeconds > 0 && !double.IsNaN(x.ActiveSeconds) && !double.IsInfinity(x.ActiveSeconds));
                if (sample == null) { missing.Add(node.step.Name); continue; }
                Change(BootSettings.Current, () => Profile.Edit(node.id, node.step).Weight = (float)sample.ActiveSeconds);
            }
            if (missing.Count > 0) Debug.Log("Bootstrapper kept weights without valid measured active time: " + string.Join(", ", missing));
        }
        private void ChangeStep(BootNode node, BootStepSettings edited, Action action) {
            Change(BootSettings.Current, () => {
                action();
                var entry = Profile.steps.FirstOrDefault(x => x.id == node.id);
                if (entry == null) Profile.steps.Add(new BootProfileStep { id = node.id, settings = edited.Copy() });
            });
        }
        private void DrawProfiles(BootSettings settings) {
            using (var section = Section.Foldout("Bootstrapper.Profiles", "Profiles", "One profile configures the app's only boot run. Pack registrations are read-only.", open: true)) {
                if (section.Open) {
                    var auto = EditorGUILayout.Toggle("Auto start", settings.autoStart);
                    if (auto != settings.autoStart) Change(settings, () => settings.autoStart = auto);
                    var choices = settings.profiles.Select(x => (x.name, x.id)).ToArray();
                    ChoiceFieldUtils.Value(new GUIContent("Unassigned scenes"), choices, settings.defaultProfile, value => Change(settings, () => settings.defaultProfile = value));
                    foreach (var profile in settings.profiles.ToArray()) {
                        using var row = new EditorGUILayout.HorizontalScope();
                        if (GUILayout.Toggle(profile == Profile, profile.name, EditorStyles.miniButton, GUILayout.Width(92)) && profile != Profile) { profileId = profile.id; Refresh(); }
                        if (profile.id is BootProfileId.DefaultGuid) EditorGUILayout.LabelField("Built-in Default", Section.CutLabel);
                        else {
                            var name = EditorGUILayout.TextField(profile.name);
                            if (name != profile.name) Change(settings, () => profile.name = name);
                            if (GUILayout.Button("Remove", GUILayout.Width(64))) Run(() => {
                                BootProfilesFile.CheckRemoval(profile.id);
                                if (EditorUtility.DisplayDialog("Remove boot profile", "Remove " + profile.name + "? Review caller usages with Preview renames first.", "Remove profile", "Keep profile")) Change(settings, () => settings.profiles.Remove(profile));
                            });
                        }
                    }
                    if (GUILayout.Button("Add profile")) Change(settings, () => {
                        var item = new BootProfileSettings { name = "Profile" + settings.profiles.Count };
                        settings.profiles.Add(item); profileId = item.id;
                    });
                    if (GUILayout.Button("Apply profile keys")) Run(() => BootProfilesFile.Apply());
                    if (GUILayout.Button("Preview renames")) Run(() => renamePreview = BootProfilesFile.PreviewRenames());
                    if (renamePreview != null) {
                        foreach (var path in renamePreview.Paths) EditorGUILayout.LabelField(path, EditorStyles.wordWrappedLabel);
                        if (GUILayout.Button("Refactor callers and apply keys")) Run(() => { BootProfilesFile.Apply(renamePreview); renamePreview = null; });
                    }
                    if (GUILayout.Button("Revert last keys and callers")) Run(BootProfilesFile.Revert);
                    EditorGUILayout.HelpBox("Schedule edits save immediately with Undo. Apply keys writes the typed API; Refactor also edits the previewed caller scripts. Revert restores the last applied files and leaves profile settings unchanged.", MessageType.Info);
                }
            }
            using (var section = Section.Foldout("Bootstrapper.SceneProfiles", "Scene profiles", "Auto uses the initial active scene, then the unassigned-scene profile. Later scene changes never activate boot again.", open: true)) {
                if (section.Open) {
                    foreach (var binding in settings.scenes.ToArray()) {
                        using var row = new EditorGUILayout.VerticalScope();
                        SceneField("Initial scene", AssetDatabase.GUIDToAssetPath(binding.sceneGuid), path => Change(settings, () => { binding.sceneGuid = AssetDatabase.AssetPathToGUID(path); }));
                        ChoiceFieldUtils.Value(new GUIContent("Profile"), settings.profiles.Select(x => (x.name, x.id)).ToArray(), binding.profile, value => Change(settings, () => binding.profile = value));
                        if (GUILayout.Button("Remove scene binding")) Change(settings, () => settings.scenes.Remove(binding));
                    }
                    if (settings.scenes.Count is 0) EditorGUILayout.HelpBox("Every scene uses the unassigned-scene profile.", MessageType.Info);
                    if (GUILayout.Button("Bind active scene")) Run(() => {
                        var path = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
                        var guid = AssetDatabase.AssetPathToGUID(path);
                        if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Save the active scene before binding it.");
                        if (settings.scenes.Any(x => x.sceneGuid == guid)) throw new InvalidOperationException("The active scene is already bound.");
                        Change(settings, () => settings.scenes.Add(new BootSceneProfile { sceneGuid = guid, profile = Profile.id }));
                    });
                }
            }
            if (Profile != null) EditorGUILayout.LabelField(Profile.name + " / Registered steps", EditorStyles.boldLabel);
        }
        private static void Run(Action action) { try { action(); } catch (Exception error) { Debug.LogError("Bootstrapper: " + error.Message); } }
        private void Change(UnityEngine.Object owner, Action action) {
            if (owner is BootSettings && !AssetDatabase.Contains(owner)) CreateAsset();
            Undo.RecordObject(owner, "Edit Bootstrapper settings"); action(); EditorUtility.SetDirty(owner); DeferredSave.Request(owner); Refresh();
        }
        private static Rect FieldRect(GUIContent label) {
            return EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), label, Section.CutLabel);
        }
        internal static void SceneField(string label, string path, Action<string> changed) {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            var picked = (SceneAsset)EditorGUI.ObjectField(FieldRect(new GUIContent(label, label + ": " + path)), scene, typeof(SceneAsset), false);
            if (picked != scene) changed(picked == null ? "" : AssetDatabase.GetAssetPath(picked));
        }
        internal static void CreateAsset() {
            var settings = BootSettings.Current;
            if (AssetDatabase.Contains(settings)) return;
            const string directory = "Assets/RiseOn/Bootstrapper/Resources";
            const string path = directory + "/" + BootSettings.ResourcePath + ".asset";
            if (System.IO.File.Exists(path)) throw new InvalidOperationException("A different asset already exists at " + path);
            System.IO.Directory.CreateDirectory(directory);
            AssetDatabase.Refresh();
            settings.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(settings, path); AssetDatabase.SaveAssetIfDirty(settings);
        }
        private void DrawStages(BootNode node, BootStepSettings settings) {
            var step = node.id;
            foreach (var stage in settings.Stages) {
                if (!node.declaration.stages.Any(value => value.Key == stage.Key)) {
                    if (GUILayout.Button("Remove undeclared stage " + stage.Key)) { ChangeStep(node, settings, () => settings.Stages.Remove(stage)); break; }
                    continue;
                }
                EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(stage.Key), EditorStyles.boldLabel);
                Mark(step, "Stages." + stage.Key + ".Weight");
                var weight = EditorGUILayout.FloatField("Stage weight", stage.Weight);
                if (weight != stage.Weight) ChangeStep(node, settings, () => stage.Weight = weight);
                for (var i = 0; i < stage.Text.Count; i++) {
                    var index = i;
                    using var row = new EditorGUILayout.HorizontalScope();
                    Mark(step, "Stages." + stage.Key + ".Text." + i);
                    var text = EditorGUILayout.TextField("Status text", stage.Text[i]);
                    if (text != stage.Text[i]) ChangeStep(node, settings, () => stage.Text[index] = text);
                    if (GUILayout.Button("Remove", GUILayout.Width(64))) { ChangeStep(node, settings, () => stage.Text.RemoveAt(index)); break; }
                }
                Mark(step, "Stages." + stage.Key + ".Add");
                if (GUILayout.Button("Add status text")) ChangeStep(node, settings, () => stage.Text.Add(""));
            }
        }
    }

    public static class BootSettingsNavigation {
        public static bool IsEnabled(BootStep step) {
            var entry = BootCatalog.editor.Values.FirstOrDefault(x => ReferenceEquals(x.factory(), step));
            return entry != null && BootSettings.Current.profiles.Any(profile => profile.Resolve(entry.id, step).Enabled);
        }
        public static void Open(BootStep step) {
            if (step == null) throw new ArgumentNullException(nameof(step));
            BootSettingsProvider.OpenStep(step);
        }
    }

    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static class BootEditorCatalog {
        internal static readonly List<IBootStepEditor> editors = new();
        public static void Register(IBootStepEditor editor) { editors.Add(editor); }
    }
}