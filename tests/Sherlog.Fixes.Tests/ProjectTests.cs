using System.Xml.Linq;

namespace Sherlog.Fixes.Tests;

public class ProjectTests
{
    // Threat T21: this code runs with admin rights inside the fix helper, so it takes no third-party packages.
    [Fact]
    public void Fixes_project_has_no_packages()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Sherlog.slnx")))
        {
            root = root.Parent ?? throw new InvalidOperationException("Could not find Sherlog.slnx.");
        }

        var project = XDocument.Load(Path.Combine(root.FullName, "src", "Sherlog.Fixes", "Sherlog.Fixes.csproj"));

        Assert.Empty(project.Descendants("PackageReference"));
        Assert.Empty(project.Descendants("ProjectReference"));
    }
}
