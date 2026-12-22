using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace AsistenteWindows.Services;

/// <summary>Una lectura del uso del equipo. Los campos nulos no se pudieron medir.</summary>
public sealed record LiveSample(
    double? Cpu, ulong MemoryUsed, ulong MemoryTotal,
    double Download, double Upload,
    double? DiskBusy, double DiskRead, double DiskWrite);

/// <summary>Uso de CPU, memoria, red y disco. Cada lectura compara con la anterior.</summary>
public sealed class LiveStats : IDisposable
{
    private (long Idle, long Total) _cpu;
    private (long Received, long Sent, long Ticks) _network;
    private IntPtr _query;
    private IntPtr _idle, _read, _write;

    public LiveStats()
    {
        // Los nombres «en inglés» funcionan también en un Windows en español.
        if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0)
        {
            _query = IntPtr.Zero;
            return;
        }
        PdhAddEnglishCounter(_query, @"\PhysicalDisk(_Total)\% Idle Time", IntPtr.Zero, out _idle);
        PdhAddEnglishCounter(_query, @"\PhysicalDisk(_Total)\Disk Read Bytes/sec", IntPtr.Zero, out _read);
        PdhAddEnglishCounter(_query, @"\PhysicalDisk(_Total)\Disk Write Bytes/sec", IntPtr.Zero, out _write);
    }

    /// <summary>La primera lectura no tiene con qué comparar: CPU, red y disco salen a cero.</summary>
    public LiveSample Read()
    {
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        GlobalMemoryStatusEx(ref memory);
        var (download, upload) = ReadNetwork();

        double? busy = null;
        double read = 0, write = 0;
        if (_query != IntPtr.Zero && PdhCollectQueryData(_query) == 0)
        {
            busy = Value(_idle) is { } idle ? Math.Clamp(100 - idle, 0, 100) : null;
            read = Value(_read) ?? 0;
            write = Value(_write) ?? 0;
        }

        return new LiveSample(ReadCpu(), memory.TotalPhysical - memory.AvailablePhysical, memory.TotalPhysical,
            download, upload, busy, read, write);
    }

    private double? ReadCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return null;
        }

        // El tiempo de kernel ya incluye el tiempo libre.
        var total = kernel + user;
        var previous = _cpu;
        _cpu = (idle, total);
        var span = total - previous.Total;
        return previous.Total == 0 || span <= 0 ? 0 : Math.Clamp(100.0 * (span - (idle - previous.Idle)) / span, 0, 100);
    }

    private (double Download, double Upload) ReadNetwork()
    {
        long received = 0, sent = 0;
        try
        {
            // Solo adaptadores con puerta de enlace: así no se cuentan dos veces los virtuales.
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus == OperationalStatus.Up
                    && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && adapter.GetIPProperties().GatewayAddresses.Count > 0)
                {
                    var statistics = adapter.GetIPStatistics();
                    received += statistics.BytesReceived;
                    sent += statistics.BytesSent;
                }
            }
        }
        catch (NetworkInformationException)
        {
            return (0, 0);
        }

        var previous = _network;
        _network = (received, sent, Environment.TickCount64);
        var seconds = (_network.Ticks - previous.Ticks) / 1000.0;
        return previous.Ticks == 0 || seconds <= 0
            ? (0, 0)
            : (Math.Max(0, received - previous.Received) / seconds, Math.Max(0, sent - previous.Sent) / seconds);
    }

    private static double? Value(IntPtr counter)
    {
        const uint asDouble = 0x200;
        return PdhGetFormattedCounterValue(counter, asDouble, IntPtr.Zero, out var value) == 0 && value.Status <= 1
            ? value.Number
            : null;
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint Load;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct CounterValue
    {
        [FieldOffset(0)] public uint Status;
        [FieldOffset(8)] public double Number;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? source, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out CounterValue value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
