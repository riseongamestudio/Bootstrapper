#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrapper.Testing;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiseOn.Bootstrapper.Tests {
    [PrebuildSetup("RiseOn.Bootstrapper.Testing.BootTestSetup")]
    public class BootOverlayRevisionTests {
        internal enum Stage { Run }
        internal class FirstStep : BootStep {
            private readonly BootStepSettings settings = new();
            internal Task<BootResult> result;
            internal int runs;
            internal FirstStep() { settings.Stages.Add(new("Run", "Starting")); }
            public override BootStepSettings Settings => settings;
            public override Object SettingsOwner => null;
            public override bool CanRetry => true;
            public override void Declare(BootDeclaration declaration) { declaration.Stages<Stage>(); }
            public override Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) { runs++; return result; }
        }
        internal class SecondStep : FirstStep { }
        internal class Window : IBootDecisionWindow {
            public Task<BootAction> ShowAsync(BootDecisionRequest request, CancellationToken token) { return BootEditorOverlay.Show(request, token); }
        }

        [UnityTest] public IEnumerator GroupRevisionKeepsReplacementOverlayInputAlive() { return CheckGroup(false); }
        [UnityTest] public IEnumerator GroupRevisionPreservesSceneOwnedInput() { return CheckGroup(true); }

        [UnityTest] public IEnumerator CancellationDuringClickDoesNotReleaseReplacementInput() {
            Assert.That(EventSystem.current, Is.Null);
            using var old = new CancellationTokenSource();
            using var replacement = new CancellationTokenSource();
            var task = BootEditorOverlay.Show(Request(), old.Token);
            for (var i = 0; i < 3; i++) yield return null;
            Submit();
            old.Cancel();
            var next = BootEditorOverlay.Show(Request(), replacement.Token);
            for (var i = 0; i < 4; i++) yield return null;
            Assert.That(task.IsCanceled, Is.True);
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Submit();
            var deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!next.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(next.IsCompletedSuccessfully, Is.True);
            replacement.Cancel();
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(EventSystem.current, Is.Null);
            Assert.That(GameObject.Find("Bootstrapper dialog input"), Is.Null);
        }

        [UnityTearDown] public IEnumerator Cleanup() {
            // Let cancellation callbacks run before removing a failed test's objects.
            yield return null;
            foreach (var root in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Where(x => x.name is "Bootstrapper Native dialog (Editor)" or "Bootstrapper dialog input" or "Scene dialog input")) Object.Destroy(root);
            yield return null;
        }

        private static IEnumerator CheckGroup(bool sceneInput) {
            Assert.That(EventSystem.current, Is.Null, "Start without a preexisting EventSystem.");
            var scene = sceneInput ? (BootEditorOverlay.createInput?.Invoke() ?? new GameObject("Scene dialog input", typeof(EventSystem), typeof(StandaloneInputModule))) : null;
            if (scene != null) scene.name = "Scene dialog input";
            BootCatalog.RegisterStages(new[] { Stage.Run }, new[] { "Run" });
            var failure = BootResult.Failed(new BootFailure("OverlayTest", "Shared", "Run", "Unavailable", "Try again", new[] { BootAction.Retry }, group: "SharedRoot"));
            var gate = new TaskCompletionSource<BootResult>();
            var first = new FirstStep { result = Task.FromResult(failure) };
            var second = new SecondStep { result = gate.Task };
            using var run = new BootHarness(new Window(), first, second);
            run.Start(); run.Tick();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Bootstrapper .* OverlayTest/Shared"));
            run.Tick();
            for (var i = 0; i < 3; i++) yield return null;
            var old = run.Snapshot.Decision;
            var input = EventSystem.current;
            Assert.That(input, Is.Not.Null);
            gate.SetResult(failure);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Bootstrapper .* OverlayTest/Shared"));
            run.Tick();
            Assert.That(run.Snapshot.Decision.Revision, Is.GreaterThan(old.Revision));
            Assert.That(run.Snapshot.Decision.AffectedSteps.Count, Is.EqualTo(2));
            Assert.That(run.Answer(old, BootAction.Retry), Is.False);
            for (var i = 0; i < 4; i++) yield return null;
            Assert.That(Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(x => x.name is "Bootstrapper Native dialog (Editor)"), Is.EqualTo(1));
            Assert.That(EventSystem.current, Is.SameAs(input), "Replacement must retain the input it borrowed.");
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            first.result = second.result = Task.FromResult(BootResult.Succeeded());
            Submit();
            var deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!run.Completed.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) { run.Tick(); yield return null; }
            Assert.That(run.Completed.IsCompletedSuccessfully, Is.True, "The replacement dialog must recover both roots through UI input.");
            Assert.That(first.runs, Is.EqualTo(2));
            Assert.That(second.runs, Is.EqualTo(2));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(GameObject.Find("Bootstrapper Native dialog (Editor)"), Is.Null);
            Assert.That(GameObject.Find("Bootstrapper dialog input"), Is.Null);
            Assert.That(EventSystem.current, sceneInput ? Is.SameAs(input) : Is.Null);
        }

        private static void Submit() {
            var input = EventSystem.current;
            Assert.That(input, Is.Not.Null);
            Assert.That(input.currentInputModule, Is.Not.Null);
#if ENABLE_INPUT_SYSTEM
            Assert.That(input.currentInputModule.GetType().Name, Is.EqualTo("InputSystemUIInputModule"));
#else
            Assert.That(input.currentInputModule, Is.TypeOf<StandaloneInputModule>());
#endif
            var root = GameObject.Find("Bootstrapper Native dialog (Editor)");
            var button = root.GetComponentInChildren<Button>();
            input.SetSelectedGameObject(button.gameObject);
            Assert.That(ExecuteEvents.Execute(input.currentSelectedGameObject, new BaseEventData(input), ExecuteEvents.submitHandler), Is.True);
        }

        private static BootDecisionRequest Request() {
            return new BootDecisionRequest { Session = 1, Attempt = 1, Failure = 1, Revision = 1, Step = "Fixture", Group = "Fixture", Title = "Startup error", Message = "Try again.", Choices = new[] { new BootDecisionChoice(BootAction.Retry, "Retry") } };
        }
    }
}
#endif