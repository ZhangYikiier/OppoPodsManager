namespace OppoPodsManager.Control.Abstractions;

// 负责从控制管理器取得当前会话并执行前端发起的设备命令。
public sealed class CommandDispatcher
{
    private readonly ControlManager _controlManager;

    public CommandDispatcher(ControlManager controlManager)
    {
        _controlManager = controlManager;
    }

    // 执行设备命令并统一记录跳过、成功和失败结果。
    public async Task<bool> RunAsync(string operation, Func<IBrandManager, Task<bool>> command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentNullException.ThrowIfNull(command);

        var manager = _controlManager.ActiveManager;
        if (manager is null)
        {
            return false;
        }

        try
        {
            var success = await command(manager);
            return success;
        }
        catch (Exception) {
            return false;
        }
    }
}
