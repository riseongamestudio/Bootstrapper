using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using RiseOn.Bootstrapper.Generator;

internal static class Program {
    private const string Contracts = @"
namespace UnityEngine {
    public enum RuntimeInitializeLoadType { AfterAssembliesLoaded }
    public class RuntimeInitializeOnLoadMethodAttribute : System.Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {} }
}
namespace UnityEngine.Scripting { public class AlwaysLinkAssemblyAttribute : System.Attribute {} }
namespace UnityEditor { public class InitializeOnLoadMethodAttribute : System.Attribute {} }
namespace RiseOn.Bootstrapper {
    public abstract class BootStep {}
    public interface IBootDecisionWindow {}
    public class BootDeclaration { public void Stages<T>() where T : struct, System.Enum {} }
    public static class BootCatalog {
        public static System.Func<BootStep> Last;
        public static void Register(string id, System.Func<BootStep> factory, bool editor) { Last = factory; }
        public static void RegisterStages<T>(T[] values, string[] names) where T : struct, System.Enum {}
    }
}
namespace RiseOn.Bootstrapper.Editor {
    public interface IBootStepEditor {}
    public static class BootEditorCatalog { public static void Register(IBootStepEditor editor) {} }
}
";

    private static int Main() {
        try { return Run(); }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static int Run() {
        var count = 0;
        Check(ref count, "static SDK identity", "public static class Sdk { public static Step Boot {get;} = new Step(); } public class Step : RiseOn.Bootstrapper.BootStep {}", null, "() => global::Sdk.Boot");
        Check(ref count, "base-typed SDK identity", "public static class Sdk { private static readonly Step boot = new Step(); public static RiseOn.Bootstrapper.BootStep Boot => boot; } public class Step : RiseOn.Bootstrapper.BootStep {}", null, "() => global::Sdk.Boot");
        Check(ref count, "base-typed block getter identity", "public static class Sdk { private static readonly Step boot = new Step(); public static RiseOn.Bootstrapper.BootStep Boot { get { return boot; } } } public class Step : RiseOn.Bootstrapper.BootStep {}", null, "() => global::Sdk.Boot");
        Check(ref count, "base-typed field identity", "public static class Sdk { public static readonly RiseOn.Bootstrapper.BootStep Boot = new Step(); } public class Step : RiseOn.Bootstrapper.BootStep {}", null, "() => global::Sdk.Boot");
        Check(ref count, "type aliases preserve boot semantics", "using StepBase = RiseOn.Bootstrapper.BootStep; using Declaration = RiseOn.Bootstrapper.BootDeclaration; public sealed class Step : StepBase {} public enum Phase { Start, End } public class Setup { public void Add(Declaration declaration) { declaration.Stages<Phase>(); } }", null, "RegisterStages(new global::Phase[]");
        Check(ref count, "internal storage and public facade are one object", "public static class Sdk { internal static readonly Step boot = new Step(); public static RiseOn.Bootstrapper.BootStep Boot => boot; } public class Step : RiseOn.Bootstrapper.BootStep {}", null, "() => global::Sdk.Boot");
        Check(ref count, "different base-typed objects remain ambiguous", "public static class Sdk { private static readonly Step a = new Step(), b = new Step(); public static RiseOn.Bootstrapper.BootStep A => a; public static RiseOn.Bootstrapper.BootStep B => b; } public class Step : RiseOn.Bootstrapper.BootStep {}", "BOOT001");
        Check(ref count, "constructor instance cached", "internal class Step : RiseOn.Bootstrapper.BootStep {}", null, "private static global::Step instance0");
        Check(ref count, "prefab views are not constructed by the catalog", "public class Window : RiseOn.Bootstrapper.IBootDecisionWindow { private Window(int value) {} } public class Step : RiseOn.Bootstrapper.BootStep {}", null, "BootCatalog.Register(");
        Check(ref count, "Editor extension", "public class View : RiseOn.Bootstrapper.Editor.IBootStepEditor {}", null, "BootEditorCatalog.Register((instance0 ??=");
        Check(ref count, "private nested type", "public class Sdk { private class Step : RiseOn.Bootstrapper.BootStep {} }", "BOOT001");
        Check(ref count, "generic type", "public class Step<T> : RiseOn.Bootstrapper.BootStep {}", "BOOT001");
        Check(ref count, "missing constructor", "public class Step : RiseOn.Bootstrapper.BootStep { public Step(int value) {} }", "BOOT001");
        Check(ref count, "ambiguous objects", "public static class Sdk { public static Step A = new Step(); public static Step B = new Step(); } public class Step : RiseOn.Bootstrapper.BootStep {}", "BOOT001");
        Check(ref count, "stage metadata", "public enum Stage { Begin, End } public class Work { public void Declare(RiseOn.Bootstrapper.BootDeclaration d) { d.Stages<Stage>(); } }", null, "RegisterStages(new global::Stage[]");
        Check(ref count, "empty stage enum", "public enum Stage {} public class Work { public void Declare(RiseOn.Bootstrapper.BootDeclaration d) { d.Stages<Stage>(); } }", "BOOT001");
        Check(ref count, "NUnit reference preserves production hooks", "public class Step : RiseOn.Bootstrapper.BootStep {}", null, "private static void Runtime()", "nunit.framework");
        Check(ref count, "test assembly excludes production hooks", "public class Step : RiseOn.Bootstrapper.BootStep {}", null, "RegisterTests()", "UnityEngine.TestRunner");
        Check(ref count, "registration defers throwing constructors", "public class Step : RiseOn.Bootstrapper.BootStep { public Step() { throw new System.InvalidOperationException(\"Deferred constructor\"); } }", null, "() => (instance0 ??=", deferred: true);
        Console.WriteLine("Generator checks passed: " + count);
        return 0;

        static void Check(ref int count, string name, string code, string diagnostic, string expected = null, string extraReference = null, bool deferred = false) {
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: new[] { "UNITY_EDITOR" });
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(System.IO.Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)).ToList();
            if (extraReference != null) {
                var assembly = CSharpCompilation.Create(extraReference, new[] { CSharpSyntaxTree.ParseText("public class ReferenceMarker {}") }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
                using var image = new System.IO.MemoryStream();
                if (!assembly.Emit(image).Success) throw new Exception("Failed to create fixture reference.");
                references.Add(MetadataReference.CreateFromImage(image.ToArray()));
            }
            var compilation = CSharpCompilation.Create("Fixture", new[] { CSharpSyntaxTree.ParseText(Contracts, parse), CSharpSyntaxTree.ParseText(code, parse) }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new BootGenerator() }, parseOptions: parse);
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
            if (diagnostic != null) {
                if (!diagnostics.Any(x => x.Id == diagnostic)) throw new Exception(name + ": expected " + diagnostic);
            } else {
                var errors = output.GetDiagnostics().Where(x => x.Severity is DiagnosticSeverity.Error).ToArray();
                if (errors.Length > 0) throw new Exception(name + ": " + string.Join("; ", errors.Select(x => x.ToString())));
                var source = string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(x => x.ToString()));
                if (!source.Contains(expected)) throw new Exception(name + ": missing generated " + expected);
                if (extraReference is "UnityEngine.TestRunner" && source.Contains("private static void Runtime()")) throw new Exception("Test assembly leaked production hooks.");
                if (deferred) {
                    using var stream = new System.IO.MemoryStream();
                    if (!output.Emit(stream).Success) throw new Exception("Failed to emit deferred-constructor fixture.");
                    var loaded = System.Reflection.Assembly.Load(stream.ToArray());
                    loaded.GetType("RiseOn.Bootstrapper.Generated.Catalog").GetMethod("Runtime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
                    var factory = (Delegate)loaded.GetType("RiseOn.Bootstrapper.BootCatalog").GetField("Last").GetValue(null);
                    try { factory.DynamicInvoke(); throw new Exception("The throwing factory did not execute."); }
                    catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException is InvalidOperationException) { }
                }
            }
            Console.WriteLine("PASS " + name);
            count++;
        }
    }
}