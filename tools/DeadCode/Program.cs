using Microsoft.Build.Locator;

namespace MosaicShell.DeadCode
{
    /// <summary>
    /// Mark-and-sweep dead-code check over host/MosaicShell.sln, on the union of the Windows build and the portable
    /// (Linux) build, so code one platform compiles out is not reported while the other still uses it.
    ///
    /// Production code is live when it is reachable from an entry point (Main, XAML, the module SDK surface). Test code
    /// is live when it is a test, or reached from one, and touches no dead production code. Production code that only
    /// tests use is dead unless keep.txt lists it as a seam and a live test still reaches it.
    ///
    ///   check  [--sln path] [--keep path] [--out dir]   report dead code; exit 1 when there is any
    ///   audit  [--sln path] [--exceptions path] [--out dir]
    ///                                                report code that is reached but does nothing useful, and stale
    ///                                                comments; exit 1 when a rule that must be clean is not
    ///   remove [--sln path] [--out dir]                 delete what the last check reported, then unneeded usings
    /// </summary>
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            _ = MSBuildLocator.RegisterDefaults();

            string mode = args.Length > 0 ? args[0] : "check";
            Options options = Options.Parse([.. args.Skip(1)]);
            switch (mode)
            {
                case "check":
                    return await Check(options);
                case "audit":
                    return await RunAudit(options);
                case "remove":
                    await Removal.Run(options);
                    return 0;
                default:
                    await Console.Error.WriteLineAsync($"unknown mode '{mode}'; use check, audit or remove");
                    return 2;
            }
        }

        private static async Task<int> RunAudit(Options options)
        {
            Audit audit = new(Audit.Accepted.Read(options.ExceptionsFile));
            await audit.Load(options.Solution);
            List<Audit.Finding> found = audit.Evaluate();
            await Audit.Write(found, options.OutDir);

            bool github = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
            foreach (Audit.Finding f in found.Where(static f => f.Fails))
            {
                int colon = f.Where.LastIndexOf(':');
                Console.WriteLine(github
                    ? $"::error file={f.Where[..colon]},line={f.Where[(colon + 1)..]}::{f.Rule}: {f.What}"
                    : $"  {f.Where}  {f.Rule}: {f.What}");
            }

            Console.WriteLine();
            foreach (IGrouping<string, Audit.Finding> g in found.GroupBy(static f => f.Rule))
            {
                Console.WriteLine($"{g.Key}: {g.Count()}{(g.First().Fails ? "" : " (advisory)")}");
            }

            if (!found.Any(static f => f.Fails))
            {
                Console.WriteLine("Audit clean.");
                return 0;
            }

            Console.WriteLine();
            Console.WriteLine("Remove the code, or reword the comment. What has to stay goes in tools/DeadCode/audit-keep.txt, with a reason.");
            Console.WriteLine($"All findings, advisory ones included: {Path.Combine(options.OutDir, "audit.tsv")}");
            return 1;
        }

        private static async Task<int> Check(Options options)
        {
            Analysis analysis = new(options.KeepPatterns());
            await analysis.Load(options.Solution);
            Analysis.Result result = analysis.Evaluate();
            await result.Write(options.OutDir);

            if (result.Dead.Count == 0)
            {
                Console.WriteLine("No dead code.");
                return 0;
            }

            bool github = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
            Console.WriteLine();
            Console.WriteLine($"Dead code: {result.Dead.Count(static n => !n.IsTest)} production, {result.Dead.Count(static n => n.IsTest)} test.");
            foreach (Analysis.Node n in result.Dead)
            {
                string what = n.IsTest ? "test code" : "production code";
                string why = n.Cause is { Length: > 0 } ? $" (uses dead {n.Cause})" : "";
                Console.WriteLine(github
                    ? $"::error file={n.File},line={n.Line}::Dead {what}: {n.Display}{why}"
                    : $"  {n.File}:{n.Line}  {n.Display}{why}");
            }

            Console.WriteLine();
            Console.WriteLine("Nothing in production reaches this code (tests do not count as a use). Wire it in, or delete it");
            Console.WriteLine("with its tests and doc mentions. `dotnet run --project tools/DeadCode -- remove` deletes everything");
            Console.WriteLine("listed above. A test-only hook that must stay goes in tools/DeadCode/keep.txt, with a reason.");
            return 1;
        }
    }

    internal sealed record Options(string Solution, string KeepFile, string ExceptionsFile, string OutDir)
    {
        public static Options Parse(string[] args)
        {
            string sln = Path.GetFullPath(Path.Combine("host", "MosaicShell.sln"));
            string keep = Path.GetFullPath(Path.Combine("tools", "DeadCode", "keep.txt"));
            string exceptions = Path.GetFullPath(Path.Combine("tools", "DeadCode", "audit-keep.txt"));
            string outDir = Path.GetFullPath(Path.Combine(".local", "deadcode"));
            for (int i = 0; i + 1 < args.Length; i += 2)
            {
                switch (args[i])
                {
                    case "--sln":
                        sln = Path.GetFullPath(args[i + 1]);
                        break;
                    case "--keep":
                        keep = Path.GetFullPath(args[i + 1]);
                        break;
                    case "--exceptions":
                        exceptions = Path.GetFullPath(args[i + 1]);
                        break;
                    case "--out":
                        outDir = Path.GetFullPath(args[i + 1]);
                        break;
                    default:
                        throw new ArgumentException($"unknown option {args[i]}");
                }
            }

            return !File.Exists(sln)
                ? throw new FileNotFoundException($"{sln} not found; run from the repository root or pass --sln", sln)
                : new Options(sln, keep, exceptions, outDir);
        }

        public List<System.Text.RegularExpressions.Regex> KeepPatterns()
        {
            return !File.Exists(KeepFile)
                ? []
                : [.. File.ReadAllLines(KeepFile)
                    .Select(static l => l.Trim())
                    .Where(static l => l.Length > 0 && !l.StartsWith('#'))
                    .Select(static l => new System.Text.RegularExpressions.Regex(l, System.Text.RegularExpressions.RegexOptions.CultureInvariant))];
        }

        public string IdsFile => Path.Combine(OutDir, "dead-ids.txt");
    }
}
