using System.Text.Json;
using OppoPodsManager.Assets.Localization;
using Xunit;

namespace OppoPodsManager.Tests;

public sealed class LocalizationTests
{
    private static readonly string[] StringResources =
    [
        "OppoPodsManager.Assets.Localization.Strings.json",
        "OppoPodsManager.Assets.Localization.Strings.en.json",
        "OppoPodsManager.Assets.Localization.Strings.de.json",
        "OppoPodsManager.Assets.Localization.Strings.ru.json"
    ];

    private static readonly string[] EqModeResources =
    [
        "OppoPodsManager.Assets.Oplus.Data.EqModeNames.json",
        "OppoPodsManager.Assets.Oplus.Data.EqModeNames.en.json",
        "OppoPodsManager.Assets.Oplus.Data.EqModeNames.de.json",
        "OppoPodsManager.Assets.Oplus.Data.EqModeNames.ru.json"
    ];

    [Fact]
    public void AllLanguageStrings_ShouldHaveIdenticalKeySets_AndNoDeadLogKeys()
    {
        var assembly = typeof(LanguageManager).Assembly;
        var dictionaries = StringResources.Select(name => LoadResourceKeys(assembly, name)).ToList();

        var baseline = dictionaries[0];
        Assert.NotEmpty(baseline);
        Assert.DoesNotContain(baseline.Keys, key => key.StartsWith("Log_", StringComparison.Ordinal));

        for (var i = 1; i < dictionaries.Count; i++)
        {
            var current = dictionaries[i];
            var missing = baseline.Keys.Except(current.Keys, StringComparer.Ordinal).ToArray();
            var extra = current.Keys.Except(baseline.Keys, StringComparer.Ordinal).ToArray();
            Assert.True(missing.Length == 0 && extra.Length == 0,
                $"Mismatch in {StringResources[i]}: missing=[{string.Join(", ", missing)}], extra=[{string.Join(", ", extra)}]");
        }
    }

    [Fact]
    public void AllEqModeNames_ShouldHaveIdenticalKeySets()
    {
        var assembly = typeof(LanguageManager).Assembly;
        var dictionaries = EqModeResources.Select(name => LoadEqMappingKeys(assembly, name)).ToList();

        var baseline = dictionaries[0];
        Assert.NotEmpty(baseline);

        for (var i = 1; i < dictionaries.Count; i++)
        {
            var current = dictionaries[i];
            Assert.Equal(
                baseline.Keys.OrderBy(k => k, StringComparer.Ordinal),
                current.Keys.OrderBy(k => k, StringComparer.Ordinal));
            Assert.All(current.Values, v => Assert.False(string.IsNullOrWhiteSpace(v)));
        }
    }

    private static Dictionary<string, string> LoadResourceKeys(System.Reflection.Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName);
        Assert.NotNull(stream);
        using var doc = JsonDocument.Parse(stream);
        return doc.RootElement.EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
    }

    private static Dictionary<string, string> LoadEqMappingKeys(System.Reflection.Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName);
        Assert.NotNull(stream);
        using var doc = JsonDocument.Parse(stream);
        return doc.RootElement.GetProperty("mapping").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
    }
}
