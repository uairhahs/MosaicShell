using System.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace MosaicShell.DeadCode
{
    internal static class Workspace
    {
        /// <summary>The portable build first, then Windows, so the restore left on disk is the Windows one.</summary>
        public static readonly bool[] Platforms = [true, false];

        public static string Name(bool portable)
        {
            return portable ? "linux" : "windows";
        }

        public static async Task<(MSBuildWorkspace Workspace, Solution Solution)> Open(string sln, bool portable)
        {
            // project.assets.json holds one platform's packages at a time: restore the one this pass loads.
            ProcessStartInfo psi = new("dotnet", $"restore \"{sln}\" -v:q -nologo -p:MosaicPortable={(portable ? "true" : "false")}")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (Process p = Process.Start(psi)!)
            {
                Task<string> stdout = p.StandardOutput.ReadToEndAsync();
                Task<string> stderr = p.StandardError.ReadToEndAsync();
                await p.WaitForExitAsync();
                if (p.ExitCode != 0)
                {
                    throw new InvalidOperationException($"restore failed: {await stdout}{await stderr}");
                }
            }

            MSBuildWorkspace ws = MSBuildWorkspace.Create(new Dictionary<string, string> { ["MosaicPortable"] = portable ? "true" : "false" });
            _ = ws.RegisterWorkspaceFailedHandler(e =>
            {
                if (e.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
                {
                    Console.Error.WriteLine($"[{Name(portable)}] {e.Diagnostic.Message}");
                }
            });
            Solution solution = await ws.OpenSolutionAsync(sln);
            return (ws, solution);
        }

        /// <summary>
        /// Compiles every project and fails when one has errors: an analysis of code that does not compile would
        /// report live code as dead.
        /// </summary>
        public static async Task<List<(Project Project, Compilation Compilation)>> Compile(Solution solution, bool portable)
        {
            List<(Project, Compilation)> result = [];
            foreach (Project project in solution.Projects)
            {
                Compilation? comp = await project.GetCompilationAsync();
                if (comp is null)
                {
                    continue;
                }

                int errors = comp.GetDiagnostics().Count(static d => d.Severity == DiagnosticSeverity.Error);
                if (errors > 0)
                {
                    throw new InvalidOperationException($"[{Name(portable)}] {project.Name} has {errors} compile errors; build it first");
                }

                result.Add((project, comp));
            }

            return result;
        }

        public static bool IsGeneratedPath(string? path)
        {
            return path is null
                || path.Replace('\\', '/').Contains("/obj/", StringComparison.Ordinal)
                || path.Contains(".nuget", StringComparison.Ordinal)
                || path.EndsWith(".g.cs", StringComparison.Ordinal);
        }

        public static bool InSource(ISymbol symbol)
        {
            return symbol.Locations.Any(static l => l.IsInSource && !IsGeneratedPath(l.SourceTree?.FilePath));
        }
    }
}
