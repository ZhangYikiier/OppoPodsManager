using System.Threading.Tasks;

namespace OppoPodsManager.UI.MainWindow;
public partial class MainWindow
{
    // 不联网检测版本：「获取更新」只用默认浏览器打开本 fork 的 Releases 页面，由用户自行下载。
    private Task OpenUpdatePageAsync()
    {
        _desktopLinks?.TryOpen(AppInfo.ReleasesUrl, "更新页面");
        return Task.CompletedTask;
    }
}
