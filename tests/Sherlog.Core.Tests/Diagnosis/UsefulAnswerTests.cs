using Sherlog.Core.Diagnosis;
using Sherlog.Core.Evidence;
using Sherlog.Core.Recipes;

namespace Sherlog.Core.Tests.Diagnosis;

/// <summary>Gate 1 (ADR 0017): every crash gets an answer that says what happened, where it points, and what to try.</summary>
public class UsefulAnswerTests
{
    private static Sherlog.Core.Diagnosis.Diagnosis Explain(params CrashEvent[] crashes) =>
        new Diagnoser([], TimeZoneInfo.Utc).Diagnose(Make.Group(crashes));

    [Fact]
    public void A_failure_in_the_apps_own_folder_points_to_the_app_but_stays_unclear()
    {
        var d = Explain(Make.AppCrash(Make.T0, "Game.exe", "engine.dll") with { InOwnFolder = true });

        Assert.Equal(ConfidenceLevel.Unclear, d.Confidence);
        Assert.Equal("Game.exe failed in its own files. We don't know yet why.", d.Summary);
        Assert.Contains("points to Game.exe, or an add-on in its folder", d.Details);
        Assert.Contains("engine.dll, a file in Game.exe's own folder", d.WhatWeKnow);
    }

    [Fact]
    public void A_failure_in_the_apps_program_file_says_so()
    {
        var d = Explain(
            Make.AppCrash(Make.T0, "Game.exe", "Game.exe") with { InOwnFolder = true },
            Make.AppCrash(Make.T0.AddHours(1), "Game.exe", "Game.exe") with { InOwnFolder = true });

        Assert.Equal("Game.exe keeps failing in its own files. We don't know yet why.", d.Summary);
        Assert.Contains("Windows recorded the failure in Game.exe, its own program file", d.WhatWeKnow);
    }

    [Fact]
    public void A_failure_elsewhere_blames_no_program()
    {
        var d = Explain(Make.AppCrash(Make.T0, "Game.exe", "ntdll.dll"));

        Assert.Equal("We don't know yet why Game.exe closed.", d.Summary);
        Assert.DoesNotContain("points to", d.Details);
        Assert.DoesNotContain("own", d.WhatWeKnow);
    }

    public static TheoryData<string> Sources => new(
        EvidenceSources.ApplicationError, EvidenceSources.ApplicationHang, EvidenceSources.DisplayReset, EvidenceSources.BugCheck,
        EvidenceSources.UnexpectedShutdown, EvidenceSources.ErrorReport, EvidenceSources.AppPopup);

    [Theory]
    [MemberData(nameof(Sources))]
    public void Every_kind_of_crash_gets_a_next_step_without_a_recipe(string source)
    {
        var d = Explain(Make.AppCrash(Make.T0, source: source));

        Assert.False(string.IsNullOrWhiteSpace(d.Summary));
        Assert.False(string.IsNullOrWhiteSpace(d.Details));
        Assert.False(string.IsNullOrWhiteSpace(d.WhatWeKnow));
    }

    [Fact]
    public void Every_recipe_gives_at_least_one_thing_to_try()
    {
        var recipes = RecipeLoader.LoadFolders([Repo.Path("library", "recipes")], Repo.SchemaPath).Recipes;

        Assert.NotEmpty(recipes);
        Assert.All(recipes, r => Assert.NotEmpty(r.Fixes));
    }
}
