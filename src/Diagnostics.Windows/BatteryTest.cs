using Diagnostics.Core;

namespace Diagnostics.Windows;

/// <summary>Battery health = current full-charge capacity as % of design capacity.</summary>
public class BatteryTest : IDiagnosticTest
{
    public string Name => "Battery";
    public int Weight => 2;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            if (Wmi.Query(@"root\cimv2", "SELECT * FROM Win32_Battery").Count == 0)
                return new TestResult(Name, 0, "No battery (desktop)", Weight, true);

            var d = Wmi.Query(@"root\WMI", "SELECT DesignedCapacity FROM BatteryStaticData").FirstOrDefault();
            var f = Wmi.Query(@"root\WMI", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity").FirstOrDefault();
            if (d is null || f is null)
                return new TestResult(Name, 0, "Battery found but capacity not reported", Weight, true);

            double design = Wmi.N(d, "DesignedCapacity") ?? 0;
            double full = Wmi.N(f, "FullChargedCapacity") ?? 0;
            if (design <= 0)
                return new TestResult(Name, 0, "Design capacity unknown", Weight, true);

            int health = (int)Math.Clamp(full / design * 100, 0, 100);

            string cycles = "";
            try
            {
                var cc = Wmi.Query(@"root\WMI", "SELECT CycleCount FROM BatteryCycleCount").FirstOrDefault();
                var n = cc is null ? null : Wmi.N(cc, "CycleCount");
                if (n is > 0) cycles = $", {n} cycles";
            }
            catch { /* not all laptops report cycles */ }

            return new TestResult(Name, health, $"{full:F0}/{design:F0} mWh ({health}% of original capacity){cycles}", Weight);
        }
        catch (Exception ex) { return new TestResult(Name, 0, "Unavailable: " + ex.Message, Weight, true); }
    });
}
