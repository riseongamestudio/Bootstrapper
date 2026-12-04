using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiseOn.Bootstrapper {
    [Serializable]
    public sealed class BootStageSettings {
        [SerializeField] private string key;
        [SerializeField] private float weight = 1;
        [SerializeField] private List<string> text = new();
        public string Key { get => key; set => key = value; }
        public float Weight { get => weight; set => weight = value; }
        public List<string> Text => text;
        public BootStageSettings(string key, params string[] text) { this.key = key; this.text.AddRange(text); }
        internal BootStageSettings Copy() { return new(key, text.ToArray()) { weight = weight }; }
    }

    [Serializable]
    public sealed class BootStepSettings {
        [SerializeField] private bool enabled = true;
        [SerializeField] private bool background;
        [SerializeField] private float weight = 1;
        [SerializeField] private float slowSeconds = 10;
        [SerializeField] private bool showBackgroundErrors = true;
        [SerializeField] private List<string> after = new();
        [SerializeField] private List<BootStageSettings> stages = new();
        [SerializeField] private List<BootAction> actions = new() { BootAction.Retry };
        [SerializeField] private string retryText = "Retry";
        [SerializeField] private string continueText = "Continue";
        [SerializeField] private string skipText = "Skip";
        [SerializeField] private string failureTitle = "Startup failed";
        [SerializeField] private string failureMessage = "We couldn't finish starting the game.";
        [SerializeField] private string waitingText = "Waiting for your response";
        public bool Enabled { get => enabled; set => enabled = value; }
        public bool Background { get => background; set => background = value; }
        public float Weight { get => weight; set => weight = value; }
        public float SlowSeconds { get => slowSeconds; set => slowSeconds = value; }
        public bool ShowBackgroundErrors { get => showBackgroundErrors; set => showBackgroundErrors = value; }
        internal List<string> After => after;
        public List<BootStageSettings> Stages => stages;
        public List<BootAction> Actions => actions;
        public string RetryText { get => retryText; set => retryText = value; }
        public string ContinueText { get => continueText; set => continueText = value; }
        public string SkipText { get => skipText; set => skipText = value; }
        public string FailureTitle { get => failureTitle; set => failureTitle = value; }
        public string FailureMessage { get => failureMessage; set => failureMessage = value; }
        public string WaitingText { get => waitingText; set => waitingText = value; }
        internal string Label(BootAction action) { return action switch { BootAction.Retry => retryText, BootAction.Continue => continueText, BootAction.Skip => skipText, _ => "" }; }
        internal BootStepSettings Copy() {
            var copy = new BootStepSettings { enabled = enabled, background = background, weight = weight, slowSeconds = slowSeconds, showBackgroundErrors = showBackgroundErrors, retryText = retryText, continueText = continueText, skipText = skipText };
            copy.after = new(after); copy.stages = stages.Select(x => x.Copy()).ToList(); copy.actions = new(actions);
            copy.failureTitle = failureTitle; copy.failureMessage = failureMessage; copy.waitingText = waitingText;
            return copy;
        }
    }

    internal sealed class BootSettings : ScriptableObject {
        internal const string ResourcePath = "RiseOnBootstrapperSettings";
        private static BootSettings current;
        private static BootSettings frozen;
        [SerializeField] internal BootDecisionView decisionViewPrefab;
        [SerializeField] internal GameObject loadingViewPrefab;
        [SerializeField] internal int decisionSortingOrder = 32760;
        [SerializeField] internal int loadingSortingOrder = 10000;
        [SerializeField] internal string loadingScene;
        [SerializeField] internal string firstScene;
        [SerializeField] internal BootStepSettings load = Stage("Load", "Loading scene");
        [SerializeField] internal BootStepSettings activate = Stage("Activate", "Opening scene");
        [SerializeField] internal BootStepSettings addressables = Stage("Initialize", "Preparing content");
        [SerializeField] internal BootStepSettings warmup = Warmup();
        [SerializeField] internal List<ShaderVariantCollection> shaders = new();
        internal static BootSettings Current {
            get {
                if (current != null) return current;
                current = Resources.Load<BootSettings>(ResourcePath);
                if (current == null) { current = CreateInstance<BootSettings>(); current.hideFlags = HideFlags.DontSave; }
                return current;
            }
        }
        internal static BootSettings Session => frozen != null ? frozen : Current;
        internal static void Clear() {
            if (frozen != null) Destroy(frozen);
            frozen = null;
            if (current != null && (current.hideFlags & HideFlags.DontSave) is not 0) Destroy(current);
            current = null;
        }
        internal static void Freeze() {
            frozen = Instantiate(Current); frozen.name = ResourcePath; frozen.hideFlags = HideFlags.DontSave;
        }
        internal static BootStepSettings Stage(string key, string text) {
            var settings = new BootStepSettings(); settings.Stages.Add(new(key, text)); return settings;
        }
        private static BootStepSettings Warmup() { var settings = Stage("Warmup", "Preparing shaders"); settings.Enabled = false; return settings; }
    }
}