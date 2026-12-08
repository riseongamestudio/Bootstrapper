using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

namespace RiseOn.Bootstrapper.Editor {
    [InitializeOnLoad]
    internal static class BootEditorSetup {
        static BootEditorSetup() {
            BootSdk.simulations = Simulations;
            BootSdk.editorSceneGuid = () => SessionState.GetString("RiseOn.Bootstrapper.InitialSceneGuid", "");
            EditorApplication.pauseStateChanged += state => BootSdk.SetPaused(state is PauseState.Paused);
            EditorApplication.playModeStateChanged += state => {
                if (state is PlayModeStateChange.ExitingEditMode) {
                    SessionState.SetString("RiseOn.Bootstrapper.InitialSceneGuid", InitialSceneGuid());
                    if (BootSdk.testMarker?.Invoke() is true) return;
                    var errors = BootValidator.Errors().ToArray();
                    if (errors.Length > 0) {
                        foreach (var error in errors) Debug.LogError("Bootstrapper configuration: " + error);
                        EditorApplication.isPlaying = false;
                        return;
                    }
                }
                if (state is PlayModeStateChange.ExitingPlayMode) BootSdk.Stop();
            };
        }
        internal static string InitialSceneGuid() {
            var startScene = UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene;
            var path = startScene != null ? AssetDatabase.GetAssetPath(startScene) : UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            return AssetDatabase.AssetPathToGUID(path);
        }
        private static Dictionary<string, (int, double)> Simulations() {
            return BootCatalog.editor.Keys.ToDictionary(x => x, x => (EditorPrefs.GetInt("RiseOn.Bootstrapper.Simulation." + x), 10d));
        }
        [MenuItem("Assets/Create/RiseOn/Boot Step", false, 100)]
        private static void CreateStep() {
            const string source = "Packages/com.riseon.bootstrapper/Editor/Templates/BootStepTemplate.cs.txt";
            if (!File.Exists(source)) throw new InvalidOperationException("The Bootstrapper step template is missing.");
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(0, ScriptableObject.CreateInstance<CreateBootStepAction>(), "StartupStep.cs", EditorGUIUtility.IconContent("cs Script Icon").image as Texture2D, source);
        }
    }

    internal sealed class CreateBootStepAction : EndNameEditAction {
        public override void Action(int instanceId, string pathName, string resourceFile) {
            var name = Path.GetFileNameWithoutExtension(pathName);
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$")) throw new ArgumentException("Choose a valid C# class name.");
            var settingsPath = Path.Combine(Path.GetDirectoryName(pathName), name + "Settings.cs");
            var settingsTemplate = Path.Combine(Path.GetDirectoryName(resourceFile), "BootStepSettingsTemplate.cs.txt");
            if (File.Exists(pathName) || File.Exists(settingsPath)) throw new IOException("A step or settings script with this name already exists.");
            var step = Encode(File.ReadAllText(resourceFile).Replace("#SCRIPTNAME#", name));
            var settings = Encode(File.ReadAllText(settingsTemplate).Replace("#SCRIPTNAME#", name));
            File.WriteAllBytes(settingsPath, settings);
            File.WriteAllBytes(pathName, step);
            AssetDatabase.Refresh();

            static byte[] Encode(string content) {
                return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(content.TrimEnd('\r', '\n').Replace("\r\n", "\n").Replace("\n", "\r\n"))).ToArray();
            }
        }
    }
}