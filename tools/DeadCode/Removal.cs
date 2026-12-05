using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MosaicShell.DeadCode
{
    /// <summary>
    /// Deletes the declarations a check listed in dead-ids.txt (a file whose every top-level type goes is deleted),
    /// then the usings that became unnecessary on both platforms. Review the diff: doc mentions are not touched.
    /// </summary>
    internal static class Removal
    {
        public static async Task Run(Options options)
        {
            if (!File.Exists(options.IdsFile))
            {
                throw new FileNotFoundException("run check first", options.IdsFile);
            }

            HashSet<string> ids = [.. File.ReadAllLines(options.IdsFile).Where(static l => l.Length > 0)];
            HashSet<string> edited = await RemoveDeclarations(options.Solution, ids);
            await RemoveUnnecessaryUsings(options.Solution, edited);
        }

        private static async Task<HashSet<string>> RemoveDeclarations(string sln, HashSet<string> ids)
        {
            Dictionary<string, List<(int Start, int End)>> spans = [with(StringComparer.OrdinalIgnoreCase)];
            HashSet<string> deleteFiles = [with(StringComparer.OrdinalIgnoreCase)];
            foreach (bool portable in Workspace.Platforms)
            {
                (Microsoft.CodeAnalysis.MSBuild.MSBuildWorkspace ws, Solution solution) = await Workspace.Open(sln, portable);
                using (ws)
                {
                    foreach ((Project _, Compilation comp) in await Workspace.Compile(solution, portable))
                    {
                        foreach (SyntaxTree tree in comp.SyntaxTrees)
                        {
                            if (Workspace.IsGeneratedPath(tree.FilePath))
                            {
                                continue;
                            }

                            CompilationUnitSyntax root = (CompilationUnitSyntax)await tree.GetRootAsync();
                            SemanticModel model = comp.GetSemanticModel(tree);
                            List<SyntaxNode> removed = [];
                            foreach (SyntaxNode d in root.DescendantNodes(static n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax or TypeDeclarationSyntax)
                                .Where(static n => n is MemberDeclarationSyntax and not BaseNamespaceDeclarationSyntax and not GlobalStatementSyntax))
                            {
                                if (!DeclaredSymbols(model, d).Any(s => s.GetDocumentationCommentId() is { } id && ids.Contains(id)))
                                {
                                    continue;
                                }

                                if (d is FieldDeclarationSyntax { Declaration.Variables.Count: > 1 })
                                {
                                    Console.Error.WriteLine($"skipped a multi-variable field in {tree.FilePath}; remove it by hand");
                                    continue;
                                }

                                removed.Add(d);
                            }

                            // Drop nodes nested inside another removed node.
                            removed = [.. removed.Where(n => !removed.Any(o => o != n && o.Span.Contains(n.Span)))];
                            if (removed.Count == 0)
                            {
                                continue;
                            }

                            List<SyntaxNode> topLevel = [.. root.DescendantNodes(static n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
                                .Where(static n => n is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)];
                            if (topLevel.Count > 0 && topLevel.All(removed.Contains))
                            {
                                _ = deleteFiles.Add(tree.FilePath);
                                continue;
                            }

                            List<(int, int)> list = spans.TryGetValue(tree.FilePath, out List<(int, int)>? l) ? l : spans[tree.FilePath] = [];
                            list.AddRange(removed.Select(RemovalSpan));
                        }
                    }
                }
            }

            foreach (string f in deleteFiles)
            {
                File.Delete(f);
                Console.WriteLine($"deleted {f}");
            }

            HashSet<string> edited = [with(StringComparer.OrdinalIgnoreCase)];
            foreach ((string file, List<(int Start, int End)> list) in spans)
            {
                if (deleteFiles.Contains(file))
                {
                    continue;
                }

                string text = File.ReadAllText(file);
                List<(int Start, int End)> merged = [.. list.Distinct().OrderByDescending(static s => s.Start)];
                merged = [.. merged.Where(s => !merged.Any(o => o != s && o.Start <= s.Start && o.End >= s.End))];
                foreach ((int start, int end) in merged)
                {
                    text = TidyAround(text.Remove(start, end - start), start);
                }

                File.WriteAllText(file, text);
                _ = edited.Add(Path.GetFullPath(file));
                Console.WriteLine($"edited {file} ({merged.Count})");
            }

            return edited;
        }

        private static IEnumerable<ISymbol> DeclaredSymbols(SemanticModel model, SyntaxNode d)
        {
            if (d is BaseFieldDeclarationSyntax f)
            {
                foreach (VariableDeclaratorSyntax v in f.Declaration.Variables)
                {
                    if (model.GetDeclaredSymbol(v) is { } s)
                    {
                        yield return s;
                    }
                }
            }
            else if (model.GetDeclaredSymbol(d) is { } s)
            {
                yield return s;
            }
        }

        private static (int, int) RemovalSpan(SyntaxNode node)
        {
            int start = node.FullSpan.Start;
            SyntaxTriviaList leading = node.GetLeadingTrivia();

            // Keep any preprocessor directive (and what precedes it) in the leading trivia.
            for (int i = leading.Count - 1; i >= 0; i--)
            {
                if (leading[i].IsDirective || leading[i].IsKind(SyntaxKind.DisabledTextTrivia))
                {
                    start = leading[i].FullSpan.End;
                    break;
                }
            }

            return (start, node.FullSpan.End);
        }

        /// <summary>Collapses a blank line the removal left behind.</summary>
        private static string TidyAround(string text, int pos)
        {
            bool BlankAt(int p, out int end)
            {
                end = p;
                while (end < text.Length && text[end] is ' ' or '\t')
                {
                    end++;
                }

                if (end < text.Length && text[end] == '\r')
                {
                    end++;
                }

                if (end < text.Length && text[end] == '\n')
                {
                    end++;
                    return true;
                }

                return false;
            }

            string PrevLine(int p)
            {
                if (p <= 0)
                {
                    return "";
                }

                int e = p - 1;
                if (e >= 0 && text[e] == '\n')
                {
                    e--;
                }

                if (e >= 0 && text[e] == '\r')
                {
                    e--;
                }

                int s = e;
                while (s >= 0 && text[s] != '\n')
                {
                    s--;
                }

                return text.Substring(s + 1, e - s);
            }

            int NextNonSpace(int p)
            {
                while (p < text.Length && text[p] is ' ' or '\t')
                {
                    p++;
                }

                return p;
            }

            if (BlankAt(pos, out int blankEnd))
            {
                string prev = PrevLine(pos).Trim();
                int ne = NextNonSpace(blankEnd);
                bool nextCloses = ne < text.Length && text[ne] == '}';
                if (prev.Length == 0 || prev.EndsWith('{') || nextCloses || BlankAt(blankEnd, out _))
                {
                    text = text.Remove(pos, blankEnd - pos);
                }
            }
            else
            {
                // The removal ended right before a closing brace with a blank line before it.
                int ne = NextNonSpace(pos);
                if (PrevLine(pos).Trim().Length == 0 && ne < text.Length && text[ne] == '}' && pos > 0)
                {
                    int s = pos - 1;
                    if (text[s] == '\n')
                    {
                        s--;
                    }

                    if (s >= 0 && text[s] == '\r')
                    {
                        s--;
                    }

                    int ls = s;
                    while (ls >= 0 && text[ls] != '\n')
                    {
                        ls--;
                    }

                    text = text.Remove(ls + 1, pos - (ls + 1));
                }
            }

            return text;
        }

        /// <summary>Removes the usings of <paramref name="files"/> that are unnecessary on every platform that compiles them.</summary>
        private static async Task RemoveUnnecessaryUsings(string sln, HashSet<string> files)
        {
            Dictionary<(string File, int Start, int End), int> unnecessary = [];
            Dictionary<string, int> compiled = [with(StringComparer.OrdinalIgnoreCase)];
            foreach (bool portable in Workspace.Platforms)
            {
                (Microsoft.CodeAnalysis.MSBuild.MSBuildWorkspace ws, Solution solution) = await Workspace.Open(sln, portable);
                using (ws)
                {
                    foreach ((Project _, Compilation comp) in await Workspace.Compile(solution, portable))
                    {
                        foreach (SyntaxTree tree in comp.SyntaxTrees)
                        {
                            string path = Path.GetFullPath(tree.FilePath);
                            if (!files.Contains(path))
                            {
                                continue;
                            }

                            compiled[path] = compiled.GetValueOrDefault(path) + 1;
                            SyntaxNode root = await tree.GetRootAsync();
                            foreach (Diagnostic d in comp.GetSemanticModel(tree).GetDiagnostics().Where(static d => d.Id == "CS8019"))
                            {
                                if (root.FindNode(d.Location.SourceSpan).FirstAncestorOrSelf<UsingDirectiveSyntax>() is { } u)
                                {
                                    (string, int, int) key = (path, u.FullSpan.Start, u.FullSpan.End);
                                    unnecessary[key] = unnecessary.GetValueOrDefault(key) + 1;
                                }
                            }
                        }
                    }
                }
            }

            foreach (IGrouping<string, KeyValuePair<(string File, int Start, int End), int>> g in unnecessary
                .Where(kv => kv.Value >= compiled[kv.Key.File])
                .GroupBy(static kv => kv.Key.File))
            {
                string text = File.ReadAllText(g.Key);
                foreach (((string _, int start, int end), int _) in g.OrderByDescending(static kv => kv.Key.Start))
                {
                    // Leave usings tangled with #if alone.
                    if (!text.AsSpan(start, end - start).Contains('#'))
                    {
                        text = text.Remove(start, end - start);
                    }
                }

                File.WriteAllText(g.Key, text);
                Console.WriteLine($"usings {g.Key}: {g.Count()}");
            }
        }
    }
}
