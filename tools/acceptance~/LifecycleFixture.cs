using System.Threading;
using System.Threading.Tasks;
using RiseOn.Bootstrapper;
using UnityEngine;

public static class LifecycleSdk {
    public static LifecycleStep Boot { get; } = new();
}

public enum LifecycleStage { Initialize }

public class LifecycleStep : BootStep {
    private readonly BootStepSettings settings = Create();
    public static int Runs;
    public static bool ConstructedBeforeExecution;
    public static bool HoldForCancellation;
    public static Task EarlyCompletion;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void CaptureCompletion() { EarlyCompletion = BootSdk.Completed; }
    public override BootStepSettings Settings => settings;
    public override Object SettingsOwner => null;
    public override void Declare(BootDeclaration declaration) { declaration.Stages<LifecycleStage>(); if (HoldForCancellation) declaration.Requires(SceneSdk.Boot.Load); }
    public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
        Runs++;
        ConstructedBeforeExecution = LifecycleWindow.Instances > 0;
        context.Begin(LifecycleStage.Initialize); context.Progress(.5f);
        while (HoldForCancellation) await context.NextFrame(token);
        await context.NextFrame(token);
        return BootResult.Succeeded();
    }
    private static BootStepSettings Create() {
        var settings = new BootStepSettings();
        settings.Stages.Add(new("Initialize", "Preparing fixture"));
        return settings;
    }
}

public class LifecycleWindow : IBootDecisionWindow {
    public static int Instances;
    public LifecycleWindow() { Instances++; }
    public Task<BootAction> ShowAsync(BootDecisionRequest request, CancellationToken token) { return new TaskCompletionSource<BootAction>().Task; }
}