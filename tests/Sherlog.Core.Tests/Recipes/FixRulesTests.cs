using Sherlog.Core.Recipes;
using Sherlog.Fixes.Actions;

namespace Sherlog.Core.Tests.Recipes;

/// <summary>What a recipe's fixes may contain (ADR 0020 and ADR 0021).</summary>
public class FixRulesTests
{
    private const string StartupAction = "      - action: disable_startup_entry\n        params: { program: Example.exe }\n";
    private const string CheckAction = "      - action: run_system_check\n        params: { check: sfc }\n";
    private const string GuideAction = "      - action: show_guidance\n        params: { guide: update-bios }\n";

    [Fact]
    public void Likely_recipe_with_startup_change_loads()
    {
        var recipe = Loads(Recipe("likely", "moderate", StartupAction));

        Assert.Equal(new DisableStartupEntry("Example.exe"), Assert.Single(Assert.Single(recipe.Fixes).Actions));
    }

    [Fact]
    public void Unclear_recipe_with_startup_change_is_rejected()
    {
        Assert.Contains("Likely", Rejected(Recipe("unclear", "moderate", StartupAction)));
    }

    // The exception in ADR 0021: Windows' own check only looks, and repair waits until it finds damage.
    [Fact]
    public void Unclear_recipe_with_system_check_loads()
    {
        Loads(Recipe("unclear", "moderate", CheckAction));
    }

    [Theory]
    [InlineData(StartupAction)]
    [InlineData(CheckAction)]
    public void Risk_below_the_action_minimum_is_rejected(string action)
    {
        Assert.Contains("moderate", Rejected(Recipe("likely", "safe", action)));
    }

    [Fact]
    public void Higher_risk_than_the_minimum_loads()
    {
        Loads(Recipe("likely", "advanced", StartupAction));
        Loads(Recipe("unclear", "advanced", GuideAction));
    }

    [Theory]
    [InlineData(StartupAction + GuideAction)]
    [InlineData(CheckAction + CheckAction)]
    public void Fix_mixing_admin_and_other_actions_is_rejected(string actions)
    {
        Assert.Contains("on its own", Rejected(Recipe("likely", "moderate", actions)));
    }

    [Theory]
    [InlineData("rollback_driver")]
    [InlineData("end_process")]
    [InlineData("set_allowlisted_setting")]
    [InlineData("run_command")]
    public void Actions_outside_the_list_are_rejected(string action)
    {
        Rejected(Recipe("likely", "moderate", $"      - action: {action}\n"));
    }

    [Theory]
    [InlineData("      - action: verify_game_files\n        params: { appid: \"730\" }\n")]
    [InlineData("      - action: run_system_check\n        params: { check: sfc, arguments: x }\n")]
    [InlineData("      - action: run_system_check\n")]
    [InlineData("      - action: run_system_check\n        params: { check: chkdsk }\n")]
    [InlineData("      - action: show_guidance\n        params: { guide: 5 }\n")]
    [InlineData("      - action: show_guidance\n        params: { guide: null }\n")]
    [InlineData("      - action: open_url\n        params: { url: \"https://evil.example/\" }\n")]
    [InlineData("      - action: open_settings_page\n        params: { uri: \"ms-settings:privacy\" }\n")]
    public void Wrong_parameters_are_rejected(string action)
    {
        Rejected(Recipe("likely", "moderate", action));
    }

    [Fact]
    public void Error_names_the_fix_and_the_problem()
    {
        var error = Rejected(Recipe("likely", "moderate", "      - action: open_url\n        params: { url: \"https://evil.example/\" }\n"));

        Assert.Contains("fix-1", error);
        Assert.Contains("evil.example", error);
    }

    [Fact]
    public void Every_library_recipe_loads()
    {
        var result = RecipeLoader.LoadFolders([Repo.Path("library", "recipes")], Repo.SchemaPath);

        Assert.Empty(result.Errors);
        Assert.NotEmpty(result.Recipes);
    }

    private static Recipe Loads(string yaml)
    {
        var result = Load(yaml);
        Assert.Empty(result.Errors);
        return Assert.Single(result.Recipes);
    }

    private static string Rejected(string yaml)
    {
        var result = Load(yaml);
        Assert.Empty(result.Recipes);
        return Assert.Single(result.Errors).Message;
    }

    private static RecipeLoadResult Load(string yaml)
    {
        var dir = Directory.CreateTempSubdirectory("sherlog-fix-rules-");
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "recipe.yaml"), yaml);
            return RecipeLoader.LoadFolders([dir.FullName], Repo.SchemaPath);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    private static string Recipe(string confidence, string risk, string actions) =>
        $"""
        id: test-recipe
        version: 1
        title: A recipe for testing fixes
        category: crash
        references:
          - https://learn.microsoft.com/en-us/
        match:
          any:
            - source: application-error
              faulting_module: example.dll
        confidence:
          default: {confidence}
        diagnosis:
          summary: "Example App stopped working."
        fixes:
          - id: fix-1
            risk: {risk}
            explain: "Do something about Example App."
            actions:

        """ + actions + """
        examples:
          - source: application-error
            faulting_module: example.dll

        """;
}
