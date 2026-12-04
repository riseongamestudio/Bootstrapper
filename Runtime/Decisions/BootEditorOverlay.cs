#if UNITY_EDITOR
using System;
using System.Threading;
using System.Threading.Tasks;
using LitMotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RiseOn.Bootstrapper {
    internal static class BootEditorOverlay {
        internal const int SortingOrder = 32760;
        internal static Func<GameObject> createInput;
        private sealed class DialogInput {
            internal GameObject root;
            internal int users;
        }
        private static DialogInput input;
        internal static Task<BootAction> Show(BootDecisionRequest request, CancellationToken token) {
            return Show(request, token, EditorUserBuildSettings.activeBuildTarget is BuildTarget.iOS, EditorPrefs.GetBool("RiseOn.Bootstrapper.DarkDialogs", EditorGUIUtility.isProSkin));
        }
        internal static Task<BootAction> Show(BootDecisionRequest request, CancellationToken token, bool ios, bool dark) {
            var unityThread = SynchronizationContext.Current ?? throw new InvalidOperationException("Show a Boot decision on the Unity thread.");
            var ready = new TaskCompletionSource<BootAction>(TaskCreationOptions.RunContinuationsAsynchronously);
            var root = new GameObject("Bootstrapper Native dialog (Editor)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            UnityEngine.Object.DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = SortingOrder;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new(390, 844); scaler.matchWidthOrHeight = .5f;
            var group = root.GetComponent<CanvasGroup>(); group.alpha = 0;
            var dim = root.AddComponent<Image>(); dim.color = new(0, 0, 0, .4f);
            var ink = dark ? Color.white : new Color(.1f, .1f, .1f);
            var card = new GameObject(ios ? "iOS Alert" : "Android Alert", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            card.transform.SetParent(root.transform, false);
            var rect = (RectTransform)card.transform; rect.anchorMin = rect.anchorMax = new(.5f, .5f); rect.sizeDelta = new(ios ? 280 : 320, 0);
            card.GetComponent<Image>().color = dark ? new(.16f, .16f, .17f) : Color.white;
            var layout = card.GetComponent<VerticalLayoutGroup>(); layout.padding = new(24, 24, 20, 16); layout.spacing = 12; layout.childControlHeight = true; layout.childForceExpandHeight = false;
            card.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(card.transform, request.Title, 20, ink, ios);
            Label(card.transform, request.Message, 16, ink, ios);
            Action releaseInput = null;
            var picked = false;
            MotionHandle fadeIn = default, fadeOut = default;
            foreach (var choice in request.Choices) {
                var label = Label(card.transform, choice.Label, 16, new(.1f, .5f, 1), ios);
                var button = label.gameObject.AddComponent<Button>();
                label.raycastTarget = true;
                button.onClick.AddListener(() => {
                    if (picked || token.IsCancellationRequested) return;
                    picked = true; group.blocksRaycasts = true; group.interactable = false;
                    if (fadeIn.IsActive()) fadeIn.Cancel();
                    fadeOut = LMotion.Create(group.alpha, 0, .2f).WithScheduler(MotionScheduler.UpdateIgnoreTimeScale).WithOnComplete(() => {
                        UnityEngine.Object.Destroy(root);
                        releaseInput?.Invoke();
                        ready.TrySetResult(choice.Action);
                    }).Bind(value => { if (group != null) group.alpha = value; });
                });
            }
            try { releaseInput = AcquireInput(); }
            catch { UnityEngine.Object.Destroy(root); throw; }
            var registration = token.Register(() => unityThread.Post(_ => {
                if (fadeIn.IsActive()) fadeIn.Cancel();
                if (fadeOut.IsActive()) fadeOut.Cancel();
                if (root != null) UnityEngine.Object.Destroy(root);
                releaseInput?.Invoke();
                ready.TrySetCanceled();
            }, null));
            _ = ready.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);
            fadeIn = LMotion.Create(0, 1, .2f).WithScheduler(MotionScheduler.UpdateIgnoreTimeScale).Bind(value => { if (group != null) group.alpha = value; });
            return ready.Task;

            static Action AcquireInput() {
                if (EventSystem.current != null && (input == null || input.root != EventSystem.current.gameObject)) return null;
                if (input == null || input.root == null) {
                    var events = createInput != null ? createInput() : new GameObject("Bootstrapper dialog input", typeof(EventSystem), typeof(StandaloneInputModule));
                    if (events == null) throw new InvalidOperationException("The Editor dialog input factory returned no EventSystem.");
                    UnityEngine.Object.DontDestroyOnLoad(events);
                    input = new DialogInput { root = events };
                }
                var lease = input;
                lease.users++;
                var released = false;
                return () => {
                    if (released) return;
                    released = true;
                    if (--lease.users is not 0) return;
                    if (ReferenceEquals(input, lease)) input = null;
                    if (lease.root == null) return;
                    // Destroy is deferred; prevent a later dialog from borrowing retired input.
                    lease.root.SetActive(false);
                    UnityEngine.Object.Destroy(lease.root);
                };
            }

            static Text Label(Transform parent, string value, int size, Color color, bool centered) {
                var label = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(LayoutElement)).GetComponent<Text>();
                label.transform.SetParent(parent, false); label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = size; label.text = value; label.color = color; label.raycastTarget = false;
                label.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                label.GetComponent<LayoutElement>().minHeight = 36;
                return label;
            }
        }
    }
}
#endif