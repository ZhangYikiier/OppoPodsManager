using OppoPodsManager.Assets.UserSettings;
using Xunit;

namespace OppoPodsManager.Tests;

public sealed class SettingsManagerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "OppoPodsManager.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void SaveAndReload_PreservesCaseInsensitiveComparers()
    {
        var path = Path.Combine(_tempDir, "settings.json");
        var manager = new SettingsManager(path);
        var store = new SettingsStore(manager);

        store.RecordBrandForMac("aa:bb:cc:dd:ee:ff", "Oppo");
        store.SetHiddenMultiDevices(["11:22:33:44:55:66"]);

        var reloaded = new SettingsManager(path);
        var reloadedStore = new SettingsStore(reloaded);

        Assert.Equal("Oppo", reloadedStore.GetBrandForMac("AA-BB-CC-DD-EE-FF"));
        Assert.Contains("11:22:33:44:55:66", reloaded.Current.HiddenMultiDeviceAddresses);
        Assert.Contains("11:22:33:44:55:66".ToLowerInvariant(), reloaded.Current.HiddenMultiDeviceAddresses);
        Assert.Same(StringComparer.OrdinalIgnoreCase, reloaded.Current.BrandByMac.Comparer);
        Assert.Same(StringComparer.OrdinalIgnoreCase, reloaded.Current.HiddenMultiDeviceAddresses.Comparer);
    }

    [Fact]
    public void LoadLegacyJsonWithMissingCollections_NormalizesSafely()
    {
        Directory.CreateDirectory(_tempDir);
        var path = Path.Combine(_tempDir, "legacy.json");
        File.WriteAllText(path, """
            {
              "Theme": "Dark",
              "Language": "en",
              "MinimizeToTray": true,
              "StartWithWindows": false,
              "CardOpacity": 60,
              "ToastDurationSeconds": 5
            }
            """);

        var loaded = new SettingsManager(path);
        Assert.Equal("Dark", loaded.Current.Theme);
        Assert.NotNull(loaded.Current.ModelOverrides);
        Assert.NotNull(loaded.Current.DeviceNames);
        Assert.NotNull(loaded.Current.HiddenMultiDeviceAddresses);
        Assert.NotNull(loaded.Current.BrandByMac);
        Assert.NotNull(loaded.Current.BackgroundHistory);
    }

    [Fact]
    public void DefaultSettings_ReturnsIsolatedCollections()
    {
        var first = AppSettings.Default;
        var second = AppSettings.Default;

        first.BrandByMac["AABBCCDDEEFF"] = "Oppo";
        Assert.Empty(second.BrandByMac);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
