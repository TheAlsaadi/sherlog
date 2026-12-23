namespace Sherlog.Cli.Tests;

public class RecipesCommandTests
{
    [Fact]
    public void Recipes_check_passes_on_valid_library()
    {
        var cli = new CliHarness();

        Assert.Equal(0, cli.Run("recipes", "check", "--library", CliHarness.ValidRecipes));
        Assert.Contains("1 recipe OK", cli.Out.ToString());
    }

    [Fact]
    public void Recipes_check_fails_on_invalid_library()
    {
        var cli = new CliHarness();

        Assert.Equal(1, cli.Run("recipes", "check", "--library", CliHarness.MixedRecipes));
        Assert.Contains("bad.yaml", cli.Error.ToString());
    }

    [Fact]
    public void Recipes_check_uses_the_bundled_library_by_default()
    {
        var cli = new CliHarness();

        Assert.Equal(0, cli.Run("recipes", "check"));
        Assert.Contains("OK", cli.Out.ToString());
    }

    [Fact]
    public void Recipes_check_fails_when_a_recipe_names_a_guide_that_does_not_exist()
    {
        var dir = Directory.CreateTempSubdirectory("sherlog-check-");
        try
        {
            var recipe = File.ReadAllText(Directory.GetFiles(CliHarness.ValidRecipes, "*.yaml").Single());
            File.WriteAllText(Path.Combine(dir.FullName, "recipe.yaml"), recipe.Replace("roll-back-graphics-driver", "no-such-guide"));
            var cli = new CliHarness();

            Assert.Equal(1, cli.Run("recipes", "check", "--library", dir.FullName));
            Assert.Contains("no-such-guide", cli.Error.ToString());
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public void Missing_library_folder_is_an_error()
    {
        var cli = new CliHarness();

        Assert.Equal(1, cli.Run("recipes", "check", "--library", "Z:\\no\\such\\folder"));
        Assert.Contains("no such folder", cli.Error.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
