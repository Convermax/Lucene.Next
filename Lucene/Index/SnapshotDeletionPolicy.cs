namespace Lucene.Index;

/// <summary>
/// <para>
/// An <see cref="IndexDeletionPolicy"/> that wraps any other <see cref="IndexDeletionPolicy"/> and adds the
/// ability to hold and later release snapshots of an index. While a snapshot is held, the <see cref="IndexWriter"/> will not remove any files associated with it even if the index is otherwise being
/// actively, arbitrarily changed. Because we wrap another arbitrary <see cref="IndexDeletionPolicy"/>,
/// this gives you the freedom to continue using whatever <see cref="IndexDeletionPolicy"/> you would
/// normally want to use with your index.
/// </para>
/// <para>
/// This class maintains all snapshots in-memory, and so the information is not persisted and not
/// protected against system failures. If persistence is important, you can use <see cref="PersistentSnapshotDeletionPolicy"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SnapshotDeletionPolicy : IndexDeletionPolicy
{
    /// <summary>
    /// Records how many snapshots are held against each commit generation
    /// </summary>
    protected readonly Dictionary<long, int> refCounts = new Dictionary<long, int>();
    /// <summary>
    /// Used to map gen to IndexCommit.
    /// </summary>
    protected readonly Dictionary<long, IndexCommit> indexCommits = new Dictionary<long, IndexCommit>();
    /// <summary>
    /// Wrapped <see cref="IndexDeletionPolicy"/>
    /// </summary>
    private readonly IndexDeletionPolicy primary;
    /// <summary>
    /// Most recently committed <see cref="IndexCommit"/>.
    /// </summary>
    protected IndexCommit lastCommit;
    /// <summary>
    /// Used to detect misuse
    /// </summary>
    private bool initCalled;
    /// <summary>
    /// Sole constructor, taking the incoming <see cref="IndexDeletionPolicy"/> to wrap.
    /// </summary>
    public SnapshotDeletionPolicy(IndexDeletionPolicy primary)
    {
        this.primary = primary;
    }

    public override void OnCommit(IReadOnlyList<IndexCommit> commits)
    {
        lock (this)
        {
            primary.OnCommit(WrapCommits(commits));
            lastCommit = commits[commits.Count - 1];
        }
    }

    public override void OnInit(IReadOnlyList<IndexCommit> commits)
    {
        lock (this)
        {
            initCalled = true;
            primary.OnInit(WrapCommits(commits));
            foreach (IndexCommit commit in commits)
            {
                if (refCounts.ContainsKey(commit.Generation))
                {
                    indexCommits.Put(commit.Generation, commit);
                }
            }

            if (!commits.IsEmpty())
            {
                lastCommit = commits[commits.Count - 1];
            }
        }
    }

    /// <summary>
    /// Release a snapshotted commit.
    /// </summary>
    /// <param name="commit">the commit previously returned by <see cref="Snapshot"/></param>
    public virtual void Release(IndexCommit commit)
    {
        lock (this)
        {
            long gen = commit.Generation;
            ReleaseGen(gen);
        }
    }

    /// <summary>
    /// Release a snapshot by generation.
    /// </summary>
    protected virtual void ReleaseGen(long gen)
    {
        if (!initCalled)
        {
            throw new InvalidOperationException("this instance is not being used by IndexWriter; be sure to use the instance returned from writer.getConfig().getIndexDeletionPolicy()");
        }

        int? refCount = refCounts.GetValueOrDefaultNullable(gen);
        if (refCount == null)
        {
            throw new ArgumentException("commit gen=" + gen + " is not currently snapshotted");
        }

        int refCountInt = refCount.Value;
        if (Asserts.Enabled && !(refCountInt > 0))
            throw new InvalidOperationException("refCountInt>0");
        refCountInt--;
        if (refCountInt == 0)
        {
            refCounts.Remove(gen);
            indexCommits.Remove(gen);
        }
        else
        {
            refCounts.Put(gen, refCountInt);
        }
    }

    /// <summary>
    /// Increments the refCount for this <see cref="IndexCommit"/>.
    /// </summary>
    protected virtual void IncRef(IndexCommit ic)
    {
        lock (this)
        {
            long gen = ic.Generation;
            int? refCount = refCounts.GetValueOrDefaultNullable(gen);
            int refCountInt;
            if (refCount == null)
            {
                indexCommits.Put(gen, lastCommit);
                refCountInt = 0;
            }
            else
            {
                refCountInt = refCount.Value;
            }

            refCounts.Put(gen, refCountInt + 1);
        }
    }

    /// <summary>
    /// <para>
    /// Snapshots the last commit and returns it. Once a commit is 'snapshotted,' it is protected from
    /// deletion (as long as this <see cref="IndexDeletionPolicy"/> is used). The snapshot can be removed by
    /// calling <see cref="Release(IndexCommit)"/> followed by a call to <see cref="IndexWriter.DeleteUnusedFiles()"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> while the snapshot is held, the files it references will not be deleted, which
    /// will consume additional disk space in your index. If you take a snapshot at a particularly bad
    /// time (say just before you call forceMerge) then in the worst case this could consume an extra
    /// 1X of your total index size, until you release the snapshot.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">if this index does not have any commits yet</exception>
    /// <returns>the <see cref="IndexCommit"/> that was snapshotted.</returns>
    public virtual IndexCommit Snapshot()
    {
        lock (this)
        {
            if (!initCalled)
            {
                throw new InvalidOperationException("this instance is not being used by IndexWriter; be sure to use the instance returned from writer.getConfig().getIndexDeletionPolicy()");
            }

            if (lastCommit == null)
            {
                // No commit yet, eg this is a new IndexWriter:
                throw new InvalidOperationException("No index commit to snapshot");
            }

            IncRef(lastCommit);
            return lastCommit;
        }
    }

    /// <summary>
    /// Returns all IndexCommits held by at least one snapshot.
    /// </summary>
    public virtual IList<IndexCommit> GetSnapshots()
    {
        lock (this)
        {
            return new List<IndexCommit>(indexCommits.Values());
        }
    }

    /// <summary>
    /// Returns the total number of snapshots currently held.
    /// </summary>
    public virtual int SnapshotCount
    {
        get
        {
            lock (this)
            {
                int total = 0;
                foreach (int refCount in refCounts.Values())
                {
                    total += refCount;
                }

                return total;
            }
        }
    }

    /// <summary>
    /// Retrieve an <see cref="IndexCommit"/> from its generation; returns null if this IndexCommit is not
    /// currently snapshotted
    /// </summary>
    public virtual IndexCommit GetIndexCommit(long gen)
    {
        lock (this)
        {
            return indexCommits.GetValueOrDefault(gen);
        }
    }

    /// <summary>
    /// Wraps each <see cref="IndexCommit"/> as a <see cref="SnapshotCommitPoint"/>.
    /// </summary>
    private IReadOnlyList<IndexCommit> WrapCommits(IReadOnlyList<IndexCommit> commits)
    {
        List<IndexCommit> wrappedCommits = new List<IndexCommit>(commits.Count);
        foreach (IndexCommit ic in commits)
        {
            wrappedCommits.Add(new SnapshotCommitPoint(this, ic));
        }

        return wrappedCommits;
    }

    /// <summary>
    /// Wraps a provided <see cref="IndexCommit"/> and prevents it from being deleted.
    /// </summary>
    private class SnapshotCommitPoint : IndexCommit
    {
        /// <summary>
        /// The <see cref="IndexCommit"/> we are preventing from deletion.
        /// </summary>
        protected IndexCommit cp;
        /// <summary>
        /// Creates a <c>SnapshotCommitPoint</c> wrapping the provided <see cref="IndexCommit"/>.
        /// </summary>
        internal SnapshotCommitPoint(SnapshotDeletionPolicy pclass, IndexCommit cp)
        {
            this.pclass = pclass;
            this.cp = cp;
        }

        public override string ToString()
        {
            return "SnapshotDeletionPolicy.SnapshotCommitPoint(" + cp + ")";
        }

        public override void Delete()
        {
            lock (this.pclass)
            {
                // Suppress the delete request if this commit point is
                // currently snapshotted.
                if (!this.pclass.refCounts.ContainsKey(cp.Generation))
                {
                    cp.Delete();
                }
            }
        }

        public override Directory Directory => cp.Directory;

        public override ICollection<string> FileNames => cp.FileNames;

        public override long Generation => cp.Generation;

        public override string SegmentsFileName => cp.SegmentsFileName;

        public override IDictionary<string, string> UserData => cp.UserData;

        public override bool IsDeleted => cp.IsDeleted;

        public override int SegmentCount => cp.SegmentCount;

        private readonly SnapshotDeletionPolicy pclass;
    }
}
