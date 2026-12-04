using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Bootstrapper {
    public static class ShaderSdk {
        public static WarmupStep Boot { get; } = new();
        public enum Stage { Warmup }
        public class WarmupStep : BootStep {
            public override BootStepSettings Settings => BootSettings.Current.warmup;
            public override Object SettingsOwner => BootSettings.Current;
            public override string Name => "Warmup shaders";
            public override string Lane => "HeavyLocal";
            public override void Declare(BootDeclaration declaration) { declaration.Stages<Stage>(); }
            public override IEnumerable<string> Validate() {
                if (Settings.Enabled && BootSettings.Current.shaders.Count is 0) yield return "Choose at least one shader variant collection.";
                if (BootSettings.Current.shaders.Exists(x => x == null)) yield return "A shader variant collection is missing.";
            }
            public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
                context.Begin(Stage.Warmup);
                var collections = BootSettings.Session.shaders.ToArray();
                for (var i = 0; i < collections.Length; i++) {
                    token.ThrowIfCancellationRequested(); collections[i].WarmUp(); context.Progress((i + 1f) / collections.Length); await context.NextFrame(token);
                }
                return BootResult.Succeeded();
            }
        }
    }
}