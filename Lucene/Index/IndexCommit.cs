namespace Lucene.Index;

/// <summary>
/// <para>
/// Expert: represents a single commit into an index as seen by the <see cref="IndexDeletionPolicy"/> or
/// <see cref="IndexReader"/>.
/// </para>
/// <para>
/// Changes to the content of an index are made visible only after the writer who made that change
/// commits by writing a new segments file (<c>segments_N</c>). This point in time, when the
/// action of writing of a new segments file to the directory is completed, is an index commit.
/// </para>
/// <para>
/// Each index commit point has a unique segments file associated with it. The segments file
/// associated with a later index commit point would have a larger N.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class IndexCommit : IComparable<IndexCommit>
{
    /// <summary>
    /// Get the segments file (<c>segments_N</c>) associated with this commit point.
    /// </summary>
    public abstract string GetSegmentsFileName();
    /// <summary>
    /// Returns all index files referenced by this commit point.
    /// </summary>
    public abstract ICollection<string> GetFileNames();
    /// <summary>
    /// Returns the <see cref="Lucene.Store.Directory"/> for the index.
    /// </summary>
    public abstract Directory GetDirectory();
    /// <summary>
    /// <para>
    /// Delete this commit point. This only applies when using the commit point in the context of
    /// IndexWriter's IndexDeletionPolicy.
    /// </para>
    /// <para>
    /// Upon calling this, the writer is notified that this commit point should be deleted.
    /// </para>
    /// <para>
    /// Decision that a commit-point should be deleted is taken by the <see cref="IndexDeletionPolicy"/>
    /// in effect and therefore this should only be called by its <see cref="IndexDeletionPolicy.OnInit">onInit()</see> or <see cref="IndexDeletionPolicy.OnCommit">onCommit()</see> methods.
    /// </para>
    /// </summary>
    public abstract void Delete();
    /// <summary>
    /// Returns true if this commit should be deleted; this is only used by <see cref="IndexWriter"/> after
    /// invoking the <see cref="IndexDeletionPolicy"/>.
    /// </summary>
    public abstract bool IsDeleted();
    /// <summary>
    /// Returns number of segments referenced by this commit.
    /// </summary>
    public abstract int GetSegmentCount();
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected IndexCommit()
    {
    }

    /// <summary>
    /// Two IndexCommits are equal if both their Directory and versions are equal.
    /// </summary>
    public override bool Equals(object other)
    {
        if (other is IndexCommit otherCommit)
        {
            return otherCommit.GetDirectory() == GetDirectory() && otherCommit.GetGeneration() == GetGeneration();
        }
        else
        {
            return false;
        }
    }

    public override int GetHashCode()
    {
        return GetDirectory().GetHashCode() + GetGeneration().GetHashCode();
    }

    /// <summary>
    /// Returns the generation (the _N in segments_N) for this IndexCommit
    /// </summary>
    public abstract long GetGeneration();
    /// <summary>
    /// Returns userData, previously passed to <see cref="IndexWriter.SetLiveCommitData(IEnumerable{KeyValuePair{string, string}})"/> for this
    /// commit. Map is <c>String -&gt; String</c>.
    /// </summary>
    public abstract IDictionary<string, string> GetUserData();
    public virtual int CompareTo(IndexCommit commit)
    {
        if (GetDirectory() != commit.GetDirectory())
        {
            throw new NotSupportedException("cannot compare IndexCommits from different Directory instances");
        }

        long gen = GetGeneration();
        long comgen = commit.GetGeneration();
        return gen.CompareTo(comgen);
    }

    /// <summary>
    /// Package-private API for IndexWriter to init from a commit-point pulled from an NRT or non-NRT
    /// reader.
    /// </summary>
    internal virtual StandardDirectoryReader GetReader()
    {
        return null;
    }
}
