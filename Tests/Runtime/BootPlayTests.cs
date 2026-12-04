using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RiseOn.Bootstrapper.Tests {
    [PrebuildSetup("RiseOn.Bootstrapper.Testing.BootTestSetup")]
    public class BootPlayTests {
        [UnityTest] public IEnumerator TestMarkerPreventsAutomaticAppSession() {
            yield return null;
            Assert.That(BootSdk.Snapshot, Is.Null);
            Assert.That(BootSdk.LoopCount(), Is.Zero);
            var scene = SceneManager.CreateScene("Boot test additive scene");
            yield return null; Assert.That(BootSdk.Snapshot, Is.Null);
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}