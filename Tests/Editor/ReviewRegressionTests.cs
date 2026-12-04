using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrapper.Editor;
using RiseOn.Bootstrapper.Testing;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiseOn.Bootstrapper.Tests {
    internal class GroupWindow : IBootDecisionWindow {
        internal System.Threading.CancellationToken token;
        internal TaskCompletionSource<BootAction> answer;
        internal int shown;
        public Task<BootAction> ShowAsync(BootDecisionRequest request, System.Threading.CancellationToken token) {
            this.token = token; shown++; answer = new(); return answer.Task;
        }
    }

    [PrebuildSetup(typeof(BootTestSetup))]
    public class ReviewRegressionTests {
        [SetUp] public void Setup() {
            BootCatalog.RegisterStages(new[] { TestStage.Prepare, TestStage.Finish }, new[] { "Prepare", "Finish" });
        }

        [Test] public void SuppliedPrefabProgressMeshTracksFillAmount() {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.riseon.bootstrapper/Runtime/Loading/BootLoading.prefab"));
            try {
                var fill = root.GetComponentsInChildren<Image>().Single(x => x.type is Image.Type.Filled);
                Assert.That(Width(fill, 0), Is.Zero);
                var first = Width(fill, .2f);
                Assert.That(first, Is.GreaterThan(0));
                var second = Width(fill, .8f);
                TestContext.WriteLine("sprite=" + fill.sprite + "; width20=" + first + "; width80=" + second);
                Assert.That(second, Is.EqualTo(first * 4).Within(.01f), "The rendered bar must grow with fillAmount.");
            } finally { UnityEngine.Object.DestroyImmediate(root); }

            static float Width(Image image, float amount) {
                image.fillAmount = amount;
                using var helper = new VertexHelper();
                typeof(Image).GetMethod("OnPopulateMesh", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(VertexHelper) }, null).Invoke(image, new object[] { helper });
                var vertices = Enumerable.Range(0, helper.currentVertCount).Select(index => {
                    var vertex = new UIVertex(); helper.PopulateUIVertex(ref vertex, index); return vertex.position.x;
                }).ToArray();
                return vertices.Length is 0 ? 0 : vertices.Max() - vertices.Min();
            }
        }

        [Test] public void SettingsUndoRefreshesValidationAndCopiedPlan() {
            var owner = BootSettings.Current;
            var initial = owner.load.Weight;
            var provider = new BootSettingsProvider();
            provider.OnActivate("", null);
            try {
                Undo.IncrementCurrentGroup();
                typeof(BootSettingsProvider).GetMethod("Change", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(provider, new object[] { owner, (Action)(() => owner.load.Weight = 7) });
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                var plan = (BootPlan)typeof(BootSettingsProvider).GetField("plan", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(provider);
                var copied = plan.nodes.Single(x => ReferenceEquals(x.step, SceneSdk.Boot.Load)).settings.Weight;
                TestContext.WriteLine("owner after Undo=" + owner.load.Weight + "; copied plan=" + copied);
                Assert.That(owner.load.Weight, Is.EqualTo(initial), "Undo must restore the owner.");
                Assert.That(copied, Is.EqualTo(owner.load.Weight), "The settings page must validate and calculate contribution from the restored owner.");
            } finally { provider.OnDeactivate(); owner.load.Weight = initial; Undo.ClearUndo(owner); }
        }

        [Test] public void FailureJoiningAnOpenGroupUpdatesItsRequest() {
            var gate = new TaskCompletionSource<BootResult>();
            var first = new FakeStep { execute = (_, _) => Task.FromResult(Failure()) };
            var second = new OtherStep { execute = (_, _) => gate.Task };
            using var run = new BootHarness(new FakeWindow(), first, second);
            run.Start(); run.Tick(); run.Tick();
            var old = run.Snapshot.Decision;
            gate.SetResult(Failure()); run.Tick();
            var members = run.Snapshot.Decision.AffectedSteps.Count;
            TestContext.WriteLine("same group=" + string.Join(",", run.Snapshot.Steps.Select(x => x.RootError)) + "; request members=" + members);
            first.execute = null; second.execute = null;
            var accepted = run.Answer(old, BootAction.Retry);
            run.Tick(); run.Tick(); run.Tick();
            TestContext.WriteLine("old request accepted=" + accepted + "; attempts after Retry=" + string.Join(",", run.Snapshot.Steps.Select(x => x.Attempt)) + "; Completed=" + run.Completed.IsCompletedSuccessfully);
            Assert.That(members, Is.EqualTo(2), "One grouped request must include both failures before recovery.");
            Assert.That(accepted, Is.False, "A changed group must reject its old revision.");
            var request = run.Snapshot.Decision;
            Assert.That(request.Revision, Is.GreaterThan(old.Revision));
            Assert.That(run.Answer(request, BootAction.Retry), Is.True);
            run.Tick(); run.Tick(); run.Tick();
            Assert.That(run.Snapshot.Steps.Select(x => x.Attempt), Is.EqualTo(new[] { 2, 2 }));
            Assert.That(run.Completed.IsCompletedSuccessfully, Is.True);

            static BootResult Failure() {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Bootstrapper .* Shared/42"));
                return BootResult.Failed(new BootFailure("Shared", "42", "Initialize", "Unavailable", "Shared service unavailable", new[] { BootAction.Retry }, group: "SharedRoot"));
            }
        }
        [Test] public void UndoDependencyRefreshesCycleErrorsAndRedoRestoresThem() {
            var owner = BootSettings.Current;
            var provider = new BootSettingsProvider();
            var previous = owner.load.After.ToArray();
            provider.OnActivate("", null);
            try {
                var plan = BootPlan.Catalog();
                var activate = plan.nodes.Single(x => ReferenceEquals(x.step, SceneSdk.Boot.Activate)).id;
                Undo.IncrementCurrentGroup();
                typeof(BootSettingsProvider).GetMethod("Change", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(provider, new object[] { owner, (Action)(() => owner.load.After.Add(activate)) });
                Undo.FlushUndoRecordObjects();
                Assert.That(ReadPlan(provider).errors.Any(x => x.Contains("cycle")), Is.True);
                Undo.PerformUndo();
                Assert.That(ReadPlan(provider).errors.Any(x => x.Contains("cycle")), Is.False);
                Undo.PerformRedo();
                Assert.That(ReadPlan(provider).errors.Any(x => x.Contains("cycle")), Is.True);
            } finally { provider.OnDeactivate(); owner.load.After.Clear(); owner.load.After.AddRange(previous); Undo.ClearUndo(owner); }

            static BootPlan ReadPlan(BootSettingsProvider provider) { return (BootPlan)typeof(BootSettingsProvider).GetField("plan", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(provider); }
        }

        [TestCase("weight", "Weight")]
        [TestCase("slow", "SlowSeconds")]
        [TestCase("text", "FailureTitle")]
        [TestCase("message", "FailureMessage")]
        [TestCase("waiting", "WaitingText")]
        [TestCase("after", "After")]
        [TestCase("stage", "Stages")]
        [TestCase("action", "Actions.Retry.Label")]
        public void ValidationCarriesTheEditableField(string kind, string field) {
            var step = new FakeStep();
            switch (kind) {
                case "weight": step.settings.Weight = 0; break;
                case "slow": step.settings.SlowSeconds = 0; break;
                case "text": step.settings.FailureTitle = ""; break;
                case "message": step.settings.FailureMessage = ""; break;
                case "waiting": step.settings.WaitingText = ""; break;
                case "after": step.settings.After.Add("Missing"); break;
                case "stage": step.settings.Stages.Clear(); break;
                case "action": step.settings.RetryText = ""; break;
            }
            var plan = new BootPlan(new[] { ("Fixture", (BootStep)step) });
            Assert.That(plan.issues.Any(x => x.Step is "Fixture" && x.Field == field), Is.True);
            Assert.That(plan.issues.Select(x => x.Message), Is.EqualTo(plan.errors));
        }

        [Test] public void ConfigurationIssuesPointToBuildProfilesAndSceneFields() {
            var owner = BootSettings.Current;
            var previous = owner.loadingScene;
            try {
                owner.loadingScene = "Assets/MissingNavigationFixture.unity";
                var issues = BootValidator.ConfigurationIssues().ToArray();
                Assert.That(issues.Any(x => x.Target is BootIssueTarget.BuildProfile), Is.True);
                Assert.That(issues.Any(x => x.Field is nameof(BootSettings.loadingScene)), Is.True);
            } finally { owner.loadingScene = previous; }
        }

        [TestCase(BootAction.Retry)] [TestCase(BootAction.Continue)] [TestCase(BootAction.Skip)]
        public void GroupRevisionCancelsPresentationAndRecoversEveryRoot(BootAction action) {
            var gate = new TaskCompletionSource<BootResult>();
            var first = new FakeStep { execute = (_, _) => Task.FromResult(Failure()) };
            var second = new OtherStep { execute = (_, _) => gate.Task };
            foreach (var step in new[] { first, second }) { step.Settings.Actions.Clear(); step.Settings.Actions.Add(action); }
            var window = new GroupWindow();
            using var run = new BootHarness(window, first, second);
            run.Start(); run.Tick(); run.Tick();
            var old = run.Snapshot.Decision;
            var token = window.token;
            gate.SetResult(Failure());
            window.answer.SetResult(action);
            run.Tick();
            Assert.That(token.IsCancellationRequested, Is.True);
            Assert.That(window.shown, Is.EqualTo(2));
            Assert.That(run.Snapshot.Decision, Is.Not.SameAs(old));
            Assert.That(run.Answer(old, action), Is.False);
            first.execute = null; second.execute = null;
            Assert.That(run.Answer(run.Snapshot.Decision, action), Is.True);
            run.Tick(); run.Tick(); run.Tick();
            Assert.That(run.Completed.IsCompletedSuccessfully, Is.True);
            Assert.That(run.Snapshot.Steps.All(x => x.Result.AllowsDependents), Is.True);
            Assert.That(run.Report.Attempts.Take(2).All(x => x.RootError is "SharedRoot"), Is.EqualTo(action is BootAction.Retry));

            static BootResult Failure() {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Bootstrapper .* Shared/42"));
                return BootResult.Failed(new BootFailure("Shared", "42", "Initialize", "Unavailable", "Shared service unavailable", new[] { BootAction.Retry, BootAction.Continue, BootAction.Skip }, group: "SharedRoot"));
            }
        }

        [Test] public void GroupChoicesUseEveryFailedOwnersPolicy() {
            var gate = new TaskCompletionSource<BootResult>();
            var first = new FakeStep { execute = (_, _) => Task.FromResult(Failure()) };
            var second = new OtherStep { execute = (_, _) => gate.Task };
            second.settings.Actions.Clear();
            using var run = new BootHarness(new FakeWindow(), first, second);
            run.Start(); run.Tick(); run.Tick();
            var old = run.Snapshot.Decision;
            gate.SetResult(Failure()); run.Tick();
            Assert.That(run.Snapshot.Decision.AffectedSteps.Count, Is.EqualTo(2));
            Assert.That(run.Snapshot.Decision.Choices, Is.Empty);
            Assert.That(run.Answer(old, BootAction.Retry), Is.False);
            Assert.That(run.Answer(run.Snapshot.Decision, BootAction.Retry), Is.False);
            Assert.That(run.Completed.IsCompleted, Is.False);

            static BootResult Failure() {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Bootstrapper .* Shared/42"));
                return BootResult.Failed(new BootFailure("Shared", "42", "Initialize", "Unavailable", "Shared service unavailable", new[] { BootAction.Retry }, group: "SharedRoot"));
            }
        }

        [Test] public void ReportUsesOneElapsedAxisForOverlappingAndQueuedWork() {
            var gate = new TaskCompletionSource<BootResult>();
            var first = new FakeStep { execute = (_, _) => gate.Task };
            var second = new OtherStep { execute = (_, _) => gate.Task };
            second.settings.Background = true;
            using var run = new BootHarness(new FakeWindow(), first, second);
            run.Start(); run.Tick(1); run.Tick(3);
            var report = run.Report;
            Assert.That(report.ElapsedSeconds, Is.EqualTo(4));
            Assert.That(report.Attempts.All(x => x.HasStarted), Is.True);
            Assert.That(report.Attempts.Select(x => x.Started), Is.EqualTo(new[] { 1d, 1d }));
            Assert.That(report.Attempts.All(x => x.Name != null && x.ActiveSeconds is 3), Is.True);
            Assert.That(report.Attempts.Count(x => x.Background), Is.EqualTo(1));
            gate.SetResult(BootResult.Succeeded()); run.Tick(2);
            Assert.That(run.Report.Attempts.Select(x => x.Ended), Is.EqualTo(new[] { 6d, 6d }));
            Assert.That(report.Attempts.All(x => x.Result == null), Is.True, "Published reports must stay immutable.");
            run.Tick(10);
            Assert.That(run.Report.ElapsedSeconds, Is.EqualTo(6), "A finished run keeps its time axis.");
        }

        [Test] public void SettingsNavigationExpandsTheRequestedStepAndTargetsItsField() {
            var provider = new BootSettingsProvider();
            provider.OnActivate("", null);
            try {
                var node = BootPlan.Catalog().nodes.Single(x => ReferenceEquals(x.step, SceneSdk.Boot.Load));
                SessionState.SetBool("Bootstrapper.Step." + node.id, false);
                provider.ShowIssue(new BootValidationIssue { Step = node.id, Field = "Weight" });
                Assert.That(SessionState.GetBool("Bootstrapper.Step." + node.id, false), Is.True);
                Assert.That(typeof(BootSettingsProvider).GetField("focus", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(provider), Is.EqualTo(node.id + ".Weight"));
                Assert.That(typeof(BootSettingsProvider).GetField("navigate", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(provider), Is.True);
            } finally { provider.OnDeactivate(); }
        }

    }
}