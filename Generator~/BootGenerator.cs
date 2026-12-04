using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace RiseOn.Bootstrapper.Generator {
    [Generator]
    public sealed class BootGenerator : ISourceGenerator {
        private static readonly DiagnosticDescriptor invalid = new("BOOT001", "Invalid boot registration", "{0}", "Bootstrapper", DiagnosticSeverity.Error, true);
        public void Initialize(GeneratorInitializationContext context) { }
        public void Execute(GeneratorExecutionContext context) {
            var compilation = context.Compilation;
            if (compilation.GetTypeByMetadataName("RiseOn.Bootstrapper.BootStep") == null) return;
            var types = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var stages = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (var tree in compilation.SyntaxTrees) {
                var model = compilation.GetSemanticModel(tree);
                foreach (var syntax in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()) {
                    if (model.GetDeclaredSymbol(syntax) is INamedTypeSymbol type) types.Add(type);
                }
                foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()) {
                    if (model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && method.Name is "Stages" && method.ContainingType.ToDisplayString() is "RiseOn.Bootstrapper.BootDeclaration") {
                        foreach (var argument in method.TypeArguments.OfType<INamedTypeSymbol>()) stages.Add(argument);
                    }
                }
            }
            var registrations = new List<string>();
            var stageRegistrations = new List<string>();
            var fields = new List<string>();
            var index = 0;
            foreach (var type in types.OrderBy(x => x.ToDisplayString(), StringComparer.Ordinal)) {
                var step = Derives(type, "RiseOn.Bootstrapper.BootStep");
                var window = type.AllInterfaces.Any(x => x.ToDisplayString() is "RiseOn.Bootstrapper.IBootDecisionWindow");
                var editorType = type.AllInterfaces.Any(x => x.ToDisplayString() is "RiseOn.Bootstrapper.Editor.IBootStepEditor");
                if ((!step && !window && !editorType) || type.IsAbstract) continue;
                if (type.Arity > 0 || !Accessible(type)) { Error(type, "Concrete boot types must be nongeneric and accessible from generated code."); continue; }
                var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                var members = types.SelectMany(x => x.GetMembers()).Where(x => x.IsStatic && Accessible(x.ContainingType) && x.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal)
                    .Where(x => x is IPropertySymbol p && p.GetMethod != null && p.Parameters.Length is 0 && SymbolEqualityComparer.Default.Equals(p.Type, type) || x is IFieldSymbol f && SymbolEqualityComparer.Default.Equals(f.Type, type)).ToArray();
                if (members.Length > 1) { Error(type, "Expose exactly one static step object; multiple factories are ambiguous."); continue; }
                string factory;
                if (members.Length is 1) factory = members[0].ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "." + members[0].Name;
                else if (type.InstanceConstructors.Any(x => x.Parameters.Length is 0 && x.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal)) {
                    if (step || editorType) {
                        var cache = "instance" + index++;
                        fields.Add("private static " + name + " " + cache + ";");
                        factory = "(" + cache + " ??= new " + name + "())";
                    } else factory = "new " + name + "()";
                } else { Error(type, "Expose an accessible static object of this concrete type, or an accessible parameterless constructor."); continue; }
                var id = Quote(compilation.AssemblyName + ":" + type.ToDisplayString());
                registrations.Add(step ? "global::RiseOn.Bootstrapper.BootCatalog.Register(" + id + ", () => " + factory + ", editor);" : editorType ? "if (editor) global::RiseOn.Bootstrapper.Editor.BootEditorCatalog.Register(" + factory + ");" : "global::RiseOn.Bootstrapper.BootCatalog.RegisterWindow(" + id + ", () => " + factory + ", editor);");
            }
            foreach (var stage in stages.OrderBy(x => x.ToDisplayString(), StringComparer.Ordinal)) {
                var members = stage.GetMembers().OfType<IFieldSymbol>().Where(x => x.HasConstantValue).ToArray();
                var name = stage.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                if (stage.TypeKind is not TypeKind.Enum || !Accessible(stage) || members.Length is 0) { Error(stage, "Stage metadata requires an accessible, nonempty enum."); continue; }
                stageRegistrations.Add("global::RiseOn.Bootstrapper.BootCatalog.RegisterStages(new " + name + "[] { " + string.Join(", ", members.Select(x => name + "." + x.Name)) + " }, new string[] { " + string.Join(", ", members.Select(x => Quote(x.Name))) + " });");
            }
            if (registrations.Count is 0 && stageRegistrations.Count is 0) return;
            var test = compilation.ReferencedAssemblyNames.Any(x => x.Name is "UnityEngine.TestRunner");
            var source = new StringBuilder("// <auto-generated/>\n");
            if (!compilation.Assembly.GetAttributes().Any(x => x.AttributeClass?.ToDisplayString() is "UnityEngine.Scripting.AlwaysLinkAssemblyAttribute")) source.AppendLine("[assembly: global::UnityEngine.Scripting.AlwaysLinkAssembly]");
            source.AppendLine("namespace RiseOn.Bootstrapper.Generated { internal static class Catalog {");
            foreach (var field in fields) source.AppendLine(field);
            source.AppendLine("private static void Register(bool editor) {");
            foreach (var registration in registrations) source.AppendLine(registration);
            foreach (var registration in stageRegistrations) source.AppendLine(registration);
            source.AppendLine("}");
            if (!test) {
                source.AppendLine("[global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.AfterAssembliesLoaded)] private static void Runtime() { Register(false); }");
                source.AppendLine("#if UNITY_EDITOR\n[global::UnityEditor.InitializeOnLoadMethod] private static void Editor() { Register(true); }\n#endif");
            } else source.AppendLine("internal static void RegisterTests() { Register(false); }");
            source.AppendLine("}");
            if (test && stageRegistrations.Count > 0) {
                source.AppendLine("internal static class TestStages {");
                source.AppendLine("[global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.AfterAssembliesLoaded)]");
                source.AppendLine("#if UNITY_EDITOR\n[global::UnityEditor.InitializeOnLoadMethod]\n#endif");
                source.AppendLine("private static void Register() {");
                foreach (var registration in stageRegistrations) source.AppendLine(registration);
                source.AppendLine("} }");
            }
            source.AppendLine("}");
            context.AddSource("RiseOn.Bootstrapper.Catalog.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));

            void Error(ISymbol symbol, string message) { context.ReportDiagnostic(Diagnostic.Create(invalid, symbol.Locations.FirstOrDefault(), symbol.ToDisplayString() + ": " + message)); }
        }
        private static bool Derives(INamedTypeSymbol type, string name) {
            for (var parent = type.BaseType; parent != null; parent = parent.BaseType) if (parent.ToDisplayString() == name) return true;
            return false;
        }
        private static bool Accessible(INamedTypeSymbol type) {
            for (var current = type; current != null; current = current.ContainingType) if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal) || current.Arity > 0) return false;
            return true;
        }
        private static string Quote(string value) { return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }
    }
}