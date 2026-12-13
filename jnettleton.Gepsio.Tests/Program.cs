using System.Diagnostics;
using JeffFerguson.Gepsio;

// Loads one XBRL instance from TestFiles and prints a short summary.
//   jnettleton.Gepsio.Tests [name-or-path ...]     (default: dutch)
// A name is one of the aliases below; anything else is a path relative to TestFiles
// (or an absolute path).
// NOTE: schema imports can be http(s)://www.xbrl.org/... URLs, so a run needs network
// access to those hosts (or a proxy that serves them) unless the files are local.
var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["dutch"] = @"dutch\offentliggorelse.xml",
    ["mmm"] = @"mmm\mmm-20161231.xml",
    ["ibm"] = @"ibm\ibm-20170630.xml",
    ["ibm2"] = @"ibm\ibm-20170927.xml",
    ["faroese"] = @"faroese\testcase.xml",
    ["faroese2"] = @"faroese\testcase-2.xml",
};

var testFiles = FindTestFiles();
if (testFiles == null)
{
    Console.Error.WriteLine("TestFiles folder not found above " + AppContext.BaseDirectory);
    return 2;
}

var requested = args.Length == 0 ? new[] { "dutch" } : args;
var failures = 0;
foreach (var name in requested)
{
    var relative = aliases.TryGetValue(name, out var mapped) ? mapped : name;
    var path = Path.GetFullPath(Path.Combine(testFiles, relative));
    Console.WriteLine("file: " + path);
    if (!File.Exists(path))
    {
        Console.WriteLine("  not found");
        failures++;
        continue;
    }

    var watch = Stopwatch.StartNew();
    try
    {
        var document = new XbrlDocument();
        document.Load(path);
        watch.Stop();
        Console.WriteLine($"  loaded in {watch.Elapsed.TotalSeconds:F1}s, IsValid={document.IsValid}, fragments={document.XbrlFragments.Count}");
        var fragmentIndex = 0;
        foreach (var fragment in document.XbrlFragments)
        {
            Console.WriteLine($"  fragment {fragmentIndex++}: schemas={fragment.Schemas.Count} facts={fragment.Facts.Count} contexts={fragment.Contexts.Count} units={fragment.Units.Count} validationErrors={fragment.ValidationErrors.Count}");
            foreach (var error in fragment.ValidationErrors.Take(10))
                Console.WriteLine("    " + error.Message);
        }
    }
    catch (Exception e)
    {
        watch.Stop();
        Console.WriteLine($"  FAILED after {watch.Elapsed.TotalSeconds:F1}s: {e.GetType().Name}: {e.Message}");
        failures++;
    }
}
return failures == 0 ? 0 : 1;

static string FindTestFiles()
{
    // Works from bin\<config>\<tfm>\ (dotnet run, Visual Studio) by walking up to the project folder.
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
    {
        var candidate = Path.Combine(dir.FullName, "TestFiles");
        if (Directory.Exists(candidate))
            return candidate;
    }
    return null;
}
