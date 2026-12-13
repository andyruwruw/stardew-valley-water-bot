using System.Text.Json;
using Xunit;

namespace WaterBot.Tests;

/// <summary>
/// Locales may leave keys out (SMAPI falls back to default.json), but every key they do have must
/// exist in default.json, which catches typos and keys left behind after a rename.
/// </summary>
public class TranslationTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "i18n");

    public static IEnumerable<object[]> Locales =>
        Directory.GetFiles(Folder, "*.json")
            .Where(f => Path.GetFileName(f) != "default.json")
            .Select(f => new object[] { Path.GetFileName(f) });

    [Theory]
    [MemberData(nameof(Locales))]
    public void LocaleKeys_AreASubsetOfDefault(string file)
    {
        var defaults = ReadKeys("default.json");
        var extra = ReadKeys(file).Except(defaults).ToList();

        Assert.True(extra.Count == 0, $"{file} has keys missing from default.json: {string.Join(", ", extra)}");
    }

    [Fact]
    public void Default_HasEveryProcessAndConfigKey()
    {
        var keys = ReadKeys("default.json");
        foreach (var option in new[] { "use_small_grouping", "refill_on_finish", "refill_if_lower", "redo_path_on_refill", "water_pet_bowl", "return_to_start", "start_key", "min_stamina_reserve" })
        {
            Assert.Contains($"config.{option}.name", keys);
            Assert.Contains($"config.{option}.desc", keys);
        }

        Assert.Contains("process.unreachable", keys);
    }

    private static HashSet<string> ReadKeys(string file)
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, file)), options);
        return document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
    }
}
