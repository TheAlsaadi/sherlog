namespace Sherlog.Core.Recipes;

/// <summary>Steps a person follows themselves. Recipes name one with the <c>show_guidance</c> action.</summary>
public sealed record Guide(string Id, string Title, IReadOnlyList<string> Steps, string Source);

/// <summary>Reads the guides in <c>library/guides</c> (format in docs/recipe-format.md).</summary>
public static class GuideLibrary
{
    public const int MaxSteps = 8;

    private const string SourcePrefix = "Source: ";

    /// <summary>Every <c>*.md</c> file in the folder, by file name without the extension.</summary>
    /// <exception cref="FormatException">A guide does not follow the format.</exception>
    public static IReadOnlyDictionary<string, Guide> Load(string folder) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.md").Select(Read).ToDictionary(g => g.Id, StringComparer.Ordinal)
            : new Dictionary<string, Guide>();

    private static Guide Read(string file)
    {
        var lines = File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0 || !lines[0].StartsWith("# ", StringComparison.Ordinal))
        {
            throw Error(file, "the first line must be a title that starts with '# '.");
        }

        var source = lines[^1].StartsWith(SourcePrefix, StringComparison.Ordinal) ? lines[^1][SourcePrefix.Length..] : string.Empty;
        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw Error(file, "the last line must be 'Source: ' and an https link.");
        }

        var steps = lines[1..^1].Select((line, i) => Step(file, line, i + 1)).ToList();
        if (steps.Count is 0 or > MaxSteps)
        {
            throw Error(file, $"it needs 1 to {MaxSteps} steps, but has {steps.Count}.");
        }

        return new Guide(Path.GetFileNameWithoutExtension(file), lines[0][2..].Trim(), steps, source);
    }

    private static string Step(string file, string line, int number)
    {
        var prefix = $"{number}. ";
        return line.StartsWith(prefix, StringComparison.Ordinal)
            ? line[prefix.Length..].Trim()
            : throw Error(file, $"expected step {number} on one line starting with '{prefix}', but found '{line}'.");
    }

    private static FormatException Error(string file, string problem) => new($"{Path.GetFileName(file)}: {problem}");
}
