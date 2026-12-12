namespace OppoPodsManager.Control.Core.Transport;


// 把"写命令 + 等待 ACK"封装为一个布尔结果：ACK 状态字节为空或首字节为 0 视为成功。
// 从 Oppo.Managers 上提到 Core，使 OPPO / Vivo 复用同一套写语义。
public sealed class CommandWriter
{
    private readonly ICommandRequester _channel;

    public CommandWriter(ICommandRequester channel)
    {
        _channel = channel;
    }

    public async Task<bool> WriteAsync(
        ushort command,
        ushort responseCommand,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        var response = await _channel.RequestAsync(command, responseCommand, payload, cancellationToken);
        var success = response.Payload.IsEmpty || response.Payload.Span[0] == 0;

        return success;
    }
}
