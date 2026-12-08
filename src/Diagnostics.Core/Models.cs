namespace Diagnostics.Core;

/// <summary>Result of one test. Score is 0-100. Skipped results are ignored in the overall score.</summary>
public record TestResult(string Name, int Score, string Details, int Weight = 1, bool Skipped = false);

public interface IDiagnosticTest
{
    string Name { get; }
    int Weight { get; }
    Task<TestResult> RunAsync();
}

public static class Scoring
{
    public static int Overall(IEnumerable<TestResult> results)
    {
        var scored = results.Where(r => !r.Skipped && r.Weight > 0).ToList();
        if (scored.Count == 0) return 0;
        double total = scored.Sum(r => r.Score * r.Weight) / (double)scored.Sum(r => r.Weight);
        return (int)Math.Round(total);
    }

    public static string Grade(int score) => score switch
    {
        >= 90 => "A (Excellent)",
        >= 75 => "B (Good)",
        >= 60 => "C (Fair)",
        >= 40 => "D (Poor)",
        _ => "F (Not recommended)"
    };

    /// <summary>green = 80-100, yellow = 50-79, red = 0-49</summary>
    public static string Band(int score) => score >= 80 ? "green" : score >= 50 ? "yellow" : "red";
}
