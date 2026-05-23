namespace CodeDiffReport.Models;

public enum FileChangeKind
{
    Added,
    Deleted,
    Modified,
    Renamed,
    Copied,
    TypeChanged,
    Unmodified
}

public sealed record FileChange
{
    public required string OldPath { get; init; }
    public required string NewPath { get; init; }
    public required FileChangeKind Kind { get; init; }
    public string? OldContent { get; init; }
    public string? NewContent { get; init; }
    public int LinesAdded { get; init; }
    public int LinesDeleted { get; init; }
    public bool IsBinary { get; init; }

    public string DisplayPath => Kind == FileChangeKind.Renamed && OldPath != NewPath
        ? $"{OldPath} → {NewPath}"
        : NewPath;
}

public sealed record DiffReport
{
    public required string BaseRef { get; init; }
    public required string TargetRef { get; init; }
    public required string BaseCommitSha { get; init; }
    public required string TargetCommitSha { get; init; }
    public required string RepoPath { get; init; }
    public required DateTimeOffset GeneratedAt { get; init; }
    public required IReadOnlyList<FileChange> Files { get; init; }

    public int TotalAdded => Files.Sum(f => f.LinesAdded);
    public int TotalDeleted => Files.Sum(f => f.LinesDeleted);
}
