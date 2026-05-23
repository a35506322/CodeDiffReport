using DiffPlex;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;

namespace CodeDiffReport.Diff;

public static class SideBySideBuilder
{
    private static readonly SideBySideDiffBuilder Builder = new(new Differ());

    public static SideBySideDiffModel Build(string? oldText, string? newText)
    {
        return Builder.BuildDiffModel(
            oldText ?? string.Empty,
            newText ?? string.Empty,
            ignoreWhitespace: false);
    }
}
