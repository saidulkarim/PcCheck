namespace Diagnostics.Windows;

/// <summary>Header details shown above the scores (not scored).</summary>
public static class SystemInfo
{
    public static List<(string Key, string Value)> Collect()
    {
        var list = new List<(string, string)>();
        try
        {
            var cs = Wmi.Query(@"root\cimv2", "SELECT Manufacturer, Model FROM Win32_ComputerSystem").First();
            list.Add(("Machine", $"{Wmi.S(cs, "Manufacturer")} {Wmi.S(cs, "Model")}"));

            var bb = Wmi.Query(@"root\cimv2", "SELECT Manufacturer, Product FROM Win32_BaseBoard").First();
            list.Add(("Motherboard", $"{Wmi.S(bb, "Manufacturer")} {Wmi.S(bb, "Product")}"));

            var bios = Wmi.Query(@"root\cimv2", "SELECT SMBIOSBIOSVersion, SerialNumber FROM Win32_BIOS").First();
            list.Add(("BIOS / Serial", $"{Wmi.S(bios, "SMBIOSBIOSVersion")} / {Wmi.S(bios, "SerialNumber")}"));

            foreach (var g in Wmi.Query(@"root\cimv2",
                "SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController"))
                list.Add(("GPU / Display",
                    $"{Wmi.S(g, "Name")} ({Wmi.S(g, "CurrentHorizontalResolution")}x{Wmi.S(g, "CurrentVerticalResolution")})"));

            var os = Wmi.Query(@"root\cimv2", "SELECT Caption, Version FROM Win32_OperatingSystem").First();
            list.Add(("OS", $"{Wmi.S(os, "Caption")} ({Wmi.S(os, "Version")})"));
        }
        catch (Exception ex) { list.Add(("Info error", ex.Message)); }
        return list;
    }
}
