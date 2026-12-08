using System.Diagnostics;
using Diagnostics.Core;

namespace Diagnostics.Windows;

/// <summary>CPU info + 6 second all-core load. A big speed drop between the first and last second suggests throttling (heat / weak cooling).</summary>
public class CpuTest : IDiagnosticTest
{
    public string Name => "CPU";
    public int Weight => 2;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            var cpus = Wmi.Query(@"root\cimv2",
                "SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor");
            string name = Wmi.S(cpus[0], "Name");
            int cores = (int)cpus.Sum(c => Wmi.N(c, "NumberOfCores") ?? 0);
            int threads = (int)cpus.Sum(c => Wmi.N(c, "NumberOfLogicalProcessors") ?? 0);
            double mhz = Wmi.N(cpus[0], "MaxClockSpeed") ?? 0;

            const int seconds = 6;
            var counts = new long[seconds];
            var sw = Stopwatch.StartNew();
            double sink = 0;

            Parallel.For(0, Environment.ProcessorCount, _ =>
            {
                double x = 1.0001;
                while (sw.ElapsedMilliseconds < seconds * 1000)
                {
                    int sec = Math.Min((int)(sw.ElapsedMilliseconds / 1000), seconds - 1);
                    for (int i = 0; i < 10000; i++) x = Math.Sqrt(x * 1.0001 + i);
                    Interlocked.Add(ref counts[sec], 10000);
                }
                sink += x; // keeps the compiler from removing the loop
            });

            GC.KeepAlive(sink);
            double first = counts[0];
            double last = counts[seconds - 1];
            double drop = first > 0 ? Math.Max((first - last) / first, 0) : 0;
            int score = (int)Math.Clamp(100 - drop * 200, 0, 100);
            if (cores > 0 && cores < 2) score = Math.Min(score, 60);

            string details = $"{name}, {cores} cores / {threads} threads, {mhz / 1000:F2} GHz max, speed drop under load: {drop:P0}";
            return new TestResult(Name, score, details, Weight);
        }
        catch (Exception ex) { return new TestResult(Name, 0, "Error: " + ex.Message, Weight, true); }
    });
}
