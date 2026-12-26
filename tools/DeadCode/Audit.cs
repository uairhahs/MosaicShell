using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace MosaicShell.DeadCode
{
    /// <summary>
    /// The findings reachability cannot give: code that is reached but does nothing useful. A member can be live because
    /// something assigns it, a parameter because every caller passes the same value, a branch because its flag is a
    /// constant. Uses are counted over the Windows and the portable build together, production and tests apart.
    /// Comments and docs are read too: a name in one that nothing defines any more is a stale comment.
    /// </summary>
    internal sealed partial class Audit(List<Audit.Accepted> exceptions)
    {
        /// <summary>
        /// Rules that report without failing: a helper called twice with one size, or a flag a test observes, can be
        /// right. Every other rule has to be clean.
        /// </summary>
        private static readonly string[] AdvisoryRules = ["duplicate-body", "ignored-result", "single-value-parameter", "test-only"];

        /// <summary>Bodies shorter than this many tokens repeat by accident.</summary>
        private const int DuplicateMinTokens = 45;

        private static readonly string[] TextFiles =
            [".axaml", ".csproj", ".css", ".html", ".iss", ".js", ".json", ".props", ".ps1", ".sh", ".ts", ".txt", ".xml", ".yml", ".yaml"];

        private readonly ConcurrentDictionary<string, Member> _members = [];
        private readonly ConcurrentDictionary<string, Param> _params = [];
        private readonly ConcurrentDictionary<string, List<string>> _bodies = [];
        private readonly ConcurrentDictionary<string, byte> _names = [];
        private readonly ConcurrentDictionary<string, Comment> _comments = [];
        private readonly ConcurrentBag<string> _identical = [];
        private readonly ConcurrentDictionary<string, string> _discards = [];
        private readonly HashSet<string> _sdk = [];
        private HashSet<string> _axaml = [];
        private string _repo = "";

        internal sealed record Finding(string Rule, string Where, string What)
        {
            public bool Fails => !AdvisoryRules.Contains(Rule);
        }

        /// <summary>One line of audit-keep.txt: a rule, and the findings of it to accept.</summary>
        internal sealed class Accepted(string rule, string pattern)
        {
            private readonly Regex _pattern = new(pattern, RegexOptions.CultureInvariant);

            public string Text => $"{rule} {pattern}";

            public bool Used { get; private set; }

            public static List<Accepted> Read(string path)
            {
                return !File.Exists(path)
                    ? []
                    : [.. File.ReadAllLines(path)
                        .Select(static l => l.Trim())
                        .Where(static l => l.Length > 0 && !l.StartsWith('#'))
                        .Select(static l => l.Split(' ', 2, StringSplitOptions.TrimEntries))
                        .Select(static p => p.Length == 2 ? new Accepted(p[0], p[1]) : throw new FormatException($"audit-keep.txt: '{p[0]}' has no pattern"))];
            }

            public bool Accepts(string findingRule, string what)
            {
                bool match = findingRule == rule && _pattern.IsMatch(what);
                Used |= match;
                return match;
            }
        }

        private sealed record Comment(string Where, string Text, bool IsDoc);

        private sealed class Member
        {
            public required string Display;
            public required string Where;
            public required ISymbol Symbol;
            public required bool Sdk;
            public int ProdReads;
            public int ProdWrites;
            public int ProdNames;
            public int TestUses;
            public int ResultUsed;
            public int ResultIgnored;
        }

        private sealed class Param
        {
            public required string Display;
            public required string Where;
            public required bool Optional;
            public int Explicit;
            public int TestExplicit;
            public int Calls;
            public bool Opaque;
            public readonly HashSet<string> Values = [];
        }

        public async Task Load(string sln)
        {
            _repo = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sln)!, ".."));
            _axaml = Analysis.ReadAxamlWords(Path.GetDirectoryName(sln)!);
            foreach (bool portable in Workspace.Platforms)
            {
                (Microsoft.CodeAnalysis.MSBuild.MSBuildWorkspace ws, Solution solution) = await Workspace.Open(sln, portable);
                using (ws)
                {
                    List<(Project Project, Compilation Compilation)> compiled = await Workspace.Compile(solution, portable);
                    foreach ((Project project, Compilation comp) in compiled)
                    {
                        AddMetadataNames(comp);
                        foreach (ISymbol s in Analysis.SdkSurface(comp))
                        {
                            _ = _sdk.Add(s.GetDocumentationCommentId() ?? "");
                        }

                        if (!IsTest(project.Name))
                        {
                            Declare(comp);
                        }
                    }

                    foreach ((Project project, Compilation comp) in compiled)
                    {
                        _ = Parallel.ForEach(comp.SyntaxTrees, tree => Walk(comp, tree, IsTest(project.Name)));
                    }
                }
            }

            await ReadOtherFiles();
        }

        /// <summary>
        /// Every word of the scripts, projects, XAML and web files, so a comment may name what they define; and every
        /// Markdown file, whose code spans are checked like comments.
        /// </summary>
        private async Task ReadOtherFiles()
        {
            ProcessStartInfo psi = new("git") { WorkingDirectory = _repo, RedirectStandardOutput = true };
            foreach (string arg in (string[])["ls-files", "--cached", "--others", "--exclude-standard"])
            {
                psi.ArgumentList.Add(arg);
            }

            using Process git = Process.Start(psi)!;
            string[] files = (await git.StandardOutput.ReadToEndAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            await git.WaitForExitAsync();
            foreach (string file in files.Where(f => File.Exists(Path.Combine(_repo, f)) && !f.StartsWith("tools/DeadCode/", StringComparison.Ordinal)))
            {
                foreach (Match m in Word().Matches(file))
                {
                    _ = _names.TryAdd(m.Value, 0);
                }

                if (file.EndsWith(".md", StringComparison.Ordinal))
                {
                    int number = 0;
                    foreach (string line in await File.ReadAllLinesAsync(Path.Combine(_repo, file)))
                    {
                        number++;
                        if (string.Join(' ', CodeSpan().Matches(line).Select(static m => m.Value)) is { Length: > 0 } spans)
                        {
                            _ = _comments.TryAdd($"{file}:{number}", new Comment($"{file}:{number}", spans, IsDoc: true));
                        }
                    }
                }
                else if (TextFiles.Contains(Path.GetExtension(file)))
                {
                    foreach (Match m in Word().Matches(await File.ReadAllTextAsync(Path.Combine(_repo, file))))
                    {
                        _ = _names.TryAdd(m.Value, 0);
                    }
                }
            }
        }

        private static bool IsTest(string project)
        {
            return project.EndsWith(".Tests", StringComparison.Ordinal);
        }

        private string At(SyntaxTree tree, int position)
        {
            FileLinePositionSpan span = tree.GetLineSpan(new Microsoft.CodeAnalysis.Text.TextSpan(position, 0));
            return $"{Path.GetRelativePath(_repo, span.Path).Replace('\\', '/')}:{span.StartLinePosition.Line + 1}";
        }

        private string At(ISymbol s)
        {
            Location l = s.Locations.First(static l => l.IsInSource && !Workspace.IsGeneratedPath(l.SourceTree?.FilePath));
            return At(l.SourceTree!, l.SourceSpan.Start);
        }

        private void Declare(Compilation comp)
        {
            foreach (INamedTypeSymbol type in Analysis.AllTypes(comp.Assembly.GlobalNamespace))
            {
                foreach (ISymbol declared in type.GetMembers())
                {
                    // [ObservableProperty] on a field: what counts is who uses the property generated from it.
                    ISymbol m = declared is IFieldSymbol f && f.GetAttributes().Any(static a => a.AttributeClass?.Name == "ObservablePropertyAttribute")
                        ? type.GetMembers(char.ToUpperInvariant(f.Name.TrimStart('_')[0]) + f.Name.TrimStart('_')[1..]).FirstOrDefault() ?? declared
                        : declared;
                    if (!Workspace.InSource(declared) || m is INamedTypeSymbol || m.GetDocumentationCommentId() is not { } id
                        || m is IMethodSymbol { AssociatedSymbol: not null }
                        || m.Name == "EqualityContract" || (m.IsImplicitlyDeclared && m is not IPropertySymbol))
                    {
                        continue;
                    }

                    _ = _members.TryAdd(id, new Member { Display = m.ToDisplayString(), Where = At(declared), Symbol = m, Sdk = _sdk.Contains(id) });
                    if (m is IMethodSymbol method)
                    {
                        foreach (IParameterSymbol p in method.Parameters)
                        {
                            _ = _params.TryAdd($"{id}#{p.Ordinal}", new Param
                            {
                                Display = $"{method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat)} -> {p.Name}",
                                Where = At(m),
                                Optional = p.IsOptional,
                                Opaque = Fixed(method) || _sdk.Contains(id) || p.RefKind != RefKind.None || p.IsParams,
                            });
                        }
                    }
                }
            }
        }

        /// <summary>The signature is not this member's to change: an override, an implementation or an entry point.</summary>
        private static bool Fixed(ISymbol m)
        {
            return m.IsOverride || m.IsVirtual || m.IsAbstract || m.Name == "Main" || m.IsExtern
                || m is IMethodSymbol { ExplicitInterfaceImplementations.Length: > 0 }
                || m is IPropertySymbol { ExplicitInterfaceImplementations.Length: > 0 }
                || (m.ContainingType is { } t && t.AllInterfaces.SelectMany(static i => i.GetMembers())
                    .Any(im => SymbolEqualityComparer.Default.Equals(t.FindImplementationForInterfaceMember(im), m)));
        }

        private void Walk(Compilation comp, SyntaxTree tree, bool test)
        {
            SemanticModel model = comp.GetSemanticModel(tree);
            SyntaxNode root = tree.GetRoot();
            bool generated = Workspace.IsGeneratedPath(tree.FilePath);
            if (!generated)
            {
                Comments(tree, root);
            }

            foreach (SyntaxNode node in root.DescendantNodes(static n => n is not UsingDirectiveSyntax))
            {
                if (node is SimpleNameSyntax name)
                {
                    SymbolInfo info = model.GetSymbolInfo(name);
                    foreach (ISymbol s in info.Symbol is { } one ? [one] : info.CandidateSymbols)
                    {
                        Count(s, name, test || generated);
                    }
                }

                if (node is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax
                    or PrimaryConstructorBaseTypeSyntax or AttributeSyntax)
                {
                    Call(model, node, test);
                }

                if (!generated && !test && node is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax)
                {
                    Body(tree, node);
                }

                if (!generated && node is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.Text: "_" }, Right: IdentifierNameSyntax r } }
                    && model.GetSymbolInfo(r).Symbol is IParameterSymbol { ContainingSymbol: IMethodSymbol owner } parameter && !Fixed(owner))
                {
                    _ = _discards.TryAdd(At(tree, node.SpanStart), $"{owner.OriginalDefinition.GetDocumentationCommentId()}#{parameter.Ordinal}");
                }

                if (!generated && node is ConditionalExpressionSyntax c && SyntaxFactory.AreEquivalent(c.WhenTrue, c.WhenFalse))
                {
                    _identical.Add(At(tree, node.SpanStart));
                }

                if (!generated && node is IfStatementSyntax { Else: { } e } i && SyntaxFactory.AreEquivalent(i.Statement, e.Statement))
                {
                    _identical.Add(At(tree, node.SpanStart));
                }
            }
        }

        private Member? Find(ISymbol s)
        {
            s = s is IMethodSymbol { ReducedFrom: { } r } ? r : s;
            s = s is IMethodSymbol { AssociatedSymbol: { } a } ? a : s;
            return s.OriginalDefinition.GetDocumentationCommentId() is { } id && _members.TryGetValue(id, out Member? m) ? m : null;
        }

        private void Count(ISymbol s, SimpleNameSyntax name, bool test)
        {
            if (Find(s) is not { } m)
            {
                return;
            }

            if (test)
            {
                _ = Interlocked.Increment(ref m.TestUses);
                return;
            }

            ExpressionSyntax whole = name;
            while ((whole.Parent is MemberAccessExpressionSyntax ma && ma.Name == whole)
                || (whole.Parent is MemberBindingExpressionSyntax mb && mb.Name == whole)
                || whole.Parent is ParenthesizedExpressionSyntax)
            {
                whole = (ExpressionSyntax)whole.Parent;
            }

            bool nameOf = name.Ancestors().OfType<InvocationExpressionSyntax>().Any(static i => i.Expression is IdentifierNameSyntax { Identifier.Text: "nameof" });
            bool write = whole.Parent is AssignmentExpressionSyntax a && a.Left == whole
                && (a.IsKind(SyntaxKind.SimpleAssignmentExpression) || a.Parent is ExpressionStatementSyntax)
                && s is not IEventSymbol;
            write |= whole.Parent is PostfixUnaryExpressionSyntax { Parent: ExpressionStatementSyntax } or PrefixUnaryExpressionSyntax { Parent: ExpressionStatementSyntax };
            _ = nameOf ? Interlocked.Increment(ref m.ProdNames)
                : write ? Interlocked.Increment(ref m.ProdWrites)
                : Interlocked.Increment(ref m.ProdReads);
            if (s is IMethodSymbol && whole.Parent is not InvocationExpressionSyntax)
            {
                // A method group: its signature is fixed by the delegate and its result goes to an unseen caller.
                _ = Interlocked.Increment(ref m.ResultUsed);
                MarkOpaque(s);
            }
        }

        private void MarkOpaque(ISymbol s)
        {
            if (s.OriginalDefinition.GetDocumentationCommentId() is { } id)
            {
                foreach (IParameterSymbol p in ((IMethodSymbol)s.OriginalDefinition).Parameters)
                {
                    if (_params.TryGetValue($"{id}#{p.Ordinal}", out Param? q))
                    {
                        q.Opaque = true;
                    }
                }
            }
        }

        private void Call(SemanticModel model, SyntaxNode node, bool test)
        {
            IOperation? op = model.GetOperation(node);
            (IMethodSymbol? target, IEnumerable<IArgumentOperation> args) = op switch
            {
                IInvocationOperation i => (i.TargetMethod, i.Arguments),
                IObjectCreationOperation o => (o.Constructor, o.Arguments),
                _ => ((IMethodSymbol?)null, (IEnumerable<IArgumentOperation>)[]),
            };
            if (target is null)
            {
                return;
            }

            IMethodSymbol def = (target.ReducedFrom ?? target).OriginalDefinition;
            if (def.GetDocumentationCommentId() is not { } id || !_members.TryGetValue(id, out Member? m))
            {
                return;
            }

            if (def.MethodKind == MethodKind.Constructor)
            {
                _ = test ? Interlocked.Increment(ref m.TestUses) : Interlocked.Increment(ref m.ProdReads);
            }

            if (test)
            {
                foreach (IArgumentOperation arg in args.Where(static a => a.ArgumentKind == ArgumentKind.Explicit))
                {
                    if (arg.Parameter is { } tp && _params.TryGetValue($"{id}#{tp.Ordinal}", out Param? tq))
                    {
                        _ = Interlocked.Increment(ref tq.TestExplicit);
                    }
                }

                return;
            }

            SyntaxNode? user = node.Parent is ConditionalAccessExpressionSyntax conditional ? conditional.Parent : node.Parent;
            bool ignored = user is ExpressionStatementSyntax
                or AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.Text: "_" } };
            _ = ignored ? Interlocked.Increment(ref m.ResultIgnored) : Interlocked.Increment(ref m.ResultUsed);

            foreach (IArgumentOperation arg in args)
            {
                if (arg.Parameter is not { } p || !_params.TryGetValue($"{id}#{p.Ordinal}", out Param? q))
                {
                    continue;
                }

                lock (q)
                {
                    q.Calls++;
                    q.Explicit += arg.ArgumentKind == ArgumentKind.Explicit ? 1 : 0;
                    IOperation v = arg.Value;
                    while (v is IConversionOperation conv)
                    {
                        v = conv.Operand;
                    }

                    _ = q.Values.Add(v.ConstantValue is { HasValue: true } k ? $"const {k.Value ?? "null"}"
                        : v is IFieldReferenceOperation { Field.IsStatic: true } f ? f.Field.ToDisplayString()
                        : v is IDefaultValueOperation ? "default"
                        : $"expr {arg.Syntax.SyntaxTree.FilePath}{arg.Syntax.SpanStart}");
                }
            }
        }

        private void Body(SyntaxTree tree, SyntaxNode node)
        {
            SyntaxNode? body = node switch
            {
                BaseMethodDeclarationSyntax m => (SyntaxNode?)m.Body ?? m.ExpressionBody,
                AccessorDeclarationSyntax a => (SyntaxNode?)a.Body ?? a.ExpressionBody,
                LocalFunctionStatementSyntax l => (SyntaxNode?)l.Body ?? l.ExpressionBody,
                _ => null,
            };
            if (body is null)
            {
                return;
            }

            List<SyntaxToken> tokens = [.. body.DescendantTokens()];
            if (tokens.Count < DuplicateMinTokens)
            {
                return;
            }

            string key = string.Join(' ', tokens.Select(static t => t.Text));
            List<string> at = _bodies.GetOrAdd(key, static _ => []);
            string where = At(tree, node.SpanStart);
            lock (at)
            {
                if (!at.Contains(where))
                {
                    at.Add(where);
                }
            }
        }

        private void Comments(SyntaxTree tree, SyntaxNode root)
        {
            foreach (SyntaxToken t in root.DescendantTokens())
            {
                if (t.IsKind(SyntaxKind.IdentifierToken) || t.IsKind(SyntaxKind.StringLiteralToken))
                {
                    foreach (Match m in Word().Matches(t.ValueText))
                    {
                        _ = _names.TryAdd(m.Value, 0);
                    }
                }
            }

            foreach (SyntaxTrivia t in root.DescendantTrivia())
            {
                bool doc = t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
                if (doc || t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia))
                {
                    string where = At(tree, t.SpanStart);
                    _ = _comments.TryAdd(where, new Comment(where, t.ToFullString(), doc));
                }
            }
        }

        /// <summary>Type and member names of every referenced assembly, so a comment that names a framework API is not stale.</summary>
        private void AddMetadataNames(Compilation comp)
        {
            foreach (PortableExecutableReference r in comp.References.OfType<PortableExecutableReference>())
            {
                if (r.FilePath is null || !_names.TryAdd(r.FilePath, 0))
                {
                    continue;
                }

                using FileStream fs = File.OpenRead(r.FilePath);
                using PEReader pe = new(fs);
                if (!pe.HasMetadata)
                {
                    continue;
                }

                MetadataReader md = pe.GetMetadataReader();
                foreach (TypeDefinitionHandle h in md.TypeDefinitions)
                {
                    TypeDefinition t = md.GetTypeDefinition(h);
                    _ = _names.TryAdd(md.GetString(t.Name).Split('`')[0], 0);
                    foreach (MethodDefinitionHandle m in t.GetMethods())
                    {
                        _ = _names.TryAdd(md.GetString(md.GetMethodDefinition(m).Name), 0);
                    }

                    foreach (PropertyDefinitionHandle p in t.GetProperties())
                    {
                        _ = _names.TryAdd(md.GetString(md.GetPropertyDefinition(p).Name), 0);
                    }

                    foreach (FieldDefinitionHandle f in t.GetFields())
                    {
                        _ = _names.TryAdd(md.GetString(md.GetFieldDefinition(f).Name), 0);
                    }
                }
            }
        }

        public List<Finding> Evaluate()
        {
            List<Finding> found = [];
            void Add(string rule, string where, string what)
            {
                if (!exceptions.Any(e => e.Accepts(rule, what)))
                {
                    found.Add(new Finding(rule, where, what));
                }
            }

            foreach (Member m in _members.Values.Where(static m => !m.Sdk))
            {
                ISymbol s = m.Symbol;
                bool external = _axaml.Contains(s.Name) || IsInterop(s.ContainingType) || s.ContainingType.Name.StartsWith("Fake", StringComparison.Ordinal)
                    || s.GetAttributes().Any(static a => a.AttributeClass?.Name.StartsWith("Json", StringComparison.Ordinal) == true);
                if (s is IPropertySymbol or IFieldSymbol && s.ContainingType.TypeKind != TypeKind.Enum && !Fixed(s) && !external && m.ProdReads == 0)
                {
                    Add(m.ProdWrites > 0 ? "write-only" : m.TestUses > 0 ? "test-only" : "never-read", m.Where, $"{m.Display} (writes {m.ProdWrites}, tests {m.TestUses})");
                }
                else if (s is IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } && m.ProdReads == 0)
                {
                    Add("enum-member", m.Where, $"{m.Display} (tests {m.TestUses})");
                }
                else if (s is IMethodSymbol { MethodKind: MethodKind.Constructor, IsImplicitlyDeclared: false } && m.ProdReads == 0
                    && !_axaml.Contains(s.ContainingType.Name))
                {
                    Add("constructor", m.Where, $"{m.Display} (tests {m.TestUses})");
                }
                else if (s is IMethodSymbol { MethodKind: MethodKind.Ordinary, ReturnsVoid: false } method && !Fixed(s) && m.ResultUsed == 0 && m.ResultIgnored > 0
                    && method.ReturnType.Name != "Task")
                {
                    Add("ignored-result", m.Where, $"{m.Display} ({m.ResultIgnored} calls)");
                }

                if (!Fixed(s) && ConstantBool(s) is { } value)
                {
                    Add("fixed-flag", m.Where, $"{m.Display} is always {value} (prod reads {m.ProdReads}, tests {m.TestUses})");
                }
            }

            foreach (Param p in _params.Values.Where(static p => !p.Opaque && p.Calls > 0))
            {
                if (p.Optional && p.Explicit == 0)
                {
                    // A parameter only tests pass is a seam (a fake clock, a temp folder), not dead.
                    if (p.TestExplicit == 0)
                    {
                        Add("default-only-parameter", p.Where, $"{p.Display}: no caller passes it ({p.Calls} calls)");
                    }
                }
                else if (p.Values.Count == 1 && !p.Values.First().StartsWith("expr", StringComparison.Ordinal) && p.Calls > 1)
                {
                    Add("single-value-parameter", p.Where, $"{p.Display}: always {p.Values.First()} ({p.Calls} calls, {p.TestExplicit} from tests)");
                }
            }

            foreach ((string where, string key) in _discards)
            {
                if (_params.TryGetValue(key, out Param? p) && !p.Opaque)
                {
                    Add("discarded-parameter", where, $"{p.Display}: assigned to _ and nothing else");
                }
            }

            foreach (List<string> at in _bodies.Values.Where(static l => l.Count > 1))
            {
                Add("duplicate-body", at.Min(StringComparer.Ordinal)!, string.Join(", ", at.Order(StringComparer.Ordinal)));
            }

            foreach (string at in _identical.Distinct())
            {
                Add("identical-branches", at, "both branches are the same");
            }

            foreach (Comment c in _comments.Values)
            {
                foreach (string line in c.Text.Split('\n').Where(static l => CodeLine().IsMatch(l)).Take(c.IsDoc ? 0 : 1))
                {
                    Add("commented-out-code", c.Where, line.Trim());
                }

                foreach (string word in Pascal().Matches(c.Text).Select(static m => m.Value).Where(w => !_names.ContainsKey(w)).Distinct())
                {
                    Add("comment-names-nothing", c.Where, word);
                }
            }

            foreach (Accepted e in exceptions.Where(static e => !e.Used))
            {
                found.Add(new Finding("unused-exception", "tools/DeadCode/audit-keep.txt:1", e.Text));
            }

            return [.. found.OrderBy(static f => f.Rule, StringComparer.Ordinal).ThenBy(static f => f.Where, StringComparer.Ordinal)];
        }

        /// <summary>The layout belongs to an operating system call, which reads every field.</summary>
        private static bool IsInterop(INamedTypeSymbol t)
        {
            return t.GetAttributes().Any(static a => a.AttributeClass?.Name == "StructLayoutAttribute") || (t.TypeKind == TypeKind.Struct && !t.IsRecord && !t.IsReadOnly);
        }

        /// <summary>The value of a bool constant, or of a member whose whole body is a literal.</summary>
        private static bool? ConstantBool(ISymbol s)
        {
            // Compiled per platform or configuration: the value this build sees is not the only one.
            if (s.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not { } declared
                || declared.FirstAncestorOrSelf<MemberDeclarationSyntax>() is not { } member || member.ContainsDirectives
                || member.GetLeadingTrivia().Any(static t => t.IsDirective))
            {
                return null;
            }

            if (s is IFieldSymbol { HasConstantValue: true, ConstantValue: bool b })
            {
                return b;
            }

            ExpressionSyntax? e = declared switch
            {
                MethodDeclarationSyntax m => m.ExpressionBody?.Expression ?? Only(m.Body),
                PropertyDeclarationSyntax { ExpressionBody: { } x } => x.Expression,
                PropertyDeclarationSyntax { AccessorList.Accessors: [{ Keyword.RawKind: (int)SyntaxKind.GetKeyword } g] } => g.ExpressionBody?.Expression ?? Only(g.Body),
                _ => null,
            };
            return e?.Kind() switch
            {
                SyntaxKind.TrueLiteralExpression => true,
                SyntaxKind.FalseLiteralExpression => false,
                _ => null,
            };

            static ExpressionSyntax? Only(BlockSyntax? block)
            {
                return block?.Statements is [ReturnStatementSyntax r] ? r.Expression : null;
            }
        }

        public static async Task Write(List<Finding> found, string outDir)
        {
            _ = Directory.CreateDirectory(outDir);
            StringBuilder sb = new();
            foreach (Finding f in found)
            {
                _ = sb.Append(f.Rule).Append('\t').Append(f.Where).Append('\t').AppendLine(f.What.ReplaceLineEndings(" "));
            }

            await File.WriteAllTextAsync(Path.Combine(outDir, "audit.tsv"), sb.ToString());
        }

        [GeneratedRegex("[A-Za-z_][A-Za-z0-9_]*")]
        private static partial Regex Word();

        [GeneratedRegex("`[^`]+`")]
        private static partial Regex CodeSpan();

        /// <summary>A name with at least two humps: a plain capitalised word proves nothing.</summary>
        [GeneratedRegex(@"\b[A-Z][a-z0-9]+(?:[A-Z][A-Za-z0-9]*)+\b")]
        private static partial Regex Pascal();

        [GeneratedRegex(@"^\s*//+\s*(?:[\w.\[\]<>]+\s*(?:=|\+=)\s*.+;|[\w.]+\(.*\);|(?:var|if|for|foreach|return|await|using)\b.*[;{)]|[{}])\s*$")]
        private static partial Regex CodeLine();
    }
}
