using Sherlog.Core.Recipes;
using Sherlog.Fixes.Actions;

namespace Sherlog.Core.Tests.Recipes;

/// <summary>The guides in <c>library/guides</c> and the format they are written in.</summary>
public class GuideTests
{
    private const string Valid = "# Update the app\n\n1. Open the app.\n2. Install the update.\n\nSource: https://example.com/help\n";

    private static IReadOnlyDictionary<string, Guide> Library => GuideLibrary.Load(Repo.Path("library", "guides"));

    private static IReadOnlySet<string> NamedInRecipes =>
        RecipeLoader.LoadFolders([Repo.Path("library", "recipes")], Repo.SchemaPath).Recipes
            .SelectMany(r => r.Fixes)
            .SelectMany(f => f.Actions)
            .OfType<ShowGuidance>()
            .Select(a => a.Guide)
            .ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void Every_guide_named_in_a_recipe_exists()
    {
        Assert.Empty(NamedInRecipes.Except(Library.Keys).Order());
    }

    [Fact]
    public void Every_guide_is_used()
    {
        Assert.Empty(Library.Keys.Except(NamedInRecipes).Order());
    }

    [Fact]
    public void Every_guide_has_steps_and_a_source()
    {
        Assert.NotEmpty(Library);
        Assert.All(Library.Values, g =>
        {
            Assert.NotEmpty(g.Title);
            Assert.InRange(g.Steps.Count, 1, GuideLibrary.MaxSteps);
            Assert.StartsWith("https://", g.Source);
        });
    }

    // A net for the obvious wordings, not a replacement for review: no guide may weaken Windows or an antivirus.
    [Fact]
    public void No_guide_tells_people_to_turn_off_a_security_feature()
    {
        const string Off = @"\b(turn(ing)? off|switch(ing)? off|disabl\w*|uninstall\w*|remov\w*|paus\w*|stop\w*)\b";
        const string Security = @"\b(antivirus|firewall|defender|bitdefender|avast|avg|sophos|core isolation|memory integrity|secure boot|protection|user account control|uac|battleye|anti-cheat)\b";

        Assert.All(Library.Values.SelectMany(g => g.Steps), step =>
            Assert.DoesNotMatch($"(?i){Off}[^.]*{Security}", step));
    }

    // A file's name and folder don't prove it is safe: malware can copy both. Only its maker or the antivirus maker can say.
    [Fact]
    public void No_guide_tells_people_to_let_a_blocked_file_through()
    {
        const string Allow = @"\b(?<!don't )(allow\w*|exclu\w*|exception|whitelist\w*|restor\w*|trust\w*)\b";
        const string Blocker = @"\b(antivirus|firewall|defender|quarantine|bitdefender|avast|avg|sophos)\b";

        Assert.All(Library.Values.SelectMany(g => g.Steps), step =>
            Assert.DoesNotMatch($"(?i)({Allow}[^.]*{Blocker}|{Blocker}[^.]*{Allow})", step));
    }

    [Fact]
    public void Valid_guide_is_read()
    {
        var guide = Assert.Single(Load(Valid)).Value;

        Assert.Equal("my-guide", guide.Id);
        Assert.Equal("Update the app", guide.Title);
        Assert.Equal(["Open the app.", "Install the update."], guide.Steps);
        Assert.Equal("https://example.com/help", guide.Source);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1. No title.\n\nSource: https://example.com/\n")]
    [InlineData("# No steps\n\nSource: https://example.com/\n")]
    [InlineData("# No source\n\n1. Open the app.\n")]
    [InlineData("# Unsafe source\n\n1. Open the app.\n\nSource: http://example.com/\n")]
    [InlineData("# Wrong number\n\n1. Open the app.\n3. Close it.\n\nSource: https://example.com/\n")]
    [InlineData("# Stray text\n\n1. Open the app.\nand more\n\nSource: https://example.com/\n")]
    [InlineData("# Too long\n\n1. a\n2. a\n3. a\n4. a\n5. a\n6. a\n7. a\n8. a\n9. a\n\nSource: https://example.com/\n")]
    public void Malformed_guide_is_an_error_naming_the_file(string text)
    {
        Assert.Contains("my-guide.md", Assert.Throws<FormatException>(() => Load(text)).Message);
    }

    [Fact]
    public void Missing_folder_has_no_guides()
    {
        Assert.Empty(GuideLibrary.Load(Repo.Path("library", "no-such-folder")));
    }

    private static IReadOnlyDictionary<string, Guide> Load(string text)
    {
        var dir = Directory.CreateTempSubdirectory("sherlog-guides-");
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "my-guide.md"), text);
            return GuideLibrary.Load(dir.FullName);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
