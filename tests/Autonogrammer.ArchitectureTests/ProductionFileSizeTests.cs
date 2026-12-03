using Shouldly;
using Xunit;

namespace Autonogrammer.ArchitectureTests;

/// <summary>
/// Production file-size gate: no production <c>.cs</c> file under <c>src/</c>, <c>services/</c>,
/// or <c>apps/</c> may exceed 1000 lines unless it is listed as an exception in
/// <c>docs/quality/file-size-ledger.md</c>. Generated output (<c>obj/</c>, <c>bin/</c>) and
/// <c>TestData/</c> fixtures are excluded.
/// </summary>
public sealed class ProductionFileSizeTests
{
    private const int MaxLines = 1000;
    private const string LedgerRelativePath = "docs/quality/file-size-ledger.md";

    private static readonly string[] ProductionRoots = ["src", "services", "apps"];

    private static readonly string[] ExcludedSegments = ["obj", "bin", "TestData"];

    /// <summary>
    /// Every production file over the line limit is ledgered.
    /// </summary>
    [Fact]
    public void ProductionFilesOver1000LinesAreListedInFileSizeLedger()
    {
        var repoRoot = ProjectGraphChecker.FindRepoRoot();
        var ledgerPath = Path.Combine(repoRoot, LedgerRelativePath.Replace('/', Path.DirectorySeparatorChar));
        File.Exists(ledgerPath).ShouldBeTrue($"expected {LedgerRelativePath} to exist");

        var ledgerPaths = ReadLedgerPaths(ledgerPath);
        ledgerPaths.ShouldNotBeEmpty($"{LedgerRelativePath} lists no production file; the ledger no longer records the oversized exceptions");

        var oversized = FindOversizedFiles(repoRoot);
        oversized.ShouldNotBeEmpty("the scan found no production file over 1000 lines; the scanner no longer reads the tree");

        var unledgered = FindUnledgered(oversized, ledgerPaths);

        unledgered.ShouldBeEmpty(
            $"every production .cs file over {MaxLines} lines must be listed in {LedgerRelativePath} (or decomposed below the limit):"
            + Environment.NewLine + string.Join(Environment.NewLine, unledgered));
    }

    /// <summary>
    /// The unledgered check reports an oversized file that is missing from the ledger.
    /// </summary>
    [Fact]
    public void FindUnledgeredReportsOversizedFileMissingFromLedger()
    {
        var root = CreateTempTree();
        try
        {
            WriteLines(Path.Combine(root, "src", "Big.cs"), MaxLines + 1);
            WriteLines(Path.Combine(root, "src", "Small.cs"), MaxLines);
            WriteLines(Path.Combine(root, "src", "obj", "Generated.cs"), MaxLines + 1);
            WriteLines(Path.Combine(root, "services", "TestData", "Fixture.cs"), MaxLines + 1);

            var oversized = FindOversizedFiles(root);
            oversized.ShouldBe(["src/Big.cs"]);

            var unledgered = FindUnledgered(oversized, new HashSet<string>(StringComparer.Ordinal) { "src/Small.cs" });
            unledgered.ShouldBe(["src/Big.cs"]);

            FindUnledgered(oversized, new HashSet<string>(StringComparer.Ordinal) { "src/Big.cs" }).ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Ledger parsing reads path cells from table rows and ignores prose, headers, and separators.
    /// </summary>
    [Fact]
    public void ReadLedgerPathsParsesOnlyCsPathCells()
    {
        var root = CreateTempTree();
        try
        {
            var ledgerPath = Path.Combine(root, "ledger.md");
            File.WriteAllLines(
                ledgerPath,
                [
                    "# Production file-size ledger",
                    string.Empty,
                    "| Path | Lines | Reason |",
                    "| --- | ---: | --- |",
                    "| src/Big.cs | 1001 | legacy - decomposition candidate |",
                    "| apps/App/Program.cs | 1200 | legacy - decomposition candidate |",
                    "Prose mentioning src/NotListed.cs outside a table row.",
                ]);

            var paths = ReadLedgerPaths(ledgerPath);
            paths.Count.ShouldBe(2);
            paths.Contains("src/Big.cs", StringComparer.Ordinal).ShouldBeTrue();
            paths.Contains("apps/App/Program.cs", StringComparer.Ordinal).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static List<string> FindOversizedFiles(string repoRoot)
    {
        var oversized = new List<string>();
        foreach (var rootName in ProductionRoots)
        {
            var root = Path.Combine(repoRoot, rootName);
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
                if (relative.Split('/').Any(segment => ExcludedSegments.Contains(segment, StringComparer.Ordinal)))
                {
                    continue;
                }

                if (File.ReadLines(file).Count() > MaxLines)
                {
                    oversized.Add(relative);
                }
            }
        }

        oversized.Sort(StringComparer.Ordinal);
        return oversized;
    }

    private static HashSet<string> ReadLedgerPaths(string ledgerPath)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(ledgerPath))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith('|'))
            {
                continue;
            }

            var cells = trimmed.Trim('|').Split('|');
            if (cells.Length == 0)
            {
                continue;
            }

            var path = cells[0].Trim().Replace('\\', '/');
            if (path.EndsWith(".cs", StringComparison.Ordinal))
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    private static List<string> FindUnledgered(IEnumerable<string> oversized, HashSet<string> ledgerPaths)
    {
        return oversized.Where(path => !ledgerPaths.Contains(path)).OrderBy(static path => path, StringComparer.Ordinal).ToList();
    }

    private static string CreateTempTree()
    {
        var root = Path.Combine(Path.GetTempPath(), "autonogrammer-file-size-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "src", "obj"));
        Directory.CreateDirectory(Path.Combine(root, "services", "TestData"));
        return root;
    }

    private static void WriteLines(string path, int count)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, Enumerable.Repeat("// line", count));
    }
}
