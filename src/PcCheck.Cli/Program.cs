using System.Security.Principal;
using System.Text;
using Diagnostics.Core;
using Diagnostics.Windows;
using Spectre.Console;

Console.OutputEncoding = Encoding.UTF8;
bool noPause = args.Contains("--no-pause");

static string MarkupColor(int s) => Scoring.Band(s);   // "green" | "yellow" | "red"
static Color BorderColor(int s) => Scoring.Band(s) switch
{
    "green" => Color.Green,
    "yellow" => Color.Yellow,
    _ => Color.Red
};

AnsiConsole.Write(new FigletText("bHiVE PC Checker").Color(Color.Aqua));

using (var id = WindowsIdentity.GetCurrent())
{
    if (!new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))
        AnsiConsole.MarkupLine("[yellow]Warning: not running as Administrator. Some tests will be limited.[/]");
}

// ---- System info ----
var info = new Table().Border(TableBorder.Rounded).AddColumn("Item").AddColumn("Value");
foreach (var (k, v) in SystemInfo.Collect()) info.AddRow(Markup.Escape(k), Markup.Escape(v));
AnsiConsole.Write(info);

// ---- Run all tests automatically ----
IDiagnosticTest[] tests = { new StorageTest(), new RamTest(), new CpuTest(), new BatteryTest(), new WifiTest(), new HardwareConsistencyTest() };
var results = new List<TestResult>();

await AnsiConsole.Progress().StartAsync(async ctx =>
{
    foreach (var t in tests)
    {
        var task = ctx.AddTask($"Testing {t.Name}...");
        task.IsIndeterminate = true;
        results.Add(await t.RunAsync());
        task.IsIndeterminate = false;
        task.Value = 100;
    }
});

// ---- Run interactive checks ----
IDiagnosticTest[] interactiveTests = { new CameraTest(), new DisplayTest(), new KeyboardTest(), new AudioTest(), new PointerTest(), new StorageCapacityTest() };
foreach (var t in interactiveTests)
{
    AnsiConsole.MarkupLine($"\n[bold]Interactive test: {Markup.Escape(t.Name)}[/]");
    results.Add(await t.RunAsync());
}

// ---- Results table ----
var table = new Table().Border(TableBorder.Rounded)
    .AddColumn("Component").AddColumn("Score").AddColumn("Details");

foreach (var r in results)
{
    string score = r.Skipped
        ? "[grey]N/A[/]"
        : r.Weight == 0
            ? "[blue]INFO[/]"
            : $"[bold {MarkupColor(r.Score)}]{r.Score}/100[/]";
    table.AddRow(Markup.Escape(r.Name), score, Markup.Escape(r.Details));
}
AnsiConsole.Write(table);

// ---- Overall ----
int overall = Scoring.Overall(results);
string oc = MarkupColor(overall);
AnsiConsole.Write(
    new Panel(new Markup(
        $"[bold {oc}]OVERALL SCORE: {overall} / 100[/]\n" +
        $"[{oc}]Grade: {Scoring.Grade(overall)}[/]"))
    .Border(BoxBorder.Double)
    .BorderColor(BorderColor(overall)));

AnsiConsole.MarkupLine("[grey]Legend: [green]80-100 good[/]  [yellow]50-79 fair[/]  [red]0-49 poor[/]  N/A = not available on this PC[/]");

if (!noPause && !Console.IsInputRedirected)
{
    AnsiConsole.MarkupLine("\n[grey]Press any key to exit...[/]");
    Console.ReadKey(true);
}
return 0;
