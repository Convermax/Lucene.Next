using Org.Apache.Lucene.Store;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public abstract class IndexCommit : IComparable<IndexCommit>
{
    /// <summary>
    /// Get the segments file (<code>segments_N</code>) associated with this commit point.
    /// </summary>
    public abstract string GetSegmentsFileName();
    /// <summary>
    /// Returns all index files referenced by this commit point.
    /// </summary>
    public abstract Collection<string> GetFileNames();
    /// <summary>
    /// Returns the {@link Directory} for the index.
    /// </summary>
    public abstract Org.Apache.Lucene.Store.Directory GetDirectory();
    /// <summary>
    /// Delete this commit point. This only applies when using the commit point in the context of
    /// IndexWriter's IndexDeletionPolicy.
    /// 
    /// <p>Upon calling this, the writer is notified that this commit point should be deleted.
    /// 
    /// <p>Decision that a commit-point should be deleted is taken by the {@link IndexDeletionPolicy}
    /// in effect and therefore this should only be called by its {@link IndexDeletionPolicy#onInit
    /// onInit()} or {@link IndexDeletionPolicy#onCommit onCommit()} methods.
    /// </summary>
    public abstract void Delete();
    /// <summary>
    /// Returns true if this commit should be deleted; this is only used by {@link IndexWriter} after
    /// invoking the {@link IndexDeletionPolicy}.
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
        if (other is IndexCommit)
        {
            IndexCommit otherCommit = (IndexCommit)(other);
            return otherCommit.GetDirectory() == GetDirectory() && otherCommit.GetGeneration() == GetGeneration();
        }
        else
        {
            return false;
        }
    }

    public override int GetHashCode()
    {
        return GetDirectory().GetHashCode() + Long.ValueOf(GetGeneration()).GetHashCode();
    }

    /// <summary>
    /// Returns the generation (the _N in segments_N) for this IndexCommit
    /// </summary>
    public abstract long GetGeneration();
    /// <summary>
    /// Returns userData, previously passed to {@link IndexWriter#setLiveCommitData(Iterable)} for this
    /// commit. Map is {@code String -> String}.
    /// </summary>
    public abstract Dictionary<string, string> GetUserData();
    public virtual int CompareTo(IndexCommit commit)
    {
        if (GetDirectory() != commit.GetDirectory())
        {
            throw new NotSupportedException("cannot compare IndexCommits from different Directory instances");
        }

        long gen = GetGeneration();
        long comgen = commit.GetGeneration();
        return Long.Compare(gen, comgen);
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