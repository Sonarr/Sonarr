#:package Microsoft.CodeAnalysis.CSharp@4.14.0
#:property PublishAot=false
#:property UseAppHost=false
// Smoke test: syntactic namespace graph (namespace decl + using directives) for a namespace prefix.
// usage: dotnet run usinggraph.cs -- <srcRoot> <namespacePrefix>
using System.Diagnostics;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var root = args[0];
var prefix = args[1];
var sw = Stopwatch.StartNew();
var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
    .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
             && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
    .ToList();

var outbound = new Dictionary<string, int>();
var inbound = new Dictionary<string, int>();
int inFragment = 0;
foreach (var f in files)
{
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(f));
    var cu = tree.GetCompilationUnitRoot();
    var ns = cu.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";
    var usings = cu.DescendantNodes().OfType<UsingDirectiveSyntax>()
        .Where(u => u.Alias == null && u.StaticKeyword.IsKind(SyntaxKind.None))
        .Select(u => u.NamespaceOrType.ToString()).Distinct();
    bool mine = ns == prefix || ns.StartsWith(prefix + ".");
    if (mine) inFragment++;
    foreach (var u in usings)
    {
        bool target = u == prefix || u.StartsWith(prefix + ".");
        if (mine && !target) outbound[u] = outbound.GetValueOrDefault(u) + 1;
        if (!mine && target) inbound[ns] = inbound.GetValueOrDefault(ns) + 1;
    }
}

Console.WriteLine(JsonSerializer.Serialize(new
{
    filesParsed = files.Count,
    filesInFragment = inFragment,
    elapsedMs = sw.ElapsedMilliseconds,
    outboundTop = outbound.OrderByDescending(kv => kv.Value).Take(8),
    inboundTop = inbound.OrderByDescending(kv => kv.Value).Take(8),
}, new JsonSerializerOptions { WriteIndented = true }));
