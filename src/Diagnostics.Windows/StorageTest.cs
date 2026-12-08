using Diagnostics.Core;

namespace Diagnostics.Windows;

/// <summary>Reads health, wear, power-on hours and error counters for each internal disk. Worst disk decides the score.</summary>
public class StorageTest : IDiagnosticTest
{
    public string Name => "Storage";
    public int Weight => 4;

    const string Scope = @"root\Microsoft\Windows\Storage";

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            var disks = Wmi.Query(Scope, "SELECT * FROM MSFT_PhysicalDisk");
            var counters = Wmi.Query(Scope, "SELECT * FROM MSFT_StorageReliabilityCounter");

            // BusType 7 = USB. Skip USB sticks (including the one pcheck may be running from).
            var internalDisks = disks.Where(d => (Wmi.N(d, "BusType") ?? 0) != 7).ToList();
            if (internalDisks.Count == 0)
                return new TestResult(Name, 0, "No internal disks found", Weight, true);

            int worst = 100;
            var lines = new List<string>();

            foreach (var d in internalDisks)
            {
                string id = Wmi.S(d, "DeviceId");
                var c = counters.FirstOrDefault(x => Wmi.S(x, "DeviceId") == id);
                double sizeGb = (Wmi.N(d, "Size") ?? 0) / 1e9;
                string media = (Wmi.N(d, "MediaType") ?? 0) switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "Disk" };
                string label = $"{Wmi.S(d, "FriendlyName")} ({media} {sizeGb:F0} GB)";

                int score = 100;
                var notes = new List<string>();

                int health = (int)(Wmi.N(d, "HealthStatus") ?? 0);
                if (health == 1) { score = Math.Min(score, 50); notes.Add("health WARNING"); }
                else if (health == 2) { score = Math.Min(score, 10); notes.Add("health UNHEALTHY"); }
                else if (health == 0) notes.Add("health OK");

                if (c != null)
                {
                    var wear = Wmi.N(c, "Wear");
                    if (wear != null) { score = Math.Min(score, (int)(100 - wear.Value)); notes.Add($"wear {wear}%"); }

                    var poh = Wmi.N(c, "PowerOnHours");
                    if (poh != null)
                    {
                        notes.Add($"{poh:F0} h powered on");
                        if (poh > 40000) score -= 15; else if (poh > 20000) score -= 5;
                    }

                    var err = Wmi.N(c, "ReadErrorsTotal");
                    if (err is > 0) { score -= 20; notes.Add($"{err} read errors"); }

                    var temp = Wmi.N(c, "Temperature");
                    if (temp is > 0) notes.Add($"{temp}°C");
                }
                else notes.Add("no SMART detail (run as Administrator)");

                score = Math.Clamp(score, 0, 100);
                worst = Math.Min(worst, score);
                lines.Add($"{label}: {string.Join(", ", notes)}");
            }
            return new TestResult(Name, worst, string.Join(" | ", lines), Weight);
        }
        catch (Exception ex) { return new TestResult(Name, 0, "Error: " + ex.Message, Weight, true); }
    });
}
