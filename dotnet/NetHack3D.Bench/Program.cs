using NetHack3D.Core.Bench;

// The bench's command line (docs/superpowers/specs/2026-12-11-bench-design.md, "Supervisor"), run by scripts/bench.sh:
//   merge --mode perf|soak --commit <hash> --out <json> <part.json>...
//   part-failed --mode perf|soak --id <stop id | seed> --kind hang|crash --log <file> --out <json>
//   compare <before.json> <after.json>
// Exit: 0 ok, 1 regressions or runs that can't be compared, 2 bad arguments or files.

const int ExitOk = 0, ExitFailed = 1, ExitUsage = 2;
const int TailLines = 40;
const string Usage = """
    Usage:
      merge --mode perf|soak --commit <hash> --out <json> <part.json>...
      part-failed --mode perf|soak --id <stop id | seed> --kind hang|crash --log <file> --out <json>
      compare <before.json> <after.json>
    """;

try
{
    return args.FirstOrDefault() switch
    {
        "merge" => Merge(args[1..]),
        "part-failed" => PartFailed(args[1..]),
        "compare" => Compare(args[1..]),
        _ => Fail(Usage),
    };
}
catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException
    or System.Text.Json.JsonException)
{
    return Fail(ex.Message);
}

static int Merge(string[] a)
{
    var (opts, rest) = Options(a, "--mode", "--commit", "--out");
    if (rest.Count == 0)
        return Fail("merge: no parts given");
    var parts = rest.Select(BenchRun.Load).ToList();
    var wrong = parts.FirstOrDefault(p => p.Info.Mode != opts["--mode"]);
    if (wrong != null)
        return Fail($"merge: a {wrong.Info.Mode} part in a {opts["--mode"]} run");
    var run = BenchParts.Merge(parts, opts["--commit"]);
    run.Save(opts["--out"]);
    Console.WriteLine($"{run.Stops.Count} stops, {run.Seeds.Count} seeds → {opts["--out"]}");
    return ExitOk;
}

static int PartFailed(string[] a)
{
    var (opts, _) = Options(a, "--mode", "--id", "--kind", "--log", "--out");
    string kind = opts["--kind"];
    if (kind is not (BenchOutcome.Hang or BenchOutcome.Crash))
        return Fail($"part-failed: --kind is {BenchOutcome.Hang} or {BenchOutcome.Crash}, not '{kind}'");
    var log = File.Exists(opts["--log"]) ? File.ReadAllLines(opts["--log"]) : [];
    string tail = string.Join('\n', log.TakeLast(TailLines));
    BenchParts.Failed(opts["--mode"], opts["--id"], kind, tail).Save(opts["--out"]);
    return ExitOk;
}

static int Compare(string[] a)
{
    if (a.Length != 2)
        return Fail(Usage);
    var r = BenchCompare.Compare(BenchRun.Load(a[0]), BenchRun.Load(a[1]));
    if (!r.Comparable)
    {
        Console.WriteLine($"❌ not comparable: {r.Why}");
        return ExitFailed;
    }
    string[] head = ["id", "measure", "before", "after", "verdict"];
    var cells = r.Rows.Select(x => new[] { x.Id, x.Measure, x.Before, x.After, x.Verdict.ToString() }).Prepend(head).ToList();
    var widths = Enumerable.Range(0, head.Length).Select(c => cells.Max(row => row[c].Length)).ToArray();
    foreach (var row in cells)
        Console.WriteLine(string.Join("  ", row.Select((cell, c) => cell.PadRight(widths[c]))).TrimEnd());
    int bad = r.Rows.Count(x => x.Verdict is Verdict.Worse or Verdict.Failed);
    Console.WriteLine(r.AnyFailure ? $"❌ {bad} regressions" : "✅ no regressions");
    return r.AnyFailure ? ExitFailed : ExitOk;
}

// Every name in `names` must be given once with a value; what isn't an option is returned in order.
static (Dictionary<string, string> Opts, List<string> Others) Options(string[] a, params string[] names)
{
    var opts = new Dictionary<string, string>();
    var rest = new List<string>();
    for (int i = 0; i < a.Length; i++)
    {
        if (names.Contains(a[i]))
        {
            if (i + 1 >= a.Length)
                throw new ArgumentException($"{a[i]} needs a value");
            if (!opts.TryAdd(a[i], a[i + 1]))
                throw new ArgumentException($"{a[i]} given twice");
            i++;
        }
        else if (a[i].StartsWith("--"))
            throw new ArgumentException($"unknown option {a[i]}");
        else
            rest.Add(a[i]);
    }
    var missing = names.Where(n => !opts.ContainsKey(n)).ToList();
    if (missing.Count > 0)
        throw new ArgumentException($"missing {string.Join(", ", missing)}");
    return (opts, rest);
}

static int Fail(string why)
{
    Console.Error.WriteLine(why);
    return ExitUsage;
}
