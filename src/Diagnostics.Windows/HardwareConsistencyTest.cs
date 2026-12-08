using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using Diagnostics.Core;

namespace Diagnostics.Windows;

public sealed class HardwareConsistencyTest : IDiagnosticTest
{
    public string Name => "Hardware Inventory";
    public int Weight => 0;

    public Task<TestResult> RunAsync() => Task.Run(Collect);

    private static TestResult Collect()
    {
        var lines = new List<string>
        {
            "Reported specifications only; this cannot prove hardware authenticity."
        };
        int sources = 0;

        try
        {
            var processors = Wmi.Query(@"root\cimv2",
                "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            if (processors.Count > 0)
            {
                sources++;
                string wmiName = Wmi.S(processors[0], "Name");
                int cores = (int)processors.Sum(p => Wmi.N(p, "NumberOfCores") ?? 0);
                int threads = (int)processors.Sum(p => Wmi.N(p, "NumberOfLogicalProcessors") ?? 0);
                string brand = ReadCpuBrand(out string vendor);
                lines.Add($"CPU: WMI '{wmiName}' ({cores} cores/{threads} threads); CPUID vendor '{vendor}', brand '{brand}'");

                bool cpuVendorMismatch =
                    vendor == "GenuineIntel" && wmiName.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
                    vendor == "AuthenticAMD" && wmiName.Contains("Intel", StringComparison.OrdinalIgnoreCase);
                if (cpuVendorMismatch)
                    lines.Add("CHECK: CPUID vendor and WMI CPU name disagree; virtualization or firmware may affect the reports.");
            }
        }
        catch (Exception ex) { lines.Add("CPU inventory unavailable: " + ex.Message); }

        try
        {
            var modules = Wmi.Query(@"root\cimv2", "SELECT Capacity, Manufacturer, PartNumber, Speed FROM Win32_PhysicalMemory");
            double moduleBytes = modules.Sum(m => Wmi.N(m, "Capacity") ?? 0);
            string moduleParts = string.Join(", ", modules.Select(m =>
                $"{Wmi.S(m, "Manufacturer")} {Wmi.S(m, "PartNumber")} {((Wmi.N(m, "Capacity") ?? 0) / 1073741824.0):F1} GiB".Trim()));
            string installedText = "SMBIOS installed size unavailable";
            ulong installedKb = 0;
            bool hasInstalled = GetPhysicallyInstalledSystemMemory(out installedKb);
            if (hasInstalled)
                installedText = $"{installedKb / 1048576.0:F1} GiB (SMBIOS)";

            var memory = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            string usableText = GlobalMemoryStatusEx(ref memory)
                ? $"{memory.TotalPhysical / 1073741824.0:F1} GiB usable by Windows"
                : "Windows usable memory unavailable";
            lines.Add($"RAM: WMI modules total {moduleBytes / 1073741824.0:F1} GiB [{moduleParts}]; {installedText}; {usableText}");
            sources++;

            if (hasInstalled && moduleBytes > 0)
            {
                double smbiosBytes = installedKb * 1024.0;
                double tolerance = Math.Max(512 * 1073741824.0, smbiosBytes * 0.05);
                if (Math.Abs(moduleBytes - smbiosBytes) > tolerance)
                    lines.Add("CHECK: WMI module total differs materially from SMBIOS installed memory; verify the modules and firmware report.");
            }
        }
        catch (Exception ex) { lines.Add("RAM inventory unavailable: " + ex.Message); }

        try
        {
            var adapters = Wmi.Query(@"root\cimv2",
                "SELECT Name, PNPDeviceID, AdapterRAM, VideoProcessor FROM Win32_VideoController");
            if (adapters.Count > 0)
            {
                sources++;
                foreach (var adapter in adapters)
                {
                    string bytesText = Wmi.N(adapter, "AdapterRAM") is double bytes
                        ? bytes >= uint.MaxValue - 1 ? "4+ GiB (WMI field may be capped)" : $"{bytes / 1073741824.0:F1} GiB (WMI)"
                        : "unknown memory (WMI)";
                    string deviceId = Wmi.S(adapter, "PNPDeviceID");
                    string pciId = GetPciId(deviceId);
                    lines.Add($"GPU: {Wmi.S(adapter, "Name")}; {Wmi.S(adapter, "VideoProcessor")}; {bytesText}; " +
                        (pciId.Length == 0 ? "PCI ID unavailable" : pciId));
                }
            }
        }
        catch (Exception ex) { lines.Add("GPU inventory unavailable: " + ex.Message); }

        try
        {
            var disks = Wmi.Query(@"root\cimv2", "SELECT Model, Size, PNPDeviceID FROM Win32_DiskDrive");
            if (disks.Count > 0)
            {
                sources++;
                foreach (var disk in disks)
                    lines.Add($"Physical disk: {Wmi.S(disk, "Model")}; {((Wmi.N(disk, "Size") ?? 0) / 1e9):F1} GB reported; {GetPciId(Wmi.S(disk, "PNPDeviceID"))}");
            }

            var volumes = DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable)
                .Select(d => $"{d.Name} {d.DriveType}: {d.TotalSize / 1e9:F1} GB total, {d.AvailableFreeSpace / 1e9:F1} GB free")
                .ToList();
            if (volumes.Count > 0)
            {
                sources++;
                lines.Add("Volumes: " + string.Join("; ", volumes));
            }
            lines.Add("Physical capacity and volume capacity are different measures; partitions, reserved areas, and virtual disks can explain differences.");
        }
        catch (Exception ex) { lines.Add("Storage inventory unavailable: " + ex.Message); }

        return sources == 0
            ? new TestResult("Hardware Inventory", 0, string.Join(Environment.NewLine, lines), 0, true)
            : new TestResult("Hardware Inventory", 0, string.Join(Environment.NewLine, lines), 0);
    }

    private static string ReadCpuBrand(out string vendor)
    {
        vendor = "unavailable";
        if (!X86Base.IsSupported) return "not available on this CPU architecture";

        var vendorRegs = X86Base.CpuId(0, 0);
        byte[] vendorBytes = new byte[12];
        BitConverter.TryWriteBytes(vendorBytes.AsSpan(0, 4), vendorRegs.Ebx);
        BitConverter.TryWriteBytes(vendorBytes.AsSpan(4, 4), vendorRegs.Edx);
        BitConverter.TryWriteBytes(vendorBytes.AsSpan(8, 4), vendorRegs.Ecx);
        vendor = Encoding.ASCII.GetString(vendorBytes).Trim('\0', ' ');

        int maxExtendedLeaf = X86Base.CpuId(unchecked((int)0x80000000), 0).Eax;
        if (unchecked((uint)maxExtendedLeaf) < 0x80000004) return "brand string unavailable";

        byte[] brandBytes = new byte[48];
        for (int leaf = 0; leaf < 3; leaf++)
        {
            var regs = X86Base.CpuId(unchecked((int)(0x80000002 + leaf)), 0);
            BitConverter.TryWriteBytes(brandBytes.AsSpan(leaf * 16, 4), regs.Eax);
            BitConverter.TryWriteBytes(brandBytes.AsSpan(leaf * 16 + 4, 4), regs.Ebx);
            BitConverter.TryWriteBytes(brandBytes.AsSpan(leaf * 16 + 8, 4), regs.Ecx);
            BitConverter.TryWriteBytes(brandBytes.AsSpan(leaf * 16 + 12, 4), regs.Edx);
        }
        return Encoding.ASCII.GetString(brandBytes).Trim('\0', ' ');
    }

    private static string GetPciId(string deviceId)
    {
        int vendorIndex = deviceId.IndexOf("VEN_", StringComparison.OrdinalIgnoreCase);
        int deviceIndex = deviceId.IndexOf("DEV_", StringComparison.OrdinalIgnoreCase);
        if (vendorIndex < 0 || deviceIndex < 0 || deviceId.Length < vendorIndex + 8 || deviceId.Length < deviceIndex + 8)
            return "";
        return $"PCI {deviceId.Substring(vendorIndex, 8)} {deviceId.Substring(deviceIndex, 8)}";
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalMemoryInKilobytes);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
