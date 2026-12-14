using OppoPodsManager.Communication.Abstractions;

namespace OppoPodsManager.Control.Core.Transport;

// 在原始字节连接上提供帧编码、串行请求和响应路由能力。
public sealed class ConnectionLink : ICommandRequester, IAsyncDisposable
{
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(4);
    private readonly IRawConnection _connection;
    private readonly IFrameCodec _codec;
    private readonly FrameRouter _router;
    private readonly SemaphoreSlim _receiveGate = new(1, 1);
    private readonly SemaphoreSlim _requestGate = new(1, 1);
    private readonly CancellationTokenSource _connectionCancellation = new();
    private int _disposed;

    public ConnectionLink(IRawConnection connection, IFrameCodec codec, FrameRouter router)
    {
        _connection = connection;
        _codec = codec;
        _router = router;
        _connection.DataReceived += OnDataReceived;
        _connection.Disconnected += OnConnectionDisconnected;
    }

    public event EventHandler? Disconnected;
    // 原始字节透传：供品牌层捕获非二进制协议帧（如华为 HFP 风格的 AT 文本行
    // +HUAWEIBATTERY=），这些不会通过 IFrameCodec 解码，也无法经 FrameRouter 路由。
    public event EventHandler<ReadOnlyMemory<byte>>? RawDataReceived;
    public FrameRouter Router => _router;

    // 会话活性打点（TickCount64，毫秒）：供 ControlManager 的会话看门狗判定
    // “发送后持续无响应”的死会话。空闲但健康的会话（无发送无接收）不会被误判。
    public long LastSendTicks => Volatile.Read(ref _lastSendField);
    public long LastReceiveTicks => Volatile.Read(ref _lastReceiveField);
    // 请求应答打点：仅在 RequestAsync 收到“与本请求命令字匹配的响应帧”时更新，用于握手验证。
    // 与 LastReceiveTicks（收到任何字节即打点）不同——其它品牌设备的裸通道可能发非协议噪声字节，
    // 令 LastReceiveTicks != 0 却从未应答本协议请求；LastResponseTicks == 0 才是可靠的“死通道”判据。
    public long LastResponseTicks => Volatile.Read(ref _lastResponseField);

    private void MarkSend() => Volatile.Write(ref _lastSendField, Environment.TickCount64);
    private void MarkReceive() => Volatile.Write(ref _lastReceiveField, Environment.TickCount64);
    private void MarkResponse() => Volatile.Write(ref _lastResponseField, Environment.TickCount64);
    private long _lastSendField;
    private long _lastReceiveField;
    private long _lastResponseField;

    public async Task SendAsync(ushort command, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _requestGate.WaitAsync(cancellationToken);
        try
        {
            await SendCoreAsync(command, payload, cancellationToken);
        }
        finally
        {
            TryReleaseGate(_requestGate);
        }
    }

    // 调用方需持有 _requestGate，确保同一连接上的所有写入不会在字节层面交错。
    private async Task SendCoreAsync(ushort command, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (!_connection.IsConnected)
            throw new InvalidOperationException("The raw connection is not connected.");
        MarkSend();
        await _connection.SendAsync(_codec.Encode(command, payload.Span), cancellationToken);
    }

    // 设备主动请求的单向应答（如 vivo 0x8509 时间请求 → 0x0509 应答）。
    // 复用请求串行门，确保它与 RequestAsync 的发送不会在字节层面交错，避免损坏 RFCOMM 流。
    public Task SendFireAndForgetAsync(ushort command, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
        => SendAsync(command, payload, cancellationToken);

    public async Task<ProtocolFrame> RequestAsync(
        ushort command,
        ushort responseCommand,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _requestGate.WaitAsync(cancellationToken);
        try
        {
            var completion = new TaskCompletionSource<ProtocolFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var subscription = _router.Subscribe(responseCommand, frame =>
            {
                MarkResponse();
                completion.TrySetResult(frame);
            });
            await SendCoreAsync(command, payload, cancellationToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _connectionCancellation.Token);
            timeout.CancelAfter(ResponseTimeout);
            try
            {
                var frame = await completion.Task.WaitAsync(timeout.Token);
                return frame;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && !_connectionCancellation.IsCancellationRequested)
            {
                throw new TimeoutException($"The device did not respond to command 0x{command:X4}.");
            }
        }
        finally
        {
            TryReleaseGate(_requestGate);
        }
    }

    // 绕过帧编解码，直接发送原始字节（如 AT 文本命令）。供品牌层在不破坏二进制协议流的前提下
    // 发送无法用 codec 表达的探测/查询。通过请求串行门避免与二进制请求在字节层面交错。
    public async Task SendRawAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _requestGate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            if (!_connection.IsConnected)
                throw new InvalidOperationException("The raw connection is not connected.");
            MarkSend();
            await _connection.SendAsync(data, cancellationToken);
        }
        finally
        {
            TryReleaseGate(_requestGate);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _connection.DataReceived -= OnDataReceived;
        _connection.Disconnected -= OnConnectionDisconnected;
        _connectionCancellation.Cancel();
        try
        {
            await _connection.DisconnectAsync(CancellationToken.None);
        }
        finally
        {
            await _connection.DisposeAsync();
            // 等待当前在途的请求与接收回调退出门禁，避免在 finally 释放前销毁 SemaphoreSlim。
            try
            {
                await _requestGate.WaitAsync(TimeSpan.FromMilliseconds(500));
                _requestGate.Release();
            }
            catch (ObjectDisposedException) { }
            try
            {
                await _receiveGate.WaitAsync(TimeSpan.FromMilliseconds(500));
                _receiveGate.Release();
            }
            catch (ObjectDisposedException) { }

            _connectionCancellation.Dispose();
            _receiveGate.Dispose();
            _requestGate.Dispose();
        }
    }

    private async void OnDataReceived(object? sender, ReadOnlyMemory<byte> bytes)
    {
        try
        {
            // 任何字节到达都视为链路活性证据（早于解析：即使解析失败也说明设备在回话）。
            MarkReceive();
            // 先透传原始字节，供品牌层抓非二进制帧（AT 文本等）。
            RawDataReceived?.Invoke(this, bytes);
            await _receiveGate.WaitAsync(_connectionCancellation.Token);
            try
            {
                foreach (var frame in _codec.Decode(bytes.Span))
                    _router.Route(frame);
            }
            finally
            {
                TryReleaseGate(_receiveGate);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch
        {
            SignalDisconnected();
        }
    }

    private static void TryReleaseGate(SemaphoreSlim gate)
    {
        try
        {
            gate.Release();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void OnConnectionDisconnected(object? sender, EventArgs args)
        => SignalDisconnected();

    private void SignalDisconnected()
    {
        if (_connectionCancellation.IsCancellationRequested)
            return;
        _connectionCancellation.Cancel();
        Disconnected?.Invoke(this, EventArgs.Empty);
    }
}

public interface ICommandChannel
{
    Task SendAsync(ushort command, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken);
}

public interface ICommandRequester : ICommandChannel
{
    Task<ProtocolFrame> RequestAsync(ushort command, ushort responseCommand, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken);
}
