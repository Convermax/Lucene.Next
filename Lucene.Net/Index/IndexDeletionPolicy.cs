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

namespace Lucene.Index;
public abstract class IndexDeletionPolicy
{
    /// <summary>
    /// Sole constructor, typically called by sub-classes constructors.
    /// </summary>
    protected IndexDeletionPolicy()
    {
    }

    /// <summary>
    /// This is called once when a writer is first instantiated to give the policy a chance to remove
    /// old commit points.
    /// 
    /// <p>The writer locates all index commits present in the index directory and calls this method.
    /// The policy may choose to delete some of the commit points, doing so by calling method {@link
    /// IndexCommit#delete delete()} of {@link IndexCommit}.
    /// 
    /// <p><u>Note:</u> the last CommitPoint is the most recent one, i.e. the "front index state". Be
    /// careful not to delete it, unless you know for sure what you are doing, and unless you can
    /// afford to lose the index content while doing that.
    /// </summary>
    /// <param name = "commits">List of current {@link IndexCommit point-in-time commits}, sorted by age (the
    ///     0th one is the oldest commit). Note that for a new index this method is invoked with an
    ///     empty list.</param>
    public abstract void OnInit(IReadOnlyList<IndexCommit> commits);
    /// <summary>
    /// This is called each time the writer completed a commit. This gives the policy a chance to
    /// remove old commit points with each commit.
    /// 
    /// <p>The policy may now choose to delete old commit points by calling method {@link
    /// IndexCommit#delete delete()} of {@link IndexCommit}.
    /// 
    /// <p>This method is only called when {@link IndexWriter#commit} or {@link IndexWriter#close} is
    /// called, or possibly not at all if the {@link IndexWriter#rollback} is called.
    /// 
    /// <p><u>Note:</u> the last CommitPoint is the most recent one, i.e. the "front index state". Be
    /// careful not to delete it, unless you know for sure what you are doing, and unless you can
    /// afford to lose the index content while doing that.
    /// </summary>
    /// <param name = "commits">List of {@link IndexCommit}, sorted by age (the 0th one is the oldest commit).</param>
    public abstract void OnCommit(IReadOnlyList<IndexCommit> commits);
}