using SmarterGPT.CommunityMod.Config;

// Resolve paths from CLI args, falling back to the standard install path.
var gameFolder = args.Length > 0
    ? args[0]
    : @"C:\Games\Star Trek Fleet Command\default\game";

var repoRoot = args.Length > 1
    ? args[1]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

var tomlPath = Path.Combine(gameFolder, "community_patch_settings.toml");
var liveVars = Path.Combine(gameFolder, "community_patch_runtime.vars");
var outDir = Path.Combine(repoRoot, "artifacts", "harness");
var outVars = Path.Combine(outDir, "community_patch_runtime.vars");

Directory.CreateDirectory(outDir);

Console.WriteLine($"Game folder : {gameFolder}");
Console.WriteLine($"Reading     : {tomlPath}");
Console.WriteLine($"Writing     : {outVars}");
Console.WriteLine();

if (!File.Exists(tomlPath))
{
    Console.Error.WriteLine($"FAIL: TOML not found at {tomlPath}");
    return 2;
}

var (state, warnings) = TomlConfigLoader.Load(tomlPath);

if (warnings.Count > 0)
{
    Console.WriteLine("Loader warnings:");
    foreach (var w in warnings) Console.WriteLine($"  - {w}");
    Console.WriteLine();
}

RuntimeVarsWriter.Write(outVars, state);

var sectionCount = state.Sections.Count;
var keyCount = state.Sections.Values.Sum(s => s.Count);
Console.WriteLine($"OK: {sectionCount} sections, {keyCount} keys.");

if (File.Exists(liveVars))
{
    var ours = File.ReadAllText(outVars).Replace("\r\n", "\n");
    var theirs = File.ReadAllText(liveVars).Replace("\r\n", "\n");
    var diffPath = Path.Combine(outDir, "diff-vs-live.txt");

    var ourLines = ours.Split('\n');
    var theirLines = theirs.Split('\n');

    var ourSet = new HashSet<string>(ourLines, StringComparer.Ordinal);
    var theirSet = new HashSet<string>(theirLines, StringComparer.Ordinal);

    var onlyOurs = ourLines.Where(l => !theirSet.Contains(l)).ToList();
    var onlyTheirs = theirLines.Where(l => !ourSet.Contains(l)).ToList();

    using var w = new StreamWriter(diffPath);
    w.WriteLine($"# Comparison: harness output vs live {Path.GetFileName(liveVars)}");
    w.WriteLine($"# Lines only in OUR output  ({onlyOurs.Count}):");
    foreach (var l in onlyOurs) w.WriteLine($"+ {l}");
    w.WriteLine();
    w.WriteLine($"# Lines only in LIVE output ({onlyTheirs.Count}):");
    foreach (var l in onlyTheirs) w.WriteLine($"- {l}");

    Console.WriteLine($"Diff written: {diffPath}");
    Console.WriteLine($"  Only in ours : {onlyOurs.Count}");
    Console.WriteLine($"  Only in live : {onlyTheirs.Count}");
}
else
{
    Console.WriteLine($"Live vars not found at {liveVars}; skipping diff.");
}

return 0;
