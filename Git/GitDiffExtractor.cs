using System.Text;
using CodeDiffReport.Models;
using LibGit2Sharp;
using LibGitChangeKind = LibGit2Sharp.ChangeKind;

namespace CodeDiffReport.Git;

public static class GitDiffExtractor
{
    public static DiffReport Extract(string repoPath, string baseRef, string targetRef)
    {
        var discovered = Repository.Discover(repoPath)
            ?? throw new InvalidOperationException($"找不到 git repository: {repoPath}");

        using var repo = new Repository(discovered);

        var baseCommit = ResolveCommit(repo, baseRef);
        var targetCommit = ResolveCommit(repo, targetRef);

        var compareOptions = new CompareOptions
        {
            IncludeUnmodified = false,
            Similarity = SimilarityOptions.Renames,
        };

        var treeChanges = repo.Diff.Compare<TreeChanges>(
            baseCommit.Tree, targetCommit.Tree, compareOptions);
        var patch = repo.Diff.Compare<Patch>(
            baseCommit.Tree, targetCommit.Tree, compareOptions);

        var files = new List<FileChange>();
        foreach (var change in treeChanges)
        {
            if (change.Status == LibGitChangeKind.Unmodified) continue;

            var patchEntry = SafeGetPatchEntry(patch, change.Path);
            var oldBlob = LookupBlob(repo, change.OldOid);
            var newBlob = LookupBlob(repo, change.Oid);
            var isBinary = (oldBlob?.IsBinary ?? false) || (newBlob?.IsBinary ?? false);

            files.Add(new FileChange
            {
                OldPath = string.IsNullOrEmpty(change.OldPath) ? change.Path : change.OldPath,
                NewPath = change.Path,
                Kind = MapKind(change.Status),
                OldContent = isBinary ? null : ReadBlob(oldBlob),
                NewContent = isBinary ? null : ReadBlob(newBlob),
                LinesAdded = patchEntry?.LinesAdded ?? 0,
                LinesDeleted = patchEntry?.LinesDeleted ?? 0,
                IsBinary = isBinary,
            });
        }

        return new DiffReport
        {
            BaseRef = baseRef,
            TargetRef = targetRef,
            BaseCommitSha = baseCommit.Sha,
            TargetCommitSha = targetCommit.Sha,
            RepoPath = repo.Info.WorkingDirectory ?? repo.Info.Path,
            GeneratedAt = DateTimeOffset.Now,
            Files = files
                .OrderBy(f => f.NewPath, StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
    }

    private static Commit ResolveCommit(Repository repo, string reference)
    {
        var branch = repo.Branches[reference];
        if (branch?.Tip != null) return branch.Tip;

        var tag = repo.Tags[reference];
        if (tag?.PeeledTarget is Commit tc) return tc;

        var obj = repo.Lookup(reference);
        return obj switch
        {
            Commit c => c,
            GitObject go => go.Peel<Commit>()
                ?? throw new ArgumentException($"reference '{reference}' 不指向 commit"),
            _ => throw new ArgumentException($"無法解析 git reference: {reference}")
        };
    }

    private static Blob? LookupBlob(Repository repo, ObjectId? oid)
    {
        if (oid is null || oid == ObjectId.Zero) return null;
        return repo.Lookup<Blob>(oid);
    }

    private static string? ReadBlob(Blob? blob)
    {
        if (blob is null) return null;
        using var stream = blob.GetContentStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static PatchEntryChanges? SafeGetPatchEntry(Patch patch, string path)
    {
        try { return patch[path]; }
        catch { return null; }
    }

    private static FileChangeKind MapKind(LibGitChangeKind status) => status switch
    {
        LibGitChangeKind.Added => FileChangeKind.Added,
        LibGitChangeKind.Deleted => FileChangeKind.Deleted,
        LibGitChangeKind.Modified => FileChangeKind.Modified,
        LibGitChangeKind.Renamed => FileChangeKind.Renamed,
        LibGitChangeKind.Copied => FileChangeKind.Copied,
        LibGitChangeKind.TypeChanged => FileChangeKind.TypeChanged,
        _ => FileChangeKind.Unmodified,
    };
}
