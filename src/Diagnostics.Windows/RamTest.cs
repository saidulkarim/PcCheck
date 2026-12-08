using Diagnostics.Core;

namespace Diagnostics.Windows;

/// <summary>RAM info + a quick pattern test on up to 256 MB. This is NOT a full MemTest - it only tests memory Windows gives us.</summary>
public class RamTest : IDiagnosticTest
{
    public string Name => "RAM";
    public int Weight => 2;

    static string TypeName(int t) => t switch
    {
        20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 34 => "DDR5", _ => "RAM"
    };

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            var sticks = Wmi.Query(@"root\cimv2",
                "SELECT Capacity, Speed, SMBIOSMemoryType FROM Win32_PhysicalMemory");
            if (sticks.Count == 0)
                return new TestResult(Name, 0, "No memory modules reported", Weight, true);

            double gb = sticks.Sum(s => Wmi.N(s, "Capacity") ?? 0) / 1073741824.0;
            double speed = sticks.Max(s => Wmi.N(s, "Speed") ?? 0);
            string type = TypeName((int)(Wmi.N(sticks[0], "SMBIOSMemoryType") ?? 0));

            int score = gb >= 16 ? 100 : gb >= 8 ? 85 : gb >= 4 ? 60 : 30;
            string note = sticks.Count == 1 && gb >= 8 ? " (single stick = single-channel)" : "";

            // Pattern test, size limited by available memory
            long avail = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            long bytes = Math.Min(256L * 1024 * 1024, avail / 4);
            string testText;
            long bad = 0;

            try
            {
                var buf = new ulong[bytes / 8];
                ulong[] patterns = { 0x5555555555555555UL, 0xAAAAAAAAAAAAAAAAUL, 0xFFFFFFFFFFFFFFFFUL, 0UL };
                foreach (var p in patterns)
                {
                    Array.Fill(buf, p);
                    for (int i = 0; i < buf.Length; i++) if (buf[i] != p) bad++;
                }
                // address-in-address pass catches stuck / shorted address lines
                for (int i = 0; i < buf.Length; i++) buf[i] = (ulong)i * 0x9E3779B97F4A7C15UL;
                for (int i = 0; i < buf.Length; i++) if (buf[i] != (ulong)i * 0x9E3779B97F4A7C15UL) bad++;

                testText = bad == 0 ? $"quick test {bytes / 1048576} MB OK" : $"quick test: {bad} ERRORS";
            }
            catch (OutOfMemoryException) { testText = "quick test skipped (low free memory)"; }

            if (bad > 0) score = 0;
            return new TestResult(Name, score,
                $"{gb:F0} GB {type}, {sticks.Count} stick(s), {speed} MHz{note}, {testText}", Weight);
        }
        catch (Exception ex) { return new TestResult(Name, 0, "Error: " + ex.Message, Weight, true); }
    });
}
