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