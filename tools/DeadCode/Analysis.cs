using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MosaicShell.DeadCode
{
    /// <summary>The reference graph of the solution and the reachability over it.</summary>
    internal sealed partial class Analysis(List<Regex> keep)
    {
        /// <summary>The module SDK surface: third-party modules call it, so it is live with no caller in this repo.</summary>
        private static readonly string[] SdkRootTypes =
        [
            "ICapabilityContext", "ICapabilityEventBus", "ICapabilityFactory", "ICapabilityUiBridge", "IModuleCapability",
            "IHostUiBridge", "IFlyoutPresenter", "FlyoutRequest", "CapabilityFlyoutSession", "CapabilityFlyoutPlatform",
            "MediaSessionPlatform", "ModuleManifest", "ITileViewFactory", "HostServices",
        ];

        private readonly Dictionary<string, Node> _nodes = [];
        private readonly HashSet<string> _forcedRoots = [];
        private readonly Lock _gate = new();

        internal sealed class Node
        {
            public required string Id;
            public required bool IsTest;
            public required string Kind;
            public required string Display;
            public required string File;
            public required int Line;

            /// <summary>The containing type, for members and nested types.</summary>
            public string? TypeId;

            /// <summary>Live unconditionally (entry point, XAML, SDK surface).</summary>
            public bool Root;

            /// <summary>Live whenever its containing type is (constructors, enum members, record properties, ...).</summary>
            public bool WithType;

            /// <summary>An override or implementation: live when its type and the member it implements are.</summary>
            public string? CondBase;

            public bool IsTestMethod;
            public bool Seam;
            public string? Cause;
            public readonly HashSet<string> Out = [];
        }

        internal sealed record Result(List<Node> Dead)
        {
            public async Task Write(string outDir)
            {
                _ = Directory.CreateDirectory(outDir);
                await File.WriteAllLinesAsync(Path.Combine(outDir, "dead-ids.txt"), Dead.Select(static n => n.Id));
                await File.WriteAllLinesAsync(
                    Path.Combine(outDir, "dead.tsv"),
                    Dead.Select(static n => string.Join('\t', n.Id, n.IsTest ? "test" : "prod", n.Kind, $"{n.File}:{n.Line}", n.Cause ?? "")));
            }
        }

        public async Task Load(string sln)
        {
            string repo = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sln)!, ".."));
            HashSet<string> axamlWords = ReadAxamlWords(Path.GetDirectoryName(sln)!);

            foreach (bool portable in Workspace.Platforms)
            {
                (Microsoft.CodeAnalysis.MSBuild.MSBuildWorkspace ws, Solution solution) = await Workspace.Open(sln, portable);
                using (ws)
                {
                    int symbols = 0;
                    foreach ((Project project, Compilation comp) in await Workspace.Compile(solution, portable))
                    {
                        foreach (INamedTypeSymbol type in AllTypes(comp.Assembly.GlobalNamespace))
                        {
                            if (!Workspace.InSource(type))
                            {
                                continue;
                            }

                            _ = Register(type, project, repo, axamlWords);
                            symbols++;
                            foreach (ISymbol m in type.GetMembers())
                            {
                                if (m.IsImplicitlyDeclared || m is INamedTypeSymbol || !Workspace.InSource(m))
                                {
                                    continue;
                                }

                                if (m is IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove or MethodKind.EventRaise })
                                {
                                    continue;
                                }

                                if (Register(m, project, repo, axamlWords))
                                {
                                    symbols++;
                                }
                            }
                        }

                        AddSdkClosure(comp);
                    }

                    Console.WriteLine($"[{Workspace.Name(portable)}] {symbols} symbols, binding references");
                    List<Document> documents = [];
                    foreach (Project project in solution.Projects)
                    {
                        documents.AddRange(project.Documents);
                        documents.AddRange(await project.GetSourceGeneratedDocumentsAsync());
                    }

                    await Parallel.ForEachAsync(
                        documents,
                        new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
                        async (doc, _) => await AddReferenceEdges(doc));
                }
            }
        }

        internal static HashSet<string> ReadAxamlWords(string hostDir)
        {
            HashSet<string> words = [with(StringComparer.Ordinal)];
            foreach (string f in Directory.EnumerateFiles(hostDir, "*.axaml", SearchOption.AllDirectories))
            {
                if (Workspace.IsGeneratedPath(f))
                {
                    continue;
                }

                foreach (Match m in Identifier().Matches(File.ReadAllText(f)))
                {
                    _ = words.Add(m.Value);
                }
            }

            return words;
        }

        public Result Evaluate()
        {
            Dictionary<string, List<Node>> byType = _nodes.Values.Where(static n => n.TypeId is not null).GroupBy(static n => n.TypeId!).ToDictionary(static g => g.Key, static g => g.ToList());
            Dictionary<string, List<Node>> condByBase = _nodes.Values.Where(static n => n.CondBase is not null).GroupBy(static n => n.CondBase!).ToDictionary(static g => g.Key, static g => g.ToList());

            HashSet<string> Reach(IEnumerable<string> roots, Func<Node, bool> allow)
            {
                HashSet<string> seen = [];
                Stack<string> work = new();
                void Push(string id)
                {
                    if (_nodes.TryGetValue(id, out Node? n) && allow(n) && seen.Add(id))
                    {
                        work.Push(id);
                    }
                }

                foreach (string r in roots)
                {
                    Push(r);
                }

                while (work.Count > 0)
                {
                    Node n = _nodes[work.Pop()];
                    foreach (string o in n.Out)
                    {
                        Push(o);
                    }

                    if (n.TypeId is not null)
                    {
                        Push(n.TypeId);
                    }

                    if (n.Kind == nameof(SymbolKind.NamedType) && byType.TryGetValue(n.Id, out List<Node>? members))
                    {
                        foreach (Node m in members)
                        {
                            if (m.WithType || (m.CondBase is not null && seen.Contains(m.CondBase)))
                            {
                                Push(m.Id);
                            }
                        }
                    }

                    if (condByBase.TryGetValue(n.Id, out List<Node>? conds))
                    {
                        foreach (Node c in conds)
                        {
                            if (c.TypeId is not null && seen.Contains(c.TypeId))
                            {
                                Push(c.Id);
                            }
                        }
                    }
                }

                return seen;
            }

            List<string> prodRoots = [.. _nodes.Values.Where(n => !n.IsTest && (n.Root || _forcedRoots.Contains(n.Id))).Select(static n => n.Id)];

            // Seam candidates: keep.txt matches, plus non-const properties of live types (how tests observe live code).
            HashSet<string> baseReach = Reach(prodRoots, static n => !n.IsTest);
            HashSet<string> seamsInUse = [.. _nodes.Values
                .Where(n => !n.IsTest && !baseReach.Contains(n.Id)
                    && (n.Seam || (n.Kind == nameof(SymbolKind.Property) && n.TypeId is not null && baseReach.Contains(n.TypeId))))
                .Select(static n => n.Id)];
            foreach (string id in seamsInUse)
            {
                _nodes[id].Seam = true;
            }

            // Start with every seam kept and shrink to the seams that surviving tests still reach.
            HashSet<string> deadProd;
            HashSet<string> deadTest;
            while (true)
            {
                HashSet<string> prodReach = Reach(prodRoots.Concat(seamsInUse), static n => !n.IsTest);
                deadProd = [.. _nodes.Values.Where(n => !n.IsTest && !prodReach.Contains(n.Id)).Select(static n => n.Id)];

                // A test-side node that references dead code dies, and so does every member of a dead test type.
                HashSet<string> tainted = [];
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    foreach (Node n in _nodes.Values.Where(n => n.IsTest && !tainted.Contains(n.Id)))
                    {
                        string? cause = n.Out.FirstOrDefault(o => deadProd.Contains(o) || tainted.Contains(o));
                        if (cause is null && n.TypeId is not null && tainted.Contains(n.TypeId) && n.Kind != nameof(SymbolKind.NamedType))
                        {
                            cause = n.TypeId;
                        }

                        if (cause is not null)
                        {
                            _ = tainted.Add(n.Id);
                            n.Cause = _nodes.TryGetValue(cause, out Node? c) ? c.Display : cause;
                            changed = true;
                        }
                    }
                }

                IEnumerable<string> liveTests = _nodes.Values
                    .Where(n => n.IsTest && !tainted.Contains(n.Id) && (n.IsTestMethod || _forcedRoots.Contains(n.Id)))
                    .Select(static n => n.Id);
                HashSet<string> testReach = Reach(liveTests, n => !tainted.Contains(n.Id));
                deadTest = [.. _nodes.Values.Where(n => n.IsTest && !testReach.Contains(n.Id)).Select(static n => n.Id)];

                HashSet<string> nextSeams = [.. _nodes.Values.Where(n => n.Seam && testReach.Contains(n.Id)).Select(static n => n.Id)];
                if (nextSeams.SetEquals(seamsInUse))
                {
                    break;
                }

                seamsInUse = nextSeams;
            }

            return new Result([.. _nodes.Values
                .Where(n => deadProd.Contains(n.Id) || deadTest.Contains(n.Id))
                .OrderBy(static n => n.File, StringComparer.Ordinal)
                .ThenBy(static n => n.Line)]);
        }

        private bool Register(ISymbol sym, Project project, string repo, HashSet<string> axamlWords)
        {
            string? id = sym.GetDocumentationCommentId();
            if (id is null)
            {
                return false;
            }

            bool isTest = project.Name.EndsWith(".Tests", StringComparison.Ordinal);
            if (!_nodes.TryGetValue(id, out Node? node))
            {
                FileLinePositionSpan loc = sym.Locations.First(static l => l.IsInSource && !Workspace.IsGeneratedPath(l.SourceTree?.FilePath)).GetLineSpan();
                node = new Node
                {
                    Id = id,
                    IsTest = isTest,
                    Kind = sym.Kind.ToString(),
                    Display = sym.ToDisplayString(),
                    File = Path.GetRelativePath(repo, loc.Path).Replace('\\', '/'),
                    Line = loc.StartLinePosition.Line + 1,
                    TypeId = sym.ContainingType?.GetDocumentationCommentId(),
                };
                _nodes[id] = node;
            }

            // Roots
            if (sym is IMethodSymbol { Name: "Main" or "BuildAvaloniaApp", IsStatic: true })
            {
                node.Root = true;
            }

            if (isTest && sym is IMethodSymbol { Name: "BuildAvaloniaApp" })
            {
                _ = _forcedRoots.Add(id);
            }

            if (sym is INamedTypeSymbol t && ((!isTest && axamlWords.Contains(t.Name)) || t.GetMembers("Main").Any(static m => m.IsStatic)))
            {
                node.Root = true;
            }

            if (!isTest && axamlWords.Contains(sym.Name)
                && (sym is IPropertySymbol || (sym is IMethodSymbol && project.Name == "MosaicShell.Host")))
            {
                node.WithType = true;
            }

            if (!isTest && keep.Any(r => r.IsMatch(id)))
            {
                node.Seam = true;
            }

            // Members the runtime needs whenever the type is alive
            switch (sym)
            {
                case IMethodSymbol m:
                    if (m.MethodKind is MethodKind.Constructor or MethodKind.StaticConstructor or MethodKind.Destructor
                        or MethodKind.UserDefinedOperator or MethodKind.Conversion
                        || m.Name is "Deconstruct" or "GetEnumerator" or "GetAwaiter" or "Dispose" or "DisposeAsync" or "PrintMembers")
                    {
                        node.WithType = true;
                    }

                    if (m.GetAttributes().Any(static a => a.AttributeClass?.Name is "ModuleInitializerAttribute" or "UnmanagedCallersOnlyAttribute"))
                    {
                        node.Root = true;
                        if (isTest)
                        {
                            // The runtime calls it when the test assembly loads; no test has to reach it.
                            _ = _forcedRoots.Add(id);
                        }
                    }

                    if (IsTestAttribute(m))
                    {
                        node.IsTestMethod = true;
                    }

                    break;
                case IFieldSymbol f when f.ContainingType.TypeKind is TypeKind.Enum or TypeKind.Struct:
                    node.WithType = true;
                    break;
                case IPropertySymbol p when p.ContainingType.IsRecord || (p.SetMethod is not null && IsPureData(p.ContainingType)):
                    node.WithType = true;
                    break;
                default:
                    break;
            }

            if (sym.GetAttributes().Any(static a => a.AttributeClass?.Name?.StartsWith("Json", StringComparison.Ordinal) == true))
            {
                node.WithType = true;
            }

            // Overrides and interface implementations
            ISymbol? baseMember = sym switch
            {
                IMethodSymbol { IsOverride: true } m => m.OverriddenMethod,
                IPropertySymbol { IsOverride: true } p => p.OverriddenProperty,
                IEventSymbol { IsOverride: true } e => e.OverriddenEvent,
                _ => null,
            };
            List<ISymbol> implemented = [];
            switch (sym)
            {
                case IMethodSymbol em:
                    implemented.AddRange(em.ExplicitInterfaceImplementations);
                    break;
                case IPropertySymbol ep:
                    implemented.AddRange(ep.ExplicitInterfaceImplementations);
                    break;
                case IEventSymbol ee:
                    implemented.AddRange(ee.ExplicitInterfaceImplementations);
                    break;
                default:
                    break;
            }

            if (sym.ContainingType is { } ct && sym is not INamedTypeSymbol)
            {
                foreach (INamedTypeSymbol iface in ct.AllInterfaces)
                {
                    foreach (ISymbol im in iface.GetMembers())
                    {
                        if (SymbolEqualityComparer.Default.Equals(ct.FindImplementationForInterfaceMember(im), sym))
                        {
                            implemented.Add(im);
                        }
                    }
                }
            }

            if (baseMember is not null)
            {
                implemented.Add(baseMember);
            }

            foreach (ISymbol b in implemented)
            {
                ISymbol orig = b.OriginalDefinition;
                if (!Workspace.InSource(orig) || node.CondBase is not null)
                {
                    // Implements a framework member, or several source members: keep it with its type.
                    node.WithType = true;
                }
                else
                {
                    node.CondBase = orig.GetDocumentationCommentId();
                }
            }

            return true;
        }

        private static bool IsTestAttribute(ISymbol s)
        {
            return s.GetAttributes().Any(static a =>
            {
                for (INamedTypeSymbol? c = a.AttributeClass; c is not null; c = c.BaseType)
                {
                    if (c.Name is "FactAttribute" or "TheoryAttribute")
                    {
                        return true;
                    }
                }

                return false;
            });
        }

        private static bool IsPureData(INamedTypeSymbol t)
        {
            return t.GetMembers().OfType<IMethodSymbol>().All(static m =>
                m.IsImplicitlyDeclared || m.AssociatedSymbol is not null || m.IsOverride
                || m.MethodKind is MethodKind.Constructor or MethodKind.StaticConstructor);
        }

        /// <summary>Marks the SDK root types and every public type their public surface exposes.</summary>
        private void AddSdkClosure(Compilation comp)
        {
            foreach (ISymbol s in SdkSurface(comp))
            {
                MarkRoot(s);
            }
        }

        /// <summary>The SDK root types, every public type their public surface exposes, and those types' public members.</summary>
        internal static List<ISymbol> SdkSurface(Compilation comp)
        {
            List<ISymbol> surface = [];
            Queue<INamedTypeSymbol> queue = new();
            HashSet<INamedTypeSymbol> seen = [with(SymbolEqualityComparer.Default)];
            foreach (INamedTypeSymbol t in AllTypes(comp.Assembly.GlobalNamespace))
            {
                if (SdkRootTypes.Contains(t.Name) && seen.Add(t))
                {
                    queue.Enqueue(t);
                }
            }

            void Consider(ITypeSymbol? ts)
            {
                switch (ts)
                {
                    case INamedTypeSymbol nt:
                        foreach (ITypeSymbol a in nt.TypeArguments)
                        {
                            Consider(a);
                        }

                        INamedTypeSymbol def = nt.OriginalDefinition;
                        if (Workspace.InSource(def) && def.DeclaredAccessibility == Accessibility.Public && seen.Add(def))
                        {
                            queue.Enqueue(def);
                        }

                        break;
                    case IArrayTypeSymbol at:
                        Consider(at.ElementType);
                        break;
                    default:
                        break;
                }
            }

            while (queue.Count > 0)
            {
                INamedTypeSymbol t = queue.Dequeue();
                surface.Add(t);
                Consider(t.BaseType);
                foreach (INamedTypeSymbol i in t.Interfaces)
                {
                    Consider(i);
                }

                foreach (ISymbol m in t.GetMembers())
                {
                    if ((m.DeclaredAccessibility != Accessibility.Public && t.TypeKind != TypeKind.Interface) || m.IsImplicitlyDeclared)
                    {
                        continue;
                    }

                    surface.Add(m);
                    switch (m)
                    {
                        case IMethodSymbol ms:
                            Consider(ms.ReturnType);
                            foreach (IParameterSymbol p in ms.Parameters)
                            {
                                Consider(p.Type);
                            }

                            break;
                        case IPropertySymbol ps:
                            Consider(ps.Type);
                            foreach (IParameterSymbol p in ps.Parameters)
                            {
                                Consider(p.Type);
                            }

                            break;
                        case IFieldSymbol fs:
                            Consider(fs.Type);
                            break;
                        case IEventSymbol es:
                            Consider(es.Type);
                            break;
                        case INamedTypeSymbol nt when nt.DeclaredAccessibility == Accessibility.Public && seen.Add(nt):
                            queue.Enqueue(nt);
                            break;
                        default:
                            break;
                    }
                }
            }

            return surface;
        }

        private void MarkRoot(ISymbol s)
        {
            if (s.GetDocumentationCommentId() is { } id && _nodes.TryGetValue(id, out Node? n))
            {
                n.Root = true;
            }
        }

        /// <summary>
        /// Adds an edge from the member each name in <paramref name="doc"/> sits in to the symbol the name binds to. One
        /// walk per document binds every name once, far cheaper than a solution-wide reference search per symbol.
        /// Doc comments are trivia and usings are skipped, so neither counts as a use.
        /// </summary>
        private async Task AddReferenceEdges(Document doc)
        {
            bool generated = doc is SourceGeneratedDocument || Workspace.IsGeneratedPath(doc.FilePath);
            SyntaxNode root = (await doc.GetSyntaxRootAsync())!;
            SemanticModel model = (await doc.GetSemanticModelAsync())!;
            List<(string? From, string Target)> edges = [];
            foreach (SyntaxNode node in root.DescendantNodes(static n => n is not UsingDirectiveSyntax))
            {
                IEnumerable<ISymbol> bound = node switch
                {
                    SimpleNameSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax
                        or PrimaryConstructorBaseTypeSyntax or ElementAccessExpressionSyntax or ElementBindingExpressionSyntax
                        => Bound(model.GetSymbolInfo(node)),

                    // Add calls a collection initializer makes implicitly.
                    ExpressionSyntax e when e.Parent is InitializerExpressionSyntax { RawKind: (int)SyntaxKind.CollectionInitializerExpression }
                        => Bound(model.GetCollectionInitializerSymbolInfo(e)),
                    _ => [],
                };
                foreach (ISymbol sym in bound)
                {
                    if (TargetId(sym) is { } targetId)
                    {
                        edges.Add((generated ? null : EnclosingMember(model, node), targetId));
                    }
                }
            }

            lock (_gate)
            {
                foreach ((string? fromId, string targetId) in edges)
                {
                    if (fromId is null || !_nodes.TryGetValue(fromId, out Node? from))
                    {
                        // Generated code, assembly attributes and the like: keep the target.
                        _ = _forcedRoots.Add(targetId);
                    }
                    else if (fromId != targetId)
                    {
                        _ = from.Out.Add(targetId);
                    }
                }
            }
        }

        private static IEnumerable<ISymbol> Bound(SymbolInfo info)
        {
            // Candidates cover method groups, as in nameof(Type.Method) or a delegate conversion.
            return info.Symbol is { } s ? [s] : info.CandidateSymbols;
        }

        /// <summary>The node a bound symbol counts against, or null for locals, parameters and symbols outside the graph.</summary>
        private string? TargetId(ISymbol sym)
        {
            ISymbol? target = sym is IAliasSymbol alias ? alias.Target : sym;
            if (target is ILocalSymbol or IParameterSymbol or IRangeVariableSymbol or ILabelSymbol or ITypeParameterSymbol
                or INamespaceSymbol or IDiscardSymbol or IMethodSymbol { MethodKind: MethodKind.LocalFunction or MethodKind.AnonymousFunction })
            {
                return null;
            }

            if (target is IMethodSymbol { ReducedFrom: { } unreduced })
            {
                target = unreduced;
            }

            target = target.OriginalDefinition;
            if (target is IMethodSymbol { AssociatedSymbol: { } assoc })
            {
                target = assoc;
            }

            // Implicit members (default constructors, record members) are not nodes: credit the nearest registered container.
            while (target is not null && (target.GetDocumentationCommentId() is not { } tid || !_nodes.ContainsKey(tid)))
            {
                target = target.ContainingSymbol is INamespaceSymbol ? null : target.ContainingSymbol;
            }

            return target?.GetDocumentationCommentId();
        }

        /// <summary>The id of the member <paramref name="node"/> sits in, or null when it sits outside any member.</summary>
        private static string? EnclosingMember(SemanticModel model, SyntaxNode node)
        {
            ISymbol? enclosing = null;

            // An attribute on a member belongs to that member, not to the enclosing type.
            if (node.FirstAncestorOrSelf<AttributeListSyntax>()?.Parent is { } attributed)
            {
                enclosing = Normalize(attributed switch
                {
                    BaseFieldDeclarationSyntax f => model.GetDeclaredSymbol(f.Declaration.Variables[0]),
                    ParameterSyntax p => model.GetDeclaredSymbol(p)?.ContainingSymbol,
                    MemberDeclarationSyntax m => model.GetDeclaredSymbol(m),
                    AccessorDeclarationSyntax a => model.GetDeclaredSymbol(a),
                    _ => null,
                });
            }

            enclosing ??= Normalize(model.GetEnclosingSymbol(node.SpanStart));
            return enclosing?.GetDocumentationCommentId() is { Length: > 0 } id ? id : null;
        }

        private static ISymbol? Normalize(ISymbol? s)
        {
            while (s is not null)
            {
                switch (s)
                {
                    case INamespaceSymbol:
                        return null;
                    case IMethodSymbol { MethodKind: MethodKind.AnonymousFunction or MethodKind.LocalFunction }:
                    case ILocalSymbol or IParameterSymbol or IRangeVariableSymbol:
                        s = s.ContainingSymbol;
                        continue;
                    case IMethodSymbol { AssociatedSymbol: { } a }:
                        return a;
                    case INamedTypeSymbol or IMethodSymbol or IPropertySymbol or IFieldSymbol or IEventSymbol:
                        return s.ContainingType is null && s is not INamedTypeSymbol ? null : s.OriginalDefinition;
                    default:
                        s = s.ContainingSymbol;
                        continue;
                }
            }

            return null;
        }

        internal static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceSymbol ns)
        {
            foreach (INamedTypeSymbol t in ns.GetTypeMembers())
            {
                foreach (INamedTypeSymbol x in Nested(t))
                {
                    yield return x;
                }
            }

            foreach (INamespaceSymbol n in ns.GetNamespaceMembers())
            {
                foreach (INamedTypeSymbol x in AllTypes(n))
                {
                    yield return x;
                }
            }
        }

        private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol t)
        {
            yield return t;
            foreach (INamedTypeSymbol n in t.GetTypeMembers())
            {
                foreach (INamedTypeSymbol x in Nested(n))
                {
                    yield return x;
                }
            }
        }

        [GeneratedRegex("[A-Za-z_][A-Za-z0-9_]*")]
        private static partial Regex Identifier();
    }
}
