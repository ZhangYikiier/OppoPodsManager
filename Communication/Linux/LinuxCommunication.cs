using System.Diagnostics;
using System.Runtime.InteropServices;
using Tmds.DBus;
using OppoPodsManager.Communication.Abstractions;

namespace OppoPodsManager.Communication.Linux;

// Linux 平台按已连接的 BlueZ 设备轮询；品牌筛选仍由发现实现负责。
public sealed class LinuxBluetoothDiscovery : IDeviceDiscoveryMonitor
{
    private readonly object _gate = new();
    private CancellationTokenSource? _monitorCancellation;
    private Task? _monitorTask;
    private IReadOnlyList<DeviceCandidate> _lastSnapshot = [];
    private long _generation;
    private bool _disposed;

    public event EventHandler<DeviceCandidatesChangedEventArgs>? DevicesChanged;

    public Task<IReadOnlyList<DeviceCandidate>> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return EnumerateCandidatesAsync(cancellationToken);
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _monitorTask is not null)
                return;
            _monitorCancellation = new CancellationTokenSource();
            _monitorTask = Task.Run(() => MonitorAsync(_monitorCancellation.Token));
        }
    }

    public void Dispose()
    {
        CancellationTokenSource? cancellation;
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            cancellation = _monitorCancellation;
            _monitorCancellation = null;
            _monitorTask = null;
            _lastSnapshot = [];
        }
        cancellation?.Cancel();
        cancellation?.Dispose();
    }

    private async Task MonitorAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var snapshot = await DiscoverAsync(cancellationToken);
                var changed = false;
                lock (_gate)
                {
                    if (_disposed)
                        return;
                    changed = !_lastSnapshot.Select(item => item.StableId)
                        .SequenceEqual(snapshot.Select(item => item.StableId));
                    if (changed)
                        _lastSnapshot = snapshot;
                }
                if (changed)
                {
                    var generation = Interlocked.Increment(ref _generation);
                    DevicesChanged?.Invoke(this, new DeviceCandidatesChangedEventArgs(snapshot, generation));
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception) {
            }

            try { await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return; }
        }
    }

    private static async Task<IReadOnlyList<DeviceCandidate>> EnumerateCandidatesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await EnumerateCandidatesViaDbusAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return await Task.Run(EnumerateCandidatesViaBluetoothctl, cancellationToken);
        }
    }

    // 优先通过 BlueZ D-Bus ObjectManager 枚举已配对且已连接的设备，避免定期拉起 bluetoothctl 子进程。
    private static async Task<IReadOnlyList<DeviceCandidate>> EnumerateCandidatesViaDbusAsync(CancellationToken cancellationToken)
    {
        using var dbus = new Connection(Address.System);
        await dbus.ConnectAsync();
        cancellationToken.ThrowIfCancellationRequested();

        var om = dbus.CreateProxy<IObjectManager>("org.bluez", "/");
        var objects = await om.GetManagedObjectsAsync();
        var result = new List<DeviceCandidate>();

        foreach (var (_, ifaces) in objects)
        {
            if (!ifaces.TryGetValue("org.bluez.Device1", out var devProps))
                continue;
            if (!TryGetBool(devProps, "Paired") || !TryGetBool(devProps, "Connected"))
                continue;
            if (!devProps.TryGetValue("Address", out var addrObj) || addrObj is not string addrStr
                || !TryParseAddress(addrStr, out var address))
                continue;

            var name = (devProps.TryGetValue("Alias", out var aliasObj) && aliasObj is string alias && !string.IsNullOrWhiteSpace(alias))
                ? alias.Trim()
                : (devProps.TryGetValue("Name", out var nameObj) && nameObj is string devName && !string.IsNullOrWhiteSpace(devName))
                    ? devName.Trim()
                    : $"耳机 {address:X12}";

            var parsedUuids = new HashSet<Guid>();
            if (devProps.TryGetValue("UUIDs", out var uuidsObj) && uuidsObj is IEnumerable<string> uuidStrings)
            {
                foreach (var uuidStr in uuidStrings)
                {
                    if (Guid.TryParse(uuidStr, out var guid))
                        parsedUuids.Add(guid);
                }
            }

            result.Add(new DeviceCandidate(
                address.ToString("X12"),
                address.ToString("X12"),
                address.ToString("X12"),
                name,
                parsedUuids.ToArray(),
                [LinuxConnectionFactory.TransportName, LinuxGattConnectionFactory.TransportName]));
        }

        return result
            .GroupBy(candidate => candidate.StableId, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(candidate => candidate.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool TryGetBool(IDictionary<string, object> props, string key)
        => props.TryGetValue(key, out var val) && val is bool b && b;

    private static IReadOnlyList<DeviceCandidate> EnumerateCandidatesViaBluetoothctl()
    {
        var result = new List<DeviceCandidate>();
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "bluetoothctl",
            Arguments = "devices Paired",
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        });
        if (process is null)
            return result;

        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(3000);
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Trim().Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !TryParseAddress(parts[1], out var address))
                continue;

            var name = parts.Length == 3 ? parts[2].Trim() : $"耳机 {address:X12}";
            if (!TryGetConnectedServiceIds(address, out var serviceIds))
                continue;

            result.Add(new DeviceCandidate(
                address.ToString("X12"),
                address.ToString("X12"),
                address.ToString("X12"),
                name,
                serviceIds,
                [LinuxConnectionFactory.TransportName, LinuxGattConnectionFactory.TransportName]));
        }
        return result
            .GroupBy(candidate => candidate.StableId, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(candidate => candidate.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    // 从 bluetoothctl 的已连接设备信息中提取系统登记的 RFCOMM 服务 UUID。
    private static bool TryGetConnectedServiceIds(ulong address, out IReadOnlyList<Guid> serviceIds)
    {
        serviceIds = [];
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "bluetoothctl",
            Arguments = $"info {FormatAddress(address)}",
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        });
        if (process is null)
            return false;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(3000);
        if (!output.Contains("Connected: yes", StringComparison.OrdinalIgnoreCase))
            return false;

        var parsed = new HashSet<Guid>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var start = line.LastIndexOf('(');
            var end = line.LastIndexOf(')');
            if (start < 0 || end <= start)
                continue;
            if (Guid.TryParse(line[(start + 1)..end], out var serviceId))
                parsed.Add(serviceId);
        }
        serviceIds = parsed.ToArray();
        return serviceIds.Count > 0;
    }

    private static bool TryParseAddress(string text, out ulong address)
        => ulong.TryParse(text.Replace(":", string.Empty).Replace("-", string.Empty),
            System.Globalization.NumberStyles.HexNumber, null, out address);

    private static string FormatAddress(ulong address)
        => string.Join(":", Enumerable.Range(0, 6)
            .Select(index => ((address >> ((5 - index) * 8)) & 0xFF).ToString("X2")));
}

public sealed class LinuxConnectionFactory : IConnectionFactory
{
    public const string TransportName = "rfcomm";

    public string Transport => TransportName;

    public async Task<IRawConnection> OpenAsync(
        DeviceCandidate candidate,
        OppoPodsManager.Communication.Abstractions.ConnectionOptions options,
        CancellationToken cancellationToken)
    {
        var connection = new LinuxRfcommConnection(candidate, options.Channel);
        try
        {
            await connection.ConnectAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}

internal sealed class LinuxRfcommConnection : IRawConnection
{
    private const string Libc = "libc";
    private const int AfBluetooth = 31;
    private const int SockStream = 1;
    private const int BtProtoRfcomm = 3;
    private const int FGetFl = 3;
    private const int FSetFl = 4;
    private const int ONonBlock = 2048;
    private const int EAgain = 11;
    private const int SolSocket = 1;
    private const int SoRcvTimeout = 20;

    private readonly DeviceCandidate _candidate;
    private readonly int _preferredChannel;
    private readonly object _socketGate = new();
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private int _socket = -1;
    private CancellationTokenSource? _readCancellation;
    private Task? _readTask;
    private int _connected;
    private int _disposed;

    public LinuxRfcommConnection(DeviceCandidate candidate, int preferredChannel = 0)
    {
        _candidate = candidate;
        _preferredChannel = preferredChannel;
    }

    public bool IsConnected => Volatile.Read(ref _connected) != 0;
    public event EventHandler<ReadOnlyMemory<byte>>? DataReceived;
    public event EventHandler? Disconnected;

    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (!ulong.TryParse(_candidate.BluetoothAddress, System.Globalization.NumberStyles.HexNumber, null, out var address))
            throw new InvalidOperationException("RFCOMM requires a Bluetooth address.");

        var connectedSocket = await Task.Run(() => ScanChannels(address, _preferredChannel, cancellationToken), cancellationToken);
        lock (_socketGate)
        {
            if (Volatile.Read(ref _disposed) != 0 || cancellationToken.IsCancellationRequested)
            {
                close(connectedSocket);
                cancellationToken.ThrowIfCancellationRequested();
                throw new ObjectDisposedException(nameof(LinuxRfcommConnection));
            }
            _socket = connectedSocket;
            Volatile.Write(ref _connected, 1);
            _readCancellation = new CancellationTokenSource();
            _readTask = Task.Run(() => ReadLoopAsync(_readCancellation.Token));
        }
    }

    public async Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            var bytes = data.ToArray();
            var offset = 0;
            while (offset < bytes.Length)
            {
                int socket;
                lock (_socketGate) socket = _socket;
                var remaining = offset == 0 ? bytes : bytes[offset..];
                var written = write(socket, remaining, (IntPtr)remaining.Length).ToInt64();
                if (written <= 0)
                    throw new IOException($"RFCOMM write failed: errno={Marshal.GetLastWin32Error()}.");
                offset += (int)written;
            }
        }
        finally
        {
            _writeGate.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        var wasConnected = Interlocked.Exchange(ref _connected, 0) != 0;
        _readCancellation?.Cancel();
        CloseSocket();
        if (_readTask is not null)
        {
            try { await _readTask.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken); }
            catch (OperationCanceledException) { }
        }
        _readCancellation?.Dispose();
        _readCancellation = null;
        _readTask = null;
        if (wasConnected)
            Disconnected?.Invoke(this, EventArgs.Empty);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        await DisconnectAsync(CancellationToken.None);
        _writeGate.Dispose();
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[1024];
        try
        {
            while (!cancellationToken.IsCancellationRequested && IsConnected)
            {
                int socket;
                lock (_socketGate) socket = _socket;
                var count = read(socket, buffer, (IntPtr)buffer.Length).ToInt64();
                if (count > 0)
                {
                    DataReceived?.Invoke(this, buffer.AsMemory(0, (int)count).ToArray());
                    continue;
                }
                if (count < 0 && Marshal.GetLastWin32Error() == EAgain)
                {
                    await Task.Delay(30, cancellationToken);
                    continue;
                }
                break;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        finally
        {
            if (Interlocked.Exchange(ref _connected, 0) != 0 && !cancellationToken.IsCancellationRequested)
                Disconnected?.Invoke(this, EventArgs.Empty);
        }
    }

    private static int ScanChannels(ulong address, int preferredChannel, CancellationToken cancellationToken)
    {
        if (preferredChannel > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var prefSocket = socket_create(AfBluetooth, SockStream, BtProtoRfcomm);
            if (prefSocket >= 0)
            {
                var prefEndpoint = BuildAddress(address, preferredChannel);
                if (connect(prefSocket, ref prefEndpoint, (uint)Marshal.SizeOf<SockAddrRc>()) == 0)
                {
                    fcntl(prefSocket, FSetFl, fcntl(prefSocket, FGetFl) | ONonBlock);
                    return prefSocket;
                }
                close(prefSocket);
            }
        }

        int? fallbackChannel = null;
        for (var channel = 1; channel <= 30; channel++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var socket = socket_create(AfBluetooth, SockStream, BtProtoRfcomm);
            if (socket < 0)
                continue;
            var endpoint = BuildAddress(address, channel);
            if (connect(socket, ref endpoint, (uint)Marshal.SizeOf<SockAddrRc>()) == 0)
            {
                // 死通道探测：沿用 OPPO/vivo/华为帧头探测；对其它无主动回包或不同帧头的品牌，
                // 记录首个可连通通道作为回退，避免全部被误判跳过。
                if (ProbeChannel(socket))
                {
                    fcntl(socket, FSetFl, fcntl(socket, FGetFl) | ONonBlock);
                    return socket;
                }
                fallbackChannel ??= channel;
            }
            close(socket);
        }

        if (fallbackChannel is { } fallback)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var socket = socket_create(AfBluetooth, SockStream, BtProtoRfcomm);
            if (socket >= 0)
            {
                var endpoint = BuildAddress(address, fallback);
                if (connect(socket, ref endpoint, (uint)Marshal.SizeOf<SockAddrRc>()) == 0)
                {
                    fcntl(socket, FSetFl, fcntl(socket, FGetFl) | ONonBlock);
                    return socket;
                }
                close(socket);
            }
        }

        throw new IOException("No RFCOMM channel is available.");
    }

    private void CloseSocket()
    {
        int socket;
        lock (_socketGate) { socket = _socket; _socket = -1; }
        if (socket >= 0)
            close(socket);
    }

    private static SockAddrRc BuildAddress(ulong address, int channel) => new()
    {
        Family = AfBluetooth,
        B0 = (byte)(address & 0xFF),
        B1 = (byte)((address >> 8) & 0xFF),
        B2 = (byte)((address >> 16) & 0xFF),
        B3 = (byte)((address >> 24) & 0xFF),
        B4 = (byte)((address >> 32) & 0xFF),
        B5 = (byte)((address >> 40) & 0xFF),
        Channel = (byte)channel
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct SockAddrRc
    {
        public ushort Family;
        public byte B0, B1, B2, B3, B4, B5;
        public byte Channel;
    }

    [DllImport(Libc, EntryPoint = "socket", SetLastError = true)] private static extern int socket_create(int domain, int type, int protocol);
    [DllImport(Libc, SetLastError = true)] private static extern int connect(int socket, ref SockAddrRc address, uint length);
    [DllImport(Libc, SetLastError = true)] private static extern IntPtr read(int socket, byte[] buffer, IntPtr count);
    [DllImport(Libc, SetLastError = true)] private static extern IntPtr write(int socket, byte[] buffer, IntPtr count);
    [DllImport(Libc, SetLastError = true)] private static extern int close(int socket);
    [DllImport(Libc, SetLastError = true)] private static extern int fcntl(int socket, int command);
    [DllImport(Libc, SetLastError = true)] private static extern int fcntl(int socket, int command, int value);

    [DllImport(Libc, SetLastError = true)]
    private static extern int setsockopt(int socket, int level, int optname, ref TimeVal optval, uint optlen);

    // RFCOMM 通道探测：已 connect 成功的通道未必能通信——有些裸 SPP 通道建链却不回 GAIA 帧。
    // 这里发一次 OPPO ProductId(0x0103) 查询帧（与 OPPO FrameCodec 编码一致），若设备在超时内回以
    // 0xAA(OPPO)/0xFF(Vivo) 帧头即视为活通道。沿用 main 分支的修复，避免“连上但握不上手”的死通道。
    private static bool ProbeChannel(int socket)
    {
        // 0xAA 07 00 00 03 01 F0 00 00 —— Header(0xAA) + len(7) + cmd(0x0103 LE) + 0xF0 + payloadLen(0)。
        var probe = new byte[] { 0xAA, 0x07, 0x00, 0x00, 0x03, 0x01, 0xF0, 0x00, 0x00 };
        var recv = new byte[64];
        var recvTimeout = new TimeVal { tv_sec = 0, tv_usec = 200000 };
        setsockopt(socket, SolSocket, SoRcvTimeout, ref recvTimeout, (uint)Marshal.SizeOf<TimeVal>());
        if (write(socket, probe, (IntPtr)probe.Length).ToInt64() <= 0)
            return false;
        IntPtr got = read(socket, recv, (IntPtr)recv.Length);
        var n = (int)(long)got;
        // 活通道：应答首字节为常见协议帧头（OPPO 0xAA / Vivo 0xFF / 华为 0x5A）。
        return n > 0 && (recv[0] == 0xAA || recv[0] == 0xFF || recv[0] == 0x5A);
    }

    private struct TimeVal
    {
        public long tv_sec;
        public long tv_usec;
    }
}
