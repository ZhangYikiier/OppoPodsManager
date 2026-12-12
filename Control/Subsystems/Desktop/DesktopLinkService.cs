using System.Diagnostics;

namespace OppoPodsManager.Control.Subsystems.Desktop;

// 统一处理桌面端外部链接打开和操作日志，避免窗口直接调用系统进程。
public sealed class DesktopLinkService
{
    // 使用 Windows 外壳打开用户选择的链接。
    public bool TryOpen(string url, string operation)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch (Exception) {
            return false;
        }
    }
}
