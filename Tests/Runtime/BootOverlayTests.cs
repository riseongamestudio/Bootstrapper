#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiseOn.Bootstrapper.Tests {
    [PrebuildSetup("RiseOn.Bootstrapper.Testing.BootTestSetup")]
    public class BootOverlayTests {
        [UnityTest] public IEnumerator AndroidLight() { return Check(false, false); }
        [UnityTest] public IEnumerator AndroidDark() { return Check(false, true); }
        [UnityTest] public IEnumerator IOSLight() { return Check(true, false); }
        [UnityTest] public IEnumerator IOSDark() { return Check(true, true); }

        [UnityTest] public IEnumerator CancellationRemovesTheOverlayWithoutSelectingAnAction() {
            using var cancel = new CancellationTokenSource();
            var request = Request();
            var task = BootEditorOverlay.Show(request, cancel.Token);
            yield return null;
            cancel.Cancel();
            var deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!task.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            yield return null;
            Assert.That(task.IsCanceled, Is.True);
            Assert.That(GameObject.Find("Bootstrapper Native dialog (Editor)"), Is.Null);
        }

        private static IEnumerator Check(bool ios, bool dark) {
            using var cancel = new CancellationTokenSource();
            var oldScale = Time.timeScale;
            Time.timeScale = 0;
            try {
                var task = BootEditorOverlay.Show(Request(), cancel.Token, ios, dark);
                for (var i = 0; i < 3; i++) yield return null;
                var root = GameObject.Find("Bootstrapper Native dialog (Editor)");
                Assert.That(root, Is.Not.Null);
                Assert.That(root.GetComponent<Canvas>().sortingOrder, Is.EqualTo(32760));
#if ENABLE_INPUT_SYSTEM
                Assert.That(UnityEngine.EventSystems.EventSystem.current.GetComponents<UnityEngine.EventSystems.BaseInputModule>().Any(x => x.GetType().Name is "InputSystemUIInputModule"), Is.True);
#endif
                var card = root.transform.Find(ios ? "iOS Alert" : "Android Alert");
                Assert.That(card, Is.Not.Null);
                Assert.That(card.GetComponent<Image>().color, Is.EqualTo(dark ? new Color(.16f, .16f, .17f) : Color.white));
                Canvas.ForceUpdateCanvases();
                Assert.That(((RectTransform)card).rect.width, Is.EqualTo(ios ? 280 : 320));
                var buttons = root.GetComponentsInChildren<Button>();
                Assert.That(buttons.Length, Is.EqualTo(1));
                Assert.That(buttons[0].GetComponent<Text>().text, Is.EqualTo("Retry"));
                buttons[0].onClick.Invoke(); buttons[0].onClick.Invoke();
                var deadline = Time.realtimeSinceStartupAsDouble + 5;
                while (!task.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(task.IsCompletedSuccessfully, Is.True);
                Assert.That(task.Result, Is.EqualTo(BootAction.Retry));
                yield return null;
                Assert.That(GameObject.Find("Bootstrapper Native dialog (Editor)"), Is.Null);
            } finally { cancel.Cancel(); Time.timeScale = oldScale; }
        }

        private static BootDecisionRequest Request() {
            return new BootDecisionRequest { Session = 1, Attempt = 1, Failure = 1, Revision = 1, Step = "Fixture", Group = "Fixture", Title = "Startup error", Message = "Check your connection and try again.", Choices = new[] { new BootDecisionChoice(BootAction.Retry, "Retry") } };
        }
    }
}
#endif