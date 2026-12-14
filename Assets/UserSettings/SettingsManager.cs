using System.Text.Json;
using System.Text.Json.Serialization;

namespace OppoPodsManager.Assets.UserSettings;

public sealed class SettingsManager
{
    private readonly object _gate = new();
    private readonly string _path;
    private AppSettings _settings;

    public SettingsManager(string path)
    {
        _path = path;
        _settings = Load(path);
    }

    public event EventHandler<AppSettings>? Changed;

    public AppSettings Current
    {
        get
        {
            lock (_gate)
                return _settings;
        }
    }

    public void Update(Func<AppSettings, AppSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        AppSettings changed;
        lock (_gate)
        {
            changed = update(_settings);
            if (changed == _settings)
                return;

            Save(_path, changed);
            _settings = changed;
        }

        Changed?.Invoke(this, changed);
    }

    // 保存开机启动设置并同步 Windows 登录启动项；系统写入失败时返回 false 且不误更新状态。
    public bool SetAutoStart(bool enabled)
    {
#if WINDOWS
        if (!WindowsStartup.TrySetEnabled(enabled))
            return false;
#else
        if (enabled && !WindowsStartup.TrySetEnabled(enabled))
            return false;
#endif
        Update(settings => settings with { StartWithWindows = enabled });
        return true;
    }

    private static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
                return AppSettings.Default;

            using var stream = File.OpenRead(path);
            var loaded = JsonSerializer.Deserialize(stream, SettingsJsonContext.Default.AppSettings);
            return loaded is null ? AppSettings.Default : Normalize(loaded);
        }
        catch (JsonException)
        {
            return AppSettings.Default;
        }
        catch (IOException)
        {
            return AppSettings.Default;
        }
    }

    // 旧版设置文件可能缺少新增字段（如 BrandByMac），反序列化后为 null；
    // 且 System.Text.Json 反序列化出的字典/集合使用默认大小写敏感比较器，需统一恢复为 OrdinalIgnoreCase。
    private static AppSettings Normalize(AppSettings s)
    {
        var modelOverrides = EnsureIgnoreCaseDictionary(s.ModelOverrides, out var modelChanged);
        var deviceNames = EnsureIgnoreCaseDictionary(s.DeviceNames, out var nameChanged);
        var hidden = EnsureIgnoreCaseSet(s.HiddenMultiDeviceAddresses, out var hiddenChanged);
        var brandByMac = EnsureIgnoreCaseDictionary(s.BrandByMac, out var brandChanged);
        var history = s.BackgroundHistory ?? [];
        var historyChanged = s.BackgroundHistory is null;

        if (!modelChanged && !nameChanged && !hiddenChanged && !brandChanged && !historyChanged)
            return s;

        return s with
        {
            ModelOverrides = modelOverrides,
            DeviceNames = deviceNames,
            HiddenMultiDeviceAddresses = hidden,
            BrandByMac = brandByMac,
            BackgroundHistory = history
        };
    }

    private static Dictionary<string, string> EnsureIgnoreCaseDictionary(
        Dictionary<string, string>? source,
        out bool changed)
    {
        if (source is null)
        {
            changed = true;
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        if (ReferenceEquals(source.Comparer, StringComparer.OrdinalIgnoreCase))
        {
            changed = false;
            return source;
        }
        changed = true;
        return new Dictionary<string, string>(source, StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> EnsureIgnoreCaseSet(
        HashSet<string>? source,
        out bool changed)
    {
        if (source is null)
        {
            changed = true;
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        if (ReferenceEquals(source.Comparer, StringComparer.OrdinalIgnoreCase))
        {
            changed = false;
            return source;
        }
        changed = true;
        return new HashSet<string>(source, StringComparer.OrdinalIgnoreCase);
    }

    private static void Save(string path, AppSettings settings)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var temporaryPath = path + ".tmp";
        using (var stream = File.Create(temporaryPath))
            JsonSerializer.Serialize(stream, settings, SettingsJsonContext.Default.AppSettings);

        File.Move(temporaryPath, path, true);
    }
}

public sealed record AppSettings(
    string Theme,
    string Language,
    bool MinimizeToTray,
    bool StartWithWindows,
    int CardOpacity,
    int ToastDurationSeconds,
    Dictionary<string, string> ModelOverrides,
    Dictionary<string, string> DeviceNames,
    HashSet<string> HiddenMultiDeviceAddresses,
    // 按蓝牙 MAC 地址缓存已确认的品牌，使同一耳机再次被发现/连接时优先命中该品牌，
    // 跳过全品牌探测，减少首次识别等待。键为归一化（去分隔符、大写）的 MAC。
    Dictionary<string, string> BrandByMac)
{
    // 保存个性化页的背景和窗口渲染选项。
    public string BackgroundPath { get; init; } = string.Empty;
    public int BackgroundBlur { get; init; }
    public bool AdvancedRender { get; init; }
    public bool AcrylicBlur { get; init; }
    // 通知弹窗开关（个性化 → 弹窗设置），默认均开启：
    //   LowBatteryToastEnabled —— 低电量 / 极低电量提醒弹窗；
    //   ConnectionToastEnabled —— 设备连接 / 断开弹窗。
    // 仅控制"是否弹出"，不影响控制层对通知的分类与状态更新。
    public bool LowBatteryToastEnabled { get; init; } = true;
    public bool ConnectionToastEnabled { get; init; } = true;
    public List<string> BackgroundHistory { get; init; } = [];

    public static AppSettings Default => CreateDefault();

    private static AppSettings CreateDefault() => new(
        "System",
        // 语言默认「自动」（空串 = 跟随系统语言，见 LanguageManager.AutomaticCultureCode）。
        // 之前误写成 "en"，导致首次启动强制英文、且「自动」选项形同虚设。
        "",
        true,
        false,
        50,
        5,
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
