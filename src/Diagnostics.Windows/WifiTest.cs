using System.ComponentModel;
using System.Runtime.InteropServices;
using Diagnostics.Core;

namespace Diagnostics.Windows;

public sealed class WifiTest : IDiagnosticTest
{
    public string Name => "Wi-Fi";
    public int Weight => 0;

    public Task<TestResult> RunAsync() => Task.Run(Collect);

    private static TestResult Collect()
    {
        IntPtr client = IntPtr.Zero;
        IntPtr interfaces = IntPtr.Zero;
        try
        {
            uint result = WlanOpenHandle(2, IntPtr.Zero, out _, out client);
            if (result != 0) throw new Win32Exception((int)result);

            result = WlanEnumInterfaces(client, IntPtr.Zero, out interfaces);
            if (result != 0) throw new Win32Exception((int)result);

            uint count = unchecked((uint)Marshal.ReadInt32(interfaces));
            if (count == 0)
                return Unavailable("No wireless network interface was found");

            int stride = Marshal.SizeOf<WlanInterfaceInfo>();
            IntPtr item = IntPtr.Add(interfaces, sizeof(uint) * 2);
            var connections = new List<(uint Quality, uint Rx, uint Tx)>();

            for (uint i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<WlanInterfaceInfo>(item);
                item = IntPtr.Add(item, stride);
                if (info.State != WlanInterfaceState.Connected) continue;

                IntPtr data = IntPtr.Zero;
                try
                {
                    result = WlanQueryInterface(client, ref info.InterfaceGuid, WlanIntfOpcode.CurrentConnection,
                        IntPtr.Zero, out uint dataSize, out data, out _);
                    if (result != 0 || data == IntPtr.Zero || dataSize < Marshal.SizeOf<WlanConnectionAttributes>())
                        continue;

                    var attributes = Marshal.PtrToStructure<WlanConnectionAttributes>(data);
                    connections.Add((attributes.Association.SignalQuality,
                        attributes.Association.RxRate, attributes.Association.TxRate));
                }
                finally
                {
                    if (data != IntPtr.Zero) WlanFreeMemory(data);
                }
            }

            if (connections.Count == 0)
                return Unavailable("No connected Wi-Fi interface reported signal data");

            var strongest = connections.MaxBy(c => c.Quality);
            string details = $"Signal: {strongest.Quality}%; link rate (receive/transmit): " +
                $"{strongest.Rx / 1000.0:F1}/{strongest.Tx / 1000.0:F1} Mbps" +
                (connections.Count > 1 ? $"; {connections.Count} Wi-Fi connections detected" : "");
            return new TestResult("Wi-Fi", (int)Math.Clamp(strongest.Quality, 0, 100), details, 0);
        }
        catch (Exception ex)
        {
            return Unavailable("Could not read Wi-Fi status: " + ex.Message);
        }
        finally
        {
            if (interfaces != IntPtr.Zero) WlanFreeMemory(interfaces);
            if (client != IntPtr.Zero) WlanCloseHandle(client, IntPtr.Zero);
        }
    }

    private static TestResult Unavailable(string details) => new("Wi-Fi", 0, details, 0, true);

    [DllImport("wlanapi.dll", ExactSpelling = true)]
    private static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

    [DllImport("wlanapi.dll", ExactSpelling = true)]
    private static extern uint WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

    [DllImport("wlanapi.dll", ExactSpelling = true)]
    private static extern uint WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr interfaceList);

    [DllImport("wlanapi.dll", ExactSpelling = true)]
    private static extern uint WlanQueryInterface(IntPtr clientHandle, ref Guid interfaceGuid, WlanIntfOpcode opcode,
        IntPtr reserved, out uint dataSize, out IntPtr data, out int valueType);

    [DllImport("wlanapi.dll", ExactSpelling = true)]
    private static extern void WlanFreeMemory(IntPtr memory);

    private enum WlanIntfOpcode
    {
        CurrentConnection = 6
    }

    private enum WlanInterfaceState
    {
        NotReady = 0,
        Connected = 1,
        AdHocNetworkFormed = 2,
        Disconnecting = 3,
        Disconnected = 4,
        Associating = 5,
        Discovering = 6,
        Authenticating = 7
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WlanInterfaceInfo
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string? Description;
        public WlanInterfaceState State;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Dot11Ssid
    {
        public uint Length;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32, ArraySubType = UnmanagedType.U1)] public byte[]? Bytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Dot11MacAddress
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6, ArraySubType = UnmanagedType.U1)] public byte[]? Bytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WlanAssociationAttributes
    {
        public Dot11Ssid Ssid;
        public int BssType;
        public Dot11MacAddress Bssid;
        public int PhyType;
        public uint PhyIndex;
        public uint SignalQuality;
        public uint RxRate;
        public uint TxRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WlanSecurityAttributes
    {
        public int SecurityEnabled;
        public int OneXEnabled;
        public int AuthAlgorithm;
        public int CipherAlgorithm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WlanConnectionAttributes
    {
        public WlanInterfaceState State;
        public int ConnectionMode;
        public WlanAssociationAttributes Association;
        public WlanSecurityAttributes Security;
    }
}
