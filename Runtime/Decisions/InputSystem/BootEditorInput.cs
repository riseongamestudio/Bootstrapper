using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace RiseOn.Bootstrapper {
    internal static class BootEditorInput {
        [UnityEditor.InitializeOnLoadMethod]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Install() {
            BootEditorOverlay.createInput = Create;

            static GameObject Create() {
                var root = new GameObject("Bootstrapper dialog input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                root.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
                return root;
            }
        }
    }
}