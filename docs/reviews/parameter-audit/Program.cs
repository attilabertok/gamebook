using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var root = Directory.GetCurrentDirectory();
var scratch = args.Single();
var manifest = File.ReadAllLines("docs/reviews/2026-11-26-parameter-review-source-manifest.txt").ToHashSet();
var visited = new HashSet<string>();
var rows = new List<Declaration>();
var references = new Dictionary<string, HashSet<string>>();
var diagnostics = new List<string>();
var metadata = new Dictionary<string, PortableExecutableReference>(StringComparer.OrdinalIgnoreCase);
foreach (var project in XDocument.Load("Gamebook.slnx").Descendants("Project"))
{
    var path = Path.GetFullPath(project.Attribute("Path")!.Value);
    var name = Path.GetFileNameWithoutExtension(path);
    var directory = Path.GetDirectoryName(path)!;
    var parsed = CSharpCommandLineParser.Default.Parse(File.ReadAllLines(Path.Combine(scratch, name + ".args")), directory, null);
    var sourcePaths = parsed.SourceFiles.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var output = Path.Combine(root, directory.Contains(Path.Combine("src", "tests")) ? "src/tests/obj" : "obj", name, "Debug", "net10.0", "generated");
    if (Directory.Exists(output)) sourcePaths.UnionWith(Directory.GetFiles(output, "*.cs", SearchOption.AllDirectories));
    var trees = sourcePaths.Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), parsed.ParseOptions, p)).ToArray();
    var refs = parsed.MetadataReferences.Select(r =>
    {
        var file = Path.GetFullPath(r.Reference, directory);
        if (!metadata.TryGetValue(file, out var reference)) metadata[file] = reference = MetadataReference.CreateFromFile(file);
        return reference.WithProperties(r.Properties);
    });
    var compilation = CSharpCompilation.Create(name, trees, refs, parsed.CompilationOptions);
    foreach (var tree in trees)
    {
        var file = Path.GetRelativePath(root, tree.FilePath).Replace('\\', '/');
        if (!manifest.Contains(file)) continue;
        visited.Add(file);
        var model = compilation.GetSemanticModel(tree);
        foreach (var problem in model.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
            diagnostics.Add($"{file}:{problem.Location.GetLineSpan().StartLinePosition.Line + 1} {problem.Id} {problem.GetMessage()}");
        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            var declaration = node switch
            {
                BaseMethodDeclarationSyntax method => (model.GetDeclaredSymbol(method) as IMethodSymbol, method.ParameterList),
                LocalFunctionStatementSyntax local => (model.GetDeclaredSymbol(local), local.ParameterList),
                DelegateDeclarationSyntax del => (model.GetDeclaredSymbol(del)?.DelegateInvokeMethod, del.ParameterList),
                TypeDeclarationSyntax { ParameterList: { } list } type => (model.GetDeclaredSymbol(type)?.InstanceConstructors.FirstOrDefault(c =>
                    c.DeclaringSyntaxReferences.Any(r => r.SyntaxTree == tree && r.Span == type.Span)), list),
                _ => default,
            };
            if (declaration is ({ } symbol, { } parameters) && parameters.Parameters.Count > 0)
            {
                var span = parameters.GetLocation().GetLineSpan();
                var kind = node switch
                {
                    LocalFunctionStatementSyntax => "local",
                    DelegateDeclarationSyntax => "delegate",
                    TypeDeclarationSyntax => "primary constructor",
                    ConstructorDeclarationSyntax => "constructor",
                    _ when symbol.ContainingType.TypeKind == TypeKind.Interface => "interface",
                    _ => "method",
                };
                var contracts = new List<string>();
                if (symbol.OverriddenMethod is { } parent) contracts.Add(Key(parent));
                if (symbol.MethodKind is MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation && symbol.ContainingType.TypeKind != TypeKind.Interface)
                {
                    foreach (var contract in symbol.ContainingType.AllInterfaces.SelectMany(t => t.GetMembers().OfType<IMethodSymbol>()).Where(m => m.Name == symbol.Name || symbol.ExplicitInterfaceImplementations.Contains(m, SymbolEqualityComparer.Default)))
                        if (SymbolEqualityComparer.Default.Equals(symbol, symbol.ContainingType.FindImplementationForInterfaceMember(contract))) contracts.Add(Key(contract));
                }
                var signature = Regex.Replace(node.ToString()[..(parameters.Span.End - node.Span.Start)], @"\s+", " ").Trim();
                rows.Add(new(Key(symbol), file, span.StartLinePosition.Line + 1, span.EndLinePosition.Line + 1, symbol.ContainingType.ToDisplayString(), symbol.Name, kind, signature,
                    symbol.DeclaredAccessibility.ToString(), parameters.Parameters.Select(p => new Parameter(p.Identifier.ValueText, p.Type?.ToString() ?? "", p.Default?.Value.ToString())).ToArray(),
                    contracts.Distinct().ToArray(), symbol.GetAttributes().Select(a => a.AttributeClass?.Name ?? "").ToArray(),
                    IsPublicSurface(symbol)));
            }
            if (node is IdentifierNameSyntax or GenericNameSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax or AttributeSyntax or PrimaryConstructorBaseTypeSyntax)
            {
                var resolved = model.GetSymbolInfo(node).Symbol;
                if (resolved is IMethodSymbol method)
                {
                    var key = Key(method);
                    if (!references.TryGetValue(key, out var sites)) references[key] = sites = [];
                    sites.Add($"{file}:{node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}");
                }
            }
        }
    }
    Console.WriteLine($"{name}: {visited.Count} source files examined so far.");
}
if (!manifest.SetEquals(visited)) throw new InvalidOperationException("Missing files: " + string.Join(", ", manifest.Except(visited)));
if (diagnostics.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, diagnostics.Take(20)));
var keys = rows.Select(r => r.Key).ToHashSet();
File.WriteAllText(Path.Combine(scratch, "data.json"), JsonSerializer.Serialize(new {
    Rows = rows.OrderBy(r => r.File, StringComparer.Ordinal).ThenBy(r => r.Line),
    References = references.Where(p => keys.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value.Order(StringComparer.Ordinal)),
    Diagnostics = diagnostics,
}));
Console.WriteLine($"{visited.Count} files, {rows.Count} parameterized declarations, {diagnostics.Count} semantic errors.");

static string Key(IMethodSymbol method)
{
    var original = (method.ReducedFrom ?? method).OriginalDefinition;
    if (original.MethodKind == MethodKind.LocalFunction && original.Locations.FirstOrDefault() is { } location)
    {
        var line = location.GetLineSpan();
        return $"{original.ContainingAssembly.Name}|local|{Path.GetFileName(line.Path)}:{line.StartLinePosition.Line + 1}|{original.Name}";
    }
    return original.ContainingAssembly.Name + "|" + original.GetDocumentationCommentId();
}

static bool IsPublicSurface(IMethodSymbol method)
{
    for (ISymbol? symbol = method; symbol is IMethodSymbol or INamedTypeSymbol; symbol = symbol.ContainingSymbol)
        if (symbol.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal)) return false;
    return true;
}

record Parameter(string Name, string Type, string? Default);
record Declaration(string Key, string File, int Line, int End, string Type, string Member, string Kind, string Signature, string Access,
    Parameter[] Parameters, string[] Contracts, string[] Attributes, bool PublicSurface);
