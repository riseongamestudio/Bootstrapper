using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.LowLevel;

namespace RiseOn.Bootstrapper {
    public static class BootSdk {
        private struct Loop { }
        private static BootSession session;
        private static long serial;
        private static bool testing;
        private static TaskCompletionSource<bool> completion = NewCompletion();
        public static BootSnapshot Snapshot => session?.Snapshot;
        public static Task Completed => completion.Task;
        public static BootReport Report => session?.Report;
        internal static Func<bool> testMarker;
        internal static Func<System.Collections.Generic.Dictionary<string, (int Mode, double Delay)>> simulations;
        internal static BootSession Session => session;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() {
            session?.Dispose(); session = null;
            completion.TrySetCanceled(); completion = NewCompletion();
            SetLoop(false);
            BootCatalog.Reset(); BootSettings.Clear();
            testing = testMarker?.Invoke() ?? Resources.Load<TextAsset>("RiseOnBootstrapperTestRun") != null;
            Application.quitting -= Stop;
            Application.quitting += Stop;
            Application.focusChanged -= Focus;
            Application.focusChanged += Focus;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Prepare() {
            if (testing) return;
            BootSettings.Freeze();
            var entries = new System.Collections.Generic.List<(string, BootStep)>();
            foreach (var entry in BootCatalog.runtime.Values) {
                try { entries.Add((entry.id, entry.factory() ?? throw new InvalidOperationException("Factory returned null."))); }
                catch (Exception exception) { BootCatalog.errors.Add(entry.id + ": step construction failed (" + exception.GetType().Name + ")."); }
            }
            var plan = new BootPlan(entries);
            plan.errors.AddRange(BootCatalog.errors);
            IBootDecisionWindow window = null;
            var settings = BootSettings.Session;
            try {
                if (!string.IsNullOrEmpty(settings.window)) {
                    if (!BootCatalog.windows.TryGetValue(settings.window, out var factory)) plan.errors.Add("The selected decision window is missing.");
                    else window = factory();
                } else window = BootCatalog.native?.Invoke();
            } catch (Exception exception) {
                Debug.LogError($"Bootstrapper decision window construction failed: {exception.GetType().Name}. Native will be used.");
            }
            session = new BootSession(++serial, plan, window, () => BootCatalog.native?.Invoke() ?? throw new InvalidOperationException("Native decision window is unavailable."), simulations: simulations?.Invoke(), completion: completion);
            foreach (var error in plan.errors) Debug.LogError("Bootstrapper configuration: " + error);
            SetLoop(true);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start() { session?.Start(); }
        private static void Tick() {
            if (session == null) return;
            session.Tick();
        }
        private static void Focus(bool focused) {
            if (!Application.isEditor) SetPaused(!focused);
        }
        internal static void SetPaused(bool paused) { if (session != null) session.Paused = paused; }
        internal static void Stop() { session?.Dispose(); SetLoop(false); }
        private static TaskCompletionSource<bool> NewCompletion() { return new(TaskCreationOptions.RunContinuationsAsynchronously); }
        internal static int LoopCount() { return Count(PlayerLoop.GetCurrentPlayerLoop());
            static int Count(PlayerLoopSystem loop) { return (loop.type == typeof(Loop) ? 1 : 0) + (loop.subSystemList?.Sum(Count) ?? 0); }
        }
        private static void SetLoop(bool install) {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Remove(ref loop);
            if (install) {
                var children = loop.subSystemList.ToList();
                children.Add(new PlayerLoopSystem { type = typeof(Loop), updateDelegate = Tick });
                loop.subSystemList = children.ToArray();
            }
            PlayerLoop.SetPlayerLoop(loop);
            static void Remove(ref PlayerLoopSystem loop) {
                if (loop.subSystemList == null) return;
                var children = loop.subSystemList.Where(x => x.type != typeof(Loop)).ToArray();
                for (var i = 0; i < children.Length; i++) Remove(ref children[i]);
                loop.subSystemList = children;
            }
        }
    }
}