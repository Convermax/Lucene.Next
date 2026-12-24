namespace Lucene.Index;

/// <summary>
/// <para>
/// Expert: policy for deletion of stale <see cref="IndexCommit">index commits</see>.
/// </para>
/// <para>
/// Implement this interface, and set it on <see cref="IndexWriterConfig.SetIndexDeletionPolicy(IndexDeletionPolicy)"/> to customize when older <see cref="IndexCommit">point-in-time commits</see> are deleted from the index directory.
/// </para>
/// <para>
/// The default deletion policy is <see cref="KeepOnlyLastCommitDeletionPolicy"/>, always removes old
/// commits as soon as a new commit is done (this matches the behavior before 2.2).
/// </para>
/// <para>
/// One expected use case for this (and the reason why it was first created) is to work around
/// problems with an index directory accessed via filesystems like NFS because NFS does not provide
/// the "delete on last close" semantics that Lucene's "point in time" search normally relies on. By
/// implementing a custom deletion policy, such as "a commit is only removed once it has been stale
/// for more than X minutes", you can give your readers time to refresh to the new commit before
/// <see cref="IndexWriter"/> removes the old commits. Note that doing so will increase the storage
/// requirements of the index. See <see href="http://issues.apache.org/jira/browse/LUCENE-710">LUCENE-710</see> for details.
/// </para>
/// </summary>
public abstract class IndexDeletionPolicy
{
    /// <summary>
    /// Sole constructor, typically called by sub-classes constructors.
    /// </summary>
    protected IndexDeletionPolicy()
    {
    }

    /// <summary>
    /// <para>
    /// This is called once when a writer is first instantiated to give the policy a chance to remove
    /// old commit points.
    /// </para>
    /// <para>
    /// The writer locates all index commits present in the index directory and calls this method.
    /// The policy may choose to delete some of the commit points, doing so by calling method <see cref="IndexCommit.Delete">delete()</see> of <see cref="IndexCommit"/>.
    /// </para>
    /// <para>
    /// <b>Note:</b> the last CommitPoint is the most recent one, i.e. the "front index state". Be
    /// careful not to delete it, unless you know for sure what you are doing, and unless you can
    /// afford to lose the index content while doing that.
    /// </para>
    /// </summary>
    /// <param name="commits">List of current <see cref="IndexCommit">point-in-time commits</see>, sorted by age (the
    ///     0th one is the oldest commit). Note that for a new index this method is invoked with an
    ///     empty list.</param>
    public abstract void OnInit(IReadOnlyList<IndexCommit> commits);
    /// <summary>
    /// <para>
    /// This is called each time the writer completed a commit. This gives the policy a chance to
    /// remove old commit points with each commit.
    /// </para>
    /// <para>
    /// The policy may now choose to delete old commit points by calling method <see cref="IndexCommit.Delete">delete()</see> of <see cref="IndexCommit"/>.
    /// </para>
    /// <para>
    /// This method is only called when <see cref="IndexWriter.Commit"/> or <see cref="IndexWriter.Dispose"/> is
    /// called, or possibly not at all if the <see cref="IndexWriter.Rollback"/> is called.
    /// </para>
    /// <para>
    /// <b>Note:</b> the last CommitPoint is the most recent one, i.e. the "front index state". Be
    /// careful not to delete it, unless you know for sure what you are doing, and unless you can
    /// afford to lose the index content while doing that.
    /// </para>
    /// </summary>
    /// <param name="commits">List of <see cref="IndexCommit"/>, sorted by age (the 0th one is the oldest commit).</param>
    public abstract void OnCommit(IReadOnlyList<IndexCommit> commits);
}
