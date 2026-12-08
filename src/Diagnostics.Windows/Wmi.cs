using System.Management;

namespace Diagnostics.Windows;

internal static class Wmi
{
    public static List<ManagementBaseObject> Query(string scope, string query)
    {
        using var searcher = new ManagementObjectSearcher(scope, query);
        using var collection = searcher.Get();
        return collection.Cast<ManagementBaseObject>().ToList();
    }

    /// <summary>Reads a numeric property, or null if missing / not a number.</summary>
    public static double? N(ManagementBaseObject o, string prop)
    {
        try { return o[prop] is null ? null : Convert.ToDouble(o[prop]); }
        catch { return null; }
    }

    public static string S(ManagementBaseObject o, string prop)
    {
        try { return o[prop]?.ToString()?.Trim() ?? ""; }
        catch { return ""; }
    }
}
