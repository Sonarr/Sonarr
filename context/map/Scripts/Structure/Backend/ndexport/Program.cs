// Exports the application type -> type dependency graph of an NDepend analysis result (.ndar) to JSON,
// with evidence: which member of the user type uses the used type, and where it is in the source.
// Usage: ndexport <project.ndproj> <analysis.ndar> <out.json>   (normally run through ../export-graph.sh)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using NDepend;
using NDepend.Analysis;
using NDepend.CodeModel;
using NDepend.Path;

static class Program
{
    static readonly string LibDir =
        Environment.GetEnvironmentVariable("NDEPEND_LIB") ?? "/mnt/f/DevCode/10x/NDepend_2027.1.2.9818/Lib";

    static int Main(string[] args)
    {
        // NDepend.API and its dependencies live in $NDependInstallDir$/Lib (same approach as the NDepend PowerTools).
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            var p = Path.Combine(LibDir, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        if (args.Length != 3)
        {
            Console.Error.WriteLine("Usage: ndexport <project.ndproj> <analysis.ndar> <out.json>");
            return 1;
        }
        return Run(args[0], args[1], args[2]);
    }

    // Separate method so the AssemblyResolve handler is registered before any NDepend type is loaded.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Run(string ndproj, string ndar, string outPath)
    {
        var sp = new NDependServicesProvider();
        var project = sp.ProjectManager.LoadProject(ndproj.ToAbsoluteFilePath());
        var result = project.LoadAnalysisResultFromFile(ndar.ToAbsoluteFilePath());
        var app = result.CodeBase.Application;

        var types = app.Types.Where(t => !t.IsGeneratedByCompiler).ToList();
        var ids = new Dictionary<IType, int>();
        foreach (var t in types) ids[t] = ids.Count;

        var typeRows = types.Select(t => new Dictionary<string, object>
        {
            ["id"] = ids[t],
            ["name"] = t.FullName,
            ["ns"] = t.ParentNamespace?.Name ?? "",
            ["asm"] = t.ParentAssembly?.Name ?? "",
            ["kind"] = t.IsInterface ? "interface" : t.IsEnumeration ? "enum" : t.IsClass ? "class" : "struct",
            ["loc"] = t.NbLinesOfCode,
            ["file"] = Src(t.SourceDecls)?.file,
            ["line"] = Src(t.SourceDecls)?.line,
        }).ToList();

        var edges = new List<Dictionary<string, object>>();
        foreach (var t in types)
        {
            foreach (var u in t.TypesUsed)
            {
                if (u == t || !ids.ContainsKey(u)) continue;      // application, non-generated types only
                var via = new List<Dictionary<string, object>>();
                if (t.BaseClass == u) via.Add(Via("inherits", t.Name, Src(t.SourceDecls)));
                if (t.InterfacesImplemented.Contains(u)) via.Add(Via("implements", t.Name, Src(t.SourceDecls)));
                foreach (var f in t.Fields.Where(f => f.FieldType == u))
                    via.Add(Via("field", f.Name, Src(f.SourceDecls) ?? Src(t.SourceDecls)));
                foreach (var m in t.MethodsAndConstructors.Where(m => m.IsUsingType(u)))
                    via.Add(Via("method", m.Name, Src(m.SourceDecls)));
                edges.Add(new Dictionary<string, object>
                {
                    ["from"] = ids[t],
                    ["to"] = ids[u],
                    ["nVia"] = via.Count,             // empty: the type appears only in a signature or a generic argument
                    ["via"] = via.Take(6).ToList(),
                });
            }
        }

        // Method level: calls, overridden base/interface methods (to resolve DI and virtual dispatch) and, for
        // constructors, the own-class methods they reference without calling (delegates such as a Debouncer target).
        // IType.Methods leaves constructors out, hence MethodsAndConstructors.
        var methods = types.SelectMany(t => t.MethodsAndConstructors).Where(m => !m.IsGeneratedByCompiler).ToList();
        var mids = new Dictionary<IMethod, int>();
        foreach (var m in methods) mids[m] = mids.Count;
        var methodRows = methods.Select(m =>
        {
            var calls = m.MethodsCalled.Where(c => mids.ContainsKey(c)).Select(c => mids[c]).ToList();
            var row = new Dictionary<string, object>
            {
                ["id"] = mids[m],
                ["t"] = ids[m.ParentType],
                ["name"] = m.Name,
                ["file"] = Src(m.SourceDecls)?.file,
                ["line"] = Src(m.SourceDecls)?.line,
                ["calls"] = calls,
                ["base"] = m.OverriddensBase.Where(b => mids.ContainsKey(b)).Select(b => mids[b]).ToList(),
                ["st"] = m.IsStatic,
                ["cc"] = m.CyclomaticComplexity,
            };
            if (m.IsConstructor)
            {
                row["refs"] = m.MembersUsed.OfType<IMethod>()
                    .Where(r => mids.ContainsKey(r) && r.ParentType == m.ParentType && !calls.Contains(mids[r]))
                    .Select(r => mids[r]).ToList();
            }
            return row;
        }).ToList();

        // Third-party usage (System.IO, System.Net.Http, Dapper, ASP.NET Core...), for the layer checks: which
        // application type uses which third-party type, with the members that use it. Code of compiler-generated
        // types (lambdas, async state machines, iterators) is attributed to the outermost application type that
        // declares it, so usage inside a lambda or an async method is not lost; such rows have "gen": true.
        IType Owner(IType t) =>
            ids.ContainsKey(t) ? t : t.OutterTypes.LastOrDefault(o => ids.ContainsKey(o)) ?? t.OutterTypes.FirstOrDefault(o => ids.ContainsKey(o));
        var extRows = new Dictionary<(int, string), Dictionary<string, object>>();
        var extVia = new Dictionary<(int, string), List<Dictionary<string, object>>>();
        foreach (var t in app.Types)
        {
            var owner = Owner(t);
            if (owner == null) continue;
            foreach (var u in t.TypesUsed.Where(u => u.IsThirdParty))
            {
                var key = (ids[owner], u.FullName);
                if (!extRows.TryGetValue(key, out var row))
                {
                    row = extRows[key] = new Dictionary<string, object>
                    {
                        ["from"] = ids[owner],
                        ["to"] = u.FullName,
                        ["ns"] = u.ParentNamespace?.Name ?? "",
                        ["asm"] = u.ParentAssembly?.Name ?? "",
                        ["gen"] = t != owner,
                    };
                    extVia[key] = new List<Dictionary<string, object>>();
                }
                else if (t == owner)
                {
                    row["gen"] = false;
                }
                foreach (var f in t.Fields.Where(f => f.FieldType == u))
                    extVia[key].Add(Via("field", f.Name, Src(f.SourceDecls) ?? Src(t.SourceDecls)));
                foreach (var m in t.MethodsAndConstructors.Where(m => m.IsUsingType(u)))
                    extVia[key].Add(Via(t == owner ? "method" : "generated", m.Name, Src(m.SourceDecls) ?? Src(owner.SourceDecls)));
            }
        }
        var ext = extRows.Select(kv =>
        {
            kv.Value["nVia"] = extVia[kv.Key].Count;
            kv.Value["via"] = extVia[kv.Key].Take(4).ToList();
            return kv.Value;
        }).ToList();

        // Application -> application edges that exist only through compiler-generated code (not in "edges",
        // which keeps IType.TypesUsed of the declaring type). Lets the reports check how much "edges" misses.
        var genEdges = new List<Dictionary<string, object>>();
        var genSeen = new HashSet<(int, int)>();
        foreach (var t in app.Types.Where(t => !ids.ContainsKey(t)))
        {
            var owner = Owner(t);
            if (owner == null) continue;
            foreach (var u in t.TypesUsed)
            {
                var target = ids.ContainsKey(u) ? u : Owner(u);
                if (target == null || target == owner || owner.IsUsingType(target)) continue;
                if (!genSeen.Add((ids[owner], ids[target]))) continue;
                var m = t.MethodsAndConstructors.FirstOrDefault(x => x.IsUsingType(u));
                genEdges.Add(new Dictionary<string, object>
                {
                    ["from"] = ids[owner],
                    ["to"] = ids[target],
                    ["via"] = new List<Dictionary<string, object>> { Via("generated", m?.Name ?? t.Name, Src(m?.SourceDecls) ?? Src(owner.SourceDecls)) },
                });
            }
        }

        // Testability inputs, per application type (code of compiler-generated nested types attributed to the owner,
        // as for "ext"): third-party methods called (DateTime.UtcNow, File.Exists, Thread.Sleep...), static fields of
        // application types used (global state), constructor signatures with the types each constructor uses (DI
        // seams) and cyclomatic complexity. Static fields: literals (const) left out; "imm" is NDepend's IsImmutable
        // (private and assigned only by the static constructor), which says nothing about a mutable collection inside.
        var xNames = new List<string>();
        var xIds = new Dictionary<string, int>();
        int XId(string n) { if (!xIds.TryGetValue(n, out var i)) { i = xIds[n] = xNames.Count; xNames.Add(n); } return i; }
        var sfRows = new List<Dictionary<string, object>>();
        var sfIds = new Dictionary<IField, int>();
        foreach (var t in types)
        {
            foreach (var f in t.Fields.Where(f => f.IsStatic && !f.IsLiteral))
            {
                sfIds[f] = sfRows.Count;
                sfRows.Add(new Dictionary<string, object>
                {
                    ["id"] = sfIds[f],
                    ["t"] = ids[t],
                    ["name"] = f.Name,
                    ["ftype"] = f.FieldType?.FullName,
                    ["ro"] = f.IsInitOnly,
                    ["imm"] = f.IsImmutable,
                    ["gen"] = f.IsGeneratedByCompiler,
                    ["pub"] = f.IsPubliclyVisible,
                    ["nAssign"] = f.MethodsAssigningMe.Count(m => !m.IsClassConstructor),
                    ["file"] = Src(f.SourceDecls)?.file ?? Src(t.SourceDecls)?.file,
                    ["line"] = Src(f.SourceDecls)?.line ?? Src(t.SourceDecls)?.line,
                });
            }
        }
        var xCalls = new Dictionary<int, Dictionary<int, List<Dictionary<string, object>>>>();
        var sfUsed = new Dictionary<int, Dictionary<int, List<Dictionary<string, object>>>>();
        foreach (var t in app.Types)
        {
            var owner = Owner(t);
            if (owner == null) continue;
            var o = ids[owner];
            foreach (var m in t.MethodsAndConstructors)
            {
                var src = Src(m.SourceDecls) ?? Src(owner.SourceDecls);
                var kind = t == owner && !m.IsGeneratedByCompiler ? "method" : "generated";
                foreach (var c in m.MethodsCalled.Where(c => c.IsThirdParty))
                {
                    var byX = xCalls.TryGetValue(o, out var a) ? a : xCalls[o] = new();
                    var list = byX.TryGetValue(XId(c.FullName), out var l) ? l : byX[XId(c.FullName)] = new();
                    list.Add(Via(kind, m.Name, src));
                }
                foreach (var f in m.FieldsUsed.Where(f => sfIds.ContainsKey(f)))
                {
                    var byF = sfUsed.TryGetValue(o, out var a) ? a : sfUsed[o] = new();
                    var list = byF.TryGetValue(sfIds[f], out var l) ? l : byF[sfIds[f]] = new();
                    list.Add(Via(m.FieldsAssigned.Contains(f) ? "assigns" : kind, m.Name, src));
                }
            }
        }
        var testability = types.Select(t => new Dictionary<string, object>
        {
            ["t"] = ids[t],
            ["cc"] = t.CyclomaticComplexity,
            // IType has no IsStatic and NDepend reports a C# static class as neither abstract nor sealed; such a class
            // is the only one without an instance constructor (others get at least the implicit default one).
            ["static"] = t.IsClass && !t.Constructors.Any(c => !c.IsClassConstructor),
            ["abstract"] = t.IsAbstract,
            ["ctors"] = t.Constructors.Where(c => !c.IsClassConstructor).Select(c => new Dictionary<string, object>
            {
                ["name"] = c.Name,
                ["n"] = c.NbParameters,
                ["pt"] = t.TypesUsed.Where(u => ids.ContainsKey(u) && c.IsUsingType(u)).Select(u => ids[u]).ToList(),
                ["px"] = t.TypesUsed.Where(u => u.IsThirdParty && c.IsUsingType(u)).Select(u => u.FullName).ToList(),
            }).ToList(),
            ["x"] = (xCalls.TryGetValue(ids[t], out var xs) ? xs : new()).Select(kv => new Dictionary<string, object>
            {
                ["m"] = kv.Key,
                ["n"] = kv.Value.Count,
                ["via"] = kv.Value.Take(3).ToList(),
            }).ToList(),
            ["sf"] = (sfUsed.TryGetValue(ids[t], out var fs) ? fs : new()).Select(kv => new Dictionary<string, object>
            {
                ["f"] = kv.Key,
                ["n"] = kv.Value.Count,
                ["assigns"] = kv.Value.Count(v => (string)v["kind"] == "assigns"),
                ["via"] = kv.Value.Take(3).ToList(),
            }).ToList(),
        }).ToList();

        // Query text of the NDepend architecture rules quoted by the layer report (as the project resolves them).
        var rules = project.CodeQueries.CodeQueriesSet.AllQueriesRecursive
            .Select(q => q.QueryString)
            .Where(s => s != null && (s.Contains("<Id>ND1403") || s.Contains("<Id>ND1404") || s.Contains("<Id>ND1407")))
            .ToList();

        var doc = new Dictionary<string, object>
        {
            ["analysis"] = ndar,
            ["analysisDate"] = result.AnalysisResultRef.Date.ToString("o"),
            ["types"] = typeRows,
            ["edges"] = edges,
            ["methods"] = methodRows,
            ["ext"] = ext,
            ["genEdges"] = genEdges,
            ["rules"] = rules,
            ["xMethods"] = xNames,
            ["staticFields"] = sfRows,
            ["testability"] = testability,
        };
        File.WriteAllText(outPath, JsonSerializer.Serialize(doc));
        Console.WriteLine($"types={typeRows.Count} edges={edges.Count} methods={methodRows.Count} ext={ext.Count} genEdges={genEdges.Count} rules={rules.Count} xMethods={xNames.Count} staticFields={sfRows.Count} -> {outPath}");
        return 0;
    }

    static (string file, uint line)? Src(IEnumerable<ISourceDecl> decls)
    {
        var d = decls?.FirstOrDefault();
        return d == null ? null : (d.SourceFile.FilePathString, d.Line);
    }

    static Dictionary<string, object> Via(string kind, string member, (string file, uint line)? src) => new()
    {
        ["kind"] = kind,
        ["member"] = member,
        ["file"] = src?.file,
        ["line"] = src?.line,
    };
}
