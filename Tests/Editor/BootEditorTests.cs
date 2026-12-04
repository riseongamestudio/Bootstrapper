using System.Linq;
using NUnit.Framework;
using RiseOn.Bootstrapper.Editor;
using RiseOn.Bootstrapper.Testing;
using UnityEditor;
using UnityEngine.TestTools;

namespace RiseOn.Bootstrapper.Tests {
    [PrebuildSetup(typeof(BootTestSetup))]
    public class BootEditorTests {
        [Test] public void GeneratedProductionCatalogContainsSharedStepsAcrossAssemblies() {
            var plan = BootPlan.Catalog();
            Assert.That(plan.nodes.Any(x => ReferenceEquals(x.step, SceneSdk.Boot.Load)), Is.True);
            Assert.That(plan.nodes.Any(x => ReferenceEquals(x.step, SceneSdk.Boot.Activate)), Is.True);
            Assert.That(plan.nodes.Any(x => ReferenceEquals(x.step, ShaderSdk.Boot)), Is.True);
            Assert.That(BootCatalog.native, Is.Not.Null);
        }

        [TestCase(false)] [TestCase(true)]
        public void LoadingSceneMustBeEnabledAndFirst(bool disabled) {
            var settings = BootSettings.Current;
            var previousLoading = settings.loadingScene; var previousFirst = settings.firstScene;
            var previousScenes = EditorBuildSettings.scenes;
            try {
                settings.loadingScene = "Assets/BootValidatorMissingScene.unity";
                settings.firstScene = "Assets/BootValidatorGameplay.unity";
                EditorBuildSettings.scenes = disabled
                    ? new[] { new EditorBuildSettingsScene(settings.loadingScene, false), new EditorBuildSettingsScene(settings.firstScene, true) }
                    : new[] { new EditorBuildSettingsScene(settings.firstScene, true), new EditorBuildSettingsScene(settings.loadingScene, true) };
                Assert.That(BootValidator.ConfigurationErrors().Any(x => x.Contains("first enabled scene")), Is.True);
                Assert.That(BootValidator.ConfigurationErrors().Any(x => x.Contains("loading scene is missing")), Is.True);
            } finally {
                settings.loadingScene = previousLoading; settings.firstScene = previousFirst;
                EditorBuildSettings.scenes = previousScenes;
            }
        }

        [Test] public void LoadingPrefabCannotAddInteractiveUGUIControls() {
            var settings = BootSettings.Current;
            var previous = settings.loadingViewPrefab;
            var root = new UnityEngine.GameObject("Passive loading fixture", typeof(UnityEngine.Canvas), typeof(BootLoadingView));
            var path = AssetDatabase.GenerateUniqueAssetPath("Assets/BootLoadingValidation.prefab");
            try {
                new UnityEngine.GameObject("Action", typeof(UnityEngine.RectTransform), typeof(UnityEngine.UI.Button)).transform.SetParent(root.transform);
                settings.loadingViewPrefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Assert.That(BootValidator.ConfigurationIssues().Any(x => x.Field == nameof(BootSettings.loadingViewPrefab) && x.Message.Contains("passive")), Is.True);
            } finally {
                settings.loadingViewPrefab = previous;
                UnityEngine.Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test] public void GameWithoutLoadingSceneIsValid() {
            var settings = BootSettings.Current;
            var previous = settings.loadingScene;
            var previousView = settings.loadingViewPrefab;
            try {
                settings.loadingScene = "";
                settings.loadingViewPrefab = null;
                Assert.That(BootValidator.ConfigurationErrors().Any(x => x.Contains("scene")), Is.False);
            } finally { settings.loadingScene = previous; settings.loadingViewPrefab = previousView; }
        }

        [Test] public void TestBuildMarkerDoesNotConstructTheRealAppPlan() {
            var previous = BootSdk.testMarker;
            var calls = 0;
            const string Id = "IsolatedTest:ThrowingOwner";
            BootCatalog.editor.Add(Id, new BootCatalog.Entry { id = Id, factory = () => { calls++; throw new System.InvalidOperationException("Real SDK settings must not be read in an isolated test build."); } });
            try {
                BootSdk.testMarker = () => true;
                new BootValidator().OnPreprocessBuild(null);
                Assert.That(calls, Is.Zero);
            } finally { BootSdk.testMarker = previous; BootCatalog.editor.Remove(Id); }
        }

        [Test] public void FrozenRunSettingsLeaveTheOwnerAssetEditable() {
            var owner = BootSettings.Current;
            var path = owner.firstScene;
            owner.firstScene = "Assets/FrozenFixture.unity";
            BootSettings.Freeze();
            var frozen = BootSettings.Session;
            try {
                owner.firstScene = "Assets/ChangedForNextRun.unity";
                Assert.That(BootSettings.Current, Is.SameAs(owner));
                Assert.That(BootSettings.Session, Is.SameAs(frozen));
                Assert.That(frozen.firstScene, Is.EqualTo("Assets/FrozenFixture.unity"));
                Assert.That(frozen, Is.Not.SameAs(owner));
            } finally { owner.firstScene = path; UnityEngine.Object.DestroyImmediate(frozen); }
        }
    }
}