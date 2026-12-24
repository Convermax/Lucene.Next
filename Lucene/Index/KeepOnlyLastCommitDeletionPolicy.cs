namespace Lucene.Index;

/// <summary>
/// This <see cref="IndexDeletionPolicy"/> implementation that keeps only the most recent commit and
/// immediately removes all prior commits after a new commit is done. This is the default deletion
/// policy.
/// </summary>
public sealed class KeepOnlyLastCommitDeletionPolicy : IndexDeletionPolicy
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public KeepOnlyLastCommitDeletionPolicy()
    {
    }

    /// <summary>
    /// Deletes all commits except the most recent one.
    /// </summary>
    public override void OnInit(IReadOnlyList<IndexCommit> commits)
    {
        // Note that commits.size() should normally be 1:
        OnCommit(commits);
    }

    /// <summary>
    /// Deletes all commits except the most recent one.
    /// </summary>
    public override void OnCommit(IReadOnlyList<IndexCommit> commits)
    {
        // Note that commits.size() should normally be 2 (if not
        // called by onInit above):
        int size = commits.Count;
        for (int i = 0; i < size - 1; i++)
        {
            commits[i].Delete();
        }
    }
}
